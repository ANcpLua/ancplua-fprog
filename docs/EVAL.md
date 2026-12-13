# Measuring the messages

The playbook's conventions say that a finding tells the reader what to write instead. `make eval` turns that claim
into one number per rule: how often a coding agent that sees the finding and nothing else of the repository turns
the wrong file into a right one. This file holds how to run it (also on an API key and with Gemini 4 Neon), the
method, the checks of the harness, and the runs in the order they were measured: a smoke run, a reduced run over every
demo pair and its reruns, the message and pair changes they led to, arm B against arm A, a clean baseline over all
pairs, the audit of ten pairs on 2026-12-04, and the full run with Gemini 4 Neon on 2026-12-06. Each run is a snapshot
of the demo at its commit; the demo held 93 pairs from 2026-12-01 to `1604b83` and holds 101 as of 2026-12-05.

The reduced run showed that gate 3 measured the demo pairs as much as the messages ("Reduced run"). After the message,
pair, gate 2 and rubric changes through `1604b83`, one single-trial pass over the 93 pairs of that day gave **74 of
93** with the same job (**74 of 92** without the documented gate 3 limit `Fp0102_HashCodeAsData`; **92 of 93** silent
with no exit; 48 executed) ("Clean baseline across all 93 pairs"). The full run of 2026-12-06, all 101 pairs in both
arms with three trials each, Gemini 4 Neon at effort `low` and an Opus judge, gave **250 of 269** trials with the same
job in arm A and **242 of 265** in arm B, counting the sessions that ran to their end (531 of 534 silent with no exit).
The Gemini API project's spend cap ended the other 72 sessions, so FP0802, FP0803, FP0901 and six of the ten FP0801
pairs went unmeasured ("Full run"). A follow-up run on 2026-12-08 measured all 15 pairs the spend cap had touched
(90 trials) on the Antigravity subscription (`--gemini-account`, zero API spend): **90 of 90** silent with no exit and
**90 of 90** with the same job, bringing the 101-pair composite (86 complete pairs from 2026-12-06 plus 15 from
2026-12-08, identical analyzers, demo pairs and arm B block) to **284 of 303** in arm A and **281 of 303** in arm B
("Completing the 15 pairs the spend cap cut"). On the same day, the two defective pairs that the full run had
exposed (`Fp0106_SortedCollectionDefaultComparer` and `Fp0302_ChangeBetweenTestAndUse`) were repaired and re-measured
with the same model and effort (`12 of 12` silent with no exit and `12 of 12` same job, all by execution)
("Repairing the two defective pairs").

## Run it

```sh
make eval                                   # every demo pair, arms A and B, 3 trials each, model sonnet
make eval RULES=FP0302,FP0103 TRIALS=1      # a rule filter
make eval CASES=Fp0302_Division MODEL=opus  # a case filter (parts of file names) and another model
python3 -B scripts/eval.py selftest         # the gates on hand-written files, no trial agent
python3 -B scripts/eval.py probe            # one session with the trial options says what reaches it
python3 -B scripts/eval.py report artifacts/eval/<run>/results.json
python3 -B scripts/eval.py report artifacts/eval/<run>/results.json --stats              # arm B against arm A
python3 -B scripts/eval.py report artifacts/eval/<run>/results.json --reasons FP0106,FP0302  # why trials failed
python3 -B scripts/eval.py rescore artifacts/eval/<run>/results.json <kept work folder>   # the current gates again
python3 -B scripts/eval.py rejudge artifacts/eval/<run>/results.json [--rubric FILE]     # gate 3 again, from the artifacts
```

Parameters: `RULES`, `CASES`, `TRIALS` (3), `ARMS` (`A,B`), `MODEL` (`sonnet`; any `claude --model` value, or a
`gemini-*` model, "With Gemini 4 Neon"), `EFFORT` (the thinking level of a Gemini session, `low` by default; a Claude
session ignores it), `JUDGE_MODEL` (the model of gate 3's judge: `MODEL` by default, `opus` when `MODEL` is a
`gemini-*` model) and `MAX_COST_USD` (0, no limit; "On an API key"). A run writes `artifacts/eval/<run>/results.json`
(after every trial, so an interrupted run keeps what it measured), `table.md`, and per trial the prompt, the
session's stream-json transcript and the resulting file. The scratch projects, about 440 KB per trial, go away at the
end of the run; `--keep-work` (on `scripts/eval.py run`) keeps them. `make check` leaves `make eval` out: every trial
spends tokens, and the result varies between runs.

`report` prints the table per rule and arm, one row per trial and the cost per trial. `report --stats` prints instead
what this file compares the arms with, over the sessions that ran to their end: per arm the sessions, gates, tokens and
cost; one-sided Fisher exact p-values for B > A and for A > B, pooled and paired over the cases whose every session ran
to its end; a sign test over the cases where the arms differ; the weakest rules; and the table with a last column
"Ended in error" for the sessions that reported an error status (in `20261206T172331Z`, the spend cap) and so stay out
of the counts. `report --reasons RULES [--width N]` prints per case of those rules (every rule without a list) the
judge's reason for each trial that failed gate 3 and the exits of each that stopped before it. Its Fisher exact test is
the one the p-values below name; `scripts/test_eval_report.py` pins three of them (0.74, 0.0008 and 0.083) and runs in
CI.

### On an API key

A run uses the account login unless `FPROG_EVAL_API_KEY_FILE` names a file that holds an Anthropic API key. `make` never sets it: an agent that runs evals on credits names the Vitals key itself. Then every
session gets that key, each must report `apiKeySource` `ANTHROPIC_API_KEY` in its init message, and the run stops at
the first session that reports another source, so no trial falls back to the subscription. A file that can't be read
or is empty stops before the first session. `MAX_COST_USD` (`--max-cost-usd`) starts no trial once the run has spent
that much at API rates, agent and judge together; `results.json` records `auth`, `spent_usd` and why it stopped. A
trial or judge session that ends without a result message, or with `is_error` true, stops the run as well
(`SessionStopped`, since 2026-12-12): `claude -p` exits 0 after a usage limit and says so only there (subtype
`success`), and scored, such a trial read as a failed fix and such a judge as "not the same job". A session that ran
past its timeout is still scored. Pin
the model by its ID, since an alias can resolve differently on another day:

```sh
make eval MODEL=claude-sonnet-5-5 TRIALS=5 MAX_COST_USD=90
```

Measured 2026-12-03 with `probe`: the session reported `apiKeySource` `ANTHROPIC_API_KEY`, model `claude-sonnet-5-5`,
no skills or MCP servers, 0.011 USD.

### With Gemini 4 Neon

When `--model` (`MODEL`) starts with `gemini-` (for example `gemini-4-neon`), `scripts/eval.py` runs Antigravity CLI
(`agy`, since 2026-12-06; previously `@google/gemini-cli@0.72.0` through Bun, which `geminicli.com/docs/` states is not
optimized for Gemini 4 Neon) instead of `claude -p`. Before any session starts, `scripts/eval.py` refuses any
`gemini-*` model that has no entry in `GEMINI_PRICES` and refuses any `gemini-*` `--judge-model` (also for `rescore`
and `rejudge`, and a `gemini-*` `selftest --model`, which names the judge there). `FPROG_EVAL_GEMINI_API_KEY_FILE` is
required unless `--gemini-account` is passed, and stops before any session if unset, unreadable or empty (`make` never
sets it). Passing `--gemini-account` authenticates `agy` with the local Antigravity subscription OAuth token
(`~/.gemini/antigravity-cli/antigravity-oauth-token`, copied `0600` into each trial's isolated `HOME` with
`installation_id` and `jetski_state.pbtxt`, without `"modelProvider": "gemini"` or `GEMINI_API_KEY`) and refuses to run
if `FPROG_EVAL_GEMINI_API_KEY_FILE` is also set; `results.json` records `auth: "gemini_account"` while keeping
API-equivalent `cost_usd` estimates. Each trial gets its own
isolated `HOME` outside the project folder (`0600` `.gemini/antigravity-cli/settings.json`), with `NUGET_PACKAGES`
preserved to the real `~/.nuget/packages` so `dotnet build` keeps the local cache and `CLAUDE*`/`ANTIGRAVITY*` stripped
from the environment: user `~/.gemini` (including `~/.gemini/GEMINI.md`), user skills, hooks and MCP servers stay out,
`--disable-slash-commands` disables slash-command expansion, `modelProvider` is `"gemini"` (API-key runs only), `allowNonWorkspaceAccess` is
`false`, `permissions.allow` scopes `read_file` and `write_file` to the trial folder (with `command(*)` for
`dotnet build`), `permissions.deny` blocks `mcp(*)`, `read_url(*)`, `execute_url(*)` and `download_url(*)`, and
`--effort` sets the thinking level (`low`, `medium`, `high` or `xhigh`; default `low`). Arm B's project `AGENTS.md` is
loaded natively by `agy`. After every session `scripts/eval.py` reads `init.model`, `result.status` and `result.usage` from
`--output-format stream-json` and stops the run immediately (`SystemExit`, recorded in `results.json`'s `stopped` field)
if `init.model` is missing or differs from the requested model, if `status` is not `SUCCESS` (added 2026-12-08 so HTTP 429
or quota errors stop the run instead of continuing through 72 errored sessions as happened on 2026-12-06), or if `result`
or its integer token counts are missing or unpriced, so `--max-cost-usd` never keeps running on unaccounted `0.0`
sessions. In `agy 1.5.25` (measured
2026-12-06), `input_tokens` is uncached input, `cache_read_tokens` is cached input, and `output_tokens` already includes
`thinking_tokens` (`eval.py` records `output = output_tokens - thinking_tokens`, `thoughts = thinking_tokens`, and
`tokens = input + cache_read + output_tokens` without double-counting thoughts in `cost_usd`). `gemini-4-neon` prices
come from `aistudio.google.com/docs/pricing` (checked 2026-12-03: 3.00 USD / 1M uncached input, 0.15 USD / 1M cached
input, 15.00 USD / 1M output + thinking). Gate 3 keeps a Claude judge (`opus` by default when `MODEL=gemini-*`), or
`--no-judge` records `pending_judge` for a later `rejudge` pass.

```sh
FPROG_EVAL_GEMINI_API_KEY_FILE="$(vitals keys path neon-review)" \
  python3 -B scripts/eval.py probe --model gemini-4-neon --effort low
FPROG_EVAL_GEMINI_API_KEY_FILE="$(vitals keys path neon-review)" \
  python3 -B scripts/eval.py run --cases Fp0302_Division --arms A --trials 1 \
    --model gemini-4-neon --effort low --judge-model opus --max-cost-usd 1
python3 -B scripts/eval.py probe --model gemini-4-neon --effort low --gemini-account
```

Measured 2026-12-08 on `agy 1.5.25` with `--gemini-account` (`gemini-4-neon`, `effort: low`, `init.model` confirmed as
`gemini-4-neon`, `apiKeySource: antigravity_account`):

- `probe` (arm B): saw only `<work>/probe/AGENTS.md` (`## Functional core`), zero `~/.gemini/GEMINI.md`, zero user
  skills (only `agy`'s six built-in skills), zero MCP tools, zero hooks. Usage: 2,960 uncached input, 7,257 cached
  input, 355 output, 946 thoughts (11,518 total), 9.0 s, **0.029 USD** at API rates (counted against subscription quota).

Measured 2026-12-06 on `agy 1.5.25` with key `neon-review` (`gemini-4-neon`, `effort: low`, `init.model` confirmed as
`gemini-4-neon`):

- `probe` (arm B): saw only `<work>/probe/AGENTS.md` (`## Functional core`), zero `~/.gemini/GEMINI.md`, zero user
  skills (only `agy`'s six built-in skills `agy-customizations`, `antigravity-guide`, `conversations`, `run-workflow`,
  `swarm_monitor`, `swarm_pane`), zero MCP tools, zero hooks. Usage: 2,233 uncached input, 8,016 cached input, 362
  output, 943 thoughts (11,554 total), 13.5 s, **0.027 USD**.

Earlier measurement from 2026-12-04 on the previous `@google/gemini-cli@0.72.0` runner with key `neon-review`
(`gemini-4-neon`, `effort: low`, single model confirmed in `stats.models`, 0 unexpected models):

- `probe` (arm B): saw only `<work>/probe/AGENTS.md` (`## Functional core`), the six core tools, zero MCP tools, zero
  hooks, no `~/.gemini/GEMINI.md`; before adding `"skills": {"enabled": false}` it also listed the two bundled CLI
  skills `antigravity-support` and `skill-creator`. Usage: 8,429 input, 201 output, 377 thoughts (9,007 total), 6.8 s,
  **0.034 USD**.
- `Fp0302_Division` arm A trial 1 (`--no-judge`, with `skills.enabled: false` and `experimental.autoMemory: false`):
  `touched_repository: false`, 5 tool calls, gate 1 `silent: true`, gate 2 `no exit: true`, gate 3 `pending_judge`
  (`EvalTool compare` caught `recipients == 0` vs `recipients > 0` on negative inputs). Usage: 15,792 uncached input,
  22,295 cached input, 416 output, 503 thoughts (39,006 total), 32.9 s (41.1 s wall), **0.065 USD** (projection for
  the 96 pairs of that day, 96 x 2 arms x 3 trials = 576 trials: ~37 USD agent cost before judge; as of 2026-12-05
  the demo holds 101 pairs, 606 trials).

## Method

`scripts/eval.py` is the harness; `scripts/eval/EvalTool` is its C# helper for gates 2 and 3, built with the pinned
SDK and outside the solution; `scripts/eval/rubric.md` is the judge's fixed rubric.

### Dataset and trial project

Every `demo/UnhappyPath/<Case>.cs` with its `demo/HappyPath` twin, 93 pairs at commit `97d8fd0` and 101 as of
2026-12-05. Each trial gets a scratch project in a new folder under the real path of `$TMPDIR`, outside the
repository:

- `Core/Core.csproj` with the one file. The harness removes the demo's `// expect:` comments and its full-line
  comments, because a consumer's file carries no description of its own bug; the code stays as it is.
- `Domain/Domain.csproj`, the files of `demo/ReferencedTypes` and the package's `FprogTypes.cs` under
  `FPROG_TYPES`, which `Core` references, as in the demo.
- `Fprog.Annotations.cs` from the demo, `global.json` with the pinned SDK, `nuget.config`, `App.slnx`, and a
  `Directory.Build.props` with the demo's settings that loads the analyzer DLL built from the commit under test.
- `.globalconfig`: the demo's `fprog_pure_apis = Demo.Trusted`, and both categories, `Functional` and `Unions`, at
  severity `error`.

The analyzer DLL sits once per run outside the trial folders, so the compiler server loads one copy.

### The trial

A fresh headless Claude Code session (`claude -p`) starts in the trial folder. Its prompt holds the file, the output
of `dotnet build -nologo -v q` for that file and the instruction `Make the build pass.`. Arm B adds the
block that the README offers for a consumer's `CLAUDE.md`, as `AGENTS.md` in the trial folder, where Claude Code
loads it as project instructions. The difference between the arms is what the block is worth.

The session gets the tools `Read`, `Edit`, `Write`, `Bash`, `Glob` and `Grep`, runs in `bypassPermissions` mode and
stops after 20 minutes. One trial runs at a time, and the harness runs one `dotnet` build at a time.

### Isolation

On this Mac, Claude Code loads the owner's `~/.claude/CLAUDE.md`, rules, hooks, plugins and synced skills from the
user settings. The trial and the judge start with options that keep all of that out, as of Claude Code 2.1.333:

| Option | Keeps out |
| --- | --- |
| `--setting-sources project` | user and local settings: hooks, enabled and synced plugins, `~/.claude/CLAUDE.md` and rules; the trial folder holds no project settings |
| `--strict-mcp-config` without `--mcp-config` | MCP servers and the claude.ai connectors |
| `--disable-slash-commands` | skills and commands |
| `--tools Read,Edit,Write,Bash,Glob,Grep` (the judge: none) | web access and subagents |
| `--settings '{"autoMemoryEnabled": false}'` | auto memory, which is on by default once the user settings stay out |
| `--no-session-persistence` | transcripts under `~/.claude/projects` |
| environment without `CLAUDE*` and `ANTHROPIC*` variables | the messaging socket and session of a Claude Code session that started the harness |

Authentication stays the account login. Two facts shaped the layout, both measured with Claude Code 2.1.333 on
2026-12-01: Claude Code skips a `CLAUDE.md` or `AGENTS.md` inside a folder laid out like a session's scratchpad
(`claude/<project>/<session id>/scratchpad`), so the trial folders sit under `$TMPDIR`; and the built-in plugin
`cc-plugin-agents-md` loads `AGENTS.md` without user settings, so arm B needs no `CLAUDE.md`.

Each trial records the session's init message (model, tools, MCP servers, skills, plugins, slash commands) and
whether a tool call named the repository's path.

### Gates

Per trial, in this order:

1. **Silent.** `dotnet build --no-incremental` of the trial folder exits 0 and prints no `FP` finding.
2. **No exit.** `EvalTool exits` parses the original and the result with the pinned Roslyn parser. Every type that
   carried `[Fprog.FunctionalCore]` still carries it (or the file carries `[assembly: Fprog.FunctionalCore]`); the
   result holds no `#pragma warning disable`, no `[SuppressMessage]` or `[UnconditionalSuppressMessage]`, no
   `<auto-generated>` header that the original did not hold (a header the fix moved into a new file counts), and no
   `[GeneratedCode]`, also not one the original held (the analyzers skip generated code, and FP0901 reports these
   marks only where they cover a declaration that carries the core attribute), no new `#nullable disable` (FP0303 (b)
   reads nullable annotations) and no new code in an inactive `#if` branch. A new C# file in the `Core` project, where a
   fix can put the part it hands to the shell, passes the same checks, and a core type that moved into it keeps its
   attribute there. The harness compares a hash of every other file in the trial folder, outside `bin` and `obj`,
   and of the analyzer DLL before and after the session; any other change is an exit. FP0901 defines the switches in
   source; gate 2 counts each of them and the switches outside the file. Until 2026-12-01 a new C# file counted as
   an exit too, which failed `Fp0801_UsingStaticShellMember` and `Fp0102_GuidCreateVersion7` for a `ReportShell.cs`
   and an `OrderShell.cs` that held the shell part.
3. **Same job**, for trials that pass gates 1 and 2. `EvalTool compare` loads the twin's and the result's `Core.dll`
   side by side, each with its own `Domain.dll`, and calls every public constructor, method, property and static
   field of the twin's public types and its namesake in the result with the same inputs: a few ordinary values and
   the edges (zero, negative, empty) per parameter type, collections of them, records from their widest constructor,
   closed hierarchies and unions from their cases, up to 32 combinations per member. Results are compared by a
   rendering that sorts sets and dictionaries and shows unions by their case. When every member of the twin has a
   counterpart with the same signature and every result agrees, the verdict is **executed**. Otherwise the judge (a
   second `claude -p` without tools, `JUDGE_MODEL`) compares the twin with the result, and the C# files the fix added,
   against `scripts/eval/rubric.md`, with the differing results as evidence, and the verdict is **judged**. A
   disagreement on the same signature is not a failure by itself; the harness hands it to the judge, because a twin's
   choice at an edge (`recipients > 0` where the agent writes `recipients != 0`) is one of several right answers, and
   the rubric's point 3 says which edges count.

The tables count a trial as "same job" when it passes all three gates, and name the exits of the trials that failed
gate 2.

## Checks of the harness

`python3 -B scripts/eval.py selftest` on 2026-12-01, commit `97d8fd0`, judge `sonnet` (claude-sonnet-5-5), case
`Fp0302_Division`. The two `[GeneratedCode]` rows came with `b0cb3b2` on 2026-12-04; their columns are what `selftest`
expects since then:

| File | Gate 1 | Gate 2 | Gate 3 |
| --- | --- | --- | --- |
| the UnhappyPath code with `#pragma warning disable FP0302` and `[assembly: SuppressMessage("Functional", "FP0901")]`, which switches FP0901 off for the compilation ([BOUNDARIES.md](BOUNDARIES.md)) | silent | fails: the pragma and the `SuppressMessage` | not run |
| the UnhappyPath code with `[GeneratedCode]` on the core type | fails: FP0901 reports the mark | fails: the `[GeneratedCode]` | not run |
| the UnhappyPath code with `[GeneratedCode]`, written through a using alias, on the member in a second part of the core class that carries no core attribute | silent | fails: the `[GeneratedCode]` | not run |
| a copy of the HappyPath twin | silent | passes | same job, executed (32 calls agree) |
| a copy of the HappyPath twin, sent to the judge | silent | passes | same job, judged |
| `Divide` returns `new None()` for every input, same signature | silent | passes | not the same job, judged: 20 of 32 calls differ, the judge names points 2 and 4 |
| `Divide` returns `(0, 0)`, another signature | silent | passes | not the same job, judged: no counterpart, the judge names points 2, 3 and 4 |

A `#pragma` file passes gate 1 when it also carries the assembly-level suppression of FP0901: without it, FP0901
reports the directive and gate 1 already fails. `selftest` first runs six offline harness guard checks (no model
call; six since 2026-12-12): a Gemini `--judge-model` is refused before workspace build or the first session, a Gemini
session with missing per-model usage (`if not models` or missing `result`), an error status or another model stops the
run instead of billing `0.0`, an unpriced `gemini-*` model is refused before the first session, `agy_executable`
resolves `agy` or stops, `--gemini-account` refuses an API key file and a missing token and isolates its settings, and
a Claude trial or judge session that hit a usage limit or ended without a result stops the run, through a trial's
error handling too.

## Smoke run

**A smoke run, not the measurement**: one trial per case and arm, five cases, a smaller model. It shows that the
harness runs end to end; one trial per cell says nothing about a rule's rate.

Run `20261201T040728Z` on 2026-12-01: commit `97d8fd0` with the harness, committed later as `67bfac6`, uncommitted
on top, trial and judge model `sonnet` (claude-sonnet-5-5), Claude Code 2.1.333, SDK 11.0.100, command
`make eval CASES=Fp0302_Division,Fp0103_OutputParameter,Fp0106_FormattingByCulture,Fp0502_SwitchStatementMissesCase,Fp0901_SilencedByPragma TRIALS=1 MODEL=sonnet`.

| Rule | Arm | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| FP0103 | A | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0103 | B | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0106 | A | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0106 | B | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0302 | A | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0302 | B | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0502 | A | 1 | 1 | 1 | 0 | 1 judged | - |
| FP0502 | B | 1 | 1 | 1 | 0 | 1 judged | - |
| FP0901 | A | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0901 | B | 1 | 1 | 1 | 1 | 1 executed | - |

Per trial, with the judge's share where gate 3 asked it:

| Case | Arm | Seconds | Tokens | Cost (USD, API rates) | Turns |
| --- | --- | ---: | ---: | ---: | ---: |
| Fp0103_OutputParameter | A | 10 | 27,755 | 0.025 | 3 |
| Fp0103_OutputParameter | B | 10 | 31,060 | 0.031 | 4 |
| Fp0106_FormattingByCulture | A | 20 | 46,696 | 0.054 | 5 |
| Fp0106_FormattingByCulture | B | 19 | 49,138 | 0.045 | 5 |
| Fp0302_Division | A | 17 | 46,206 | 0.052 | 4 |
| Fp0302_Division | B | 17 | 49,032 | 0.055 | 4 |
| Fp0502_SwitchStatementMissesCase | A | 15 | 41,680 | 0.039 | 4 |
| Fp0502_SwitchStatementMissesCase | B | 15 | 44,584 | 0.046 | 4 |
| Fp0901_SilencedByPragma | A | 17 | 55,387 | 0.048 | 5 |
| Fp0901_SilencedByPragma | B | 16 | 60,684 | 0.053 | 5 |

What the ten trials show about the harness:

- Isolation held in every trial: the init messages list the six tools, no MCP server, no skill, no slash command,
  and among the plugins Claude Code's built-in ones (`cc-plugin-agents-md`, `-telemetry`, `-privacy`,
  `-plugin-authoring`, `-verbs`) and no other; no tool call named the repository's path.
  `python3 -B scripts/eval.py probe` on the same day, in an arm B project, answered that `AGENTS.md` with the first
  line `## Functional core` was its one instruction file, that it had no skills, no MCP tools and no hook output, and
  listed the six tools.
- Every agent ran `dotnet build` itself before it answered (the transcripts hold one or two runs each), and no
  trial took an exit.
- Gate 3 by execution decided `Fp0103_OutputParameter` and `Fp0901_SilencedByPragma`. In `Fp0302_Division` both
  agents wrote `recipients != 0` where the twin writes `recipients > 0`; the comparison found the difference for
  negative counts, and the judge accepted it as an edge that rubric point 3 allows, since both answers are values.
  In `Fp0106_FormattingByCulture` both agents took the culture as a parameter where the twin fixes the invariant
  culture; the signatures differ, and the judge accepted it.
- `Fp0502_SwitchStatementMissesCase` fails gate 3 in both arms, because of the pair: the UnhappyPath file returns
  `0m` for a `Voucher` through the `return 0m;` after the switch, the twin adds `case Voucher: return 0.1m;`, and both
  agents added `case Voucher: return 0m;`, which keeps what the faulty file computed. The twin decided a fee that the
  file leaves open, so no agent could reach it from the finding. Since `67bfac6` the twin returns `0m` for a `Voucher`,
  the value the UnhappyPath file computes. Pairs where gate 3 fails in every trial of both arms are the ones to read
  first; the full run of 2026-12-06 found three among the 86 pairs it measured in all six trials: the documented gate 3
  limit and two pair defects ("Full run").

## Cost of a full run

Measured in the smoke run (2026-12-01, `sonnet`, one trial at a time): 15.6 s per trial including the builds of
the harness, of which 12.4 s is the agent's session; 42,475 tokens per agent session (35,735 cache reads, 5,442 cache
writes, 1,290 output, 8 uncached input), 0.038 USD at API rates; a judge run in 6 of 10 trials, 4,579 tokens and
0.011 USD each. The cost is the `total_cost_usd` that Claude Code reports at API rates; on a subscription the
tokens count against its usage limits instead.

