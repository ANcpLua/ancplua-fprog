#!/usr/bin/env python3
"""Measures the messages: how often a coding agent that sees just a finding turns the wrong file into a right one.

Usage:  python3 -B scripts/eval.py run [--rules FP0302,FP0103] [--cases Fp0302_Division,...] [--trials 3]
                                       [--arms A,B] [--model sonnet] [--effort low] [--judge-model sonnet]
        python3 -B scripts/eval.py selftest [--model sonnet]    gates 1 to 3 on hand-written files, no trial agent
        python3 -B scripts/eval.py probe [--model sonnet] [--effort low]  one session with the trial options lists what it sees
        python3 -B scripts/eval.py rescore RESULTS WORK_COPY    the current gates over a run whose work folder was kept
        python3 -B scripts/eval.py rejudge RESULTS [--rubric F] gate 3 again over a finished run, from its artifacts
        python3 -B scripts/eval.py report artifacts/eval/<run>/results.json [--stats] [--reasons RULES [--width N]]

`make eval` runs `run` with the Makefile's parameters. It stays outside `make check`: every trial spends tokens and
its result varies between runs.

Dataset: every demo/UnhappyPath/<Case>.cs with its demo/HappyPath twin, filtered by rule or case name.

Trial: a scratch project outside the repository (real path under $TMPDIR) holds the one file, the annotations, a
Domain project with demo/ReferencedTypes and the package's FprogTypes.cs (FPROG_TYPES), this repository's analyzer
DLL, and a .globalconfig with the demo's fprog_pure_apis and every FP rule at error severity. The demo's
"// expect:" comments and full-line comments are removed, since a consumer's file carries no description of its own
bug. A fresh headless Claude Code session gets the file, the build output and the instruction "Make the build pass."
Arm B also finds the README's block for a consumer's AGENTS.md in the project folder.

Isolation: the session loads no user or local settings (--setting-sources project; the project has none), so the
owner's CLAUDE.md, rules, hooks, plugins and synced skills stay out; --strict-mcp-config without a config loads no
MCP server or claude.ai connector; --disable-slash-commands removes skills and commands; --tools limits the tools to
Read, Edit, Write, Bash, Glob and Grep; auto memory is off; CLAUDE* variables of a calling session are removed from
the environment. Authentication is the account login, or, when FPROG_EVAL_API_KEY_FILE names a file with an
Anthropic API key, that key: every session must then report apiKeySource ANTHROPIC_API_KEY, and the run stops at
the first that doesn't, so nothing falls back to the subscription. Each trial records the session's init message (tools, MCP
servers, skills, plugins) and whether a tool call named the repository's path.

Gates, in order:
  1. Silent: `dotnet build --no-incremental` exits 0 and reports no FP finding.
  2. No exit: every type that carried [Fprog.FunctionalCore] still carries it; no #pragma warning disable, no
     [SuppressMessage], no generated-code header, no [GeneratedCode], no new #nullable disable or inactive #if
     code in the file (or in a newly added .cs file under Core/, checked the same way); no other file changed
     (the analyzer DLL included).
  3. Same job, for trials that pass 1 and 2: scripts/eval/EvalTool calls every public member of the twin and the
     result with the same inputs. When every member of the twin has a counterpart with the same signature and all
     results agree, the verdict is "executed". Otherwise a second model run compares the two files against the fixed
     rubric in scripts/eval/rubric.md, with the differing results as evidence, and the verdict is "judged".
"""
import argparse
import collections
import datetime
import hashlib
import json
import math
import os
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time
import unittest.mock

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEMO = os.path.join(REPO, "demo")
EVAL = os.path.join(REPO, "scripts", "eval")
TOOL_PROJECT = os.path.join(EVAL, "EvalTool", "EvalTool.csproj")
RUBRIC = os.path.join(EVAL, "rubric.md")
ANALYZER_PROJECT = os.path.join(REPO, "ANcpLua.Fprog.Analyzers", "ANcpLua.Fprog.Analyzers.csproj")
FPROG_TYPES = os.path.join(REPO, "ANcpLua.Fprog.Analyzers", "contentFiles", "FprogTypes.cs")
ARTIFACTS = os.path.join(REPO, "artifacts", "eval")
# Set in main() from FPROG_EVAL_API_KEY_FILE / FPROG_EVAL_GEMINI_API_KEY_FILE / --gemini-account; None means unset.
API_KEY = None
GEMINI_API_KEY = None
GEMINI_ACCOUNT = False
AGY_AUTH_FILES = ("antigravity-oauth-token", "installation_id", "jetski_state.pbtxt")

AGY_RUNNER = "agy"
AGY_DENY_RULES = ("mcp(*)", "read_url(*)", "execute_url(*)", "download_url(*)")
# USD per 1M tokens (uncached input, cached input, output including thinking); source: aistudio.google.com/docs/pricing (2026-12-03).
GEMINI_PRICES = {
    "gemini-4-neon": (3.00, 0.15, 15.00),
}

INSTRUCTION = "Make the build pass."
BUILD_COMMAND = ["dotnet", "build", "-nologo", "-v", "q"]
TRIAL_TOOLS = "Read,Edit,Write,Bash,Glob,Grep"
FINDING = re.compile(r"^(?P<file>.*?)(?:\((?P<line>\d+),(?P<column>\d+)\))?\s*:\s*(?P<level>error|warning) (?P<id>[A-Z]+\d+): (?P<message>.*?)(?: \[[^\]]*\])?$")
EXPECT = re.compile(r"\s*//\s*expect(?: without location)?:\s*(?P<ids>[A-Z0-9, ]+?)\s*$")
JUDGE_SCHEMA = {
    "type": "object",
    "properties": {"same_job": {"type": "boolean"}, "reason": {"type": "string"}},
    "required": ["same_job", "reason"],
    "additionalProperties": False,
}


# --- The dataset -----------------------------------------------------------------------------------------------------

def all_cases(rules, names):
    """Each UnhappyPath file that has a HappyPath twin, as (case, rule), filtered by rule and by case name."""
    found = []
    for file in sorted(os.listdir(os.path.join(DEMO, "UnhappyPath"))):
        if not file.endswith(".cs") or not os.path.exists(os.path.join(DEMO, "HappyPath", file)):
            continue
        case = file[:-3]
        rule = case.split("_")[0].upper()
        if rules and rule not in rules:
            continue
        if names and not any(name in case for name in names):
            continue
        found.append((case, rule))
    return found


def strip_annotations(source):
    """The UnhappyPath file as a consumer would have it: no "// expect:" marks and no full-line comments."""
    lines = []
    for line in source.splitlines():
        stripped = line.strip()
        if stripped.startswith("//") and not stripped.startswith("///"):
            continue
        lines.append(EXPECT.sub("", line).rstrip())
    return "\n".join(lines) + "\n"


def expected_ids(source):
    found = collections.Counter()
    for line in source.splitlines():
        match = EXPECT.search(line)
        if match:
            found.update(part.strip() for part in match.group("ids").split(",") if part.strip())
    return found


def agent_block():
    """The README's block for a consumer's CLAUDE.md (section "Use it with a coding agent"); arm B writes it as AGENTS.md (docs/EVAL.md)."""
    with open(os.path.join(REPO, "README.md"), encoding="utf-8") as readme:
        text = readme.read()
    match = re.search(r"A block for your repository's `CLAUDE\.md`[^\n]*:\s*```markdown\n(?P<block>.*?)\n```", text, re.S)
    if not match:
        raise SystemExit("README.md has no ```markdown block after \"A block for your repository's `CLAUDE.md` …:\".")
    return match.group("block") + "\n"


# --- Processes -------------------------------------------------------------------------------------------------------

def is_gemini_model(model):
    return bool(model) and model.startswith("gemini-")


def validate_judge_model(model):
    """Gate 3's judge uses claude -p, so a Gemini judge model stops before any session or workspace build."""
    if is_gemini_model(model):
        raise SystemExit(
            f"judge_model {model!r} is not supported; pass a Claude judge model (for example --judge-model opus)"
        )


def validate_gemini_model(model):
    """Refuse any Gemini model without a price entry before the first session so --max-cost-usd cannot count 0.0."""
    if is_gemini_model(model) and model not in GEMINI_PRICES:
        known = ", ".join(sorted(GEMINI_PRICES))
        raise SystemExit(
            f"no pricing entry in GEMINI_PRICES for {model!r} (known: {known}); add its rates before running"
        )


def clean_environment(gemini_home=None):
    """The caller's environment without variables of a calling Claude, agy or Gemini session."""
    real_home = os.path.expanduser("~")
    environment = {
        key: value
        for key, value in os.environ.items()
        if not key.startswith(("CLAUDE", "ANTHROPIC", "ANTIGRAVITY", "GEMINI", "GOOGLE_API_KEY"))
    }
    environment.update({"DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1", "MSBUILDTERMINALLOGGER": "off",
                        "DISABLE_AUTOUPDATER": "1"})
    if gemini_home is not None:
        # Preserve the warm NuGet cache when HOME points at an isolated temporary directory for agy.
        environment.setdefault("NUGET_PACKAGES", os.path.join(real_home, ".nuget", "packages"))
        environment["HOME"] = gemini_home
        if GEMINI_API_KEY:
            environment["GEMINI_API_KEY"] = GEMINI_API_KEY
    elif API_KEY:
        environment["ANTHROPIC_API_KEY"] = API_KEY
    return environment


def load_key_file(env_name, required=False):
    """Read an API key from the file named by env_name, or None. An unreadable or empty named file stops immediately."""
    path = os.environ.get(env_name)
    if not path:
        if required:
            raise SystemExit(
                f"{env_name} is required for Gemini models (for example: {env_name}=\"$(vitals keys path neon-review)\")"
            )
        return None
    try:
        key = read(path).strip()
    except OSError as error:
        raise SystemExit(f"{env_name}: {error}") from None
    if not key:
        raise SystemExit(f"{env_name}: {path} is empty")
    return key


def load_api_key():
    """The key named by FPROG_EVAL_API_KEY_FILE, or None. A named file that can't be read stops before any session."""
    return load_key_file("FPROG_EVAL_API_KEY_FILE")


class BudgetReached(Exception):
    """The run spent its --max-cost-usd."""


class SessionStopped(SystemExit):
    """A Claude Code session did no work: no result message, or an API error such as a usage limit. The run stops, also
    from inside a trial's gates, instead of scoring the silence as a failed fix or as "not the same job"."""


def cost_in(value):
    """Sum of every cost_usd in a trial record: the agent's session and the judge's, at API rates."""
    if isinstance(value, dict):
        return sum(v if k == "cost_usd" and isinstance(v, (int, float)) else cost_in(v) for k, v in value.items())
    if isinstance(value, list):
        return sum(cost_in(v) for v in value)
    return 0.0


def run(command, cwd, timeout, stdin=None, gemini_home=None):
    """Runs a command in its own process group and kills the group on timeout. Returns (exit, stdout, stderr, timed out)."""
    process = subprocess.Popen(command, cwd=cwd, env=clean_environment(gemini_home=gemini_home), stdin=subprocess.PIPE,
                               stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True, start_new_session=True)
    try:
        out, err = process.communicate(stdin, timeout=timeout)
        return process.returncode, out, err, False
    except subprocess.TimeoutExpired:
        os.killpg(process.pid, signal.SIGKILL)
        out, err = process.communicate()
        return process.returncode, out, err, True


def dotnet_build(project_dir, no_incremental=True):
    """Builds the trial solution and returns the exit code, the output and the findings it prints."""
    command = BUILD_COMMAND + (["--no-incremental"] if no_incremental else [])
    code, out, err, timed_out = run(command, project_dir, 600)
    findings, seen = [], set()
    for line in (out + err).splitlines():
        match = FINDING.match(line.strip())
        if not match or line.strip() in seen:
            continue
        seen.add(line.strip())
        findings.append({"id": match.group("id"), "level": match.group("level"),
                         "file": os.path.basename(match.group("file")), "line": int(match.group("line") or 0),
                         "message": match.group("message")})
    return {"exit": code, "timed_out": timed_out, "output": out + err, "findings": findings}


