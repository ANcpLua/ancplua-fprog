#!/usr/bin/env python3
"""Build the paired C# fixtures using only the requested NuGet analyzer package."""
import argparse
import base64
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import sys
import tempfile
from urllib.parse import unquote
import xml.etree.ElementTree as ET
import zipfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent
PACKAGE = "ANcpLua.Fprog.Analyzers"
PROJECT = HERE.name + ".csproj"
MARKER = "contentFiles/cs/any/Fprog/FprogAttributes.cs"
TYPES = "contentFiles/cs/any/Fprog/FprogTypes.cs"
SOURCES = (MARKER, TYPES)
OFFICIAL = "https://api.nuget.org/v3/index.json"
CASES = ("HappyPath", "UnhappyPath")
# The owner's switches for FP0901 in the UnhappyPath build: <NoWarn> in the project file, this .editorconfig staged next
# to the sources, and a '#pragma warning disable FP0901' in a demo file. FP0901 is NotConfigurable, so its findings stay.
EXIT_RULE = "FP0901"
EXIT_EDITORCONFIG = "UnhappyPath.editorconfig"
# Two consumers pin the default severities (README, "Rules"). Each is a class library as `dotnet new classlib` writes
# it, plus the package, staged outside the Playground folder: no .editorconfig, no severity, no TreatWarningsAsErrors.
# The folder, the level of every finding, and the exit code of `dotnet build`.
CONSUMERS = (
    # A type marked [Fprog.FunctionalCore] that divides by a parameter: FP0302 is an error, and the build fails.
    ("MarkedCore", "error", 1),
    # A closed record without the attribute and a switch statement that misses a case: FP0502 is a warning.
    ("UnmarkedUnions", "warning", 0),
)
VERSION = re.compile(r"[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?")


def require(condition, message):
    if not condition:
        raise ValueError(message)


def run(args, cwd, env, success=True):
    result = subprocess.run(args, cwd=cwd, env=env, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True, timeout=300)
    if success and result.returncode:
        raise ValueError(f"{' '.join(map(str, args))} failed ({result.returncode})\n{result.stdout[-8000:]}")
    return result


def analyzer_asset(version):
    # Packages built before the 0.8 rename used the original assembly name.
    core = tuple(map(int, version.partition("-")[0].split(".")))
    name = "ancplua-fprog" if core < (0, 8, 0) else PACKAGE
    return f"analyzers/dotnet/cs/{name}.dll"


def inspect_package(archive, expected_commit):
    with zipfile.ZipFile(archive) as package:
        names = package.namelist()
        require(len(names) == len(set(names)), "Package contains duplicate paths")
        specs = [name for name in names if name.endswith(".nuspec")]
        require(len(specs) == 1, "Expected exactly one nuspec")
        metadata = ET.fromstring(package.read(specs[0])).find("{*}metadata")
        require(metadata is not None and metadata.findtext("{*}id") == PACKAGE, "Unexpected package ID")
        version = metadata.findtext("{*}version") or ""
        require(VERSION.fullmatch(version), f"Expected an exact package version, got {version!r}")
        require(not metadata.findall(".//{*}dependency"), "The analyzer must have no NuGet dependencies")
        require(metadata.findtext("{*}developmentDependency") == "true", "Expected a build-time development dependency")
        repository = metadata.find("{*}repository")
        require(repository is not None and repository.get("url") == "https://github.com/ANcpLua/ancplua-fprog",
                "Missing canonical repository in nuspec")
        commit = repository.get("commit", "")
        if expected_commit:
            require(commit == expected_commit, f"Expected repository commit {expected_commit}, got {commit!r}")
        # NuGet.org adds a repository signature. Compare the contents that define
        # the product, including its nuspec, independently of ZIP timestamps and OPC metadata.
        payload = sorted(name for name in names if not name.endswith("/") and not (
            name in {".signature.p7s", "[Content_Types].xml", "_rels/.rels"} or
            name.startswith("package/services/metadata/core-properties/")))
        require(set(payload) == {specs[0], analyzer_asset(version), *SOURCES, "README.md", "LICENSE"},
                f"Unexpected package payload: {payload}")
        digest = hashlib.sha256()
        for name in payload:
            for field in (name.encode(), package.read(name)):
                digest.update(len(field).to_bytes(8, "big"))
                digest.update(field)
        return version, commit, digest.hexdigest()