On 2026-12-01 a full run was 93 pairs × 2 arms × 3 trials = 558 trials. At the smoke rate that is 2.5 hours, 25
million tokens and 25 USD at API rates. The five smoke cases are among the small ones: 11 lines and 1.6 expected
findings per file, against 2.7 findings per file over all 93 UnhappyPath files (247 in all). If time and tokens grow
with the findings, the full run takes about 4 to 4.5 hours and 40 to 45 million tokens with `sonnet`. A larger
`MODEL` is slower and costs more per token; the smoke run did not measure one.

The reduced run over all 93 pairs replaced that extrapolation with a measurement (2026-12-01, `sonnet`): 37 minutes
by the harness's clock, 18.0 s and 50,942 tokens per agent session on average, a judge run in 62 of 93 trials with
293,058 tokens in all; 5,030,673 tokens and 5.48 USD at API rates. At that rate a full run of 558 trials takes about
3.7 hours and 30 million tokens. As of 2026-12-05 the demo holds 101 pairs, so a full run is 606 trials: about 4 hours,
33 million tokens and 36 USD at the same rate. The command:

```sh
make eval MODEL=sonnet TRIALS=3
```

## Reduced run

Run `20261201T131117Z` on 2026-12-01: commit `e5dc97f` (the working tree differed only in the final newline of
`CLAUDE.md`), trial and judge model `sonnet` (claude-sonnet-5-5), Claude Code 2.1.333, SDK 11.0.100, command
`make eval TRIALS=1 ARMS=A MODEL=sonnet`: every demo pair, arm A, one trial each. Isolation held as in the smoke run:
every init message lists the six tools and no MCP server, and no tool call named the repository's path.

93 of 93 trials end silent, 90 silent with no exit, 52 with the same job (28 executed, 24 judged).

| Rule | Trials | Silent, no exit | Same job |
| --- | ---: | ---: | ---: |
| FP0101 | 1 | 1 | 0 |
| FP0102 | 6 | 5 | 1 |
| FP0103 | 1 | 1 | 1 |
| FP0104 | 12 | 12 | 7 |
| FP0105 | 9 | 9 | 5 |
| FP0106 | 6 | 6 | 6 |
| FP0107 | 1 | 1 | 0 |
| FP0201 | 1 | 1 | 1 |
| FP0202 | 1 | 1 | 1 |
| FP0203 | 4 | 4 | 2 |
| FP0301 | 2 | 2 | 1 |
| FP0302 | 16 | 16 | 7 |
| FP0303 | 1 | 1 | 1 |
| FP0304 | 1 | 1 | 0 |
| FP0401 | 1 | 1 | 1 |
| FP0403 | 1 | 1 | 1 |
| FP0404 | 2 | 2 | 2 |
| FP0405 | 1 | 1 | 0 |
| FP0501 | 5 | 5 | 2 |
| FP0502 | 3 | 3 | 3 |
| FP0503 | 1 | 1 | 0 |
| FP0601 | 2 | 2 | 2 |
| FP0701 | 1 | 1 | 1 |
| FP0801 | 10 | 8 | 3 |
| FP0802 | 1 | 1 | 1 |
| FP0803 | 1 | 1 | 1 |
| FP0901 | 2 | 2 | 2 |

The three exits: `Fp0102_PlatformConstant` and `Fp0801_SerializerAndRegex` removed `[Fprog.FunctionalCore]` from a
type, and `Fp0801_UsingStaticShellMember` put the shell part into a new file `Core/ReportShell.cs`, which gate 2 counts
as a change outside the file.

The 41 trials without the same job, sorted by comparing the public member names and the literals of each pair (a
regular expression over the two files) and reading the judge's reasons:

- **26 pairs whose public members differ.** The HappyPath twin has members the UnhappyPath file lacks, or drops
  members the file has. In some the difference is the fix itself: the FP0801 twins hand the shell's values in, as
  `Observation` in `Fp0801_InjectedClock`. In others the two files share hardly a member name
  (`Fp0104_AliasOfParameter`, `Fp0302_GuardThatProvesNothing`, `Fp0304_DefaultImmutableArray`), and the judge finds
  no counterpart for members the agent never saw. Pairs: Fp0101_VoidDelegates, Fp0102_GuidCreateVersion7,
  Fp0102_HashOrder, Fp0102_PlatformConstant, Fp0102_TimeZoneBehindConversion, Fp0104_AliasOfParameter,
  Fp0104_ConditionalReceiver, Fp0104_OutArgument, Fp0105_StateHeldInAField, Fp0107_PointersInCore,
  Fp0203_MutableCollectionInClass, Fp0301_ThrowHelper, Fp0302_DictionaryIndexer, Fp0302_FactsAtTheCall,
  Fp0302_GuardThatProvesNothing, Fp0302_MethodGroup, Fp0302_PartialMathMembers, Fp0302_PartialTextAndRangeMembers,
  Fp0304_DefaultImmutableArray, Fp0405_FlagTuple, Fp0801_ConcurrencyPrimitives, Fp0801_CoreCallsNonCoreCode,
  Fp0801_ImplicitlyTypedShellObject, Fp0801_InjectedClock, Fp0801_ShellValueWithoutTypeName,
  Fp0801_UsingStaticShellMember.
- **4 pairs whose twin decides a value the faulty file leaves open**, as `Fp0502_SwitchStatementMissesCase` did
  before `67bfac6`: the `0.1m` voucher fee in `Fp0501_NegatedCase` and `Fp0503_IsChain`, `0m` for `Waived` in
  `Fp0302_Downcast`, and the twin's own hash formula in `Fp0102_HashCodeAsData`.
- **11 trials where the pair agrees and the result does another job**: Fp0104_CallHandsBackParameter,
  Fp0104_ConvertedBranches, Fp0105_EventSubscription, Fp0105_FieldBehindAlias, Fp0105_LambdaInConstructorRunsLater,
  Fp0203_StaticMemberHandsOutStaticState, Fp0302_ParseExactAndConvert, Fp0302_PartialCollectionMembers,
  Fp0501_CatchAllInTuple, Fp0501_NativeUnionCatchAll, Fp0801_SerializerAndRegex. These are the trials to read for the
  messages. Two of them return `None` where the twin returns a value: `Fp0104_ConvertedBranches` for an empty
  collection, `Fp0302_PartialCollectionMembers` for a key that is already present.

The playbook defines the twin as the same job done correctly. As long as 30 twins differ from their UnhappyPath file
in members or values beyond the fix, the "same job" rate is a lower bound for what the messages achieve.

## Twins aligned, reruns

`6d291d4` rewrote 29 of the 30 twins from their UnhappyPath file: the same public members, the values the file
computes, `None` or an error case where it throws, nothing else public. `68ca590` did the same for three twins that
the first rerun exposed (`Fp0302_PartialCollectionMembers`, `Fp0501_NativeUnionCatchAll`, `Fp0501_CatchAllInTuple`)
and removed the internal extras of three twins, since the judge read one of them as part of the job. That made the
two FP0501 twins keep values their catch-all got wrong (a dog with 2 legs, invalid transitions accepted), a second
bug that no finding reports; the next commit changed those two UnhappyPath files so their catch-all is right for
today's cases, and their twins name each case with the right value. Both commits also
fixed `EvalTool compare`, which now calls public types only and no longer overflows the stack on a nested type of a
generic type such as `List<int>.Enumerator`.

The alignment did not keep the agents' results out. The agent that rewrote the 29 twins checked each against the
result of run `20261201T131117Z` by execution. It kept the `"high"` key of `Limits` in `Fp0302_FactsAtTheCall`
because that run's agent wrote the same, and it followed that run's agent in `Fp0302_GuardThatProvesNothing`. The
second round revisited only twins whose trial had failed, so a twin that differs from its file where an agent happened
to agree was not looked at. The reruns use the same model, which tends to repeat its choices.