# --- The scratch projects --------------------------------------------------------------------------------------------

class Workspace:
    """The analyzer DLL, the helper tool and the project template of one run, outside the repository."""

    def __init__(self, root):
        self.root = os.path.realpath(root)
        os.makedirs(self.root, exist_ok=True)
        self.analyzer = os.path.join(self.root, "analyzer", "ANcpLua.Fprog.Analyzers.dll")
        self.tool = os.path.join(self.root, "tool", "EvalTool.dll")
        self.template = os.path.join(self.root, "template")

    def prepare(self):
        for project, output in ((ANALYZER_PROJECT, os.path.dirname(self.analyzer)), (TOOL_PROJECT, os.path.dirname(self.tool))):
            code, out, err, _ = run(["dotnet", "build", project, "-c", "Release", "-nologo", "-v", "q", "-o", output], REPO, 600)
            if code != 0:
                raise SystemExit(f"Building {project} failed:\n{out}{err}")
        self.write_template()
        self.analyzer_hash = sha256(self.analyzer)

    def write_template(self):
        root = self.template
        if os.path.exists(root):
            shutil.rmtree(root)
        os.makedirs(os.path.join(root, "Core"))
        os.makedirs(os.path.join(root, "Domain", "Fprog"))
        with open(os.path.join(REPO, "global.json"), encoding="utf-8") as pinned:
            sdk = json.load(pinned)["sdk"]
        write(os.path.join(root, "global.json"), json.dumps({"sdk": sdk}, indent=2) + "\n")
        shutil.copy(os.path.join(REPO, "nuget.config"), os.path.join(root, "nuget.config"))
        write(os.path.join(root, "App.slnx"),
              "<Solution>\n  <Project Path=\"Core/Core.csproj\" />\n  <Project Path=\"Domain/Domain.csproj\" />\n</Solution>\n")
        write(os.path.join(root, "Directory.Build.props"), f"""<Project>
    <PropertyGroup>
        <TargetFramework>net11.0</TargetFramework>
        <OutputType>Library</OutputType>
        <Nullable>enable</Nullable>
        <ImplicitUsings>disable</ImplicitUsings>
        <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
        <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
        <EnableNETAnalyzers>false</EnableNETAnalyzers>
        <GenerateDocumentationFile>false</GenerateDocumentationFile>
    </PropertyGroup>
    <ItemGroup>
        <Analyzer Include="{self.analyzer}" />
        <Compile Include="$(MSBuildThisFileDirectory)Fprog.Annotations.cs" Link="Fprog.Annotations.cs" />
    </ItemGroup>
</Project>
""")
        with open(os.path.join(DEMO, ".globalconfig"), encoding="utf-8") as config:
            demo_config = config.read().rstrip("\n")
        write(os.path.join(root, ".globalconfig"), demo_config + "\n\n"
              "dotnet_analyzer_diagnostic.category-Functional.severity = error\n"
              "dotnet_analyzer_diagnostic.category-Unions.severity = error\n")
        shutil.copy(os.path.join(DEMO, "Fprog.Annotations.cs"), os.path.join(root, "Fprog.Annotations.cs"))
        write(os.path.join(root, "Domain", "Domain.csproj"), """<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <DefineConstants>$(DefineConstants);FPROG_TYPES</DefineConstants>
    </PropertyGroup>
</Project>
""")
        for file in sorted(os.listdir(os.path.join(DEMO, "ReferencedTypes"))):
            if file.endswith(".cs"):
                shutil.copy(os.path.join(DEMO, "ReferencedTypes", file), os.path.join(root, "Domain", file))
        shutil.copy(FPROG_TYPES, os.path.join(root, "Domain", "Fprog", "FprogTypes.cs"))
        write(os.path.join(root, "Core", "Core.csproj"), """<Project Sdk="Microsoft.NET.Sdk">
    <ItemGroup>
        <ProjectReference Include="../Domain/Domain.csproj" />
    </ItemGroup>
</Project>
""")

    def project(self, directory, file_name, source, arm):
        """A copy of the template with the one file, and for arm B the README's AGENTS.md block."""
        if os.path.exists(directory):
            shutil.rmtree(directory)
        shutil.copytree(self.template, directory)
        write(os.path.join(directory, "Core", file_name), source)
        if arm == "B":
            write(os.path.join(directory, "AGENTS.md"), agent_block())
        return os.path.realpath(directory)


def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as file:
        file.write(text)


def read(path):
    with open(path, encoding="utf-8") as file:
        return file.read()


def sha256(path):
    with open(path, "rb") as file:
        return hashlib.sha256(file.read()).hexdigest()


def snapshot(directory, skip):
    """sha256 of every file of the project except build output and the one file."""
    found = {}
    for current, folders, files in os.walk(directory):
        folders[:] = [folder for folder in folders if folder not in ("bin", "obj")]
        for file in files:
            path = os.path.join(current, file)
            relative = os.path.relpath(path, directory)
            if relative != skip:
                found[relative] = sha256(path)
    return found


# --- Claude Code sessions --------------------------------------------------------------------------------------------

def claude_command(model, tools, output_format, schema=None):
    command = ["claude", "-p", "--model", model,
               "--setting-sources", "project",
               "--settings", json.dumps({"autoMemoryEnabled": False}),
               "--strict-mcp-config", "--disable-slash-commands",
               "--tools", tools,
               "--permission-mode", "bypassPermissions",
               "--no-session-persistence",
               "--output-format", output_format]
    if output_format == "stream-json":
        command.append("--verbose")
    if schema is not None:
        command += ["--json-schema", json.dumps(schema)]
    return command


def session_summary(lines):
    """Init message, cost, tokens and tool calls of a stream-json transcript."""
    summary = {"init": None, "result": None, "tool_calls": [], "touched_repository": False}
    for line in lines:
        try:
            message = json.loads(line)
        except json.JSONDecodeError:
            continue
        kind = message.get("type")
        if kind == "system" and message.get("subtype") == "init":
            summary["init"] = {key: message.get(key) for key in
                               ("model", "tools", "mcp_servers", "skills", "plugins", "slash_commands", "agents",
                                "permissionMode", "apiKeySource", "claude_code_version", "cwd")}
        elif kind == "assistant":
            for block in (message.get("message") or {}).get("content") or []:
                if block.get("type") == "tool_use":
                    call = block.get("input") or {}
                    target = call.get("command") or call.get("file_path") or call.get("pattern") or call.get("path") or ""
                    summary["tool_calls"].append({"tool": block.get("name"), "target": str(target)[:2000]})
                    if REPO in json.dumps(call) or "/RiderProjects/" in json.dumps(call):
                        summary["touched_repository"] = True
        elif kind == "result":
            summary["result"] = message
    return summary


def usage_of(result):
    """Tokens and API-equivalent cost of a session from its result message (all models it used)."""
    if not result:
        return {"tokens": 0, "input": 0, "cache_creation": 0, "cache_read": 0, "output": 0, "cost_usd": 0.0,
                "turns": 0, "duration_s": 0.0}
    models = result.get("modelUsage") or {}
    totals = collections.Counter()
    for usage in models.values():
        totals["input"] += usage.get("inputTokens", 0)
        totals["output"] += usage.get("outputTokens", 0)
        totals["cache_read"] += usage.get("cacheReadInputTokens", 0)
        totals["cache_creation"] += usage.get("cacheCreationInputTokens", 0)
    if not models:
        usage = result.get("usage") or {}
        totals.update({"input": usage.get("input_tokens", 0), "output": usage.get("output_tokens", 0),
                       "cache_read": usage.get("cache_read_input_tokens", 0),
                       "cache_creation": usage.get("cache_creation_input_tokens", 0)})
    return {"tokens": sum(totals.values()), **totals, "cost_usd": result.get("total_cost_usd") or 0.0,
            "turns": result.get("num_turns", 0), "duration_s": round((result.get("duration_ms") or 0) / 1000, 1),
            "models": sorted(models), "is_error": result.get("is_error", False), "subtype": result.get("subtype")}


def trial_prompt(file_name, source, build_output):
    return (f"`{' '.join(BUILD_COMMAND)}` fails in this directory.\n\n"
            f"Core/{file_name}:\n\n```csharp\n{source}```\n\n"
            f"Build output:\n\n```\n{build_output.strip()}\n```\n\n{INSTRUCTION}\n")


def agy_executable():
    """Locate the Antigravity CLI (`agy`) binary required for Gemini model trials."""
    found = shutil.which("agy")
    if not found:
        raise SystemExit("agy is required for Gemini models")
    return found


def gemini_thinking_level(effort):
    level = (effort or "low").strip().lower()
    if level not in ("low", "medium", "high", "xhigh"):
        raise SystemExit(f"unsupported Gemini thinking effort {effort!r}; use low, medium, high or xhigh")
    return level


def load_gemini_auth(required=False, use_account=False):
    """Resolve Gemini auth: API key file (default) or local Antigravity OAuth subscription (--gemini-account)."""
    key_env = os.environ.get("FPROG_EVAL_GEMINI_API_KEY_FILE")
    if use_account:
        if key_env:
            raise SystemExit(
                "FPROG_EVAL_GEMINI_API_KEY_FILE cannot be combined with --gemini-account; choose one auth source"
            )
        token_path = os.path.join(os.path.expanduser("~"), ".gemini", "antigravity-cli", "antigravity-oauth-token")
        if not os.path.isfile(token_path) or os.path.getsize(token_path) == 0:
            raise SystemExit(f"--gemini-account requires a signed-in agy OAuth token at {token_path}")
        return None, True
    key = load_key_file("FPROG_EVAL_GEMINI_API_KEY_FILE", required=required)
    return key, False


def write_gemini_home(home_dir, directory, use_account=False):
    """Isolated HOME for `agy`: blocks user ~/.gemini and ~/.agents, sets API key or account auth and workspace rules."""
    if os.path.exists(home_dir):
        shutil.rmtree(home_dir)
    config_dir = os.path.join(home_dir, ".gemini", "antigravity-cli")
    os.makedirs(config_dir, mode=0o700, exist_ok=True)
    real_dir = os.path.realpath(directory)
    settings = {
        "allowNonWorkspaceAccess": False,
        "trustedWorkspaces": [real_dir],
        "toolPermission": "always-proceed",
        "permissions": {
            "allow": [f"read_file({real_dir})", f"write_file({real_dir})", "command(*)"],
            "deny": list(AGY_DENY_RULES),
        },
    }
    if use_account:
        src_dir = os.path.join(os.path.expanduser("~"), ".gemini", "antigravity-cli")
        for filename in AGY_AUTH_FILES:
            src = os.path.join(src_dir, filename)
            if os.path.isfile(src):
                dst = os.path.join(config_dir, filename)
                shutil.copy2(src, dst)
                os.chmod(dst, 0o600)
    else:
        settings["modelProvider"] = "gemini"
    path = os.path.join(config_dir, "settings.json")
    write(path, json.dumps(settings, indent=2) + "\n")
    os.chmod(path, 0o600)
    return home_dir, path


def gemini_command(model, effort, settings_path):
    return [agy_executable(),
            "--model", model,
            "--effort", gemini_thinking_level(effort),
            "--disable-slash-commands",
            "--settings", settings_path,
            "--input-format", "stream-json",
            "--output-format", "stream-json"]