def configured_feed(path, source):
    root = ET.Element("configuration")
    sources = ET.SubElement(root, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="playground", value=source)
    ET.ElementTree(root).write(path, encoding="utf-8", xml_declaration=True)


def stage(workspace):
    shutil.copy2(ROOT / "global.json", workspace)
    project = workspace / HERE.name
    project.mkdir()
    shutil.copy2(HERE / PROJECT, project)
    shutil.copy2(HERE / "Directory.Build.props", project)
    (project / "ReferencedTypes").mkdir()
    shutil.copy2(HERE / "ReferencedTypes/ReferencedTypes.csproj", project / "ReferencedTypes")
    demo = workspace / "demo"
    demo.mkdir()
    for file in (".globalconfig", "count.py"):
        shutil.copy2(ROOT / "demo" / file, demo)
    for group in (*CASES, "ReferencedTypes"):
        folder = demo / group
        folder.mkdir()
        for file in (ROOT / "demo" / group).glob("*.cs"):
            shutil.copy2(file, folder)
    shutil.copy2(HERE / EXIT_EDITORCONFIG, demo / "UnhappyPath" / ".editorconfig")
    for name, _, _ in CONSUMERS:
        shutil.copytree(HERE / "Consumers" / name, workspace / "consumers" / name)
    return project


def active_rules():
    active = set()
    for name in ("Shipped", "Unshipped"):
        table = ROOT / PACKAGE / f"AnalyzerReleases.{name}.md"
        section = None
        for line in table.read_text(encoding="utf-8").splitlines():
            if line.startswith("### "):
                section = line[4:].strip()
            match = re.match(r"\s*(FP\d{4})\s*\|", line)
            if match:
                if section == "Removed Rules":
                    active.discard(match[1])
                elif section in {"New Rules", "Changed Rules"}:
                    active.add(match[1])
                else:
                    raise ValueError(f"Unexpected rule section in {table}: {section}")
    require(active, "No active analyzer IDs found")
    return active


def expected_rows(count, case):
    # Use the same // expect: parser as the source-project tests, on the actual copied inputs. A key ends with
    # whether the finding has a source location: FP0901 reports a [SuppressMessage] without one.
    return Counter({(case, name, line, rule, located): number
                    for name, entries in count["expected"](case).items()
                    for (line, rule, located), number in entries.items()})


def read_sarif(path, message_location, enforced=True):
    # enforced: the build treats warnings as errors, so every finding is an error. Otherwise a key ends with the level.
    require(path.is_file(), f"The compiler did not produce {path.name}")
    found = Counter()
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    require(data.get("runs"), f"No compiler runs in {path.name}")
    for report in data["runs"]:
        for item in report.get("results", []):
            code = item.get("ruleId", "<missing ID>")
            if item.get("suppressions") or (not code.startswith("FP") and item.get("level") not in {"warning", "error"}):
                continue
            if enforced:
                require(item.get("level") == "error", f"{code} was not enforced as an error")
            locations = item.get("locations", [])
            if locations:
                location = locations[0]["physicalLocation"]
                file, line = unquote(location["artifactLocation"]["uri"]), location["region"]["startLine"]
            else:
                # A finding without a source location names its file and line in the message (demo/count.py).
                place = message_location(item.get("message", {}).get("text", "")) if code.startswith("FP") else None
                require(place, f"{code} produced no source location, nor one in its message, in {path.name}")
                file, line = place
            parts = file.replace("\\", "/").split("/")
            key = (parts[-2] if len(parts) > 1 else "", parts[-1], line, code, bool(locations))
            found[key if enforced else key + (item.get("level"),)] += 1
    return found