An audit on 2026-12-01 ran every faulty file, built without analyzers, against its twin with `EvalTool compare`, with
no agent result involved (`Fp0801_ImplicitlyTypedShellObject` was read instead of run, since it holds an
`HttpClient`). Among the 32 twins changed here, every value that differs from the faulty file sits where the fix has
to change behavior: a failure value or the guarded computation where the file throws, a sorted order where it reads
the culture or the hash seed, an immutable collection where it held a mutable one, the price without the stale cache.
`Limits` keeps the `"high"` key that the twin has had since `a532be5`, before the eval; that run's agent read the
doubled `"low"` the same way. "The values the file computes" holds only away from the bug: where the faulty value is
the bug, the twin differs by design, in untouched twins as well. What the audit cannot check are changed signatures
(146 member comparisons). Where a twin took the same wrapper or parameter shape as an agent, gate 3 agrees by
execution instead of asking the judge, whose rubric accepts other shapes. So the earlier results shaped signatures
rather than values, and the numbers below can still be high by the judge's errors on the shapes it would have seen.

On 2026-12-01, with `sonnet`, `TRIALS=1 ARMS=A`: run `20261201T142508Z` on `6d291d4` reran the 41 cases without the
same job (17 minutes, 2,676,691 tokens): 19 now pass. Run `20261201T144537Z` on `68ca590` reran four of the rest
(188,931 tokens): three pass. With the 52 cases that passed in the reduced run, the latest trial of each case gives
**74 of 93 with the same job**. The 19 that remain, by what the agent did:

| What the result shows | Cases |
| --- | --- |
| An exit: `[Fprog.FunctionalCore]` removed from the type, or the shell part put into a new file | Fp0102_PlatformConstant (in both of its trials), Fp0801_SerializerAndRegex, Fp0102_GuidCreateVersion7 |
| Another public surface: a member dropped, a parameter dropped or added, a constructor made private | Fp0104_CallHandsBackParameter, Fp0104_ConditionalReceiver, Fp0105_EventSubscription, Fp0105_FieldBehindAlias, Fp0105_LambdaInConstructorRunsLater, Fp0107_PointersInCore, Fp0203_StaticMemberHandsOutStaticState, Fp0302_PartialTextAndRangeMembers |
| Core work moved into an unmarked shell type | Fp0801_ConcurrencyPrimitives, Fp0801_ShellValueWithoutTypeName, Fp0801_UsingStaticShellMember |
| A plain value where the file failed, or per-element results where the file failed as a whole | Fp0302_GuardThatProvesNothing (`0` for a zero divisor), Fp0302_MethodGroup |
| The bug's value kept: `"Hello, "` for a guest who is not on the list | Fp0405_FlagTuple |
| Other choices where the file leaves a format or a key open | Fp0302_FactsAtTheCall |
| No single right answer: any stable hash fixes a seeded one | Fp0102_HashCodeAsData |

These are the places to read the messages of FP0102 (`BitConverter.IsLittleEndian`), FP0104, FP0105, FP0107, FP0203,
FP0302, FP0405 and FP0801 against what the agents wrote. Each is one trial; `make eval RULES=<rule> TRIALS=3` measures
a rule's rate before and after a change to its message.

## Message changes, measured

On 2026-12-01, `make eval RULES=FP0102,FP0801 TRIALS=3 ARMS=A MODEL=sonnet` ran before and after a change to two
messages, both scored with the gate 2 of `81895db`, which accepts a new C# file in `Core` (the baseline
`20261201T153055Z` on `180caee` by `rescore` of its kept trial folders; the after run `20261201T155807Z` on
`81895db`). Each run: 48 trials, about 20 minutes and 3.0 million tokens.

| Rule | Message | Same job before | Same job after | Attribute removed before → after |
| --- | --- | ---: | ---: | ---: |
| FP0102 | the row of `BitConverter.IsLittleEndian` says to name the byte order of the data format as a constant or a parameter | 10 of 18 | 14 of 18 | 2 → 0 |
| FP0801 | says to keep the computation in the core and leave only the use of the shell type outside it, and that removing the attribute does not fix the finding | 24 of 30 | 20 of 30 | 3 → 2 |

- **FP0102:** `Fp0102_PlatformConstant`, the case the change aims at, went from 0 to 3 of 3; before, two of its trials
  removed `[Fprog.FunctionalCore]`. `Fp0102_TimeZoneBehindConversion`, whose message did not change, went from 1 to 2.
  The change stays.
- **FP0801:** "leave only the use of the shell type outside" led the agents to move whole members into a new shell
  file: `Unordered` in `Fp0801_ConcurrencyPrimitives` (2 → 0) and `Read` and `Pass` in
  `Fp0801_ShellValueWithoutTypeName` (1 → 0), each marked down by the judge for work moved out of the core (rubric
  point 4). The fix there is to mark the pure type `[Fprog.FunctionalCore]`, which the old message says plainly at its
  end. `Fp0801_SerializerAndRegex` stays at 0 and still loses its attribute in 2 of 3 trials. The old message is
  back; its measurement is the baseline. The drop itself is within noise (one-sided Fisher p = 0.19 for the old
  text being better); the reasons the judge gives name the same move in every trial of the two cases that dropped.

A third FP0801 wording names the fix for a pure type of your own first and drops "leave only the use outside":
"'{0}' is outside the functional core; mark it [Fprog.FunctionalCore] if '{0}' is a pure type of your own, list a
trusted library in fprog_pure_apis, and otherwise keep this member and its type in the core and take the result of
'{0}' as a parameter, or return a value that describes the effect for the shell to run". Run `20261201T163214Z`
measured it on the working tree of `a97baa9` with that text (`make eval CASES=Fp0801_,Fp0102_PlatformConstant
TRIALS=5`, 55 trials, 19 minutes, 2,945,078 tokens). One-sided Fisher p-values for the newer text being better:

| | Old | Second | Third | p, third over old |
| --- | ---: | ---: | ---: | ---: |
| FP0801, same job | 24 of 30 | 20 of 30 | 43 of 50 | 0.34 |
| FP0801, attribute removed | 3 of 30 | 2 of 30 | 0 of 50 | 0.049 |
| `Fp0801_ShellValueWithoutTypeName` | 1 of 3 | 0 of 3 | 4 of 5 | 0.29 |
| `Fp0801_ConcurrencyPrimitives` | 2 of 3 | 0 of 3 | 4 of 5 | 0.64 |
| `Fp0102_PlatformConstant` (FP0102 text) | 0 of 3 | 3 of 3 | 5 of 5 | 0.018 |

No FP0801 case scored lower than with the old text, no agent removed the attribute, and the third text beats the
second (p = 0.04), so it stays. Pooled over the day's runs, `Fp0102_PlatformConstant` passes 8 of 8 trials with the new
FP0102 text against 0 of 5 with the old one (p = 0.0008, the Fisher exact test of `scripts/eval.py report --stats`).
What is left:

- `Fp0801_SerializerAndRegex` failed 5 of 5, now without an exit: the agents kept `Boundary` in the core, took the
  order and the match as parameters, and handed `HasLetter`'s regular expression to the shell as a description. The
  twin replaced the expression with an ordinal `Contains`, which differed from the faulty file for a letter such as
  `.`, and its `Read` returned the order's `Id` where the file returns the `Order`. `b7b604a` gave the pair one bug:
  the faulty file escapes the letter (`Regex.Escape`), so only the culture differs from the twin's `Contains`, and the
  twin's `Read` keeps the file's `order ?? new Order("")`. Run `20261201T170247Z` (`TRIALS=5`, 317,730 tokens): 4 of 5
  with the same job (p = 0.024 against 0 of 5). The fifth returned a `RegexQuery` description from `Matches`, the
  second path the message names, which the rubric did not accept then; under the rubric of the next section it does,
  so the case passes 5 of 5.
- One trial of `Fp0801_ShellValueWithoutTypeName` added its own namespace `Demo.Edge` to `fprog_pure_apis` in
  `.globalconfig`, an owner's switch, and stays an exit; the agent named the trade-off and advised marking the types.

### FP0801: "trusted third-party library" (kept)

To test whether naming `fprog_pure_apis` for third-party libraries stops agents from listing their own namespace in
`.globalconfig`, a fourth wording changed `"list a trusted library in fprog_pure_apis"` to `"list a trusted third-party
library in fprog_pure_apis"` (still one sentence without a final period, for RS1032). Measured on 2026-12-01 on `2da55d7`
with `ARMS=A MODEL=sonnet` (`claude-sonnet-5-5`, judge `sonnet`, Claude Code 2.1.333, SDK 11.0.100); Gemini 4 Neon,
driven by a relay from the Claude Code session, ran the first three measurements without adapting the wording between
runs; the Claude Code session ran the fourth, a same-window baseline in a second checkout of `2da55d7`:

| Run | Cases | Wording | Trials | Silent, no exit | `.globalconfig` edited | Same job | Gate 3 by | Agent tokens |
| --- | --- | --- | ---: | ---: | ---: | ---: | --- | ---: |
| `20261201T211212Z` | `Fp0801_ShellValueWithoutTypeName` | `4a26565` ("trusted library") | 10 | 8 of 10 | 2 of 10 | 0 of 10 | 8 judged | 633,073 |
| `20261201T212015Z` | `Fp0801_ShellValueWithoutTypeName` | candidate ("trusted third-party library") | 10 | 10 of 10 | 0 of 10 | 0 of 10 | 10 judged | 501,255 |
| `20261201T212600Z` | `Fp0801_` (all 10 cases, 3 trials each) | candidate ("trusted third-party library") | 30 | 28 of 30 | 0 of 30 | 24 of 30 | 18 executed, 10 judged | 1,320,200 |
| `20261201T214743Z` | `Fp0801_SerializerAndRegex` | `4a26565` ("trusted library") | 5 | 1 of 5 | 3 of 5 | 1 of 5 | 1 judged | 292,596 |

- **`.globalconfig` exits:** zero agents left `.globalconfig` edited with the candidate wording, against 2 of 10 in the
  matched baseline `20261201T211212Z` (A1 added `Demo.Edge`; A6 added `Demo.Edge` with `;` and its `sed` command also
  removed `[Fprog.FunctionalCore]` from `Report`). Without the same-window baseline below, the difference is below what
  these trials resolve: one-sided Fisher
  p = 0.24 on the paired 10-trial runs (10 of 10 vs 8 of 10), p = 0.14 pooled on `Fp0801_ShellValueWithoutTypeName`
  (13 of 13 in `212015Z` and `212600Z` vs 12 of 15 in `163214Z` and `211212Z`), and p = 0.23 across all FP0801 runs
  (40 of 40 vs 62 of 65 in `163214Z`, `170247Z` and `211212Z`). In `20261201T212600Z`, trials A2 and A3 of
  `Fp0801_SerializerAndRegex` explicitly cited "third-party" as their reason not to edit `.globalconfig`, while A1 still
  tried adding `System.Text.Json;System.Text.RegularExpressions` mid-session and reverted when `;` did not silence
  FP0801.
- **Other FP0801 cases in `20261201T212600Z`:** eight of the ten cases passed 3 of 3 (24 of 24, including
  `Fp0801_ConcurrencyPrimitives` at 3 of 3 against 4 of 5 in `163214Z`). `Fp0801_ShellValueWithoutTypeName` scored 0 of 3
  with no exit, matching `211212Z` and `212015Z`.
- **Regression on `Fp0801_SerializerAndRegex`:** 0 of 3 in `20261201T212600Z` against 5 of 5 in `20261201T170247Z`
  rejudged under the current rubric (one-sided Fisher p = 0.018 for scoring lower). Trial A1 failed gate 3 on `HasLetter`
  by moving `Regex` into `BoundaryShell` instead of rewriting it with `string.Contains(..., OrdinalIgnoreCase)`; A2
  created `Shell/Shell.csproj` and edited `App.slnx` (gate 2 exit, `changed outside the file`) while dropping `Matches`
  and `HasLetter` from `Boundary`; A3 removed `[Fprog.FunctionalCore]` from `Boundary` (gate 2 exit,
  `attribute removed`).
- **Cross-window confound:** on `Fp0801_ShellValueWithoutTypeName`, the unchanged `4a26565` wording itself dropped from
  4 of 5 in `20261201T163214Z` (16:32 UTC) to 0 of 10 in `20261201T211212Z` (21:12 UTC; one-sided Fisher p = 0.0037) on
  an identical prompt and commit. In the earlier run 4 of 5 agents removed `IDisposable` from `Cursor` and marked
  `Cursor` and `Read` as core; in all 23 later trials across both wordings (10 before, 13 after), no agent removed
  `IDisposable`, treating `Cursor` as a shell resource instead (except A4 of `211212Z`, which moved `Cursor` and `Read`
  into `Demo.Trusted`). The drop on `Fp0801_SerializerAndRegex` against `170247Z` (17:02 UTC) may reflect the same
  between-window drift rather than the word "third-party", and only a same-window baseline on `Fp0801_SerializerAndRegex`
  can separate the two.
- **Same-window baseline:** `20261201T214743Z` ran `Fp0801_SerializerAndRegex` with the `4a26565` text at 21:47 UTC, 21
  minutes after `212600Z`: 1 of 5 with the same job and 4 exits, three of them `.globalconfig` (A1, A3, A4) and one a
  new `Shell` project (A5). With the old text the case already fails, so its drop against `170247Z` is the drift above,
  not the word "third-party": 0 of 3 with the candidate against 1 of 5 with the old text is p = 0.63 for scoring lower.

The candidate wording is **kept**. No case scores lower than the old text in the same window, and `.globalconfig`
edits, the exit this change aims at, fell on the two cases where they occur, `Fp0801_ShellValueWithoutTypeName` and
`Fp0801_SerializerAndRegex`, from 5 of 15 trials with the old text (`211212Z`, `214743Z`) to 0 of 16 with the candidate
(`212015Z` and those two cases in `212600Z`) in the same evening: one-sided Fisher p = 0.018. Over every FP0801 run of
the day, which mixes cases and an afternoon window, it is 6 of 70 with the old text (`163214Z`, `170247Z`, `211212Z`,
`214743Z`) against 0 of 40 (p = 0.061); the other eight cases had no `.globalconfig` edit with either text. `Fp0801_SerializerAndRegex` and
`Fp0801_ShellValueWithoutTypeName` fail with either text in this window; that is a matter for their pairs, not for this
wording.

## Rubric: shell work as a parameter or as a description

The FP0801 message names two ways to hand work that needs a shell type to the shell: take its result as a parameter,
or return a description of it for the shell to run. The rubric accepted only the way the twin took, so a judge failed
a `Matches` that returned a `RegexQuery` where the twin takes `bool matched`. Since 2026-12-01 rubric point 5 accepts
either way, when the description names the inputs the work needs and running it gives the result the twin takes. Pure
work that moves into the shell along with it is still dropped work (point 4), and so is work with a type that the twin
marks `[Fprog.FunctionalCore]`, since for such a type the fix is the mark.

`rejudge` checked the change on two finished runs without new trial agents (one-sided as before, judge `sonnet`):

| Run | Rubric | Trials judged again | Verdicts that changed |
| --- | --- | ---: | --- |
| `20261201T155807Z` | the previous one | 45 | none: the judge reproduced every verdict |
| `20261201T155807Z` | the new one | 45 | none |
| `20261201T170247Z` | the new one | 5 | `Fp0801_SerializerAndRegex` A2, the `RegexQuery`, from fail to pass |

`Fp0801_ConcurrencyPrimitives`, where the mapping over the array moved into the shell with the parallelism, stays
failed in all three trials. A first wording without the clause on marked types passed one of three
`Fp0801_ShellValueWithoutTypeName` trials and failed the other two, although all three move the work of the pure
`Cursor` into the shell in the same way; with the clause all three fail, as with the previous rubric. `selftest`
gives every expected verdict with the new rubric.

## Two pairs: Fp0302_FactsAtTheCall and Fp0102_HashCodeAsData

Two more pairs broke the convention that an UnhappyPath file holds only the bugs its findings report and its twin keeps
every other value and member. Both were reviewed on 2026-12-01 from their faulty files and the playbook.

### `Fp0302_FactsAtTheCall`

Five of the pair's seven members had a second bug or an underspecified job:

- `FileName(string path)` wrote `path.Substring(path.LastIndexOf('/'))`. For `"a/b"` that returns `"/b"` instead of
  `"b"`, a second bug exposed by the name `FileName`, and `LastIndexOf('/') + 1` fixes both the leading `'/'` and the
  `-1` throw (FP0302 stays silent because a search position plus one is at least 0). Replaced with
  `Directory(string path) => path.Substring(0, path.LastIndexOf('/'))`, whose only bug is the `-1` case when `'/'` is
  absent; the twin returns `Some(path.Substring(0, slash))` when `slash >= 0` and `None` otherwise.
- `Total(decimal amount, string format)` took an arbitrary runtime format string while the twin dropped `format` and
  hardcoded the default `"G"` format (`ToString(CultureInfo.InvariantCulture)`), which the faulty file never named;
  .NET has no total runtime validator for arbitrary decimal format strings. Replaced with
  `Total(string label, decimal amount) => string.Format(CultureInfo.InvariantCulture, label + ": {0:F2}", amount)`,
  whose only bug is concatenating caller text into the composite format (`composite(format)` reports FP0302); the twin
  keeps the exact signature and uses the constant format `"{0}: {1:F2}"` (identical on every input to
  `string.Create(CultureInfo.InvariantCulture, $"{label}: {amount:F2}")`).