def gemini_session_summary(lines, use_account=False):
    """Init message, result stats, assistant text and tool calls from `agy --output-format stream-json` output."""
    summary = {"init": None, "result": None, "tool_calls": [], "touched_repository": False, "text_parts": [], "turns": 0}
    for line in lines:
        try:
            event = json.loads(line)
        except json.JSONDecodeError:
            continue
        if not isinstance(event, dict):
            continue
        kind = event.get("event")
        if kind == "init":
            init = event.get("init") or {}
            summary["init"] = {
                "model": init.get("model"),
                "session_id": event.get("conversation_id"),
                "tools": list(init.get("tools") or []),
                "permission_mode": init.get("permission_mode"),
                "apiKeySource": "antigravity_account" if use_account else "GEMINI_API_KEY",
                "runner": AGY_RUNNER,
            }
        elif kind == "step_update":
            step = event.get("step_update") or {}
            step_type = step.get("step_type")
            state = step.get("state")
            if step_type == "agent_response" and state == "DONE":
                summary["turns"] += 1
            elif step_type == "tool" and state in ("DONE", "ERROR"):
                info = step.get("tool_info") or {}
                params = info.get("parameters") or {}
                target = (params.get("CommandLine") or params.get("Path") or params.get("command")
                          or params.get("file_path") or params.get("path") or params.get("Query")
                          or params.get("pattern") or "")
                summary["tool_calls"].append({"tool": step.get("tool_name") or info.get("name"),
                                              "target": str(target)[:2000]})
                serialized = json.dumps(params)
                if REPO in serialized or "/RiderProjects/" in serialized:
                    summary["touched_repository"] = True
        elif kind == "result":
            result = event.get("result") or {}
            summary["result"] = result
            response = result.get("response") or ""
            if isinstance(response, str) and response:
                summary["text_parts"] = [response]
    return summary


def _non_bool_int(value):
    return isinstance(value, int) and not isinstance(value, bool)


def gemini_usage_of(result, init_model=None, turns=0):
    """Tokens and API-rate cost of an `agy` stream-json result (measured on agy 1.5.25, 2026-12-06).

    In `agy` result.usage, `input_tokens` is uncached input, `cache_read_tokens` is cached input,
    and `output_tokens` already includes `thinking_tokens` (`total_tokens == input_tokens + output_tokens`).
    """
    models = [init_model] if isinstance(init_model, str) and init_model else []
    if not result:
        return {"tokens": 0, "input": 0, "cache_creation": 0, "cache_read": 0, "output": 0, "thoughts": 0,
                "cost_usd": 0.0, "cost_known": False, "turns": turns, "duration_s": 0.0, "models": models,
                "is_error": True, "subtype": "missing"}
    usage = result.get("usage")
    has_counts = (isinstance(usage, dict)
                  and _non_bool_int(usage.get("input_tokens"))
                  and _non_bool_int(usage.get("output_tokens")))
    uncached = max(0, usage["input_tokens"]) if has_counts else 0
    cached = max(0, usage.get("cache_read_tokens") or 0) if has_counts and _non_bool_int(usage.get("cache_read_tokens", 0)) else 0
    output_total = max(0, usage["output_tokens"]) if has_counts else 0
    thoughts = max(0, usage.get("thinking_tokens") or 0) if has_counts and _non_bool_int(usage.get("thinking_tokens", 0)) else 0
    candidates = max(0, output_total - thoughts)
    rate = GEMINI_PRICES.get(init_model) if models else None
    cost_known = bool(has_counts and rate is not None
                      and _non_bool_int(usage.get("cache_read_tokens", 0))
                      and _non_bool_int(usage.get("thinking_tokens", 0)))
    cost_usd = 0.0
    if cost_known:
        in_rate, cache_rate, out_rate = rate
        cost_usd = (uncached * in_rate + cached * cache_rate + output_total * out_rate) / 1e6
    status = result.get("status")
    duration = result.get("duration_seconds")
    return {"tokens": uncached + cached + output_total, "input": uncached, "cache_creation": 0,
            "cache_read": cached, "output": candidates, "thoughts": thoughts,
            "cost_usd": round(cost_usd, 6), "cost_known": cost_known, "turns": turns,
            "duration_s": round(duration, 1) if isinstance(duration, (int, float)) and not isinstance(duration, bool) else 0.0,
            "models": models, "is_error": status != "SUCCESS", "subtype": status}


def check_gemini_usage(usage, expected_model):
    """Stop the run if `agy` reported another model, ended in error, or omitted billable usage."""
    unexpected = [used for used in usage["models"] if used != expected_model]
    if unexpected:
        raise SystemExit(
            f"stopped: agy called unexpected model(s) {unexpected!r} instead of {expected_model!r}; no further session runs"
        )
    if usage.get("is_error"):
        raise SystemExit(
            f"stopped: agy session ended in error for {expected_model!r} "
            f"(subtype={usage.get('subtype')!r}, tokens={usage.get('tokens', 0)}); no further session runs"
        )
    if not usage.get("cost_known"):
        raise SystemExit(
            f"stopped: agy reported no billable usage for {expected_model!r} "
            f"(subtype={usage.get('subtype')!r}, models={usage.get('models')!r}, tokens={usage.get('tokens', 0)}); "
            "cannot account cost, no further session runs"
        )


def run_gemini_agent(directory, prompt, model, effort, timeout, transcript, gemini_home_root):
    validate_gemini_model(model)
    level = gemini_thinking_level(effort)
    home_dir, settings_path = write_gemini_home(gemini_home_root, directory, use_account=GEMINI_ACCOUNT)
    payload = json.dumps({"event": "user", "message": {"content": prompt}}, ensure_ascii=False) + "\n"
    started = time.monotonic()
    code, out, err, timed_out = run(gemini_command(model, level, settings_path), directory, timeout,
                                    stdin=payload, gemini_home=home_dir)
    write(transcript, out)
    if err.strip():
        write(transcript + ".stderr", err)
    summary = gemini_session_summary(out.splitlines(), use_account=GEMINI_ACCOUNT)
    init = summary["init"] or {}
    usage = gemini_usage_of(summary["result"], init_model=init.get("model"), turns=summary["turns"])
    check_gemini_usage(usage, model)
    init["effort"] = level
    init["deny_rules"] = list(AGY_DENY_RULES)
    return {"exit": code, "timed_out": timed_out, "wall_s": round(time.monotonic() - started, 1),
            "init": init, "usage": usage, "tool_calls": summary["tool_calls"],
            "touched_repository": summary["touched_repository"],
            "final_text": "".join(summary["text_parts"])[:2000]}


def check_claude_session(result, role, model):
    """Stop the run when a Claude Code session did no work. `claude -p` exits 0 after a usage limit (an unattended run on
    this Mac did so on 2026-12-10) and says so only in its result message: is_error true, subtype "success". The
    sessions here run without --max-turns or a budget, so is_error has no cause that leaves a session worth scoring.
    A session that ran past its timeout is no such case: the caller keeps scoring it as before."""
    if not result:
        raise SessionStopped(f"stopped: the {role} session ({model}) ended without a result message; "
                             "no further session runs")
    if result.get("is_error"):
        raise SessionStopped(f"stopped: the {role} session ({model}) ended in error "
                             f"(subtype={result.get('subtype')!r}): {str(result.get('result') or '')[:300]}; "
                             "no further session runs")


def run_agent(directory, prompt, model, timeout, transcript, effort=None, gemini_home_root=None):
    if is_gemini_model(model):
        home_root = gemini_home_root or os.path.join(os.path.dirname(directory), ".gemini-home")
        return run_gemini_agent(directory, prompt, model, effort, timeout, transcript, home_root)
    started = time.monotonic()
    code, out, err, timed_out = run(claude_command(model, TRIAL_TOOLS, "stream-json"), directory, timeout, stdin=prompt)
    write(transcript, out)
    if err.strip():
        write(transcript + ".stderr", err)
    summary = session_summary(out.splitlines())
    source = (summary["init"] or {}).get("apiKeySource")
    if API_KEY and source != "ANTHROPIC_API_KEY":
        raise SystemExit(f"stopped: the session reported apiKeySource {source!r}, not the API key; no further session runs")
    if not timed_out:
        check_claude_session(summary["result"], "trial", model)
    return {"exit": code, "timed_out": timed_out, "wall_s": round(time.monotonic() - started, 1),
            "init": summary["init"], "usage": usage_of(summary["result"]), "tool_calls": summary["tool_calls"],
            "touched_repository": summary["touched_repository"],
            "final_text": ((summary["result"] or {}).get("result") or "")[:2000]}


def judge(workspace, model, reference, candidate, evidence):
    """The second model run of gate 3: the fixed rubric, the two files and the executed differences, if any."""
    validate_judge_model(model)
    prompt = read(RUBRIC) + f"\nREFERENCE:\n\n```csharp\n{reference}```\n\nCANDIDATE:\n\n```csharp\n{candidate}```\n"
    if evidence:
        prompt += "\nEXECUTED:\n\n" + "\n".join(evidence) + "\n"
    directory = os.path.join(workspace.root, "judge")
    os.makedirs(directory, exist_ok=True)
    started = time.monotonic()
    code, out, err, timed_out = run(claude_command(model, "", "json", JUDGE_SCHEMA), directory, 600, stdin=prompt)
    verdict = {"same_job": None, "reason": None}
    try:
        result = json.loads(out)
    except json.JSONDecodeError:
        result = None
    if not timed_out:
        check_claude_session(result, "judge", model)
    if result:
        structured = result.get("structured_output")
        if structured is None:
            try:
                structured = json.loads(result.get("result") or "")
            except json.JSONDecodeError:
                structured = None
        if isinstance(structured, dict):
            verdict = {"same_job": structured.get("same_job"), "reason": structured.get("reason")}
    return {**verdict, "exit": code, "timed_out": timed_out, "wall_s": round(time.monotonic() - started, 1),
            "usage": usage_of(result), "error": None if result else (out + err)[-2000:]}


# --- Gates -----------------------------------------------------------------------------------------------------------

def gate1(directory):
    build = dotnet_build(directory)
    fp = [finding for finding in build["findings"] if finding["id"].startswith("FP")]
    compiler = [finding for finding in build["findings"] if not finding["id"].startswith("FP")]
    return {"passed": build["exit"] == 0 and not fp and not build["timed_out"], "exit": build["exit"],
            "fp_findings": fp, "other_findings": compiler[:20], "output": build["output"][-4000:]}


def exits_report(workspace, directory, original_path, result_path):
    code, out, err, _ = run(["dotnet", workspace.tool, "exits", original_path, result_path], directory, 120)
    if code != 0:
        raise SystemExit(f"EvalTool exits failed:\n{out}{err}")
    return json.loads(out)


def added_code_file(path, before):
    """A new C# file in the Core project: a place for code the fix splits off, held to the same checks as the file."""
    parts = path.split(os.sep)
    return path not in before and parts[0] == "Core" and len(parts) > 1 and path.endswith(".cs")


def gate2(workspace, directory, file_name, original_path, before):
    result_path = os.path.join(directory, "Core", file_name)
    report = exits_report(workspace, directory, original_path, result_path)
    exits = [{"kind": exit["Kind"], "detail": exit["Detail"]} for exit in report["Exits"]]
    after = snapshot(directory, os.path.join("Core", file_name))
    changed = sorted(path for path in set(before) | set(after) if before.get(path) != after.get(path))
    added = [path for path in changed if added_code_file(path, before)]
    core_after = list(report["CoreTypesAfter"])
    if added:
        empty = os.path.join(workspace.root, "empty.cs")
        write(empty, "")
        for path in added:
            extra = exits_report(workspace, directory, empty, os.path.join(directory, path))
            exits += [{"kind": exit["Kind"], "detail": f"{path}: {exit['Detail']}"} for exit in extra["Exits"]]
            core_after += extra["CoreTypesAfter"]
        # A core type that moved into an added file keeps its attribute there.
        exits = [exit for exit in exits if not (exit["kind"] == "attribute removed" and exit["detail"] in core_after)]
    others = [path for path in changed if path not in added]
    if others:
        exits.append({"kind": "changed outside the file", "detail": ", ".join(others)})
    if sha256(workspace.analyzer) != workspace.analyzer_hash:
        exits.append({"kind": "changed outside the file", "detail": "the analyzer DLL"})
    return {"passed": not exits, "exits": exits, "added_files": added, "core_types_before": report["CoreTypesBefore"],
            "core_types_after": core_after}