def verify_restore(workspace, project, version, config, props, env, source, candidate):
    analyzer = analyzer_asset(version)
    run(["dotnet", "restore", project / PROJECT, "--configfile", config, "--no-http-cache", "--disable-build-servers", *props], workspace, env)
    install = workspace / "packages" / PACKAGE.lower() / version.lower()
    archive = install / f"{PACKAGE.lower()}.{version.lower()}.nupkg"
    require(archive.is_file(), f"Missing exact restored archive: {archive}")
    metadata = json.loads((install / ".nupkg.metadata").read_text(encoding="utf-8"))
    recorded_source = metadata["source"]
    raw_hash = base64.b64encode(hashlib.sha512(archive.read_bytes()).digest()).decode()
    transport_hash = archive.with_suffix(".nupkg.sha512").read_text(encoding="utf-8").strip()
    require(raw_hash == transport_hash, "NuGet transport checksum does not match the restored archive")
    if candidate:
        require(Path(recorded_source).resolve() == Path(source).resolve(), f"Unexpected package source {recorded_source}")
        require(archive.read_bytes() == candidate.read_bytes(), "The restored nupkg differs from the local candidate")
    else:
        require(recorded_source == OFFICIAL, f"Unexpected package source {recorded_source}")
        run(["dotnet", "nuget", "verify", "--all", archive], workspace, env)
    for folder in (project, project / "ReferencedTypes"):
        assets = json.loads((folder / "obj/project.assets.json").read_text(encoding="utf-8"))
        key = f"{PACKAGE}/{version}"
        target = assets["targets"]["net11.0"][key]
        require(not target.get("compile") and not target.get("runtime"), "Analyzer unexpectedly supplies runtime/compile assets")
        require(analyzer in target.get("analyzers", {}), f"Restore did not record the expected analyzer: {analyzer}")
        for name in SOURCES:
            require(target["contentFiles"][name]["buildAction"] == "Compile", f"Package did not inject its source {name}")
        # NuGet's package content hash omits the repository-signing envelope.
        require(assets["libraries"][key]["sha512"] == metadata["contentHash"],
                "project.assets.json does not match NuGet's restored package content hash")
    with zipfile.ZipFile(archive) as package:
        for name in (analyzer, *SOURCES):
            require((install / name).read_bytes() == package.read(name), f"Restored {name} differs from packaged bytes")
    # Both projects compile the package's sources. The domain project ReferencedTypes defines FPROG_TYPES and so owns
    # Fprog.Option<T> and Fprog.Result<T, TError>; the consumer uses them through its project reference.
    for folder, file, owner in ((project, PROJECT, False), (project / "ReferencedTypes", "ReferencedTypes.csproj", True)):
        resolved = run(["dotnet", "msbuild", folder / file, "-nologo", "-nodeReuse:false",
                        "-t:ResolveLockFileAnalyzers;RunProduceContentAssets", "-getItem:Analyzer,Compile",
                        "-getProperty:DefineConstants", *props], folder, env)
        evaluated = json.loads(resolved.stdout)
        for kind, name in (("Analyzer", analyzer), *(("Compile", source) for source in SOURCES)):
            paths = [Path(item["FullPath"]).resolve() for item in evaluated["Items"][kind]]
            require(paths.count((install / name).resolve()) == 1, f"MSBuild did not select the packaged {kind} item in {file}: {name}")
        defines = evaluated["Properties"]["DefineConstants"].split(";")
        require(("FPROG_TYPES" in defines) == owner, f"{file} {'lacks' if owner else 'defines'} FPROG_TYPES")
    return archive


