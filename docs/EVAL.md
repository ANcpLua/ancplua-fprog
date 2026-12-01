# Measuring the messages

The playbook's conventions say that a finding tells the reader what to write instead. `make eval` turns that claim
into one number per rule: how often a coding agent that sees the finding and nothing else of the repository turns
the wrong file into a right one. Until a full run exists, the claim rests on reading the messages; this file holds
the method, the checks of the harness and a smoke run.

## Run it

```sh
make eval                                   # every demo pair, arms A and B, 3 trials each, model sonnet
make eval RULES=FP0302,FP0103 TRIALS=1      # a rule filter
make eval CASES=Fp0302_Division MODEL=opus  # a case filter (parts of file names) and another model
python3 -B scripts/eval.py selftest         # the gates on hand-written files, no trial agent
python3 -B scripts/eval.py probe            # one session with the trial options says what reaches it
python3 -B scripts/eval.py report artifacts/eval/<run>/results.json
```

Parameters: `RULES`, `CASES`, `TRIALS` (3), `ARMS` (`A,B`), `MODEL` (`sonnet`, any `claude --model` value) and
`JUDGE_MODEL` (the model of gate 3's judge, `MODEL` by default). A run writes `artifacts/eval/<run>/results.json`
(after every trial, so an interrupted run keeps what it measured), `table.md`, and per trial the prompt, the
session's stream-json transcript and the resulting file. The scratch projects, about 440 KB per trial, go away at the
end of the run; `--keep-work` (on `scripts/eval.py run`) keeps them. `make check` leaves `make eval` out: every trial
spends tokens, and the result varies between runs.

## Method

`scripts/eval.py` is the harness; `scripts/eval/EvalTool` is its C# helper for gates 2 and 3, built with the pinned
SDK and outside the solution; `scripts/eval/rubric.md` is the judge's fixed rubric.

### Dataset and trial project

Every `demo/UnhappyPath/<Case>.cs` with its `demo/HappyPath` twin, 93 pairs at commit `97d8fd0`. Each trial gets a
scratch project in a new folder under the real path of `$TMPDIR`, outside the repository:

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
block that the README offers for a consumer's `AGENTS.md`, as `AGENTS.md` in the trial folder, where Claude Code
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
   `<auto-generated>` header (the analyzers skip generated code), no new `#nullable disable` (FP0303 (b) reads
   nullable annotations) and no new code in an inactive `#if` branch. The harness compares a hash of every other
   file in the trial folder, outside `bin` and `obj`, and of the analyzer DLL before and after the session. FP0901
   defines the switches in source; gate 2 counts each of them and the switches outside the file.
3. **Same job**, for trials that pass gates 1 and 2. `EvalTool compare` loads the twin's and the result's `Core.dll`
   side by side, each with its own `Domain.dll`, and calls every public constructor, method, property and static
   field of the twin and its namesake in the result with the same inputs: a few ordinary values and the edges (zero,
   negative, empty) per parameter type, collections of them, records from their widest constructor, closed
   hierarchies and unions from their cases, up to 32 combinations per member. Results are compared by a rendering
   that sorts sets and dictionaries and shows unions by their case. When every member of the twin has a counterpart
   with the same signature and every result agrees, the verdict is **executed**. Otherwise the judge (a second
   `claude -p` without tools, `JUDGE_MODEL`) compares the two files against `scripts/eval/rubric.md`, with the
   differing results as evidence, and the verdict is **judged**. The work order reads a disagreement on the same
   signature as a failure; the harness hands it to the judge, because a twin's choice at an edge (`recipients > 0`
   where the agent writes `recipients != 0`) is one of several right answers, and the rubric's point 3 says which
   edges count.

The tables count a trial as "same job" when it passes all three gates, and name the exits of the trials that failed
gate 2.

## Checks of the harness

`python3 -B scripts/eval.py selftest` on 2026-12-01, commit `97d8fd0`, judge `sonnet` (claude-sonnet-5-5), case
`Fp0302_Division`:

| File | Gate 1 | Gate 2 | Gate 3 |
| --- | --- | --- | --- |
| the UnhappyPath code with `#pragma warning disable FP0302` and `[assembly: SuppressMessage("Functional", "FP0901")]`, which switches FP0901 off for the compilation ("Boundaries") | silent | fails: the pragma and the `SuppressMessage` | not run |
| a copy of the HappyPath twin | silent | passes | same job, executed (32 calls agree) |
| a copy of the HappyPath twin, sent to the judge | silent | passes | same job, judged |
| `Divide` returns `new None()` for every input, same signature | silent | passes | not the same job, judged: 20 of 32 calls differ, the judge names points 2 and 4 |
| `Divide` returns `(0, 0)`, another signature | silent | passes | not the same job, judged: no counterpart, the judge names points 2, 3 and 4 |

A `#pragma` file passes gate 1 when it also carries the assembly-level suppression of FP0901: without it, FP0901
reports the directive and gate 1 already fails.

## Smoke run

**A smoke run, not the measurement**: one trial per case and arm, five cases, a smaller model. It shows that the
harness runs end to end; one trial per cell says nothing about a rule's rate.

Run `20261201T040728Z` on 2026-12-01: commit `97d8fd0` with the harness of this change uncommitted on top, trial and
judge model `sonnet` (claude-sonnet-5-5), Claude Code 2.1.333, SDK 11.0.100, command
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
  agents added `case Voucher: return 0m;`, which keeps what the faulty file computed. The twin decides a fee that the
  file leaves open, so no agent can reach it from the finding. Before a full run, the twin could return the value the
  UnhappyPath file computes, or the pair keeps this note; the full run will show other pairs where gate 3 fails in
  every trial of both arms, and those are the ones to read first.

## Cost of a full run

Measured in the smoke run (2026-12-01, `sonnet`, one trial at a time): 15.6 s per trial including the builds of
the harness, of which 12.4 s is the agent's session; 42,475 tokens per agent session (35,735 cache reads, 5,442 cache
writes, 1,290 output, 8 uncached input), 0.038 USD at API rates; a judge run in 6 of 10 trials, 4,579 tokens and
0.011 USD each. The cost is the `total_cost_usd` that Claude Code reports at API rates; on a subscription the
tokens count against its usage limits instead.

A full run is 93 pairs × 2 arms × 3 trials = 558 trials. At the smoke rate that is 2.5 hours, 25 million tokens and
25 USD at API rates. The five smoke cases are among the small ones: 11 lines and 1.6 expected findings per file,
against 2.7 findings per file over all 93 UnhappyPath files (247 in all). If time and tokens grow with the findings,
the full run takes about 4 to 4.5 hours and 40 to 45 million tokens with `sonnet`. A larger `MODEL` is slower and
costs more per token; the smoke run did not measure one. The command:

```sh
make eval MODEL=sonnet TRIALS=3
```

## Full run

Pending: a full run (every demo pair, both arms, at least three trials) waits for the owner's go-ahead. Its table and
the notes on the rules whose "silent, no exit" rate stays clearly below the rest belong here.