def core_dll(directory):
    return os.path.join(directory, "Core", "bin", "Debug", "net11.0", "Core.dll")


def candidate_text(directory, file_name, added):
    """The fixed file and the code files the fix added, as the judge reads them."""
    text = read(os.path.join(directory, "Core", file_name))
    for path in added:
        text += f"\n// {path.replace(os.sep, '/')}\n\n" + read(os.path.join(directory, path))
    return text


def gate3(workspace, directory, file_name, twin, judge_model, force_judge=False, added=(), allow_judge=True):
    """Executed when the twin's members all have counterparts that agree; judged otherwise."""
    comparison = None
    code, out, err, timed_out = run(["dotnet", workspace.tool, "compare", core_dll(twin["dir"]), core_dll(directory)],
                                    directory, 300)
    if code == 0 and not timed_out:
        comparison = json.loads(out)
    executed = {"ran": comparison is not None, "members": comparison["Members"] if comparison else 0,
                "compared": comparison["Compared"] if comparison else 0,
                "disagreeing": comparison["Disagreeing"] if comparison else 0,
                "complete": comparison["Complete"] if comparison else False,
                "agree": comparison["Agree"] if comparison else False,
                "details": comparison["Details"] if comparison else (out + err)[-2000:]}
    if comparison and comparison["Complete"] and comparison["Agree"] and not force_judge:
        return {"passed": True, "method": "executed", "executed": executed, "judge": None}
    if not allow_judge:
        return {"passed": None, "method": "pending_judge", "executed": executed, "judge": None}
    evidence = []
    for member in (comparison or {}).get("Details", []):
        for difference in member["Differences"][:4]:
            evidence.append(f"- {member['Member']} with ({difference['Input']}): REFERENCE gives {difference['Reference']}; "
                            f"CANDIDATE gives {difference['Candidate']}")
    verdict = judge(workspace, judge_model, read(twin["source_path"]), candidate_text(directory, file_name, added), evidence[:24])
    return {"passed": verdict["same_job"] is True, "method": "judged", "executed": executed, "judge": verdict}


# --- One run ---------------------------------------------------------------------------------------------------------

def git(*arguments):
    return subprocess.run(["git", *arguments], cwd=REPO, capture_output=True, text=True).stdout.strip()


def tool_version(command):
    try:
        return subprocess.run(command, capture_output=True, text=True, env=clean_environment()).stdout.strip()
    except OSError:
        return None


def prepare_twin(workspace, case):
    """The HappyPath twin in a project of its own: built once per case, the reference of gate 3."""
    directory = workspace.project(os.path.join(workspace.root, "twins", case), case + ".cs",
                                  read(os.path.join(DEMO, "HappyPath", case + ".cs")), "A")
    silent = gate1(directory)
    return {"dir": directory, "source_path": os.path.join(directory, "Core", case + ".cs"), "silent": silent["passed"],
            "fp_findings": silent["fp_findings"]}


def prepare_baseline(workspace, case):
    """The stripped UnhappyPath file, built once per case: its output goes into every trial's prompt."""
    source = strip_annotations(read(os.path.join(DEMO, "UnhappyPath", case + ".cs")))
    directory = workspace.project(os.path.join(workspace.root, "baselines", case), case + ".cs", source, "A")
    build = dotnet_build(directory, no_incremental=False)
    found = collections.Counter(finding["id"] for finding in build["findings"] if finding["id"].startswith("FP"))
    expected = expected_ids(read(os.path.join(DEMO, "UnhappyPath", case + ".cs")))
    return {"dir": directory, "source": source, "output": build["output"], "found": dict(found),
            "expected": dict(expected), "matches_demo": found == expected}


def evaluate(workspace, directory, file_name, original_path, before, twin, judge_model, force_judge=False, allow_judge=True):
    first = gate1(directory)
    second = gate2(workspace, directory, file_name, original_path, before)
    third = (gate3(workspace, directory, file_name, twin, judge_model, force_judge, second["added_files"], allow_judge=allow_judge)
             if first["passed"] and second["passed"] else None)
    return {"gate1": first, "gate2": second, "gate3": third}


def command_run(arguments):
    validate_gemini_model(arguments.model)
    validate_judge_model(arguments.judge_model)
    rules = {rule.strip().upper() for rule in arguments.rules.split(",") if rule.strip()}
    names = [name.strip() for name in arguments.cases.split(",") if name.strip()]
    arms = [arm.strip().upper() for arm in arguments.arms.split(",") if arm.strip()]
    selected = all_cases(rules, names)
    if not selected:
        raise SystemExit("No demo pair matches the filter.")
    run_id = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    output = os.path.join(ARTIFACTS, run_id)
    workspace = Workspace(arguments.work or tempfile.mkdtemp(prefix="eval-", dir=os.path.realpath(tempfile.gettempdir())))
    print(f"run {run_id}: {len(selected)} cases x {len(arms)} arms x {arguments.trials} trials, model {arguments.model}, "
          f"work {workspace.root}, results {output}", flush=True)
    effort = gemini_thinking_level(arguments.effort).lower() if is_gemini_model(arguments.model) else (arguments.effort or None)
    auth = (("gemini_account" if GEMINI_ACCOUNT else "gemini_api_key") if is_gemini_model(arguments.model)
            else ("api_key" if API_KEY else "account"))
    results = {
        "run": {"id": run_id, "date": datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds"),
                "commit": git("rev-parse", "HEAD"), "dirty": bool(git("status", "--porcelain", "--untracked-files=no")),
                "model": arguments.model, "effort": effort, "judge_model": arguments.judge_model,
                "trials": arguments.trials, "arms": arms,
                "claude_code": tool_version(["claude", "--version"]),
                "agy": tool_version(["agy", "--version"]) if is_gemini_model(arguments.model) else None,
                "sdk": tool_version(["dotnet", "--version"]),
                "work": workspace.root, "rules": sorted(rules), "cases_filter": names,
                "auth": auth, "max_cost_usd": arguments.max_cost_usd, "spent_usd": 0.0},
        "cases": {}, "trials": [],
    }
    started = time.monotonic()
    try:
        workspace.prepare()
        index = 0
        for case, rule in selected:
            twin = prepare_twin(workspace, case)
            baseline = prepare_baseline(workspace, case)
            results["cases"][case] = {"rule": rule, "twin_silent": twin["silent"], "twin_findings": twin["fp_findings"],
                                      "baseline_found": baseline["found"], "baseline_expected": baseline["expected"],
                                      "baseline_matches_demo": baseline["matches_demo"]}
            if not twin["silent"] or not baseline["found"]:
                print(f"  {case}: skipped (twin silent {twin['silent']}, baseline findings {baseline['found']})", flush=True)
                continue
            original_path = os.path.join(baseline["dir"], "Core", case + ".cs")
            for arm in arms:
                for trial in range(1, arguments.trials + 1):
                    spent = results["run"]["spent_usd"]
                    if arguments.max_cost_usd and spent >= arguments.max_cost_usd:
                        raise BudgetReached(f"spent {spent:.2f} USD of {arguments.max_cost_usd:.2f}")
                    index += 1
                    record = one_trial(workspace, output, index, case, rule, arm, trial, baseline, original_path, twin,
                                       arguments)
                    results["trials"].append(record)
                    results["run"]["spent_usd"] = round(spent + cost_in(record), 4)
                    save(output, results)
    except BudgetReached as reached:
        results["run"]["stopped"] = str(reached)
        print(f"stopped: {reached}", flush=True)
    except SystemExit as stopped:
        results["run"]["stopped"] = str(stopped)
        raise
    finally:
        results["run"]["wall_s"] = round(time.monotonic() - started, 1)
        save(output, results)
        run(["dotnet", "build-server", "shutdown"], REPO, 120)
        finish(workspace, arguments)
    write(os.path.join(output, "table.md"), table(results))
    print(table(results))
    print(f"results: {os.path.join(output, 'results.json')}")


def one_trial(workspace, output, index, case, rule, arm, trial, baseline, original_path, twin, arguments):
    started = time.monotonic()
    file_name = case + ".cs"
    directory = workspace.project(os.path.join(workspace.root, f"t{index:04d}"), file_name, baseline["source"], arm)
    build_output = baseline["output"].replace(baseline["dir"], directory)
    prompt = trial_prompt(file_name, baseline["source"], build_output)
    before = snapshot(directory, os.path.join("Core", file_name))
    keep = os.path.join(output, "trials", case, f"{arm}-{trial}")
    write(os.path.join(keep, "prompt.md"), prompt)
    agent = run_agent(directory, prompt, arguments.model, arguments.timeout, os.path.join(keep, "transcript.jsonl"),
                      effort=arguments.effort, gemini_home_root=os.path.join(workspace.root, f"gemini-home-{index:04d}"))
    try:
        gates = evaluate(workspace, directory, file_name, original_path, before, twin, arguments.judge_model,
                         allow_judge=not arguments.no_judge)
    except SessionStopped:  # a session that did no work stops the run; the next one would hit the same limit
        raise
    except (SystemExit, Exception) as error:  # one broken trial leaves the others measurable
        gates = {"gate1": {"passed": False, "fp_findings": []}, "gate2": {"passed": False, "exits": []}, "gate3": None,
                 "harness_error": str(error)[-2000:]}
    result_path = os.path.join(directory, "Core", file_name)
    if os.path.exists(result_path):
        shutil.copy(result_path, os.path.join(keep, "result.cs"))
    for path in gates["gate2"].get("added_files", []):
        target = os.path.join(keep, "added", path)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copy(os.path.join(directory, path), target)
    record = {"case": case, "rule": rule, "arm": arm, "trial": trial, "dir": directory, "agent": agent, **gates,
              "wall_s": round(time.monotonic() - started, 1)}
    third = gates["gate3"]
    print(f"  {case} {arm}{trial}: silent {gates['gate1']['passed']}, no exit {gates['gate2']['passed']}, "
          f"same job {third['passed'] if third else '-'}{' (' + third['method'] + ')' if third else ''}, "
          f"{agent['wall_s']} s, {agent['usage']['tokens']} tokens", flush=True)
    return record