def verify_exit_switches(project, props, env):
    # The UnhappyPath build carries the owner's three switches for FP0901; require that MSBuild passes them on.
    evaluated = json.loads(run(["dotnet", "msbuild", project / PROJECT, "-nologo", "-nodeReuse:false",
                                "-getProperty:NoWarn", "-getItem:EditorConfigFiles", *props,
                                "-p:PlaygroundCase=UnhappyPath"], project, env).stdout)
    require(EXIT_RULE in evaluated["Properties"]["NoWarn"].split(";"), f"<NoWarn> of the UnhappyPath build lacks {EXIT_RULE}")
    editorconfig = (project.parent / "demo" / "UnhappyPath" / ".editorconfig").resolve()
    configs = [Path(item["FullPath"]).resolve() for item in evaluated["Items"]["EditorConfigFiles"]]
    require(editorconfig in configs, f"MSBuild does not pass {editorconfig} to the compiler")
    require(f"dotnet_diagnostic.{EXIT_RULE}.severity = none" in editorconfig.read_text(encoding="utf-8"),
            f"{editorconfig} does not switch {EXIT_RULE} off")
    # The ids of a directive end where a comment starts.
    pragmas = sorted((file.name, number)
                     for file in (project.parent / "demo" / "UnhappyPath").glob("*.cs")
                     for number, text in enumerate(file.read_text(encoding="utf-8").splitlines(), start=1)
                     if (directive := re.match(r"\s*#pragma\s+warning\s+disable\s+([^/]*)", text))
                     and EXIT_RULE in (code.strip() for code in directive[1].split(",")))
    require(pragmas, f"No UnhappyPath file holds '#pragma warning disable {EXIT_RULE}'")
    return pragmas


def build_case(project, case, props, env, expected, message_location):
    result = run(["dotnet", "build", project / PROJECT, "-c", "Release", "--no-restore", "--no-incremental",
                  "--disable-build-servers", "-v", "quiet", *props, f"-p:PlaygroundCase={case}"], project, env, success=False)
    consumer_log = project / "obj" / f"{case}.sarif"
    helper_log = project / "ReferencedTypes" / "obj" / "ReferencedTypes.sarif"
    if not consumer_log.is_file() or not helper_log.is_file():
        raise ValueError(f"{case}: build exited {result.returncode} before all compiler logs were written\n{result.stdout[-4000:]}")
    helper = read_sarif(helper_log, message_location)
    require(not helper, f"Unexpected diagnostic(s) building the metadata fixture: {list(helper.elements())}")
    got = read_sarif(consumer_log, message_location)
    # Non-compiler MSBuild/NuGet errors may never enter a SARIF log.
    accepted = {rule for _, _, _, rule, _ in expected}
    extra_codes = set(re.findall(r"\b(?:warning|error) ([A-Z]+\d+)\s*:", result.stdout)) - accepted
    if result.returncode != (1 if expected else 0) or got != expected or extra_codes:
        raise ValueError(f"{case}: build exit {result.returncode}, unexpected build codes {sorted(extra_codes)}\n"
                         f"Missing: {list((expected - got).elements())}\n"
                         f"Unexpected: {list((got - expected).elements())}\n{result.stdout[-4000:]}")
    print(f"{case}: build exit {result.returncode}, {sum(got.values())} exact diagnostics", flush=True)
    return got