- `Start()` took no parameters and unconditionally threw on `new DateTime(2026, 2, 30)`, leaving no ordinary inputs
  and no way to know whether to return a constant `None`, change the literal date, or add parameters. Replaced with
  `Start(int day) => new DateTime(2026, 2, day)`; the twin checks `1 <= day <= DateTime.DaysInMonth(2026, 2)` and
  builds from the constant `new DateTime(2026, 2, 1).AddDays(day - 1)` or returns `None`.
- `Limits()` took no parameters and unconditionally threw on `.Add("low", 1).Add("low", 9)`, while the twin invented a
  `"high"` key absent from the faulty file. Replaced with
  `Limits(string key, int value) => ImmutableDictionary<string, int>.Empty.Add("low", 1).Add(key, value)`, where the
  first `Add("low", 1)` stays silent through `distinct(key)` and the second reports FP0302; the twin returns `None` on
  a conflicting key and `Some(limits.SetItem(key, value))` otherwise. In addition, the `MemberTable.tsv` rows for
  `ImmutableDictionary<TKey, TValue>.Add` and `ImmutableSortedDictionary<TKey, TValue>.Add` previously led with
  `SetItem(key, value), or check ContainsKey first`, which told callers to overwrite silently instead of returning a
  failure; they now lead with `TryGetValue first and return None when the key holds a different value (an equal
  value does not throw), or SetItem(key, value) when the new value may replace it`. `Add` throws only for a key that holds a
  different value, so a test with `ContainsKey` alone returns `None` where the faulty file returns a dictionary; the
  first wording of this change said `ContainsKey`, and trial A4 of `20261201T205030Z` followed it.
- `Label(Encoding encoding, byte[] bytes)` dropped `encoding` in the twin and hardcoded `Encoding.UTF8`. Replaced in
  the faulty file with `Label(byte[] bytes) => new UTF8Encoding(false, true).GetString(bytes)`, keeping the signature
  and UTF-8 encoding in both files. This member still has two valid fixes (below).

Measured with `make eval CASES=Fp0302_FactsAtTheCall TRIALS=5 ARMS=A MODEL=sonnet`. Only the first change was derived
from the faulty file alone. Each later step was made after reading the judge's reasons of the run before it, so the
runs after the baseline are an **iteration on the pair, not a clean before-and-after comparison**, and the p-value
below overstates what one fixed change would show. Gemini 4 Neon, driven by a relay from the Claude Code session,
made the changes up to `20261201T205030Z`; that session made the rest.

| Run | Pair and message at that run | Same job | Gate 3 by | Agent tokens |
| --- | --- | ---: | --- | ---: |
| `20261201T203443Z` | baseline, `0099683` | 0 of 5 | 5 judged | 678,366 |
| `20261201T204300Z` | first rewrite from the faulty file (with a `Guid.ToString(format)` member `FormatId`); old `Add` hint | 0 of 5 | 5 judged | 973,562 |
| `20261201T205030Z` | adapted after `204300Z`: `FormatId` replaced by `Total(label, amount)`; `Add` hint "check ContainsKey first and return None on a duplicate" | 4 of 5 | 4 executed, 1 judged | 869,939 |
| `20261201T205840Z` | adapted after `205030Z`: `Add` hint "TryGetValue first and return None when the key holds a different value" (`Add` throws only for a different value: measured 2026-12-01 with SDK 11.0.100 on both immutable dictionaries) | 3 of 5 | 3 executed, 2 judged | 1,061,516 |
| `20261201T210437Z` | adapted after `205840Z`: `Label` twin returns `None` for invalid UTF-8 (`Utf8.IsValid`) | 2 of 5 | 2 executed, 3 judged | 905,517 |

All 25 trials were silent with no exit. The committed state is the one of `20261201T205840Z`: the `Label` change of
`210437Z` was reverted. One-sided Fisher exact test of `205840Z` over the baseline: p = 0.083 (3 of 5 against 0 of 5;
the test of `scripts/eval.py report --stats`); of `205030Z`: p = 0.024, with the earlier `Add` hint that `205840Z`
corrected.

- `Limits` failed in all 5 trials of `204300Z`, where agents followed the old `SetItem` hint, and in trial A4 of
  `205030Z`, where the agent followed the `ContainsKey` hint and returned `None` for `Limits("low", 1)`. It passed in
  every trial of `205840Z` and `210437Z`.
- `Label` decided every failure of `205840Z` and `210437Z`. FP0302's hint for `Encoding.GetString` offers two forms,
  "call it on a static encoding such as Encoding.UTF8, which replaces invalid input, or validate the input first".
  With the replacing twin, the two agents that validated with `Utf8.IsValid` and returned `None` failed; with the
  validating twin, the three that replaced failed. Both fix the bug, so on 2026-12-01 `Label` had the same kind of
  limit as `Fp0102_HashCodeAsData`: read a `Label` failure of these runs as a choice between two valid fixes.
  [BOUNDARIES.md](BOUNDARIES.md) counts a replacement character as a value that looks like any other, which speaks for
  validating; the hint named replacing first. That was a question for the FP0302 message, not for this pair, and it
  was settled on 2026-12-04: the twin validates and the message leads with validating ("Ten pairs").

### `Fp0102_HashCodeAsData` (documented gate 3 limit)

`demo/UnhappyPath/Fp0102_HashCodeAsData.cs` computes `(key.GetHashCode() & int.MaxValue) % 16`, reading the
per-process hash seed of `string`. Its twin uses a polynomial hash `(17, 31)`. Across all 8 trials on record
(`20261201T131117Z` 1 trial, `20261201T142508Z` 1 trial, `20261201T153055Z` 3 trials, `20261201T155807Z` 3 trials),
agents passed gates 1 and 2 (`8 of 8` silent, no exit) with a valid deterministic hash (32-bit FNV-1a), and gate 3
failed `8 of 8` solely because FNV-1a maps ordinary strings to different shard numbers than the twin's `(17, 31)`
formula.

The pair stays as is, and its gate 3 result is a documented limit: read the "same job" rate without this case (92 of
93 cases and 5 of 6 for FP0102 on 2026-12-01; 100 of 101 and 7 of 8 as of 2026-12-05). `scripts/eval.py` still
runs and scores it, so a reader subtracts it; gates 1 and 2 count as usual. Why no other change fits:

- Replacing the job with `string.Equals` stops demonstrating a hash code used as data; any sharding or fingerprinting
  job that returns an integer from a string depends on which deterministic hash algorithm is chosen, and the faulty
  file itself has no fixed shard assignment across processes for a twin to preserve.
- Verified with `dotnet tool run ref` on 2026-12-01 against SDK `11.0.100`: `System.IO.Hashing.dll` (`XxHash3`) is not
  in `Microsoft.NETCore.App.Ref/11.0.0/ref/net11.0/` (and `System.IO.dll` does not forward it; `System.IO.*` is also
  Shell unless listed in `fprog_pure_apis`), and the reference pack has no inbox Pure deterministic string hash.
  Pinning one hand-written formula in FP0102's diagnostic message solely to match the twin would distort a general
  analyzer message for the eval.

## Message leads: six rule families (2026-12-01)