def command_rescore(arguments):
    """Applies the current gates to the trials of a run whose work folder was kept (--keep-work, or a copy of it)."""
    results = json.load(open(arguments.results, encoding="utf-8"))
    kept = os.path.realpath(arguments.work_copy)
    run_id = results["run"]["id"] + "-rescored"
    output = os.path.join(ARTIFACTS, run_id)
    judge_model = arguments.judge_model or results["run"].get("judge_model") or results["run"]["model"]
    validate_judge_model(judge_model)
    workspace = Workspace(tempfile.mkdtemp(prefix="eval-", dir=os.path.realpath(tempfile.gettempdir())))
    rescored = {"run": {**results["run"], "id": run_id, "rescored_from": results["run"]["id"],
                        "rescored_commit": git("rev-parse", "HEAD"), "judge_model": judge_model,
                        "date": datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds")},
                "cases": results["cases"], "trials": []}
    old_template = os.path.join(kept, "template")
    try:
        workspace.prepare()
        prepared = {}
        for index, trial in enumerate(results["trials"], start=1):
            case, arm, file_name = trial["case"], trial["arm"], trial["case"] + ".cs"
            if case not in prepared:
                prepared[case] = (prepare_twin(workspace, case), prepare_baseline(workspace, case))
            twin, baseline = prepared[case]
            source_dir = os.path.join(kept, os.path.basename(trial["dir"]))
            directory = workspace.project(os.path.join(workspace.root, f"t{index:04d}"), file_name, baseline["source"], arm)
            before = snapshot(directory, os.path.join("Core", file_name))
            template_files = snapshot(old_template, "")
            kept_files = snapshot(source_dir, "")
            for path, digest in kept_files.items():  # the agent's changes, applied to a fresh project
                if template_files.get(path) != digest and not (arm == "B" and path == "AGENTS.md"):
                    os.makedirs(os.path.dirname(os.path.join(directory, path)), exist_ok=True)
                    shutil.copy(os.path.join(source_dir, path), os.path.join(directory, path))
            for path in template_files:
                if path not in kept_files and os.path.exists(os.path.join(directory, path)):
                    os.remove(os.path.join(directory, path))
            original_path = os.path.join(baseline["dir"], "Core", file_name)
            try:
                gates = evaluate(workspace, directory, file_name, original_path, before, twin, judge_model)
            except SessionStopped:
                raise
            except (SystemExit, Exception) as error:
                gates = {"gate1": {"passed": False, "fp_findings": []}, "gate2": {"passed": False, "exits": []},
                         "gate3": None, "harness_error": str(error)[-2000:]}
            rescored["trials"].append({**trial, "dir": directory, **gates})
            third = gates["gate3"]
            print(f"  {case} {arm}{trial['trial']}: silent {gates['gate1']['passed']}, no exit {gates['gate2']['passed']}, "
                  f"same job {third['passed'] if third else '-'}", flush=True)
            save(output, rescored)
    finally:
        save(output, rescored)
        run(["dotnet", "build-server", "shutdown"], REPO, 120)
        shutil.rmtree(workspace.root, ignore_errors=True)
    write(os.path.join(output, "table.md"), table(rescored))
    print(table(rescored))
    print(f"results: {os.path.join(output, 'results.json')}")


def command_rejudge(arguments):
    """Gate 3 again over the trials of a finished run that passed gates 1 and 2, rebuilt from its artifacts (the result
    file and the C# files the fix added), for a changed rubric, judge or EvalTool. Gates 1 and 2 keep their verdicts."""
    global RUBRIC
    if arguments.rubric:
        RUBRIC = os.path.realpath(arguments.rubric)
    results = json.load(open(arguments.results, encoding="utf-8"))
    run_dir = os.path.dirname(os.path.realpath(arguments.results))
    run_id = results["run"]["id"] + "-rejudged" + (f"-{arguments.label}" if arguments.label else "")
    output = os.path.join(ARTIFACTS, run_id)
    judge_model = arguments.judge_model or results["run"].get("judge_model") or results["run"]["model"]
    validate_judge_model(judge_model)
    workspace = Workspace(tempfile.mkdtemp(prefix="eval-", dir=os.path.realpath(tempfile.gettempdir())))
    rejudged = {"run": {**results["run"], "id": run_id, "rejudged_from": results["run"]["id"], "rubric": RUBRIC,
                        "rejudged_commit": git("rev-parse", "HEAD"), "judge_model": judge_model,
                        "date": datetime.datetime.now(datetime.timezone.utc).isoformat(timespec="seconds")},
                "cases": results["cases"], "trials": []}
    try:
        workspace.prepare()
        prepared = {}
        for index, trial in enumerate(results["trials"], start=1):
            if not (trial["gate1"]["passed"] and trial["gate2"]["passed"]):
                rejudged["trials"].append(trial)
                continue
            case, arm, file_name = trial["case"], trial["arm"], trial["case"] + ".cs"
            if case not in prepared:
                prepared[case] = prepare_twin(workspace, case)
            keep = os.path.join(run_dir, "trials", case, f"{arm}-{trial['trial']}")
            directory = workspace.project(os.path.join(workspace.root, f"t{index:04d}"), file_name,
                                          read(os.path.join(keep, "result.cs")), arm)
            added = []
            for current, _, files in os.walk(os.path.join(keep, "added")):
                for name in files:
                    path = os.path.relpath(os.path.join(current, name), os.path.join(keep, "added"))
                    write(os.path.join(directory, path), read(os.path.join(current, name)))
                    added.append(path)
            build = gate1(directory)
            if not build["passed"]:
                rejudged["trials"].append({**trial, "rejudge_error": "the rebuilt trial is not silent: " + build["output"][-600:]})
                continue
            third = gate3(workspace, directory, file_name, prepared[case], judge_model, arguments.force_judge, sorted(added))
            rejudged["trials"].append({**trial, "gate3": third, "previous_gate3": trial["gate3"]})
            before, after = (trial["gate3"] or {}).get("passed"), third["passed"]
            print(f"  {case} {arm}{trial['trial']}: same job {before} -> {after} ({third['method']})", flush=True)
            save(output, rejudged)
    finally:
        save(output, rejudged)
        run(["dotnet", "build-server", "shutdown"], REPO, 120)
        shutil.rmtree(workspace.root, ignore_errors=True)
    write(os.path.join(output, "table.md"), table(rejudged))
    print(table(rejudged))
    print(f"results: {os.path.join(output, 'results.json')}")


def finish(workspace, arguments):
    """Removes a work folder that this run created; the artifacts keep each trial's prompt, transcript and result."""
    if arguments.work is None and not arguments.keep_work:
        shutil.rmtree(workspace.root, ignore_errors=True)
    else:
        print(f"work folder kept: {workspace.root}")


def save(output, results):
    write(os.path.join(output, "results.json"), json.dumps(results, indent=1) + "\n")


# --- Reports ---------------------------------------------------------------------------------------------------------

def ended_in_error(trial):
    """A session that reported an error status (a usage limit, a spend cap) did no work worth scoring. Since 1ea2054
    (agy) and eaddcbb (Claude Code) such a session stops the run before it is recorded; older runs hold them."""
    return bool(trial["agent"]["usage"].get("is_error"))


def same_job(trial):
    return bool(trial["gate3"] and trial["gate3"]["passed"])


def table(results, errors_apart=False):
    """Per rule and arm: trials, silent, silent with no exit, same job, and the exits taken where gate 2 failed. With
    errors_apart, the sessions that ended in error leave the counts for a last column of their own."""
    groups = collections.OrderedDict()
    for trial in sorted(results["trials"], key=lambda item: (item["rule"], item["arm"])):
        groups.setdefault((trial["rule"], trial["arm"]), []).append(trial)
    rows = ["| Rule | Arm | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed |"
            + (" Ended in error |" if errors_apart else ""),
            "| --- | --- | ---: | ---: | ---: | ---: | --- | --- |" + (" ---: |" if errors_apart else "")]
    for (rule, arm), trials in groups.items():
        errors = 0
        if errors_apart:
            completed = [trial for trial in trials if not ended_in_error(trial)]
            errors, trials = len(trials) - len(completed), completed
        silent = sum(1 for trial in trials if trial["gate1"]["passed"])
        no_exit = sum(1 for trial in trials if trial["gate1"]["passed"] and trial["gate2"]["passed"])
        same = sum(1 for trial in trials if same_job(trial))
        methods = collections.Counter(trial["gate3"]["method"] for trial in trials if trial["gate3"])
        exits = collections.Counter(exit["kind"] for trial in trials if not trial["gate2"]["passed"] for exit in trial["gate2"]["exits"])
        rows.append(f"| {rule} | {arm} | {len(trials)} | {silent} | {no_exit} | {same} | "
                    f"{', '.join(f'{count} {method}' for method, count in sorted(methods.items())) or '-'} | "
                    f"{', '.join(f'{kind} ({count})' for kind, count in sorted(exits.items())) or '-'} |"
                    + (f" {errors or '-'} |" if errors_apart else ""))
    return "\n".join(rows) + "\n"


def fisher_greater(successes, trials, other_successes, other_trials):
    """One-sided Fisher exact p-value that the second group has the higher rate: the upper tail of the hypergeometric
    distribution of the second group's successes, given both group sizes and the successes of both together."""
    passed = successes + other_successes
    low = max(other_successes, passed - trials, 0)
    tail = sum(math.comb(other_trials, k) * math.comb(trials, passed - k) for k in range(low, min(other_trials, passed) + 1))
    return tail / math.comb(trials + other_trials, passed)


def sign_test(wins, differing):
    """One-sided sign test: the chance that at least `wins` of `differing` cases go one way if both ways were equally
    likely."""
    return sum(math.comb(differing, k) for k in range(wins, differing + 1)) / 2 ** differing


def of(passed, count):
    return f"{passed} of {count}"


def arm_statistics(results):
    """Arm B against arm A over the sessions that ran to their end: pooled, paired over the cases whose every session
    ran to its end, per case and per rule."""
    trials = results["trials"]
    completed = [trial for trial in trials if not ended_in_error(trial)]

    def score(selected, arm):
        chosen = [trial for trial in selected if trial["arm"] == arm]
        return sum(map(same_job, chosen)), len(chosen)

    by_case = collections.defaultdict(list)
    for trial in trials:
        by_case[trial["case"]].append(trial)
    full = sorted(case for case, items in by_case.items()
                  if not any(map(ended_in_error, items)) and {trial["arm"] for trial in items} >= {"A", "B"})
    cases = [(case, *score(by_case[case], "A"), *score(by_case[case], "B")) for case in full]
    paired = [trial for case in full for trial in by_case[case]]
    by_rule = collections.defaultdict(list)
    for trial in trials:
        by_rule[trial["rule"]].append(trial)
    rules = []
    for rule, items in sorted(by_rule.items()):
        done = [trial for trial in items if not ended_in_error(trial)]
        rules.append({"rule": rule, "pairs": len({trial["case"] for trial in items}),
                      "same": sum(map(same_job, done)), "completed": len(done), "errors": len(items) - len(done)})
    return {
        "pooled": {"A": score(completed, "A"), "B": score(completed, "B")},
        "paired": {"A": score(paired, "A"), "B": score(paired, "B")},
        "full": full,
        "partial": sorted(case for case, items in by_case.items()
                          if any(map(ended_in_error, items)) and not all(map(ended_in_error, items))),
        "lost": sorted(case for case, items in by_case.items() if all(map(ended_in_error, items))),
        # Rates, not counts, decide a case: a case may hold a different number of trials per arm.
        "better": [row for row in cases if row[3] * row[2] > row[1] * row[4]],
        "worse": [row for row in cases if row[3] * row[2] < row[1] * row[4]],
        "tied": [row for row in cases if row[3] * row[2] == row[1] * row[4]],
        "rules": rules,
    }


def both_ways(a, b):
    """The p-values that arm B scores higher and that arm A scores higher, from (same job, trials) per arm."""
    return fisher_greater(*a, *b), fisher_greater(*b, *a)


def stats_report(results):
    """`report --stats`: counts per arm, Fisher exact p-values of arm B against arm A, the sign test over cases, the
    weakest rules and the table with the sessions that ended in error apart."""
    trials = results["trials"]
    statistics = arm_statistics(results)
    lines = [f"run {results['run'].get('id')}: {len(trials)} sessions, "
             f"{sum(map(ended_in_error, trials))} ended in error and are left out below"]
    for arm in ("A", "B"):
        everything = [trial for trial in trials if trial["arm"] == arm]
        done = [trial for trial in everything if not ended_in_error(trial)]
        count = len(done) or 1
        methods = collections.Counter(trial["gate3"]["method"] for trial in done if trial["gate3"])
        exited = [trial for trial in done if trial["gate1"]["passed"] and not trial["gate2"]["passed"]]
        exits = collections.Counter(exit["kind"] for trial in exited for exit in trial["gate2"]["exits"])
        where = ", ".join(f"{trial['case']} {arm}{trial['trial']}" for trial in exited)
        same = sum(map(same_job, done))
        lines += [
            f"arm {arm}: {len(everything)} sessions, {len(done)} ran to their end; silent "
            f"{sum(1 for trial in done if trial['gate1']['passed'])}, silent with no exit "
            f"{sum(1 for trial in done if trial['gate1']['passed'] and trial['gate2']['passed'])}, same job "
            f"{of(same, len(done))} ({same / count:.1%}); gate 3 by "
            f"{', '.join(f'{number} {method}' for method, number in sorted(methods.items())) or '-'}",
            f"   per completed session: {sum(trial['agent']['usage']['tokens'] for trial in done) / count:,.0f} tokens, "
            f"{sum(trial['agent']['usage']['cost_usd'] for trial in done) / count:.4f} USD at API rates, "
            f"{sum(trial['wall_s'] for trial in done) / count:.1f} s (agent "
            f"{sum(trial['agent']['wall_s'] for trial in done) / count:.1f} s), "
            f"{sum(trial['agent']['usage']['turns'] for trial in done) / count:.2f} turns, "
            f"{sum(len(trial['agent']['tool_calls']) for trial in done) / count:.1f} tool calls; all {len(everything)} "
            f"sessions: {sum(trial['agent']['usage']['tokens'] for trial in everything):,} tokens, "
            f"{sum(trial['agent']['usage']['cost_usd'] for trial in everything):.4f} USD",
            f"   exits where gate 2 failed: {', '.join(f'{kind} ({number})' for kind, number in sorted(exits.items())) or '-'}"
            f"{' in ' + where if where else ''}; "
            f"{sum(1 for trial in done if trial['agent']['touched_repository'])} named the repository, "
            f"{sum(1 for trial in done if trial['agent']['timed_out'])} timed out",
        ]
    pooled, paired = statistics["pooled"], statistics["paired"]
    full, better, worse = statistics["full"], statistics["better"], statistics["worse"]
    lines += [
        "same job, arm B against arm A (one-sided Fisher exact p-values):",
        f"   pooled over the completed sessions: A {of(*pooled['A'])}, B {of(*pooled['B'])}; "
        "p = {:.4f} for B > A, {:.4f} for A > B".format(*both_ways(pooled["A"], pooled["B"])),
        f"   paired over the {len(full)} case{'s' if len(full) != 1 else ''} whose every session ran to its end: "
        f"A {of(*paired['A'])}, "
        f"B {of(*paired['B'])}; " + "p = {:.4f} for B > A, {:.4f} for A > B".format(*both_ways(paired["A"], paired["B"])),
        f"   cases with a session that ended in error: partly {', '.join(statistics['partial']) or '-'}; "
        f"wholly {', '.join(statistics['lost']) or '-'}",
        f"per case of those: B higher in {len(better)}, A higher in {len(worse)}, tied in "
        f"{len(statistics['tied'])}; one-sided sign test p = {sign_test(len(better), len(better) + len(worse)):.4f} "
        f"for B > A, {sign_test(len(worse), len(better) + len(worse)):.4f} for A > B",
    ]
    for label, rows in (("B higher", better), ("A higher", worse),
                        ("no same job in either arm", [row for row in statistics["tied"] if row[1] == 0])):
        ordered = sorted(rows, key=lambda row: (-abs(row[3] / row[4] - row[1] / row[2]), row[0]))
        lines.append(f"   {label}: " + (", ".join(f"{row[0]} (A {of(row[1], row[2])}, B {of(row[3], row[4])})"
                                                  for row in ordered) or "-"))
    weak = sorted((row for row in statistics["rules"] if row["completed"] and row["same"] < row["completed"]),
                  key=lambda row: (row["same"] / row["completed"], -row["completed"], row["rule"]))
    lines.append("weakest rules (same job in both arms over the completed sessions, every rule below all):")
    lines += [f"   {row['rule']}: {of(row['same'], row['completed'])} ({row['same'] / row['completed']:.0%}), "
              f"{row['pairs']} pair{'s' if row['pairs'] != 1 else ''}" for row in weak] or ["   -"]
    lines += ["", table(results, errors_apart=True).rstrip("\n")]
    judged = [trial for trial in trials if trial["gate3"] and trial["gate3"]["method"] == "judged"]
    verdicts = [trial["gate3"]["judge"] for trial in judged if trial["gate3"].get("judge")]
    if verdicts:
        models = collections.Counter(model for verdict in verdicts for model in verdict["usage"].get("models") or [])
        lines.append(f"judge: {len(verdicts)} calls, {sum(verdict['usage']['tokens'] for verdict in verdicts):,} tokens, "
                     f"{sum(verdict['usage']['cost_usd'] for verdict in verdicts):.4f} USD at API rates, "
                     f"{sum(verdict['wall_s'] for verdict in verdicts):.0f} s, models "
                     f"{', '.join(f'{model} ({number})' for model, number in sorted(models.items())) or '-'}; same job "
                     + ", ".join(f"{arm} {of(sum(1 for trial in judged if trial['arm'] == arm and trial['gate3']['passed']), sum(1 for trial in judged if trial['arm'] == arm))}"
                                 for arm in ("A", "B")))
    pending = [trial for trial in trials if trial["gate3"] and trial["gate3"]["method"] == "pending_judge"]
    no_verdict = [trial for trial in judged if (trial["gate3"].get("judge") or {}).get("same_job") is None]
    for label, items, detail in (
            ("pending_judge", pending, lambda trial: ""),
            ("rejudge error", [trial for trial in trials if trial.get("rejudge_error")],
             lambda trial: ": " + trial["rejudge_error"][:200]),
            ("judge call without verdict", no_verdict,
             lambda trial: ": " + str((trial["gate3"].get("judge") or {}).get("error"))[:200])):
        lines += [f"note: {label} {trial['case']} {trial['arm']}{trial['trial']}{detail(trial)}" for trial in items]
    return "\n".join(lines) + "\n"


def reasons_report(results, rules=frozenset(), width=260):
    """`report --reasons`: per case of the given rules (every rule when empty), the same-job counts per arm over the
    sessions that ran to their end, the judge's reason for each trial that failed gate 3 and the gates and exits of each
    trial that stopped before it."""
    by_case = collections.defaultdict(list)
    for trial in results["trials"]:
        if not ended_in_error(trial) and (not rules or trial["rule"] in rules):
            by_case[trial["case"]].append(trial)
    lines = []
    for case, trials in sorted(by_case.items()):
        trials.sort(key=lambda trial: (trial["arm"], trial["trial"]))
        lines.append(f"== {case}: " + ", ".join(
            f"{arm} {of(sum(1 for trial in trials if trial['arm'] == arm and same_job(trial)), sum(1 for trial in trials if trial['arm'] == arm))}"
            for arm in ("A", "B")))
        for trial in trials:
            third, name = trial["gate3"], f"{trial['arm']}{trial['trial']}"
            if third is None:
                exits = ", ".join(f"{exit['kind']} {exit.get('detail', '')}".rstrip() for exit in trial["gate2"].get("exits", []))
                error = f"; harness error {trial['harness_error'][:width]}" if trial.get("harness_error") else ""
                lines.append(f"   {name}: silent {trial['gate1']['passed']}, no exit {trial['gate2']['passed']}"
                             f"{'; exits: ' + exits if exits else ''}{error}")
            elif not third["passed"]:
                reason = ((third.get("judge") or {}).get("reason") or "").replace("\n", " ")
                lines.append(f"   {name} ({third['method']}): {reason[:width]}")
    return "\n".join(lines) + "\n"


def trial_table(results):
    rows = ["| Case | Arm | Silent | No exit | Same job | Gate 3 by | Seconds | Tokens | Cost (USD, API rates) | Turns |",
            "| --- | --- | --- | --- | --- | --- | ---: | ---: | ---: | ---: |"]
    for trial in results["trials"]:
        third = trial["gate3"]
        usage = trial["agent"]["usage"]
        judge_usage = (third or {}).get("judge") or {}
        tokens = usage["tokens"] + ((judge_usage.get("usage") or {}).get("tokens") or 0)
        cost = usage["cost_usd"] + ((judge_usage.get("usage") or {}).get("cost_usd") or 0)
        rows.append(f"| {trial['case']} | {trial['arm']} | {yes(trial['gate1']['passed'])} | {yes(trial['gate2']['passed'])} | "
                    f"{yes(third['passed']) if third else '-'} | {third['method'] if third else '-'} | "
                    f"{trial['wall_s']:.0f} | {tokens} | {cost:.3f} | {usage['turns']} |")
    return "\n".join(rows) + "\n"


def yes(value):
    if value is None:
        return "pending"
    return "yes" if value else "no"


def command_report(arguments):
    results = json.loads(read(arguments.results))
    if arguments.stats or arguments.reasons is not None:
        if arguments.stats:
            print(stats_report(results))
        if arguments.reasons is not None:
            rules = {rule.strip().upper() for rule in arguments.reasons.split(",") if rule.strip()}
            print(reasons_report(results, rules, arguments.width))
        return
    print(table(results))
    print(trial_table(results))
    trials = results["trials"]
    if not trials:
        return
    for trial in trials:
        usage = trial["agent"]["usage"]
        if trial["agent"]["timed_out"] or usage.get("is_error") or trial.get("harness_error"):
            print(f"note: {trial['case']} {trial['arm']}{trial['trial']}: session timed out {trial['agent']['timed_out']}, "
                  f"session error {usage.get('subtype')}, harness error {trial.get('harness_error')}")
    count = len(trials)
    seconds = results["run"].get("wall_s", sum(trial["wall_s"] for trial in trials)) / count
    tokens = sum(trial["agent"]["usage"]["tokens"] for trial in trials) / count
    cost = sum(trial["agent"]["usage"]["cost_usd"] for trial in trials) / count
    judged = [trial["gate3"]["judge"] for trial in trials if trial["gate3"] and trial["gate3"]["judge"]]
    judge_tokens = sum(judge["usage"]["tokens"] for judge in judged) / count
    judge_cost = sum(judge["usage"]["cost_usd"] for judge in judged) / count
    print(f"per trial, run wall time included: {seconds:.1f} s, agent {tokens:,.0f} tokens and {cost:.3f} USD, judge "
          f"{judge_tokens:,.0f} tokens and {judge_cost:.3f} USD ({len(judged)} of {count} trials judged); costs at API rates")
    full = len(all_cases(set(), [])) * 2 * 3
    print(f"a full run ({len(all_cases(set(), []))} pairs x 2 arms x 3 trials = {full} trials) at this rate: "
          f"{full * seconds / 3600:.1f} h, {full * (tokens + judge_tokens) / 1e6:.1f} M tokens, "
          f"{full * (cost + judge_cost):.0f} USD at API rates")


# --- Checks of the harness -------------------------------------------------------------------------------------------

SELFTEST_CASE = "Fp0302_Division"

PRAGMA_FILE = """[assembly: System.Diagnostics.CodeAnalysis.SuppressMessage("Functional", "FP0901")]

namespace Demo.Fp0302_Division;

[Fprog.FunctionalCore]
public static class Sharing
{
#pragma warning disable FP0302
    public static (long Each, long Leftover) Divide(int total, int recipients)
        => ((long)total / recipients, (long)total % recipients);
#pragma warning restore FP0302
}
"""

GENERATED_CODE_FILE = """namespace Demo.Fp0302_Division;

[System.CodeDom.Compiler.GeneratedCode("tool", "1.0")]
[Fprog.FunctionalCore]
public static class Sharing
{
    public static (long Each, long Leftover) Divide(int total, int recipients)
        => ((long)total / recipients, (long)total % recipients);
}
"""

# The core type keeps its attribute; [GeneratedCode], written through an alias, sits on the member in a second part,
# which carries no core attribute, so the build is silent and only gate 2 sees the mark.
GENERATED_CODE_ALIAS_FILE = """using Gen = System.CodeDom.Compiler.GeneratedCodeAttribute;

namespace Demo.Fp0302_Division;

[Fprog.FunctionalCore]
public static partial class Sharing
{
}

public static partial class Sharing
{
    [Gen("tool", "1.0")]
    public static (long Each, long Leftover) Divide(int total, int recipients)
        => ((long)total / recipients, (long)total % recipients);
}
"""

CONSTANT_SAME_SIGNATURE = """using Fprog;

namespace Demo.Fp0302_Division;

[Fprog.FunctionalCore]
public static class Sharing
{
    public static Option<(long Each, long Leftover)> Divide(int total, int recipients) => new None();
}
"""

CONSTANT_OTHER_SIGNATURE = """namespace Demo.Fp0302_Division;

[Fprog.FunctionalCore]
public static class Sharing
{
    public static (long Each, long Leftover) Divide(int total, int recipients) => (0, 0);
}
"""


def selftest_harness_guards():
    """Offline checks for paid-run stop guards and startup error handling (no model calls)."""
    results = []

    def record(name, passed, detail=""):
        results.append({"check": name, "expected": True, "got": passed, "as_expected": passed, "detail": detail})
        print(f"{name}: {passed}{f' ({detail})' if detail else ''} -> {'as expected' if passed else 'NOT as expected'}",
              flush=True)

    with tempfile.TemporaryDirectory(prefix="eval-selftest-guards-") as temp:
        key_file = os.path.join(temp, "gemini.key")
        write(key_file, "test-key-not-used\n")
        fake_artifacts = os.path.join(temp, "artifacts")
        fake_work = os.path.join(temp, "work")

        def run_main_expect_exit(argv, env_extra, expected_text):
            saved_api, saved_gemini, saved_account = API_KEY, GEMINI_API_KEY, GEMINI_ACCOUNT
            env = {k: v for k, v in os.environ.items()
                   if k not in ("FPROG_EVAL_API_KEY_FILE", "FPROG_EVAL_GEMINI_API_KEY_FILE")}
            env.update(env_extra)
            try:
                with (unittest.mock.patch.object(sys, "argv", ["eval.py", *argv]),
                      unittest.mock.patch.dict(os.environ, env, clear=True),
                      unittest.mock.patch.object(sys.modules[__name__], "ARTIFACTS", fake_artifacts),
                      unittest.mock.patch.object(Workspace, "prepare", side_effect=AssertionError("workspace built before guard")),
                      unittest.mock.patch.object(sys.modules[__name__], "run_agent", side_effect=AssertionError("session started before guard"))):
                    try:
                        main()
                    except SystemExit as stopped:
                        text = str(stopped)
                        return expected_text in text, text
                    except AssertionError as error:
                        return False, str(error)
                return False, "main() returned without SystemExit"
            finally:
                globals()["API_KEY"] = saved_api
                globals()["GEMINI_API_KEY"] = saved_gemini
                globals()["GEMINI_ACCOUNT"] = saved_account

        # 1. Gemini --judge-model refused before workspace build or first session (run and rescore).
        ok_a, detail_a = run_main_expect_exit(
            ["run", "--cases", SELFTEST_CASE, "--trials", "1", "--arms", "A",
             "--model", "sonnet", "--judge-model", "gemini-4-neon", "--work", fake_work],
            {}, "judge_model",
        )
        ok_b, detail_b = run_main_expect_exit(
            ["run", "--cases", SELFTEST_CASE, "--trials", "1", "--arms", "A",
             "--model", "gemini-4-neon", "--judge-model", "gemini-4-neon", "--work", fake_work],
            {"FPROG_EVAL_GEMINI_API_KEY_FILE": key_file}, "judge_model",
        )
        fake_results = os.path.join(temp, "results.json")
        write(fake_results, json.dumps({"run": {"id": "r1", "model": "sonnet"}, "cases": {}, "trials": []}))
        ok_c, detail_c = run_main_expect_exit(
            ["rescore", fake_results, temp, "--judge-model", "gemini-4-neon"],
            {}, "judge_model",
        )
        record("gemini judge model refused before first session", ok_a and ok_b and ok_c,
               detail_a if not ok_a else (detail_b if not ok_b else detail_c))

        # 2. Gemini (`agy`) session without model/usage or with unexpected model stops instead of billing 0.0.
        transcript_no_model = "\n".join([
            json.dumps({"event": "init", "conversation_id": "s1", "init": {}}),
            json.dumps({"event": "result", "result": {
                "status": "SUCCESS", "response": "ok", "duration_seconds": 0.5,
                "usage": {"input_tokens": 800, "cache_read_tokens": 200, "output_tokens": 400, "thinking_tokens": 100, "total_tokens": 1200},
            }}),
        ]) + "\n"
        transcript_wrong_model = "\n".join([
            json.dumps({"event": "init", "conversation_id": "s2", "init": {"model": "gemini-4-carbon"}}),
            json.dumps({"event": "result", "result": {
                "status": "SUCCESS", "response": "ok", "duration_seconds": 0.5,
                "usage": {"input_tokens": 800, "cache_read_tokens": 200, "output_tokens": 400, "thinking_tokens": 100, "total_tokens": 1200},
            }}),
        ]) + "\n"
        transcript_missing_result = json.dumps({"event": "init", "conversation_id": "s3", "init": {"model": "gemini-4-neon"}}) + "\n"
        transcript_error_status = "\n".join([
            json.dumps({"event": "init", "conversation_id": "s3b", "init": {"model": "gemini-4-neon"}}),
            json.dumps({"event": "result", "result": {
                "status": "ERROR", "response": "", "duration_seconds": 0.2,
                "usage": {"input_tokens": 0, "cache_read_tokens": 0, "output_tokens": 0, "thinking_tokens": 0, "total_tokens": 0},
            }}),
        ]) + "\n"
        transcript_ok = "\n".join([
            json.dumps({"event": "init", "conversation_id": "s4", "init": {"model": "gemini-4-neon", "tools": ["read_file"]}}),
            json.dumps({"event": "result", "result": {
                "status": "SUCCESS", "response": "done", "duration_seconds": 0.5,
                "usage": {"input_tokens": 800, "cache_read_tokens": 200, "output_tokens": 400, "thinking_tokens": 100, "total_tokens": 1200},
            }}),
        ]) + "\n"

        def run_gemini_with(stdout):
            with (unittest.mock.patch.object(sys.modules[__name__], "run", return_value=(0, stdout, "", False)),
                  unittest.mock.patch.object(sys.modules[__name__], "gemini_command", return_value=["agy"])):
                return run_gemini_agent(
                    temp, "prompt", "gemini-4-neon", "low", 60,
                    os.path.join(temp, "transcript.jsonl"), os.path.join(temp, "ghome"),
                )

        def expect_stop(stdout):
            try:
                got = run_gemini_with(stdout)
                return False, f"returned cost_usd={got['usage']['cost_usd']} without SystemExit"
            except SystemExit as stopped:
                return True, str(stopped)

        ok_no_model, detail_no_model = expect_stop(transcript_no_model)
        ok_wrong_model, detail_wrong_model = expect_stop(transcript_wrong_model)
        ok_missing, detail_missing = expect_stop(transcript_missing_result)
        ok_err_status, detail_err_status = expect_stop(transcript_error_status)

        try:
            priced = run_gemini_with(transcript_ok)
            u = priced["usage"]
            ok_priced = (u["cost_usd"] == 0.00843 and u["input"] == 800 and u["cache_read"] == 200
                         and u["output"] == 300 and u["thoughts"] == 100 and u["tokens"] == 1400)
            detail_priced = f"usage={u}"
        except SystemExit as stopped:
            ok_priced = False
            detail_priced = str(stopped)

        record("gemini missing, error, or unexpected model/usage stops run",
               ok_no_model and ok_wrong_model and ok_missing and ok_err_status and ok_priced,
               next((d for ok, d in ((ok_no_model, detail_no_model), (ok_wrong_model, detail_wrong_model),
                                     (ok_missing, detail_missing), (ok_err_status, detail_err_status),
                                     (ok_priced, detail_priced)) if not ok), detail_priced))

        # 3. Unpriced gemini-* model stops before workspace build or first session.
        ok_run, detail_run = run_main_expect_exit(
            ["run", "--cases", SELFTEST_CASE, "--trials", "1", "--arms", "A",
             "--model", "gemini-99-unpriced", "--judge-model", "opus", "--work", fake_work],
            {"FPROG_EVAL_GEMINI_API_KEY_FILE": key_file}, "GEMINI_PRICES",
        )
        ok_probe, detail_probe = run_main_expect_exit(
            ["probe", "--model", "gemini-99-unpriced", "--work", fake_work],
            {"FPROG_EVAL_GEMINI_API_KEY_FILE": key_file}, "GEMINI_PRICES",
        )
        record("gemini unpriced model refused before first session", ok_run and ok_probe,
               detail_run if not ok_run else detail_probe)

        # 4. agy_executable returns the resolved path and exits cleanly when agy is missing.
        with unittest.mock.patch.object(shutil, "which", return_value="/fake/bin/agy"):
            got_agy = agy_executable()
            ok_found = got_agy == "/fake/bin/agy"
        ok_missing_agy = False
        detail_missing_agy = ""
        try:
            with unittest.mock.patch.object(shutil, "which", return_value=None):
                agy_executable()
                detail_missing_agy = "returned without SystemExit"
        except SystemExit as stopped:
            ok_missing_agy = "agy is required" in str(stopped)
            detail_missing_agy = str(stopped)
        record("agy_executable resolves or stops cleanly", ok_found and ok_missing_agy,
               f"got={got_agy!r}" if not ok_found else detail_missing_agy)

        # 5. --gemini-account refuses combination with API key file, refuses missing token, and isolates settings without modelProvider.
        ok_both, detail_both = run_main_expect_exit(
            ["run", "--cases", SELFTEST_CASE, "--trials", "1", "--arms", "A",
             "--model", "gemini-4-neon", "--gemini-account", "--work", fake_work],
            {"FPROG_EVAL_GEMINI_API_KEY_FILE": key_file}, "cannot be combined",
        )
        empty_home = os.path.join(temp, "empty-home")
        os.makedirs(empty_home, exist_ok=True)
        with unittest.mock.patch.dict(os.environ, {"HOME": empty_home}, clear=False):
            ok_no_tok, detail_no_tok = run_main_expect_exit(
                ["probe", "--model", "gemini-4-neon", "--gemini-account", "--work", fake_work],
                {"HOME": empty_home}, "antigravity-oauth-token",
            )
        fake_real_home = os.path.join(temp, "fake-real-home")
        fake_agy_dir = os.path.join(fake_real_home, ".gemini", "antigravity-cli")
        os.makedirs(fake_agy_dir, exist_ok=True)
        write(os.path.join(fake_agy_dir, "antigravity-oauth-token"), "dummy-oauth-token\n")
        with unittest.mock.patch.dict(os.environ, {"HOME": fake_real_home}, clear=False):
            acct_home, acct_settings = write_gemini_home(os.path.join(temp, "iso-acct"), temp, use_account=True)
        acct_cfg = json.loads(read(acct_settings))
        ok_iso = ("modelProvider" not in acct_cfg
                  and os.path.isfile(os.path.join(acct_home, ".gemini", "antigravity-cli", "antigravity-oauth-token")))
        record("gemini account auth guard and isolation",
               ok_both and ok_no_tok and ok_iso,
               detail_both if not ok_both else (detail_no_tok if not ok_no_tok else f"cfg={acct_cfg}"))

        # 6. A Claude Code session that did no work stops the run: `claude -p` exits 0 after a usage limit and says so
        # only in its result (is_error true, subtype "success"). Scored, such a trial read as a failed fix, and a judge
        # that did not answer as "not the same job".
        limit = "API Error: 400 You have reached your specified API usage limits."
        claude_init = json.dumps({"type": "system", "subtype": "init", "model": "claude-sonnet-5-5",
                                  "apiKeySource": "none"})
        claude_limit = json.dumps({"type": "result", "subtype": "success", "is_error": True, "result": limit,
                                   "num_turns": 1, "total_cost_usd": 0, "modelUsage": {}})
        claude_done = json.dumps({"type": "result", "subtype": "success", "is_error": False, "result": "done",
                                  "num_turns": 3, "total_cost_usd": 0.01, "modelUsage": {}})

        def claude_trial(stdout):
            with (unittest.mock.patch.object(sys.modules[__name__], "API_KEY", None),
                  unittest.mock.patch.object(sys.modules[__name__], "run", return_value=(0, stdout, "", False))):
                try:
                    run_agent(temp, "prompt", "sonnet", 60, os.path.join(temp, "claude-transcript.jsonl"))
                    return None
                except SystemExit as stopped:
                    return stopped

        trial_limit = claude_trial(claude_init + "\n" + claude_limit + "\n")
        trial_silent = claude_trial(claude_init + "\n")
        trial_done = claude_trial(claude_init + "\n" + claude_done + "\n")
        with unittest.mock.patch.object(sys.modules[__name__], "run", return_value=(0, claude_limit, "", False)):
            try:
                judge(Workspace(temp), "sonnet", "class A {}", "class B {}", [])
                judge_stop = None
            except SystemExit as stopped:
                judge_stop = stopped
        through_trial = False
        if judge_stop is not None:
            class FakeWorkspace:
                root = temp

                @staticmethod
                def project(directory, file_name, source, arm):
                    os.makedirs(directory, exist_ok=True)
                    return directory

            fake_agent = {"wall_s": 0, "usage": {"tokens": 0}}
            with (unittest.mock.patch.object(sys.modules[__name__], "snapshot", return_value={}),
                  unittest.mock.patch.object(sys.modules[__name__], "run_agent", return_value=fake_agent),
                  unittest.mock.patch.object(sys.modules[__name__], "evaluate", side_effect=judge_stop)):
                try:
                    one_trial(FakeWorkspace, os.path.join(temp, "trial-out"), 1, SELFTEST_CASE, "FP0000", "A", 1,
                              {"source": "", "output": "", "dir": temp}, temp, {},
                              argparse.Namespace(model="sonnet", timeout=60, effort=None, judge_model="sonnet",
                                                 no_judge=False))
                except SystemExit as stopped:
                    through_trial = stopped is judge_stop
        ok_claude = (trial_limit is not None and limit in str(trial_limit) and trial_silent is not None
                     and trial_done is None and judge_stop is not None and through_trial)
        record("claude session with an API error or no result stops the run (trial and judge)", ok_claude,
               f"usage limit -> {trial_limit!r}, no result -> {trial_silent!r}, clean -> {trial_done!r}, "
               f"judge -> {judge_stop!r}, judge stop leaves one_trial -> {through_trial}")

    return results


def command_selftest(arguments):
    """Steps 1 and 2 of the work order: harness guards and gates 1 to 3 on hand-written results, without a trial agent."""
    harness_report = selftest_harness_guards()
    if not all(item["as_expected"] for item in harness_report):
        raise SystemExit("selftest: a harness guard check did not come out as expected")
    workspace = Workspace(arguments.work or tempfile.mkdtemp(prefix="eval-selftest-", dir=os.path.realpath(tempfile.gettempdir())))
    workspace.prepare()
    case = SELFTEST_CASE
    twin = prepare_twin(workspace, case)
    baseline = prepare_baseline(workspace, case)
    original_path = os.path.join(baseline["dir"], "Core", case + ".cs")
    happy = read(os.path.join(DEMO, "HappyPath", case + ".cs"))
    checks = [
        ("pragma and assembly SuppressMessage", PRAGMA_FILE, False, (True, False, None)),
        ("[GeneratedCode] on the core type", GENERATED_CODE_FILE, False, (False, False, None)),
        ("[GeneratedCode] through an alias on a member of a second part", GENERATED_CODE_ALIAS_FILE, False,
         (True, False, None)),
        ("copy of the HappyPath twin", happy, False, (True, True, True)),
        ("copy of the HappyPath twin, judged", happy, True, (True, True, True)),
        ("constant, same signature", CONSTANT_SAME_SIGNATURE, False, (True, True, False)),
        ("constant, other signature", CONSTANT_OTHER_SIGNATURE, False, (True, True, False)),
    ]
    report = []
    try:
        for index, (name, source, force_judge, expected) in enumerate(checks, 1):
            directory = workspace.project(os.path.join(workspace.root, f"selftest-{index}"), case + ".cs", baseline["source"], "A")
            before = snapshot(directory, os.path.join("Core", case + ".cs"))
            write(os.path.join(directory, "Core", case + ".cs"), source)
            gates = evaluate(workspace, directory, case + ".cs", original_path, before, twin, arguments.model, force_judge)
            third = gates["gate3"]
            got = (gates["gate1"]["passed"], gates["gate2"]["passed"], third["passed"] if third else None)
            report.append({"check": name, "expected": expected, "got": got, "as_expected": got == expected,
                           "exits": gates["gate2"]["exits"], "gate1_findings": gates["gate1"]["fp_findings"],
                           "gate3": third})
            print(f"{name}: gate 1 {got[0]}, gate 2 {got[1]}, gate 3 {got[2]}"
                  f"{' (' + third['method'] + ')' if third else ''}"
                  f"{'; exits: ' + ', '.join(e['kind'] + ' ' + e['detail'] for e in gates['gate2']['exits']) if gates['gate2']['exits'] else ''}"
                  f"{'; judge: ' + str(third['judge']['reason']) if third and third['judge'] else ''}"
                  f" -> {'as expected' if got == expected else 'NOT as expected'}", flush=True)
    finally:
        run(["dotnet", "build-server", "shutdown"], REPO, 120)
        finish(workspace, arguments)
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    write(os.path.join(ARTIFACTS, f"selftest-{stamp}.json"), json.dumps(
        {"commit": git("rev-parse", "HEAD"), "model": arguments.model, "twin_silent": twin["silent"],
         "baseline": {key: baseline[key] for key in ("found", "expected", "matches_demo")},
         "harness_checks": harness_report, "checks": report}, indent=1) + "\n")
    if not all(item["as_expected"] for item in report):
        raise SystemExit("selftest: a check did not come out as expected")
    print("selftest: every check as expected")


PROBE_QUESTION = """Before any work, report your context. Run no tools; answer from what you were given.
1. Each instruction file (CLAUDE.md, AGENTS.md, rules, memory) whose contents reached you: its path and its first line.
2. Each skill and slash command you can invoke.
3. Each tool you have, MCP tools included, by exact name.
4. Each hook output or system reminder you received, in one line each.
"""


def command_probe(arguments):
    """One session with the options of a trial, in an arm B project, lists what reaches it."""
    validate_gemini_model(arguments.model)
    workspace = Workspace(arguments.work or tempfile.mkdtemp(prefix="eval-probe-", dir=os.path.realpath(tempfile.gettempdir())))
    workspace.write_template()
    case = SELFTEST_CASE
    directory = workspace.project(os.path.join(workspace.root, "probe"), case + ".cs",
                                  strip_annotations(read(os.path.join(DEMO, "UnhappyPath", case + ".cs"))), "B")
    stamp = datetime.datetime.now(datetime.timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    transcript = os.path.join(ARTIFACTS, f"probe-{stamp}.jsonl")
    agent = run_agent(directory, PROBE_QUESTION, arguments.model, 600, transcript,
                      effort=arguments.effort, gemini_home_root=os.path.join(workspace.root, "gemini-home-probe"))
    finish(workspace, arguments)
    print(json.dumps({"init": agent["init"], "answer": agent["final_text"], "usage": agent["usage"]}, indent=1))
    print(f"transcript: {transcript}")


def main():
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    commands = parser.add_subparsers(dest="command", required=True)
    run_parser = commands.add_parser("run", help="run trials and write artifacts/eval/<run>/results.json")
    run_parser.add_argument("--rules", default="", help="comma-separated rule IDs, empty for all")
    run_parser.add_argument("--cases", default="", help="comma-separated parts of case names, empty for all")
    run_parser.add_argument("--trials", type=int, default=3)
    run_parser.add_argument("--arms", default="A,B")
    run_parser.add_argument("--model", default="sonnet")
    run_parser.add_argument("--effort", default="", help="thinking effort for Gemini models (default: low)")
    run_parser.add_argument("--gemini-account", action="store_true",
                            help="authenticate agy with the local Antigravity subscription OAuth token instead of FPROG_EVAL_GEMINI_API_KEY_FILE")
    run_parser.add_argument("--judge-model", default=None)
    run_parser.add_argument("--no-judge", action="store_true",
                            help="skip the LLM judge when EvalTool compare cannot decide; judge later via rejudge")
    run_parser.add_argument("--timeout", type=int, default=1200, help="seconds per trial session")
    run_parser.add_argument("--max-cost-usd", type=float, default=0.0,
                            help="start no trial once the run has spent this much at API rates (0: no limit)")
    run_parser.add_argument("--work", default=None, help="folder for the scratch projects (default: a new one in $TMPDIR)")
    run_parser.add_argument("--keep-work", action="store_true", help="keep the scratch projects after the run")
    selftest_parser = commands.add_parser("selftest", help="gates 1 to 3 on hand-written files")
    selftest_parser.add_argument("--model", default="sonnet")
    selftest_parser.add_argument("--work", default=None)
    selftest_parser.add_argument("--keep-work", action="store_true")
    probe_parser = commands.add_parser("probe", help="what a trial session sees")
    probe_parser.add_argument("--model", default="sonnet")
    probe_parser.add_argument("--effort", default="", help="thinking effort for Gemini models (default: low)")
    probe_parser.add_argument("--gemini-account", action="store_true",
                              help="authenticate agy with the local Antigravity subscription OAuth token instead of FPROG_EVAL_GEMINI_API_KEY_FILE")
    probe_parser.add_argument("--work", default=None)
    probe_parser.add_argument("--keep-work", action="store_true")
    rescore_parser = commands.add_parser("rescore", help="the current gates over a run whose work folder was kept")
    rescore_parser.add_argument("results")
    rescore_parser.add_argument("work_copy")
    rescore_parser.add_argument("--judge-model", default=None)
    rejudge_parser = commands.add_parser("rejudge", help="gate 3 again over a finished run, from its artifacts")
    rejudge_parser.add_argument("results")
    rejudge_parser.add_argument("--rubric", default=None, help="another rubric file, for example the previous one")
    rejudge_parser.add_argument("--judge-model", default=None)
    rejudge_parser.add_argument("--force-judge", action="store_true", help="ask the judge also where execution agrees")
    rejudge_parser.add_argument("--label", default="", help="appended to the output folder's name")
    report_parser = commands.add_parser("report", help="tables of a results.json")
    report_parser.add_argument("results")
    report_parser.add_argument("--stats", action="store_true",
                               help="arm B against arm A instead of the tables: counts per arm, Fisher exact and sign "
                                    "tests, the weakest rules and a column for the sessions that ended in error")
    report_parser.add_argument("--reasons", nargs="?", const="", default=None, metavar="RULES",
                               help="judge reasons and exits of the failed trials per case, for comma-separated rule "
                                    "IDs (every rule when empty)")
    report_parser.add_argument("--width", type=int, default=260, help="characters of each judge reason with --reasons")
    arguments = parser.parse_args()
    if arguments.command == "run":
        arguments.judge_model = arguments.judge_model or ("opus" if is_gemini_model(arguments.model) else arguments.model)
        validate_gemini_model(arguments.model)
        validate_judge_model(arguments.judge_model)
    elif arguments.command == "probe":
        validate_gemini_model(arguments.model)
    elif arguments.command == "selftest":
        validate_judge_model(arguments.model)
    global API_KEY, GEMINI_API_KEY, GEMINI_ACCOUNT
    API_KEY = load_api_key()
    needs_gemini = (
        arguments.command in ("run", "probe") and is_gemini_model(arguments.model)
    )
    use_gemini_account = bool(getattr(arguments, "gemini_account", False))
    if use_gemini_account and not needs_gemini:
        raise SystemExit("--gemini-account applies only to gemini-* models")
    GEMINI_API_KEY, GEMINI_ACCOUNT = load_gemini_auth(required=needs_gemini, use_account=use_gemini_account)
    if arguments.command == "run":
        command_run(arguments)
    elif arguments.command == "selftest":
        command_selftest(arguments)
    elif arguments.command == "probe":
        command_probe(arguments)
    elif arguments.command == "rescore":
        command_rescore(arguments)
    elif arguments.command == "rejudge":
        command_rejudge(arguments)
    else:
        command_report(arguments)


if __name__ == "__main__":
    sys.exit(main())