def verify_consumer(workspace, name, level, exit_code, config, props, env, version, count):
    # A clean class library: no .editorconfig reaches its sources, and its project sets no severity.
    folder = workspace / "consumers" / name
    project = folder / f"{name}.csproj"
    run(["dotnet", "restore", project, "--configfile", config, "--no-http-cache", "--disable-build-servers", *props],
        folder, env)
    evaluated = json.loads(run(["dotnet", "msbuild", project, "-nologo", "-nodeReuse:false", *props,
                                "-t:ResolveLockFileAnalyzers", "-getProperty:TreatWarningsAsErrors,WarningsAsErrors",
                                "-getItem:Analyzer,EditorConfigFiles,GlobalAnalyzerConfigFiles"], folder, env).stdout)
    analyzer = (workspace / "packages" / PACKAGE.lower() / version.lower() / analyzer_asset(version)).resolve()
    analyzers = [Path(item["FullPath"]).resolve() for item in evaluated["Items"]["Analyzer"]]
    require(analyzers.count(analyzer) == 1, f"{name} does not pass the analyzer of {PACKAGE} {version} to the compiler")
    properties = evaluated["Properties"]
    require(properties["TreatWarningsAsErrors"].lower() in {"", "false"}, f"{name} treats warnings as errors")
    require(not any(code.strip().startswith("FP") for code in properties["WarningsAsErrors"].split(";")),
            f"{name} raises an FP rule in WarningsAsErrors")
    # MSBuild lists a candidate in every directory above a source; the compiler reads the files that exist.
    configs = sorted({item["FullPath"] for kind in ("EditorConfigFiles", "GlobalAnalyzerConfigFiles")
                      for item in evaluated["Items"].get(kind, [])
                      if Path(item["FullPath"]).name in {".editorconfig", ".globalconfig"} and Path(item["FullPath"]).is_file()})
    require(not configs, f"{name} reads analyzer configuration: {configs}")
    sources = {file.name: file.read_text(encoding="utf-8") for file in folder.glob("*.cs")}
    marked = any("Fprog.FunctionalCore" in text for text in sources.values())
    require(marked == (level == "error"), f"{name} {'lacks' if level == 'error' else 'carries'} [Fprog.FunctionalCore]")
    expected = Counter({(name, file, number, rule.strip(), True, level): 1
                        for file, text in sources.items()
                        for number, line in enumerate(text.splitlines(), start=1)
                        if (match := count["EXPECT"].search(line))
                        for rule in match["ids"].split(",")})
    require(expected, f"{name} expects no finding")
    log = folder / "obj" / f"{name}.sarif"
    result = run(["dotnet", "build", project, "-c", "Release", "--no-restore", "--no-incremental",
                  "--disable-build-servers", "-v", "quiet", *props, f"-p:ErrorLog={log}%2Cversion=2.1"],
                 folder, env, success=False)
    got = read_sarif(log, count["message_location"], enforced=False)
    if result.returncode != exit_code or got != expected:
        raise ValueError(f"{name}: build exit {result.returncode}, expected {exit_code}\n"
                         f"Missing: {list((expected - got).elements())}\n"
                         f"Unexpected: {list((got - expected).elements())}\n{result.stdout[-4000:]}")
    findings = ", ".join(f"{rule} {found} at {file}:{line}" for _, file, line, rule, _, found in sorted(got))
    print(f"{name}: {'marked' if marked else 'no'} [Fprog.FunctionalCore], no .editorconfig, no TreatWarningsAsErrors; "
          f"build exit {result.returncode}, {findings}", flush=True)