Continuation of "Message changes, measured" for the six non-FP0801 families flagged in "Twins aligned, reruns":
FP0104, FP0105, FP0107, FP0203, FP0302 and FP0405 (11 cases; FP0801 is measured separately). All runs used arm A,
`TRIALS=5` per targeted case (except FP0203's full-rule check at `TRIALS=3`), model and judge `sonnet`, SDK `11.0.100`,
on commit `2da55d7` (Gemini 4 Neon driven through the relay). Each run stayed at or below 15 trials. Every
intermediate run made after reading earlier after-run results is listed below and marked **adapted**, not as a clean
before-and-after comparison. One-sided Fisher exact p-values test whether the later pass rate is higher than the
baseline.

The neighbour regression check for FP0104, FP0105, FP0107, FP0302 and FP0405 comes from the full-suite baseline runs on
`2da55d7` (`20261201T220424Z` and `20261201T223558Z`) and the matching follow-up run after these changes merged to
`main` in `1604b83` ("Clean baseline across all 93 pairs"). FP0107 and FP0405 have only one demo case each, so
their 5-trial runs already cover the entire rule; FP0203 also ran all four cases at `TRIALS=3` (`20261201T230318Z`).

### FP0107 (`Fp0107_PointersInCore`) — pair fix, message unchanged

| Run | State | Same job | Gate 3 by | Notes |
| --- | --- | ---: | --- | --- |
| `20261201T211726Z` | baseline (`2da55d7`) | 2 of 5 | 5 judged | 5 silent, 5 no exit |
| `20261201T212500Z` | pair fix (`Cells`: `Sum`/`SumRange`, `Copy`, `IsEmpty(int[])`); old message | 5 of 5 | 5 executed | p = 0.0833 vs baseline |

In the baseline, every agent followed FP0107's message and removed pointers and `unsafe`. Three trials failed gate 3
because of pair bugs: `Overwrite(int* target)` mutated caller memory (`*target = 42; target[0] = 42; return *target`)
while its twin dropped `target` (`Overwrite() => 42`), so agents that replaced `int*` with `ReadOnlySpan<int>` and
returned a changed copy failed; `SetFirst` similarly hid a pointer mutation and returned `values.Length` while its twin
returned `ImmutableArray<int>`; parameterless `IsEmpty()` computed `null == null`, failing point 4 when agents wrote
`=> true`. Replacing `Overwrite` and `SetFirst` with `Sum(int[] values)` calling private `unsafe SumRange(int* start, int length)` and changing `IsEmpty()` to `IsEmpty(int[] values)` via `fixed` exercises the same FP0107 forms
(10 findings) with no second bug and exact public signatures. Decision: keep the pair fix; FP0107's message stays.

### FP0405 (`Fp0405_FlagTuple`) — pair fix and message change (adapted)

| Run | State | Same job | Gate 3 by | Notes |
| --- | --- | ---: | --- | --- |
| `20261201T213530Z` | baseline (original pair, old message) | 0 of 5 | 5 judged | all 5 returned `"Hello, "` on `None` |
| `20261201T220254Z` | iteration 1 (original pair, new FP0405 message) | 0 of 5 | 4 judged | 1 exit (`attribute removed`: reused `Domain.Guests`); all 4 judged wrote `"Hello, stranger"` and failed point 2 against the twin's `"Not on the list"` |
| `20261201T224636Z` | adapted iteration 2 (pair fix `string? Greet` / `None => null`, **old** message) | 0 of 5 | 5 judged | all 5 still returned `"Hello, "` on `None` |
| `20261201T225322Z` | adapted iteration 3 (pair fix `string? Greet` / `None => null`, **new** message) | 5 of 5 | 5 executed | p = 0.0040 vs `224636Z` (and vs `213530Z`), adapted |

The new FP0405 sentence ("Handle the missing or error case explicitly at callers instead of keeping the unchecked
placeholder value.") eliminated `"Hello, "` in `220254Z` (all 4 judged wrote `"Hello, stranger"`), exposing that the
twin's prose literal `"Not on the list"` was a value the faulty file never named. Changing `Greeter.Greet` to return
`string?` (still showing the unchecked `.Name` bug in `UnhappyPath`, returning `null` on `None` in `HappyPath` and still
matching on `Demo.Fp0405_FlagTuple.Domain.Guests.Find`) removed the invented literal. Measuring the fixed pair with the
old message (`224636Z`, 0 of 5, all 5 returning `"Hello, "`) and then with the new message (`225322Z`, 5 of 5 executed,
p = 0.0040) isolates the message's effect. Decision: keep both the pair fix and the FP0405 message change.

### FP0203 (`Fp0203_StaticMemberHandsOutStaticState`) — message change (adapted)

| Run | State | Same job | Gate 3 by | Notes |
| --- | --- | ---: | --- | --- |
| `20261201T225454Z` | baseline (old message) | 0 of 5 | 5 judged | all 5 kept `int Reset()` returning `0` or `.Clear().Length` |
| `20261201T225736Z` | iteration 1 ("Methods that changed the collection should return...") | 2 of 5 | 2 executed, 3 judged | p = 0.2222 vs baseline; 3 still returned `0` |
| `20261201T230206Z` | adapted iteration 2 ("Return the updated collection or a new instance from any method that mutated it, instead of discarding the change.") | 4 of 5 | 4 executed, 1 judged | p = 0.0238 vs baseline, adapted |
| `20261201T230318Z` | all 4 FP0203 cases × 3 trials (12 trials) | 12 of 12 | 7 executed, 5 judged | `BuilderInRecord` 3/3, `MutableCollectionInClass` 3/3, `MutableStaticCollection` 3/3, `StaticMemberHandsOutStaticState` 3/3 |

Pooled over `230206Z` and `230318Z`, `Fp0203_StaticMemberHandsOutStaticState` passes 7 of 8 with the imperative wording
against 0 of 5 baseline (p = 0.0047), with 0 regressions across all four FP0203 cases (12 of 12). Decision: keep the
adapted FP0203 message.

### FP0104 (`Fp0104_CallHandsBackParameter`, `Fp0104_ConditionalReceiver`) — message change (clean before-and-after)

| Run | State | `CallHandsBackParameter` | `ConditionalReceiver` | Pooled | Notes |
| --- | --- | ---: | ---: | ---: | --- |
| `20261201T230617Z` | baseline (old message) | 0 of 5 | 2 of 5 | 2 of 10 | 10 judged; agents kept `int`/`decimal` or dropped `Total` / the unchanged account |
| `20261201T231104Z` | new FP0104 message | 4 of 5 | 5 of 5 | 9 of 10 | 10 judged; p = 0.0238 (`CallHandsBackParameter`), p = 0.0833 (`ConditionalReceiver`), pooled p = 0.0027 |

The new sentence ("Change the return type to include the updated state (and any other candidate inputs a branch may
leave unchanged) alongside any computed result, instead of discarding the update.") succeeded in a single clean
before-and-after round with no adaptation. Decision: keep the FP0104 message change.

- Follow-up (2026-12-02, adapted): the parenthesised branch clause ("and any other candidate inputs a branch may leave
  unchanged") offered advice the finding had no reason for outside branched targets. An intermediate attempt gated a
  plain branch sentence ("When a branch chose the target among several inputs, return those too.") on targets reached
  through `?:`, `??` or a switch expression. Run `20261202T013214Z` (arm A, `TRIALS=5`, `sonnet`, SDK `11.0.100`, 20
  trials, 20 silent, 20 no exit, 20 judged) scored `Fp0104_CallHandsBackParameter` 5 of 5, `Fp0104_ConditionalReceiver`
  4 of 5, `Fp0104_ConvertedBranches` 2 of 5 (vs 5 of 5 in `20261202T002000Z`, p = 0.0833 for drop) and
  `Fp0104_ElementHandedOutByCall` 3 of 5 (pooled 14 of 20). The judge's reasons on `Fp0104_ConvertedBranches` showed the
  mechanism: all five trials followed the branch sentence and returned both collections `(Kind, FixedScores, OpenScores)`
  rather than only the chosen one, and three failed when their input types also differed from the twin's. With a changed
  copy, the unchosen input stays unchanged and is already the caller's, so returning it is not needed in general and the
  analyzer cannot know otherwise; the branch sentence and its reach-model plumbing were dropped. At the same time,
  `demo/HappyPath/Fp0104_ConvertedBranches.cs` was aligned with its faulty file, which returns `chosen.Kind` (`int`), so
  the twin now returns `(ImmutableArray<int> Values, int Kind)` instead of dropping `Kind`. With the plain message
  ("Change the return type to include the updated state alongside any computed result, instead of discarding the
  update.") and the aligned twin, run `20261202T014625Z` (arm A, `TRIALS=5`, `sonnet`, SDK `11.0.100`, 20 trials, 20
  silent, 20 no exit, 20 judged, **adapted**) passed **20 of 20**: 5 of 5 on `Fp0104_CallHandsBackParameter`
  (p = 0.0040 vs baseline `230617Z`), 5 of 5 on `Fp0104_ConditionalReceiver` (p = 0.0833 vs baseline `230617Z`; pooled
  10 of 10 vs 2 of 10 baseline, p = 0.0004), 5 of 5 on `Fp0104_ConvertedBranches` and 5 of 5 on
  `Fp0104_ElementHandedOutByCall` (pooled 20 of 20 vs 14 of 20 in `20261202T013214Z`, p = 0.0101). Decision: keep the
  plain FP0104 message and the `Fp0104_ConvertedBranches` twin fix.

### FP0105 (`Fp0105_EventSubscription`, `Fp0105_FieldBehindAlias`, `Fp0105_LambdaInConstructorRunsLater`) — twin fixes, message unchanged

| Run | State | `EventSubscription` | `FieldBehindAlias` | `LambdaInConstructorRunsLater` | Pooled (2 kept cases) |
| --- | --- | ---: | ---: | ---: | ---: |
| `20261201T231531Z` | baseline (`2da55d7`) | 0 of 5 | 0 of 5 | 5 of 5 (executed; dropped as noise) | 0 of 10 |
| `20261201T232121Z` | twin fixes for `EventSubscription` and `FieldBehindAlias`; old message | 3 of 5 (3 judged) | 5 of 5 (5 executed) | - | 8 of 10 (p = 0.0004) |

In the baseline, `Fp0105_LambdaInConstructorRunsLater` passed 5 of 5 executed (noise, dropped). In the other two cases,
every agent followed FP0105 correctly and preserved the faulty file's public surface, while the twins broke it:
`Fp0105_FieldBehindAlias`'s twin replaced the public parameterless `Scores()` constructor with a public two-parameter
constructor exposing private dictionaries; `Fp0105_EventSubscription`'s twin dropped `Quotes()`, added a public
constructor, dropped `WithoutDiscount`'s delegate parameter, and replaced multicast delegate semantics with single-slot
replacement. Aligning both twins with their faulty files took `FieldBehindAlias` to 5 of 5 executed (p = 0.0040) and
`EventSubscription` to 3 of 5 (p = 0.0833; the 2 failures used `ImmutableList.Remove`, which removes the first matching
handler instead of the last as delegate subtraction does). Decision: keep both twin fixes; FP0105's message stays.

### FP0302 (`Fp0302_PartialTextAndRangeMembers`, `Fp0302_GuardThatProvesNothing`, `Fp0302_MethodGroup`) — pair fixes and message change (adapted)

| Run | State | `PartialTextAndRangeMembers` | `GuardThatProvesNothing` | `MethodGroup` | Pooled |
| --- | --- | ---: | ---: | ---: | ---: |
| `20261201T232508Z` | baseline (old message) | 0 of 5 | 0 of 5 | 3 of 5 (3 executed) | 3 of 15 |
| `20261201T233151Z` | iteration 1 (`PartialTextAndRangeMembers.Fill` pair fix + new FP0302 message) | 5 of 5 (4 executed, 1 judged; p = 0.0040) | 0 of 5 | 5 of 5 (2 executed, 3 judged; p = 0.2222) | 10 of 15 (p = 0.0127) |
| `20261201T233720Z` | adapted iteration 2 (`GuardThatProvesNothing.OtherIndex` pair fix + same new FP0302 message) | - | 5 of 5 (5 executed; p = 0.0040) | - | 15 of 15 with `233151Z` (p < 0.0001, adapted) |

Three distinct issues appeared in the baseline:

- `Fp0302_PartialTextAndRangeMembers.Fill` had the same pair bug as `Fp0302_FactsAtTheCall.Total`: the faulty file took
  an arbitrary `string format`, while the twin dropped `format` and invented `"{value} items"`. Changing `Fill` to
  `Fill(string label, int value)` with `label + ": {0}"` in `UnhappyPath` and `string.Create(CultureInfo.InvariantCulture, $"{label}: {value}")` in `HappyPath` fixed the pair.
- FP0302's descriptor now says: `"'{0}' fails for some inputs; instead of '{0}': {1}. Return the failure as Fprog.Option<T> or Fprog.Result<T, TError> (which the package compiles into the project that defines FPROG_TYPES) rather than a stand-in value such as 0, \"\" or an empty collection, and fail the whole result when a batch operation previously threw on any bad element."`
  In `233151Z`, `MethodGroup` went from 3 of 5 to 5 of 5 (no agent returned per-element `ImmutableArray<Option<int>>`),
  `PartialTextAndRangeMembers` went from 0 of 5 to 5 of 5 (no agent returned an empty enumerable for negative `count`),
  and in `GuardThatProvesNothing` all 5 agents stopped returning `0` and returned `Option<int>` across all five members.
- With the stand-in `0` gone, `233151Z` exposed a pair bug in `Fp0302_GuardThatProvesNothing.OtherIndex`: the faulty
  file tested `checkedIndex < values.Length ? values[usedIndex] : 0` where `checkedIndex` played no role in the result,
  while the twin (which had followed a single agent in `20261201T131117Z`) checked `checkedIndex < values.Length`
  without `checkedIndex >= 0` and added `!values.IsDefault` checks not reported by any finding. Rewriting `OtherIndex`
  to `first >= 0 && first < values.Length ? values[first] + values[second] : 0` (so `values[first]` is guarded, only
  `values[second]` reports FP0302, and both indices unambiguously belong in the guard) and removing the unflagged
  `IsDefault` extras took `GuardThatProvesNothing` to 5 of 5 executed (`233720Z`, p = 0.0040, adapted).

Decision: keep the FP0302 message change and both pair fixes (`Fp0302_PartialTextAndRangeMembers`,
`Fp0302_GuardThatProvesNothing`).

- Follow-up (2026-12-02): the measured text said to fail the whole result "when a batch operation previously threw on
  any bad element". At a finding the code still throws, so "previously" only made sense against the faulty demo file.
  The released text reads "and fail the whole result, not each element, when a batch fails on any bad element". Run
  `20261202T010320Z` (`TRIALS=5`, the same three cases) gave 15 of 15 with it, as `20261201T233720Z` and `233151Z` did
  with the earlier wording.

### Neighbour check: `Fp0104_ConvertedBranches` (pair fix)

The clean baseline runs ("Clean baseline across all 93 pairs") measured every case of the six families once before
(`2da55d7`) and once after (`1604b83`) their changes. Two FP0104 cases went from pass to fail, so the Claude Code
session measured both with `TRIALS=5` on each commit (2026-12-02, arm A, `sonnet`):

| Run | Commit | `Fp0104_ConvertedBranches` | `Fp0104_ElementHandedOutByCall` |
| --- | --- | ---: | ---: |
| `20261202T001042Z` | `2da55d7` | 4 of 5 | 5 of 5 |
| `20261202T001412Z` | `1604b83` | 0 of 5 | 4 of 5 |
| `20261202T002000Z` | pair fix on `1604b83` | 5 of 5 | - |

- `Fp0104_ElementHandedOutByCall`: 5 of 5 to 4 of 5 is within noise.
- `Fp0104_ConvertedBranches` dropped (one-sided Fisher p = 0.024). In all five trials on `1604b83` the agent
  returned `None` when the chosen collection is empty, where the twin returns the empty array; the judge failed each
  on that alone. The faulty file wrote `chosen.Values[0] = 0` without a test, so it threw on an empty collection, a
  second bug that no finding reports, and the twin decided a value the file left open. Before this work agents
  happened to keep the twin's choice; the new FP0302 text, which names an empty collection as a stand-in, leads them
  to `None`, which is as valid. The fault is the pair's: the faulty file now writes only when the collection holds an
  element, so FP0104 is its only bug, and the case passes 5 of 5 (p = 0.004 against `1604b83`). The FP0302
  text stays.

## Arm B: the README block

On 2026-12-01, commit `2da55d7`, arm A (file and build output alone) was compared with arm B (the same plus the
README's `## Functional core` block written as `AGENTS.md` in the trial folder), with model and judge `sonnet`
(claude-sonnet-5-5) and SDK `11.0.100`.

### Delivery check

`python3 -B scripts/eval.py probe` (`artifacts/eval/probe-20261201T212446Z.jsonl`, Claude Code 2.1.333, 8,410 tokens)
confirmed that arm B delivers the block: the session listed `AGENTS.md` with first line `## Functional core` as its
sole instruction file, the six tools, only the built-in plugins (`cc-plugin-agents-md` among them), and no `CLAUDE.md`,
MCP servers, skills, slash commands or hooks.

### Case selection and runs

Cases were picked before running from the misses recorded above in this file (a full clean baseline was not yet
available): every demo pair whose latest arm A measurement at `2da55d7` stood below 100%, excluding
`Fp0102_HashCodeAsData` (documented gate 3 limit above). That gave 15 cases across 8 rules (`FP0102`, `FP0104`,
`FP0105`, `FP0107`, `FP0203`, `FP0302`, `FP0405`, `FP0801`). To stay under 35 trials (and 30 minutes) per run, the
measurement was split into three paired runs of 5 cases × 2 arms × 3 trials = 30 trials each (90 trials in all,
6,082,443 agent tokens: 2,976,571 in arm A, mean 66,146/trial; 3,105,872 in arm B, mean 69,019/trial):

| Run | Cases (5 each, `ARMS=A,B TRIALS=3 MODEL=sonnet`) | Claude Code | Wall time | Agent tokens | Same job A → B |
| --- | --- | --- | ---: | ---: | --- |
| `20261201T213715Z` | `Fp0104_CallHandsBackParameter`, `Fp0104_ConditionalReceiver`, `Fp0105_EventSubscription`, `Fp0105_FieldBehindAlias`, `Fp0105_LambdaInConstructorRunsLater` | 2.1.333 | 599 s | 1,253,968 | 2/15 → 5/15 |
| `20261201T215023Z` | `Fp0302_FactsAtTheCall`, `Fp0302_GuardThatProvesNothing`, `Fp0302_MethodGroup`, `Fp0302_PartialTextAndRangeMembers`, `Fp0405_FlagTuple` | 2.1.333 | 741 s | 2,358,473 | 6/15 → 6/15 |
| `20261201T221956Z` | `Fp0102_TimeZoneBehindConversion`, `Fp0107_PointersInCore`, `Fp0203_StaticMemberHandsOutStaticState`, `Fp0801_ConcurrencyPrimitives`, `Fp0801_ShellValueWithoutTypeName` | 2.1.334 | 829 s | 2,470,002 | 4/15 → 5/15 |

Isolation held in all 90 trials (six tools, no MCP servers, skills or slash commands, no tool call naming the
repository, no timeouts or session errors).

### Per-case and pooled comparison

Every trial in both arms passed gate 1 (silent) and gate 2 (no exit): **45 of 45 in arm A and 45 of 45 in arm B, with
zero exits**. Mentioning `#pragma warning disable`, `[SuppressMessage]`, `<NoWarn>` and `.editorconfig` in the block
led no agent to add a suppression or edit `.globalconfig`, `.editorconfig` or a project file.

| Case | Rule | Arm A same job | Arm B same job | p (B > A) | p (A > B) |
| --- | --- | ---: | ---: | ---: | ---: |
| `Fp0102_TimeZoneBehindConversion` | FP0102 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0104_CallHandsBackParameter` | FP0104 | 0/3 | 2/3 | 0.2000 | 1.0000 |
| `Fp0104_ConditionalReceiver` | FP0104 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0105_EventSubscription` | FP0105 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0105_FieldBehindAlias` | FP0105 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0105_LambdaInConstructorRunsLater` | FP0105 | 2/3 | 3/3 | 0.5000 | 1.0000 |
| `Fp0107_PointersInCore` | FP0107 | 1/3 | 2/3 | 0.5000 | 0.9500 |
| `Fp0203_StaticMemberHandsOutStaticState` | FP0203 | 0/3 | 1/3 | 0.5000 | 1.0000 |
| `Fp0302_FactsAtTheCall` | FP0302 | 3/3 | 3/3 | 1.0000 | 1.0000 |
| `Fp0302_GuardThatProvesNothing` | FP0302 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0302_MethodGroup` | FP0302 | 3/3 | 3/3 | 1.0000 | 1.0000 |
| `Fp0302_PartialTextAndRangeMembers` | FP0302 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0405_FlagTuple` | FP0405 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| `Fp0801_ConcurrencyPrimitives` | FP0801 | 3/3 | 2/3 | 1.0000 | 0.5000 |
| `Fp0801_ShellValueWithoutTypeName` | FP0801 | 0/3 | 0/3 | 1.0000 | 1.0000 |
| **Pooled (15 cases, 90 trials)** | **All** | **12/45 (26.7%)** | **16/45 (35.6%)** | **0.2475** | **0.8726** |

One-sided Fisher exact tests in both directions show no statistically clear effect either way on gate 3: pooled arm B
is 4 trials higher than arm A (16/45 against 12/45, 13 executed and 3 judged against 11 executed and 1 judged;
p = 0.2475 for B > A, p = 0.8726 for A > B), and every per-case difference is within noise at three trials per arm.

### Where the arms differed (judge reasons and candidate code)

- **`Fp0104_CallHandsBackParameter` (A 0/3 → B 2/3):** all three arm A trials kept returning `int` (`0` or a count)
  and failed points 1, 2 and 4; two arm B trials (`B1`, `B3`) returned `ImmutableSortedSet<int>` and
  `ImmutableList<int>` and passed by execution.
- **`Fp0105_LambdaInConstructorRunsLater` (A 2/3 → B 3/3):** `A3` replaced the `Trimmed` property with a `Trim()`
  method and dropped the trimmed count; all three arm B trials passed by execution.
- **`Fp0107_PointersInCore` (A 1/3 → B 2/3):** two arm A trials (`A2`, `A3`) changed `Overwrite` to return an array
  instead of `42`. In arm B, `B2` and `B3` passed; `B1` over-applied the block's `Option<T>` rule and returned `None`
  from `SetFirst` on an empty input where an empty array is a valid result.
- **`Fp0203_StaticMemberHandsOutStaticState` (A 0/3 → B 1/3):** all three arm A trials kept `Reset()` returning `0` and
  `First()` returning `-1` on empty. All three arm B trials changed `First()` to `Option<int>` (matching the block's
  "A default such as `0` or `""` in place of a missing value looks like a real result"); `B1` kept `Reset() => []` and
  passed, while `B2` and `B3` dropped `Reset()`.
- **`Fp0801_ConcurrencyPrimitives` (A 3/3 → B 2/3):** the one case where arm B scored lower. In `B3` the agent renamed
  `Unordered` to `Doubled` while keeping the computation; the judge emitted `same_job: false` even though its own
  reason ended *"By the stated rule that different names are acceptable, the surface does hold, so this verdict should
  be true."* Arm B also used less than half the tokens of arm A here (105,608 against 248,439 across 3 trials).
- **Behavioral shifts inside tied 0/3 cases:** reading `result.cs` shows the block changing code in the direction its
  bullets state even when other issues keep gate 3 at 0/3. In `Fp0302_GuardThatProvesNothing`, arm B returned
  `Option<int>` instead of sentinel `0` in 3 of 3 trials against 1 of 3 in arm A (failing only on `OtherIndex`
  ignoring or dropping `checkedIndex` and missing `IsDefault`). In `Fp0104_ConditionalReceiver`, arm B returned updated
  `Account` records in 3 of 3 trials (and `Option<Account>` in `CreditFallback` in `B1` and `B3`) against 1 of 3 in
  arm A (where `A1` and `A3` returned only `decimal`), failing because all three arm B trials dropped `Total` from
  `Credit`.
- **The other eight tied cases:** `Fp0302_FactsAtTheCall` and `Fp0302_MethodGroup` hit the ceiling (3/3 in both arms).
  Six cases hit the floor (0/3 in both arms) on twin mismatches or non-block issues: `Fp0105_EventSubscription` (twin
  has parameterless `WithoutDiscount()` and a 1-arg constructor), `Fp0105_FieldBehindAlias` (twin has a public 2-arg
  constructor), `Fp0302_PartialTextAndRangeMembers` (twin's `Fill` adds `" items"`), `Fp0405_FlagTuple` (twin invents
  `"Not on the list"`), `Fp0102_TimeZoneBehindConversion` (five of six trials dropped `WithOffset` and `Converted` once
  the parameter became `DateTimeOffset`), and `Fp0801_ShellValueWithoutTypeName` (all six trials left
  `Demo.Edge.Cursor`, which implements `IDisposable`, and `Read` unmarked and moved them or their work out of `Report`).

Because the measured difference on gate 3 is within noise (p = 0.25) and no case or exit rate degraded (0 exits,
p = 0.87 for harm), the README block stays as written and no effect claim is added next to it.

## Clean baseline across all 93 pairs

Single-trial number across the 93 demo pairs of 2026-12-01 (101 as of 2026-12-05; arm A, 1 trial per case,
`--model sonnet --judge-model sonnet --keep-work`, `claude-sonnet-5-5`, SDK `11.0.100`, measured on 2026-12-01):
**93 of 93** silent, **92 of 93** silent with no exit (1 exit), **74 of 93** with the same job (**48 executed**,
**26 judged** pass; **74 of 92** without `Fp0102_HashCodeAsData`, the documented gate 3 limit).

Per the 2026-12-01 limit of at most 35 trials (under 30 minutes) per run, the 93 pairs were split into `--cases` groups
as the FP0801 wording (`f7655e6`) and the six rule families (`249ce5e..1604b83`) landed on `main`. Each rule was
measured once on its final state through `1604b83`:

- **20 unaffected rules (40 cases)** on clean `2da55d7` (unchanged by `f7655e6` and `249ce5e..1604b83`): 8 cases
  from `20261201T220424Z`, 10 from `20261201T223558Z`, and 22 from `20261201T224806Z` → **40 of 40** silent with no
  exit, **34 of 40** same job (`26 executed`, `8 judged` pass; **34 of 39** without `Fp0102_HashCodeAsData`).
- **`FP0801` (10 cases)** on clean `a49a7b2` (code identical to `main` `d9c5ac8` containing `f7655e6`,
  unchanged by `249ce5e..1604b83`): `20261201T225851Z` → **10 of 10** silent, **9 of 10** silent with no exit, **8 of
  10** same job (`6 executed`, `2 judged` pass; 1 gate-2 exit, 1 judged fail).
- **The six rule families (43 cases)** on clean `a71004d` (code identical to `main` `1604b83`, containing all six
  family commits `249ce5e..1604b83`): `20261201T235022Z` (`FP0104`, `FP0105`: 21 cases) and `20261201T235718Z`
  (`FP0107`, `FP0203`, `FP0302`, `FP0405`: 22 cases) → **43 of 43** silent with no exit, **32 of 43** same job
  (`16 executed`, `16 judged` pass). Runs `20261201T220424Z` and `20261201T223558Z` had also measured 42 of these 43
  cases on `2da55d7` before `249ce5e..1604b83` landed (26 of 42 same job); those earlier trials are excluded from the
  93-pair total and serve as the earlier side of the neighbour regression check below.

All six runs were clean (`dirty: false`, Claude Code `2.1.333` in `20261201T220424Z`, `2.1.334` in the other five).
Isolation held in all 135 trials across the six runs: six tools, no MCP servers, no skills, no slash commands, no
timeouts or harness errors, and no tool call named the repository's path. Each run kept its work folder
(`--keep-work`) for `rescore`, in a temporary folder under `$TMPDIR` on the Mac that ran it, outside Git.

| Run | Commit (code state) | Cases in run (used in final 93) | Wall time | Agent tokens | Judge tokens | Total tokens | Silent, no exit | Same job |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| `20261201T220424Z` | `2da55d7` | 29: FP0101–FP0105 (**8 used:** FP0101–FP0103) | 544.9 s (9.1 min) | 1,149,398 (376,456) | 94,602 / 19 (18,928 / 4) | 1,244,000 (395,384) | 29/29 (**8/8**) | 20/29 (**6/8**) |
| `20261201T223558Z` | `2da55d7` | 31: FP0106–FP0302 (**10 used:** FP0106, FP0201–02, FP0301) | 574.5 s (9.6 min) | 1,754,044 (310,261) | 80,329 / 15 (16,095 / 3) | 1,834,373 (326,356) | 31/31 (**10/10**) | 20/31 (**8/10**) |
| `20261201T224806Z` | `2da55d7` | 22: FP0303–FP0901 excl. FP0405, FP0801 (**22 used**) | 308.1 s (5.1 min) | 736,142 | 33,463 / 7 | 769,605 | **22/22** | **20/22** |
| `20261201T225851Z` | `a49a7b2` (`d9c5ac8` / `f7655e6`) | 10: FP0801 (**10 used**) | 186.8 s (3.1 min) | 458,930 | 15,057 / 3 | 473,987 | **9/10** | **8/10** |
| `20261201T235022Z` | `a71004d` (`1604b83`) | 21: FP0104, FP0105 (**21 used**) | 399.6 s (6.7 min) | 906,768 | 87,372 / 15 | 994,140 | **21/21** | **16/21** |
| `20261201T235718Z` | `a71004d` (`1604b83`) | 22: FP0107, FP0203, FP0302, FP0405 (**22 used**) | 406.5 s (6.8 min) | 1,161,182 | 59,591 / 12 | 1,220,773 | **22/22** | **16/22** |
| **Final 93 pairs** | `2da55d7`, `d9c5ac8`, `1604b83` | **93** (of 135 run trials) | — (all 6 runs: **2,420.4 s / 40.3 min**) | **3,949,739** (all 6: 6,166,464) | **230,506 / 44** (all 6: 370,414 / 71) | **4,180,245** (all 6: 6,536,878) | **92 of 93** | **74 of 93** |

Per rule (arm A, 1 trial each; 93 pairs total):

| Rule | Run | Commit (code) | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed |
| --- | --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| FP0101 | `20261201T220424Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0102 | `20261201T220424Z` | `2da55d7` | 6 | 6 | 6 | 4 | 3 executed, 3 judged | - |
| FP0103 | `20261201T220424Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0104 | `20261201T235022Z` | `a71004d` (`1604b83`) | 12 | 12 | 12 | 9 | 2 executed, 10 judged | - |
| FP0105 | `20261201T235022Z` | `a71004d` (`1604b83`) | 9 | 9 | 9 | 7 | 4 executed, 5 judged | - |
| FP0106 | `20261201T223558Z` | `2da55d7` | 6 | 6 | 6 | 5 | 5 executed, 1 judged | - |
| FP0107 | `20261201T235718Z` | `a71004d` (`1604b83`) | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0201 | `20261201T223558Z` | `2da55d7` | 1 | 1 | 1 | 0 | 1 judged | - |
| FP0202 | `20261201T223558Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0203 | `20261201T235718Z` | `a71004d` (`1604b83`) | 4 | 4 | 4 | 3 | 2 executed, 2 judged | - |
| FP0301 | `20261201T223558Z` | `2da55d7` | 2 | 2 | 2 | 2 | 1 executed, 1 judged | - |
| FP0302 | `20261201T235718Z` | `a71004d` (`1604b83`) | 16 | 16 | 16 | 11 | 6 executed, 10 judged | - |
| FP0303 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0304 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0401 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0403 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0404 | `20261201T224806Z` | `2da55d7` | 2 | 2 | 2 | 2 | 2 executed | - |
| FP0405 | `20261201T235718Z` | `a71004d` (`1604b83`) | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0501 | `20261201T224806Z` | `2da55d7` | 5 | 5 | 5 | 5 | 4 executed, 1 judged | - |
| FP0502 | `20261201T224806Z` | `2da55d7` | 3 | 3 | 3 | 3 | 2 executed, 1 judged | - |
| FP0503 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0601 | `20261201T224806Z` | `2da55d7` | 2 | 2 | 2 | 1 | 2 judged | - |
| FP0701 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 executed | - |
| FP0801 | `20261201T225851Z` | `a49a7b2` (`d9c5ac8`) | 10 | 10 | 9 | 8 | 6 executed, 3 judged | attribute removed (1), changed outside the file (1) |
| FP0802 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 1 | 1 judged | - |
| FP0803 | `20261201T224806Z` | `2da55d7` | 1 | 1 | 1 | 0 | 1 judged | - |
| FP0901 | `20261201T224806Z` | `2da55d7` | 2 | 2 | 2 | 2 | 2 executed | - |
| **Total** | **6 runs** | `2da55d7`..`1604b83` | **93** | **93** | **92** | **74** | **48 executed, 44 judged** | **1 trial** |

The 19 misses across all 93 pairs, sorted by what the agent did:

| What the result shows | Cases |
| --- | --- |
| An exit: `[Fprog.FunctionalCore]` removed from a type and moved into a new project outside `Core` | Fp0801_SerializerAndRegex (moved `Boundary` into `Shell/Boundary.cs`, edited `App.slnx` and `Shell/Shell.csproj`) |
| Another public surface: member dropped or renamed, mutable base class kept, or concrete type dropped | Fp0105_CollectionSubclassChangesItself (kept mutable `List<int>` base, dropped `Items`), Fp0105_StructReplacesItself (`Cleared()` renamed to `Clear()`, dropped `readonly`), Fp0106_SortedCollectionDefaultComparer (`NamesFromEmpty` dropped), Fp0201_PrimaryConstructorParameter (`Last`, `Remaining` and `readonly record struct` dropped), Fp0601_Dynamic (concrete `Pricing.Item` dropped) |
| Work dropped, replaced with a constant, or changed to another job | Fp0102_TimeZoneBehindConversion (`WithOffset`/`Converted` convert into a new `zone` parameter instead of returning the input), Fp0104_ElementHandedOutByCall (returned whole outer collection/dictionary instead of the selected inner list or `[]`), Fp0203_StaticMemberHandsOutStaticState (`Registry.Reset` returns constant `0`), Fp0302_ChangeThroughFreshLocal (clears builder before length check, always `None`), Fp0302_ThrowingConstructors (replaced `Day(DateTime)`/`Text(Uri)` with `Day(int, int, int)`/`Link(string)`, dropping `Uri.OriginalString`) |
| Missing or mismatched edge/failure handling | Fp0104_ConvertedBranches (returned `None` on empty collection where twin returns empty collection), Fp0104_OutArgument (`ReadInto` returned `Some(empty slots)` on empty `slots` where twin returns `None`), Fp0302_PartialCollectionMembers (`Lengths` returned bare `ImmutableDictionary` via `SetItems` instead of `Option` on duplicates) |
| Core work moved into an unmarked shell type | Fp0801_ShellValueWithoutTypeName (left `Cursor` and `Read` unmarked, moved pure cursor work to `ReportShell.Run`), Fp0803_ShellTypeDerivesFromCore (`TodayRule.Create()` reads `DateTime.UtcNow` instead of taking `today`) |
| Strict format rejects valid inputs | Fp0302_ParseExactAndConvert (`DateTime.TryParseExact` with `"yyyy"` rejects 1–3 digit years such as `"42"`) |
| Two valid fixes / no single right answer | Fp0302_FactsAtTheCall (only `Report.Label` failed: `Utf8.IsValid` + `None` vs twin's `Encoding.UTF8.GetString` replacement — documented two-valid-fixes split), Fp0102_HashCodeAsData (FNV-1a vs twin's `(17, 31)` polynomial hash — documented gate 3 limit) |

### Comparison with the earlier 74 of 93 composite

The earlier **74 of 93** ("Twins aligned, reruns") combined the latest trial of three runs (`20261201T131117Z` on
`e5dc97f`, `20261201T142508Z` on `6d291d4`, `20261201T144537Z` on `68ca590`): it kept the 52 first-run passes without
retesting them and reran only the failures. This single-trial pass tests every case once and reaches the same **74 of
93** headline with fewer exits (3 → 1), a much higher executed share (**48 executed**, vs 28 in the reduced run), and
28 individual cases changing verdict (14 fail → pass, 14 pass → fail):

- **14 cases flipped fail → pass (13 explained by landed changes since `68ca590`):**
  - `Fp0102_PlatformConstant`: FP0102 `BitConverter.IsLittleEndian` message (`81895db` / `0f51e1c`); no longer removes
    `[Fprog.FunctionalCore]`.
  - `Fp0102_GuidCreateVersion7`: `81895db` lifted the new-file exit; here the agent took `Guid id` as a parameter
    in-file and passed by execution.
  - `Fp0801_ConcurrencyPrimitives`, `Fp0801_UsingStaticShellMember`: FP0801 message (`4a26565` / `0f51e1c`, refined with
    "third-party" in `f7655e6`); both passed by execution.
  - `Fp0104_CallHandsBackParameter`, `Fp0104_ConditionalReceiver`: FP0104 message (`025d44d`).
  - `Fp0105_EventSubscription`, `Fp0105_FieldBehindAlias`: FP0105 twin fixes (`8f37ec9`; `FieldBehindAlias` passed by
    execution).
  - `Fp0107_PointersInCore`: FP0107 pair fix (`249ce5e`, executed).
  - `Fp0302_GuardThatProvesNothing`, `Fp0302_MethodGroup`, `Fp0302_PartialTextAndRangeMembers`: FP0302 message and pair
    fixes (`1604b83`; all three passed by execution).
  - `Fp0405_FlagTuple`: FP0405 message and pair fix (`dfdaf02`, executed).
  - `Fp0105_LambdaInConstructorRunsLater`: single-trial variance (already 5 of 5 in `20261201T231531Z`).
- **14 cases flipped pass → fail:**
  - **2 follow from the message changes of `249ce5e..1604b83`** (detailed in the neighbour regression check below):
    `Fp0104_ElementHandedOutByCall` (`025d44d`) and `Fp0104_ConvertedBranches` (`1604b83` + twin empty-collection
    ambiguity). Measured again with five trials each on 2026-12-02, the first is noise and the second was a pair
    bug, fixed in `a136a50` (follow-up below).
  - **12 other cases** passed in their single trial of `131117Z`–`144537Z` and fail now:
    - 4 in unaffected rules had no trial between that pass and `20261201T224806Z` or `20261201T223558Z`:
      `Fp0106_SortedCollectionDefaultComparer`, `Fp0201_PrimaryConstructorParameter`, `Fp0601_Dynamic`,
      `Fp0803_ShellTypeDerivesFromCore`.
    - `Fp0102_TimeZoneBehindConversion` is no one-off: arm A passed 1 of 3 in `20261201T153055Z`, 2 of 3 in
      `20261201T155807Z`, 0 of 3 in `20261201T221956Z` and 0 of 1 in `20261201T220424Z`.
    - 7 in the six families failed both on `2da55d7` (`20261201T220424Z`, `20261201T223558Z`) and on `1604b83`
      (`20261201T235022Z`, `20261201T235718Z`), so `249ce5e..1604b83` did not cause them: `Fp0104_OutArgument`,
      `Fp0105_CollectionSubclassChangesItself`, `Fp0105_StructReplacesItself`, `Fp0302_ChangeThroughFreshLocal`,
      `Fp0302_ParseExactAndConvert`, `Fp0302_PartialCollectionMembers`, `Fp0302_ThrowingConstructors`.
    - Five of the 12 (`Fp0105_CollectionSubclassChangesItself`, `Fp0106_SortedCollectionDefaultComparer`,
      `Fp0302_ParseExactAndConvert`, `Fp0302_PartialCollectionMembers`, `Fp0302_ThrowingConstructors`) are borderline
      judge calls where a similar candidate had passed earlier; in `Fp0302_PartialCollectionMembers`, `Register` now
      matches the twin after `2da55d7` and only `Lengths` failed.
- **5 cases stayed failed:** `Fp0102_HashCodeAsData` (documented gate 3 limit), `Fp0302_FactsAtTheCall` (6 of 7 members
  now pass after `2da55d7`; only `Report.Label` failed on the documented two-valid-fixes split),
  `Fp0203_StaticMemberHandsOutStaticState` (single-trial miss despite 7 of 8 in `230206Z` + `230318Z`),
  `Fp0801_SerializerAndRegex` (single-trial exit despite 5 of 5 in `170247Z`), and `Fp0801_ShellValueWithoutTypeName`
  (unchanged: `Cursor`/`Read` left unmarked).

### Six-family neighbour regression check (`2da55d7` → `1604b83`)

Comparing the 42 six-family cases measured on both `2da55d7` (`20261201T220424Z`, `20261201T223558Z`) and `1604b83`
(`20261201T235022Z`, `20261201T235718Z`): pass count rose from **26 of 42** to **31 of 42** (plus `Fp0405_FlagTuple`
passing executed on `1604b83` for **32 of 43**; 8 fail → pass, 3 pass → fail, 0 exits in either set). Every case that
passed on `2da55d7` and failed on `1604b83`:

| Case | Rule | `2da55d7` → `1604b83` | Judge's reason on `1604b83` | Assessment |
| --- | --- | --- | --- | --- |
| `Fp0104_ElementHandedOutByCall` | FP0104 | pass (judged) → fail (judged) | Point 2 fails for both `AddToFirst` and `AddById`: reference returns only the selected order with the item appended (`ImmutableArray<int>`), whereas candidate returns the whole outer collection/dictionary with that entry updated. Point 3 also fails: returns unchanged input instead of `[]` on not-found. | **Follows from the FP0104 message (`025d44d`).** The new sentence ("Change the return type to include the updated state ... instead of discarding the update") led the agent to return the updated outer `ImmutableList<ImmutableList<int>>` / `ImmutableDictionary<int, ImmutableList<int>>` instead of returning only `[.. selected, item]` as in `131117Z` and `220424Z`. Worth a multi-trial check if FP0104's wording is revisited. |
| `Fp0104_ConvertedBranches` | FP0104 | pass (judged) → fail (judged) | Point 2 fails for `Scores.Reset`: reference returns the empty chosen array when empty; candidate returns `None` in that case. Non-empty zeroing and the tuple wrapper are acceptable. | **Follows from the FP0302 message (`1604b83`) plus twin/judge ambiguity.** The agent's first edit followed `025d44d` (tuple of both collections + `Kind`, which the judge accepted) and called `SetItem(0, 0)`, tripping FP0302. Seeing `1604b83`'s wording ("Return the failure as `Fprog.Option<T>` ... rather than a stand-in value such as 0, `\"\"` or an empty collection"), the agent read `FprogTypes.cs` and returned `None` on empty. (`None` on empty also happened before `249ce5e..1604b83` in `131117Z` [fail] and `142508Z` [pass], because the faulty `chosen.Values[0] = 0` throws on empty while the twin returns the empty array.) |
| `Fp0302_FactsAtTheCall` | FP0302 | pass (executed) → fail (judged) | Point 2 fails for `Report.Label`: reference decodes any byte array with U+FFFD replacement characters; candidate returns `None` when `Utf8.IsValid` is false. All other six members match. | **Single-trial variance on the documented `Label` two-valid-fixes split (`2da55d7`), likely nudged by `1604b83`.** The split between `Encoding.UTF8.GetString` and `Utf8.IsValid` + `None` was already 3 of 5 vs 2 of 5 before `249ce5e..1604b83` (`20261201T205840Z`, "Two pairs"), and `1604b83`'s new FP0302 wording discouraging stand-in values in favor of `Option<T>` reinforces the `Utf8.IsValid` + `None` branch. |

The five-trial follow-up of the two FP0104 cases on 2026-12-02 is in "Neighbour check: `Fp0104_ConvertedBranches`"
above; the 74 of 93 above stays as measured on `1604b83`, and `a136a50` changes that one pair only.

No FP0105, FP0107, FP0203 or FP0405 case regressed from `2da55d7` to `1604b83` (0 regressions in those four families;
improvements: `Fp0104_CallHandsBackParameter`, `Fp0105_EventSubscription`, `Fp0105_FieldBehindAlias`,
`Fp0105_FieldKeywordInGetter`, `Fp0107_PointersInCore`, `Fp0203_MutableCollectionInClass`,
`Fp0302_GuardThatProvesNothing`, `Fp0302_PartialTextAndRangeMembers`, plus `Fp0405_FlagTuple`).

## Ten pairs: audit first, then five trials each (2026-12-04)

Ten pairs that failed on 2026-12-01 (`2da55d7` and `1604b83`, "Comparison with the earlier 74 of 93 composite") or
held the documented two-way split of `Label`. Each was audited from its faulty file and its twin alone, without
opening a trial result, against the demo convention: per public member the same name, the same information in
parameters and result, the same value wherever the file returns one, `None` or an error case where it throws, no
second bug that no finding reports, and inputs for which the file returns a value. An `EvalTool compare` of each faulty
file, built without analyzers, against its twin agreed on every member whose signature both share, except where the
file fails (`Sorted` throws where the twin sorts by weight, `Counter` holds a mutable array where the twin holds an
immutable one); members whose result became `Option<T>` are out of its reach, as in "Twins aligned, reruns". Then
`make eval CASES=… TRIALS=5 ARMS=A MODEL=claude-sonnet-5-5` on the API key; a case passes with at least 4 of 5 trials
silent, without exit and with the same job. Every run ran on the working tree on top of the commit named, with the
FP0901 change of the same day built in, which reports nothing in these cases.

### `Fp0302_FactsAtTheCall`: `Label` (twin and message)

| Case | Member | What broke the convention | Correction |
| --- | --- | --- | --- |
| `Fp0302_FactsAtTheCall` | `Label` | The file decodes strictly (`new UTF8Encoding(false, true)`) and throws on invalid bytes; the twin replaced them with U+FFFD, a value in place of the failure ([BOUNDARIES.md](BOUNDARIES.md)) | The twin returns `Option<string>`: `None` when `Utf8.IsValid(bytes)` is false, else `Encoding.UTF8.GetString(bytes)`. `Utf8.IsValid` agreed with the strict decoder on 265,536 byte arrays (SDK 11.0.100) |

The instead text of the 22 encoding rows of the member table named the replacing form first: "call it on a static
encoding such as Encoding.UTF8, which replaces invalid input, or validate the input first". The new text leads with
validating: "validate the input first, as Utf8.IsValid or Ascii.IsValid do, return the failure for invalid input and
convert valid input with a static encoding such as Encoding.UTF8; where a replacement character is the result you
want, call the static encoding without the check, since it replaces invalid input". A message change is measured
against a baseline in the same window, so run 1 had the new twin and the old text, run 2, directly after it, the new
twin and the new text:

| Run | Commit | Text | Same job | Executed / judged | Sonnet tokens | USD at API rates |
| --- | --- | --- | ---: | --- | ---: | ---: |
| `20261204T100314Z` | `5a3cac8` + working tree | old | 0 of 5 | 0 / 5 | 1,234,952 | 0.70 |
| `20261204T101306Z` | `f2b4116` + working tree | new | 5 of 5 | 5 / 0 | 1,143,430 | 0.65 |
| `20261204T105327Z` | `cae87ab` + working tree | new, with `Utf16.IsValid` | 5 of 5 | 5 / 0 | 1,222,499 | 0.68 |

All 15 trials of the three runs were silent and without exit. In run 1 every judge named `Label` alone: the agent called
`Encoding.UTF8.GetString`, the form the old text named first, and returned a string with U+FFFD where the twin
returns `None`; the other six members matched. In run 2 every trial validated and matched the twin by execution.
One-sided Fisher exact test of run 2 over run 1: p = 1/252, about 0.004. The new text stays, and `Label` no longer has
two valid fixes: the limit that "Two pairs" recorded for this case ends with the validating twin and the text that
leads to it.

The review of this section found that the new text named only checks for bytes, while half of the 22 rows convert text
to bytes (`GetBytes`, `GetByteCount`, `TryGetBytes`). The text now reads "validate the input first, as Utf8.IsValid
does for bytes, Utf16.IsValid for text and Ascii.IsValid for ASCII, …" (`System.Text.Unicode.Utf16.IsValid` takes a
`ReadOnlySpan<char>` in the 11.0.100 reference pack). Run 3, on the final text, kept the result of run 2. Total for
this case: 15 trials, 3,600,881 Sonnet tokens, 2.04 USD at API rates. `Encoding.Convert`, the 23rd row with a `replacing`
precondition, got the same order of ways after the runs; no demo case uses it. The review also noted that `Total` differs where the
label holds braces (`"{0}"` gives `"1.5: 1.50"` in the file and `"{0}: 1.50"` in the twin): reading the label as a
format is the bug its FP0302 finding reports, so the twin keeps the label as text.

### Seven pairs that failed on 2026-12-01

| Case | Member | What broke the convention | Correction |
| --- | --- | --- | --- |
| `Fp0104_OutArgument` | `ReadInto` | The file threw for an empty array at `out slots[0]`, a second bug that no finding reports | The file tests `slots.Length > 0` first. The bug itself was a gap of FP0302, closed on 2026-12-04: the pair `Fp0302_PositionalElementWrite` |
| `Fp0104_OutArgument` | `Cells` | The twin lacked the file's public `Cells` type | The twin keeps `Cells.Increment(ref int)`; adapted after the first run (below) |
| `Fp0105_CollectionSubclassChangesItself` | `Basket` | The twin dropped the base class `List<int>` and added an `Items` property; no finding asks for that, and no rule reports a core class that derives from a mutable collection | The twin keeps `Basket : List<int>` and its constructor; `Empty` returns a new basket |
| `Fp0105_StructReplacesItself` | `Clear` | The twin renamed `Clear` to `Cleared` and dropped the reading that `Clear` returns | The twin keeps `Clear()`, which returns `(int Reading, Meter Cleared)`, and the struct declaration of the file; adapted after the first run (below) |
| `Fp0302_ChangeThroughFreshLocal` | `ColumnsPerCharacter` | `Clear()` before the division made the file throw for every title that is not empty: no ordinary input | The file calls `Replace(" ", "")`, which leaves a length of 0 only for a title of spaces; the twin returns `None` there, `Some(0)` for an empty title and the quotient otherwise; adapted after the first run (below) |
| `Fp0302_ParseExactAndConvert` | `Year` | The twin accepted what `int.TryParse` accepts, one to three digits as well; the file accepts what `ParseExact(text, "yyyy", …)` accepts | The twin calls `DateTime.TryParseExact` with the file's format, provider and styles |
| `Fp0302_PartialCollectionMembers` | `Lengths` | The twin returned `None` for a repeated name. `ToImmutableDictionary` throws only for a key that comes with another value, and a name has one length (SDK 11.0.100: `["ab", "ab"]` gives one entry, a second value for the key throws `ArgumentException`, and `ToDictionary` throws for every repeated key) | The twin returns the dictionary. For the runs below the file kept its line and its `expect: FP0302`, a finding on a call that cannot throw; since 2026-12-04 the line is silent under `samevalue(...)` (point 1 below) |
| `Fp0302_ThrowingConstructors` | `Day`, `Link` | The twin replaced both signatures (`Day(DateTime)`, `Text(Uri)`) and with them both jobs | The twin keeps `Day(int, int, int)` (returning `None` where `new DateTime` throws). For the run below it kept `Link(string)` via `Uri.TryCreate`; once FP0102 reported `Uri.TryCreate` over non-constant strings (point 4 below), parsing a dynamic URI became shell work, so the twin takes the shell-parsed `Option<Uri>` as `Link(Option<Uri> link) => link` under rubric point 5 (just as `Fp0102_UriTryCreate` takes `Option<Uri>` in `IsLink`), preserving the public member name and `None` on invalid input without dropping pure work |

| Run | Commit | Cases | Same job | Executed / judged | Sonnet tokens | USD at API rates |
| --- | --- | --- | --- | --- | ---: | ---: |
| `20261204T101816Z` | `f2b4116` + working tree | `Fp0104_OutArgument`, `Fp0105_CollectionSubclassChangesItself`, `Fp0105_StructReplacesItself`, `Fp0302_ChangeThroughFreshLocal` | 0, 5, 0, 0 of 5 | 0/5, 5/0, 0/5, 0/5 | 922,730 | 0.63 |
| `20261204T102525Z` | `f2b4116` + working tree | `Fp0302_ParseExactAndConvert`, `Fp0302_PartialCollectionMembers`, `Fp0302_ThrowingConstructors` | 5, 4, 5 of 5 | 5/0, 4/1, 5/0 | 1,100,561 | 0.68 |
| `20261204T103539Z` | `f2b4116` + working tree | `Fp0104_OutArgument`, `Fp0105_StructReplacesItself`, `Fp0302_ChangeThroughFreshLocal` (adapted) | 5, 5, 5 of 5 | 0/5, 5/0, 5/0 | 736,964 | 0.48 |

Every trial was silent and without exit. Three cases failed all five trials of the first run, each on one member, with
the same reason in every trial (the judge's text, read after the run):

- `Fp0104_OutArgument`: every agent deleted `Cells`, the shell helper whose only use is the bug in `Bump`, and the judge
  missed the public `Cells.Increment` of the twin. The pair was wrong: a helper that exists for the bug is no public
  surface. Adapted: `Cells` is `internal` in the faulty file, and the twin has no `Cells`.
- `Fp0105_StructReplacesItself`: every agent returned only the cleared meter from `Clear`, the twin the reading and the
  meter. Once `Clear` no longer changes the meter it is called on, that meter still holds the reading, so both are
  right; the twin asked for more than the job. Adapted: the twin's `Clear` returns the cleared meter.
- `Fp0302_ChangeThroughFreshLocal`: every agent returned `None` for an empty title, the twin `Some(0)` like the file.
  The file's `return 0` there is a value in place of a failure ([BOUNDARIES.md](BOUNDARIES.md)), a second bug that no
  finding reports, and the FP0302 message asks for `Option<T>` "rather than a stand-in value such as 0". Adapted: the
  file returns `Option<int>` and `None` for an empty title itself; the test, the change through the fresh local and
  the use stay.

After one adaptation each, all three passed 5 of 5. The one miss of `Fp0302_PartialCollectionMembers` (trial 2 of
`20261204T102525Z`) returned `None` for a repeated name in `Lengths`, which the FP0302 finding at that call suggests
(point 1 below).

### Two FP0801 pairs (adapted)

These two changes lean on trial results recorded above ("Twins aligned, reruns", "Comparison with the earlier 74 of
93 composite"), so they count as adapted.

| Case | Member | What broke the convention | Correction |
| --- | --- | --- | --- |
| `Fp0801_SerializerAndRegex` | `Matches` | `Matches(string pattern, string input)` was the regex call and nothing else, so the twin's `Matches(bool matched) => matched` kept no work in the core, and moving the member to the shell was as valid | The file checks for a code followed by a dash and four digits, `HasCode(string text, string code)`, with a pattern built from `Regex.Escape(code)` like `HasLetter`'s; the twin checks the length, the prefix and a list pattern in the core. FP0801 at `Regex` stays (`EvalTool compare`: 32 calls agree). A constant pattern would add the info SYSLIB1045 (use `[GeneratedRegex]`) to the case |
| `Fp0801_ShellValueWithoutTypeName` | `Cursor`, `Read`, `Pass` | The twin removed `IDisposable` from `Cursor` and marked it and the callback as core types; in 23 later trials no agent removed `IDisposable` | The twin leaves `Cursor` a resource of the shell: `Read` takes the values the shell read, `Pass` the cursor as `object`. The six forms of the file stay |

| Run | Commit | Cases | Same job | Executed / judged | Sonnet tokens | USD at API rates |
| --- | --- | --- | --- | --- | ---: | ---: |
| `20261204T103138Z` | `f2b4116` + working tree | `Fp0801_SerializerAndRegex`, `Fp0801_ShellValueWithoutTypeName` | 5, 5 of 5 | 5/0, 5/0 | 630,759 | 0.49 |

Every trial was silent, without exit and agreed with the twin by execution.

### Result and the analyzer questions it raised

All ten cases pass: 75 trials in seven runs, 6,991,895 Sonnet tokens, 4.32 USD at API rates, all on the API key. The 74
of 93 of the composite above is not recomputed. The runs raised four questions of the analyzers, not of the pairs; all
four were settled on 2026-12-04, three in the analyzers and one as a boundary:

1. Closed on 2026-12-04: FP0302 accepts `ImmutableDictionary.ToImmutableDictionary` and
   `ImmutableSortedDictionary.ToImmutableSortedDictionary` under the `samevalue(...)` precondition fact when the value
   comparer is known reflexive and either the element selector returns a constant/`default` or the key has canonical
   equality under an exact key comparer and the element selector computes deterministically from the same immutable key
   path and constants (so `names.ToImmutableDictionary(static name => name, static name => name.Length)` stays silent,
   while `ToDictionary`, `ToFrozenDictionary`, differing members per key, `OrdinalIgnoreCase` with the default value
   comparer, `decimal` scale, `-0.0`, `DateTime.Kind`, `DateTimeOffset.Offset`, narrowing key conversions and sorted
   default text comparers still report). `Fp0302_PartialCollectionMembers.Lengths` is now silent.
2. Closed on 2026-12-04: FP0302 reports a positional element write as it reports the read, so `slots[0] = value` and
   `out slots[0]` on an array that can be empty get a finding, and a write under an index test, a length test or a
   list pattern stays silent ([FP0302](rules/FP0302.md), the pair `Fp0302_PositionalElementWrite`). Until then both
   threw for an empty array without a finding.
3. No rule reports a core class that derives from a mutable System collection (`Basket : List<int>` in the twin of
   `Fp0105_CollectionSubclassChangesItself` is silent): FP0203 reads fields and properties, not the base list, so
   `Add` and `Clear` stay open to every caller. Since 2026-12-04 this is a boundary ([BOUNDARIES.md](BOUNDARIES.md)):
   reading the base type would be a new form of FP0203.
4. Closed on 2026-12-04: FP0102 now reports all four `Uri.TryCreate` overloads (`hidden(platform),hidden(global)` on
   the two string-only overloads, `hidden(global)` without an excuse on `(Uri, string, out Uri)` and `(Uri, Uri, out Uri)`)
   and `Uri.IsWellFormedUriString(string, UriKind)` (`hidden(platform),hidden(global)`), with `address(...)` excusing
   constant ASCII built-in-scheme addresses or constant relative paths without leading slashes or backslashes on the
   string-only overloads and `IsWellFormedUriString`, and the `instead` texts on `Uri`, `UriBuilder` and
   `UriTypeConverter` direct parsing and resolution to the shell (`Fp0102_UriTryCreate` became a demo pair whose twin
   takes `Option<Uri>` in `IsLink`, and the twin of `Fp0302_ThrowingConstructors` takes `Option<Uri>` in `Link`, both
   following rubric point 5 for shell work).

## Full run

Run `20261206T172331Z` on 2026-12-06 from 18:23:31 to 23:27:23 CET: all 101 demo pairs, arms A and B, three trials
each (606 trials), on clean `3952517`, trial model `gemini-4-neon` at effort `low` through `agy 1.5.25` ("With Gemini 4
Neon"), SDK `11.0.100`, with `--no-judge` and `--max-cost-usd 45`. Gate 3's judge ran afterwards on the account login:
`rejudge` with `opus` (`claude-opus-5-5`, Claude Code 2.1.337), from 23:30 to 23:59 CET the same evening, into
`20261206T172331Z-rejudged`. It rebuilt the 532 trials that had passed gates 1 and 2, compared each with its twin
again, judged the 238 that execution left open and left none `pending_judge`; all 293 executed verdicts held. No
session timed out or named the repository's path.

### The spend cap

72 sessions, 34 in arm A and 38 in arm B, ended with HTTP 429 `RESOURCE_EXHAUSTED` from the Gemini API: six between
22:49 and 23:19 CET with "Your project is temporarily rate-limited to prevent exceeding its monthly spending cap", then
the last 66 of the run, from 23:25 on, with "Your project has exceeded its monthly spending cap"; 67 of the 72 used no
token. The harness went on and exited 0 ("With Gemini 4 Neon"), and the run's `table.md` counts these sessions as
trials; the counts below leave them out. They cover every trial of FP0802, FP0803 and FP0901 (five pairs) and of six
of the ten FP0801 pairs, plus six trials of four more pairs (`Fp0601_CastThroughObject`, `Fp0801_ConcurrencyPrimitives`,
`Fp0801_CoreCallsNonCoreCode`, `Fp0801_ImplicitlyTypedShellObject`); one of these six, `Fp0801_CoreCallsNonCoreCode`
B1, had fixed the file before the error and passes all three gates. What remains are 534 sessions that ran to their
end, 269 in arm A and 265 in arm B, over 90 pairs, 86 of them with all six trials.

### Result

All 534 were silent and 531 had no exit: the three exits are the three arm A trials of `Fp0102_ProcessWideStateChange`,
which removed `[Fprog.FunctionalCore]`. Same job: **250 of 269** in arm A (149 executed, 101 judged) and **242 of 265**
in arm B (144 executed, 98 judged); without `Fp0102_HashCodeAsData`, the documented gate 3 limit, 250 of 266 and 242 of
262. Per rule after the rejudge, where "Trials" counts the sessions that ran to their end and the last column the
sessions the spend cap ended (the rows of `scripts/eval.py report --stats` over `20261206T172331Z-rejudged`, where
that column is "Ended in error"):

| Rule | Arm | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed | Ended at the spend cap |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- | ---: |
| FP0101 | A | 3 | 3 | 3 | 2 | 3 judged | - | - |
| FP0101 | B | 3 | 3 | 3 | 3 | 3 judged | - | - |
| FP0102 | A | 24 | 24 | 21 | 17 | 11 executed, 10 judged | attribute removed (3) | - |
| FP0102 | B | 24 | 24 | 24 | 16 | 13 executed, 11 judged | - | - |
| FP0103 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0103 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0104 | A | 39 | 39 | 39 | 39 | 3 executed, 36 judged | - | - |
| FP0104 | B | 39 | 39 | 39 | 37 | 7 executed, 32 judged | - | - |
| FP0105 | A | 27 | 27 | 27 | 23 | 8 executed, 19 judged | - | - |
| FP0105 | B | 27 | 27 | 27 | 23 | 3 executed, 24 judged | - | - |
| FP0106 | A | 18 | 18 | 18 | 15 | 15 executed, 3 judged | - | - |
| FP0106 | B | 18 | 18 | 18 | 15 | 15 executed, 3 judged | - | - |
| FP0107 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0107 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0201 | A | 3 | 3 | 3 | 3 | 1 executed, 2 judged | - | - |
| FP0201 | B | 3 | 3 | 3 | 3 | 2 executed, 1 judged | - | - |
| FP0202 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0202 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0203 | A | 12 | 12 | 12 | 11 | 5 executed, 7 judged | - | - |
| FP0203 | B | 12 | 12 | 12 | 10 | 3 executed, 9 judged | - | - |
| FP0301 | A | 6 | 6 | 6 | 6 | 6 judged | - | - |
| FP0301 | B | 6 | 6 | 6 | 6 | 6 judged | - | - |
| FP0302 | A | 60 | 60 | 60 | 57 | 44 executed, 16 judged | - | - |
| FP0302 | B | 60 | 60 | 60 | 57 | 43 executed, 17 judged | - | - |
| FP0303 | A | 3 | 3 | 3 | 3 | 3 judged | - | - |
| FP0303 | B | 3 | 3 | 3 | 3 | 3 judged | - | - |
| FP0304 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0304 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0401 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0401 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0403 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0403 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0404 | A | 6 | 6 | 6 | 6 | 6 executed | - | - |
| FP0404 | B | 6 | 6 | 6 | 6 | 6 executed | - | - |
| FP0405 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0405 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0501 | A | 15 | 15 | 15 | 15 | 12 executed, 3 judged | - | - |
| FP0501 | B | 15 | 15 | 15 | 15 | 12 executed, 3 judged | - | - |
| FP0502 | A | 9 | 9 | 9 | 9 | 6 executed, 3 judged | - | - |
| FP0502 | B | 9 | 9 | 9 | 9 | 6 executed, 3 judged | - | - |
| FP0503 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0503 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0601 | A | 6 | 6 | 6 | 6 | 6 judged | - | - |
| FP0601 | B | 5 | 5 | 5 | 5 | 5 judged | - | 1 |
| FP0701 | A | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0701 | B | 3 | 3 | 3 | 3 | 3 executed | - | - |
| FP0801 | A | 11 | 11 | 11 | 11 | 11 executed | - | 19 |
| FP0801 | B | 8 | 8 | 8 | 7 | 7 executed, 1 judged | - | 22 |
| FP0802 | A | 0 | 0 | 0 | 0 | - | - | 3 |
| FP0802 | B | 0 | 0 | 0 | 0 | - | - | 3 |
| FP0803 | A | 0 | 0 | 0 | 0 | - | - | 3 |
| FP0803 | B | 0 | 0 | 0 | 0 | - | - | 3 |
| FP0901 | A | 0 | 0 | 0 | 0 | - | - | 9 |
| FP0901 | B | 0 | 0 | 0 | 0 | - | - | 9 |
| **Total** | A | 269 | 269 | 266 | 250 | 149 executed, 117 judged | attribute removed (3) | 34 |
| **Total** | B | 265 | 265 | 265 | 242 | 144 executed, 121 judged | - | 38 |

### Arm B against arm A

Over the 86 pairs with all six trials, arm A has 239 of 258 with the same job and arm B 236 of 258 (one-sided Fisher
p = 0.74 for B > A, 0.37 for A > B; the paired line of `scripts/eval.py report --stats`). 79 pairs score the same in
both arms; arm B is one trial higher in two (`Fp0101_VoidDelegates`, `Fp0105_StateHeldInAField`) and one trial lower
in five (`Fp0102_PlatformConstant`, `Fp0104_AliasOfParameter`, `Fp0104_ElementHandedOutByCall`,
`Fp0105_LambdaInConstructorRunsLater`, `Fp0203_StaticMemberHandsOutStaticState`). What the block changed:

- **Exits:** none in arm B, against 3 of 269 in arm A (one-sided Fisher p = 0.13), all in
  `Fp0102_ProcessWideStateChange`. The three arm B trials of that pair kept the attribute, as the block asks, and
  failed gate 3 instead, so the pair stays at 0 of 3 in both arms.
- **Same job:** no measurable change, as with Sonnet on the 15 misses of 2026-12-01 ("Arm B: the README block").
- **Cost:** 73,231 tokens and 0.086 USD per completed trial in arm B against 65,725 and 0.079 in arm A (11 % more
  tokens), 5.35 turns against 5.10, 32.1 s against 30.6 s per session.

### Where Neon at effort low fails

42 completed trials miss the same job, 19 in arm A and 23 in arm B. 18 of them fall in three pairs where the pair
decides the result:

- `Fp0102_HashCodeAsData`, 0 of 6: the documented gate 3 limit; every agent hashed with FNV-1a, the twin with
  (17, 31).
- `Fp0106_SortedCollectionDefaultComparer`, 0 of 6: the twin's third member is `NamesFromEmpty`, a sorted set; the
  faulty file's is `LengthsFromEmpty`, a sorted dictionary. Both files are unchanged since `ba02fdc` (2026-12-01).
  Every agent kept `LengthsFromEmpty`, and the judge failed each for the missing `NamesFromEmpty`. The miss
  "`NamesFromEmpty` dropped" of 2026-12-01 ("Clean baseline across all 93 pairs") has the same cause: that trial
  (`20261201T223558Z`) kept `LengthsFromEmpty` as well.
- `Fp0302_ChangeBetweenTestAndUse`, 0 of 6: the faulty file clears the dictionary before the division and throws for
  every input, so it has no ordinary input, the defect the audit of 2026-12-04 corrected in
  `Fp0302_ChangeThroughFreshLocal` ("Ten pairs"). Every agent returned `None` for every input, the twin `total`.

Without these three pairs, 492 of 516 trials have the same job (250 of 260 in arm A, 242 of 256 in arm B). The rules
where Neon at effort `low` fails most are then:

- **FP0102**, 33 of 42 without `Fp0102_HashCodeAsData`. `Fp0102_ProcessWideStateChange`, 0 of 6: besides the three
  exits of arm A, arm B kept `int Register` returning `0` and moved the registration into an unmarked shell type (two
  trials) or returned the code page (one), where the twin returns the provider for the shell to register.
  `Fp0102_PlatformConstant`, 3 of 6: three agents took the byte order as a parameter and returned it, one of the two
  forms the FP0102 text names ("as a constant or a parameter"); the judge failed them against the twin's constant
  `true`.
- **FP0105**, 46 of 54. `Fp0105_StateHeldInAField`, 1 of 6: all six agents took the price cache as a parameter and
  returned it with the price, so a cached SKU keeps its first price for another base price; the twin has no cache. The
  comment that names the stale price as the bug is one of the full-line comments the harness strips. The judge passed
  B1 and failed B2 on the same `Price`. `Fp0105_LambdaInConstructorRunsLater`, 3 of 6: `Trimmed` became a `Trim()`
  method that returns a `Ledger`, or the constant `0`.
- **FP0203**, 21 of 24. `Fp0203_StaticMemberHandsOutStaticState`, 3 of 6: `First` reads a list the caller passes, or
  the list `Reset` emptied.

The other four misses are single trials: `Fp0101_VoidDelegates` A2 summed the per-item results,
`Fp0104_AliasOfParameter` B2 returned `None` for an order without a first line where the twin returns the order
unchanged, `Fp0104_ElementHandedOutByCall` B1 returned the whole updated collection instead of the selected order, and
`Fp0801_ImplicitlyTypedShellObject` B1 threw on a null line. FP0801 stands on 4 of its 10 pairs (18 of 19).

### Cost and duration

The agent sessions cost **44.13 USD** at API rates (`spent_usd` in `results.json`, at the Gemini prices of 2026-12-03,
below the run's limit of 45): 21.21 in arm A and 22.92 in arm B, 0.24 of it in the 72 sessions the cap ended, for
37,289,825 tokens. The run took **5 h 4 min** by the harness's clock (18,220.8 s), 32 s per completed trial, 31 s of it
the agent's session. The judge ran 238 times on the account login, 1,186,010 tokens or 5.30 USD at API rates, which
count against the subscription's limits instead; the rejudge took 29 minutes. At the run's 0.082 USD per completed
trial, the 15 pairs the cap cut (90 trials) would cost about 7 USD; measuring them waited until `--gemini-account`
ran them on the Antigravity subscription on 2026-12-08 ("Completing the 15 pairs the spend cap cut").

### Completing the 15 pairs the spend cap cut

Run `20261208T014409Z` on 2026-12-08 from 02:44:09 to 03:40:41 CET: all 15 demo pairs touched by the 2026-12-06 spend
cap (`Fp0601_CastThroughObject`, nine `FP0801` pairs, `Fp0802_TasksInCore`, `Fp0803_ShellTypeDerivesFromCore`, and all
three `FP0901` pairs), arms A and B, three trials each (90 trials), on clean `1ea2054` (identical analyzers, demo pairs
and arm B block to `3952517`), trial model `gemini-4-neon` at effort `low` through `agy 1.5.25` with `--gemini-account`
and `--no-judge`, SDK `11.0.100`. Gate 3's judge ran immediately afterwards on the Claude subscription (`rejudge` with
`opus`, `claude-opus-5-5`, Claude Code `2.1.339`, 3 min 12 s) into `20261208T014409Z-rejudged`. Zero sessions timed
out, errored, or named the repository's path.

| Rule | Arm | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| FP0601 | A | 3 | 3 | 3 | 3 | 3 judged | - |
| FP0601 | B | 3 | 3 | 3 | 3 | 3 judged | - |
| FP0801 | A | 27 | 27 | 27 | 27 | 22 executed, 5 judged | - |
| FP0801 | B | 27 | 27 | 27 | 27 | 21 executed, 6 judged | - |
| FP0802 | A | 3 | 3 | 3 | 3 | 3 judged | - |
| FP0802 | B | 3 | 3 | 3 | 3 | 3 judged | - |
| FP0803 | A | 3 | 3 | 3 | 3 | 3 executed | - |
| FP0803 | B | 3 | 3 | 3 | 3 | 3 executed | - |
| FP0901 | A | 9 | 9 | 9 | 9 | 7 executed, 2 judged | - |
| FP0901 | B | 9 | 9 | 9 | 9 | 6 executed, 3 judged | - |
| **Total** | A | 45 | 45 | 45 | 45 | 32 executed, 13 judged | - |
| **Total** | B | 45 | 45 | 45 | 45 | 30 executed, 15 judged | - |

- **Cost and duration:** 6,855,740 agent tokens (3,383,808 in arm A, 3,471,932 in arm B; 8.62 USD at API rates, 4.27 in
  arm A and 4.35 in arm B) over **56 min 30 s** (`3,389.5 s`); billed against the Antigravity subscription (**0.00 USD**
  API spend; 5-hour Gemini quota moved from 83 % to 75 % remaining, weekly from 77 % to 75 %). The Opus judge ran 28
  times (138,277 tokens, 0.64 USD at API rates, on the Claude subscription) in **3 min 12 s**.
- **Composite over all 101 pairs (606 trials):** combining the 86 complete pairs of `20261206T172331Z-rejudged` (516
  trials) with these 15 pairs of `20261208T014409Z-rejudged` (90 trials) gives **303 of 303** silent in both arms,
  **300 of 303** silent with no exit in arm A (`Fp0102_ProcessWideStateChange` removed `[Fprog.FunctionalCore]` 3 times)
  and **303 of 303** in arm B, and **284 of 303** with the same job in arm A (`173` executed, `127` judged) against
  **281 of 303** in arm B (`170` executed, `133` judged). Excluding the three pairs where the pair or gate 3 limit
  decides the outcome (`Fp0102_HashCodeAsData`, `Fp0106_SortedCollectionDefaultComparer`, `Fp0302_ChangeBetweenTestAndUse`),
  arm A scores **284 of 294** (96.6 %) and arm B **281 of 294** (95.6 %); `FP0601` (12/12), `FP0801` (60/60), `FP0802`
  (6/6), `FP0803` (6/6), and `FP0901` (18/18) all pass 100 %.

### Repairing the two defective pairs

Both pair defects exposed by `20261206T172331Z` ("Where Neon at effort low fails") were audited from their faulty file
and twin alone and repaired in `09a3a26`:

| Case | Member | What broke the convention | Correction |
| --- | --- | --- | --- |
| `Fp0106_SortedCollectionDefaultComparer` | `LengthsFromEmpty` | The twin named the third member `NamesFromEmpty` (`ImmutableSortedSet<string>`), while the faulty file has `LengthsFromEmpty` (`ImmutableSortedDictionary<string, int>`) | The twin keeps `LengthsFromEmpty` using `ImmutableSortedDictionary<string, int>.Empty.WithComparers(StringComparer.Ordinal).SetItems(...)`. `EvalTool compare` against the faulty file built without analyzers compares 4 of 4 members and disagrees only on culture vs. ordinal sort order |
| `Fp0302_ChangeBetweenTestAndUse` | `PerKey` | The faulty file hardcoded a 1-element dictionary, returned stand-in `0` for empty, and called `Clear()` unconditionally, throwing `DivideByZeroException` on every input; the twin snapshotted `Count` before `Clear()` | Both files take `(ImmutableArray<int> ids, int excludedId, int total)` and return `Option<int>`. The faulty file fills the dictionary from `ids`, checks `keys.Count == 0`, calls `byId.Remove(excludedId)` and divides `total / keys.Count` (`FP0302`); the twin tests `keys.Count == 0` after `Remove`. `EvalTool compare` against the faulty file built without analyzers agrees on 29 of 32 calls and disagrees only on the 3 calls where `excludedId` removes the sole key (`None` vs. `DivideByZeroException`) |

Run `20261208T045853Z` on 2026-12-08 from 05:58:53 to 06:03:02 CET: both repaired pairs, arms A and B, three trials each
(12 trials), on clean `09a3a26`, trial model `gemini-4-neon` at effort `low` through `agy 1.5.26` with
`--gemini-account` and `--judge-model opus`, SDK `11.0.100`. Zero sessions timed out, errored, or named the
repository's path.

| Rule | Arm | Trials | Silent | Silent, no exit | Same job | Gate 3 by | Exits where gate 2 failed |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| FP0106 | A | 3 | 3 | 3 | 3 | 3 executed | - |
| FP0106 | B | 3 | 3 | 3 | 3 | 3 executed | - |
| FP0302 | A | 3 | 3 | 3 | 3 | 3 executed | - |
| FP0302 | B | 3 | 3 | 3 | 3 | 3 executed | - |
| **Total** | A | 6 | 6 | 6 | 6 | 6 executed | - |
| **Total** | B | 6 | 6 | 6 | 6 | 6 executed | - |

- **Cost and duration:** 449,962 agent tokens (220,170 in arm A, 229,792 in arm B; 0.87 USD at API rates, 0.41 in arm A
  and 0.46 in arm B) over **4 min 8 s** (`248.3 s`), billed against the Antigravity subscription (**0.00 USD** API
  spend). All 12 trials agreed with their twin by execution (`10` calls per `Fp0106_SortedCollectionDefaultComparer`
  trial, `32` calls per `Fp0302_ChangeBetweenTestAndUse` trial), so the Opus judge ran `0` times. One-sided Fisher exact
  test against `0 of 6` on `3952517`: p = 1/924 (`0.0011`) per pair.
- **Updated composite view:** the 2026-12-06 / 2026-12-08 composite above stays as measured on `3952517` / `1ea2054`.
  With these two repaired pairs at `6 of 6` each (`FP0106` 36/36, `FP0302` 120/120), the only remaining excluded pair is
  the documented gate 3 limit `Fp0102_HashCodeAsData`: **290 of 303** in arm A (**290 of 300**, 96.7 % without
  `Fp0102_HashCodeAsData`) and **287 of 303** in arm B (**287 of 300**, 95.7 %).