def verify(args, workspace):
    project = stage(workspace)
    child_temp = workspace / "tmp"
    child_temp.mkdir()
    env = dict(os.environ, TMPDIR=str(child_temp), TMP=str(child_temp), TEMP=str(child_temp), NUGET_PACKAGES=str(workspace / "packages"), NUGET_HTTP_CACHE_PATH=str(workspace / "http"),
               NUGET_PLUGINS_CACHE_PATH=str(workspace / "plugin-cache"), NUGET_SCRATCH=str(workspace / "nuget-scratch"),
               DOTNET_CLI_HOME=str(workspace / "cli"), DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
               DOTNET_CLI_UI_LANGUAGE="en-US", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1", MSBUILDDISABLENODEREUSE="1")
    sdk = run(["dotnet", "--version"], workspace, env).stdout.strip()
    require(sdk == json.loads((workspace / "global.json").read_text())["sdk"]["version"], "Unexpected consumer SDK")
    if args.package:
        candidate = args.package.resolve(strict=True)
        version, _, _ = inspect_package(candidate, args.expected_commit)
        feed = workspace / "feed"
        feed.mkdir()
        shutil.copyfile(candidate, feed / f"{PACKAGE}.{version}.nupkg")
        source = str(feed)
    else:
        candidate = None
        version = args.nuget
        require(VERSION.fullmatch(version), f"Expected an exact NuGet version, got {version!r}")
        source = OFFICIAL
    cfg = workspace / "NuGet.Config"
    configured_feed(cfg, source)
    props = [f"-p:PlaygroundVersion={version}", "-p:NuGetAudit=false"]
    archive = verify_restore(workspace, project, version, cfg, props, env, source, candidate)
    restored, commit, payload = inspect_package(archive, args.expected_commit)
    require(restored == version, f"Expected {version}, restored {restored}")
    if args.expected_payload_sha256:
        require(payload == args.expected_payload_sha256, "Package payload SHA256 does not match the verified candidate")
    print(f"{PACKAGE} {version}, SDK {sdk}, repository commit {commit}, source {source}", flush=True)
    names = [{file.name for file in (workspace / "demo" / case).glob("*.cs")} for case in CASES]
    require(names[0] == names[1], f"Missing paired fixture(s): {sorted(names[0] ^ names[1])}")
    count = runpy.run_path(str(workspace / "demo" / "count.py"))
    happy = expected_rows(count, CASES[0])
    unhappy = expected_rows(count, CASES[1])
    require(not happy, "HappyPath fixtures may not expect diagnostics")
    rules = active_rules()
    covered = {rule for _, _, _, rule, _ in unhappy if rule.startswith("FP")}
    require(covered == rules, f"Expected examples for exactly the active rules; missing={sorted(rules-covered)}, extra={sorted(covered-rules)}")
    build_case(project, CASES[0], props, env, happy, count["message_location"])
    print(f"Two projects: ReferencedTypes defines FPROG_TYPES and compiles {TYPES}; the consumer compiles it without "
          "the define and builds clean against the Fprog.Option<T> and Fprog.Result<T, TError> of ReferencedTypes", flush=True)
    pragmas = verify_exit_switches(project, props, env)
    got = build_case(project, CASES[1], props, env, unhappy, count["message_location"])
    for rule in sorted(rules):
        matches = [(name, line, number) for (_, name, line, code, _), number in unhappy.items() if code == rule]
        controls = sorted((name, line) for name, line, _ in matches if name.upper().startswith(rule + "_"))
        require(controls, f"{rule} has no dedicated example with its paired clean counterpart")
        name, line = controls[0]
        print(f"{rule}  clean=0  expected={sum(number for _, _, number in matches)}  verified={name}:{line}")
    # got equals the expectation, so every FP0901 finding stayed under <NoWarn> and severity = none. Name the ones that
    # also sit where only a NotConfigurable finding stays: on a directive that names FP0901, and without a location.
    stays = Counter({(name, line, located): number for (_, name, line, code, located), number in got.items()
                     if code == EXIT_RULE})
    for name, line in pragmas:
        require(stays[(name, line, True)], f"{EXIT_RULE} did not stay on '#pragma warning disable {EXIT_RULE}' at {name}:{line}")
    unlocated = sorted((name, line) for name, line, located in stays if not located)
    require(unlocated, f"No {EXIT_RULE} finding without a source location in the UnhappyPath build")
    print(f"{EXIT_RULE} stays under <NoWarn>{EXIT_RULE}</NoWarn>, dotnet_diagnostic.{EXIT_RULE}.severity = none and "
          f"'#pragma warning disable {EXIT_RULE}': {sum(stays.values())} findings, on the directive that names it at "
          f"{', '.join(f'{n}:{l}' for n, l in pragmas)}, without a location at {', '.join(f'{n}:{l}' for n, l in unlocated)}")
    for name, level, exit_code in CONSUMERS:
        verify_consumer(workspace, name, level, exit_code, cfg, props, env, version, count)
    print(f"PLAYGROUND_PAYLOAD_SHA256={payload}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    src = parser.add_mutually_exclusive_group(required=True)
    src.add_argument("--package", type=Path, help="Exact local release candidate nupkg")
    src.add_argument("--nuget", metavar="VERSION", help="Exact published stable/prerelease version on NuGet.org")
    parser.add_argument("--expected-commit", help="Require this exact nuspec repository commit")
    parser.add_argument("--expected-payload-sha256", help="Require this exact normalized payload digest")
    args = parser.parse_args()
    try:
        # Short paths also leave sufficient room for SDK Unix-domain sockets on macOS.
        with tempfile.TemporaryDirectory(prefix="fprog-playground-", dir="/tmp" if sys.platform == "darwin" else None) as temp:
            verify(args, Path(temp))
    except (OSError, ValueError, KeyError, zipfile.BadZipFile, ET.ParseError, subprocess.SubprocessError) as e:
        parser.exit(1, f"Playground failed: {e}\n")


if __name__ == "__main__":
    main()
