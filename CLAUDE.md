# ancplua-fprog

Three rules for unions ([README.md](README.md)), for the agents that work on nami. Alexander decided on 2026-12-22:
a rule that is not active in nami is deleted, and what helps an agent decides, not a catalog.

- `UnionCases.cs` is the model. A pattern is a tree of about ten kinds of node, and each kind has one answer: does it
  take this case, null, or a case that does not exist yet? A wrong report is a wrong answer there. A second place that
  knows a spelling is how the version before this one grew to 19,000 lines and was never finished.
- `EverySwitchTests` writes every pattern of two steps, adds a case to the union and runs the program: what it answers
  is the truth, and the rules have to say the same. To claim a bug, add its pattern to the lists and see that test fail.
- `RuleTests` holds what those switches do not vary. `consumer.sh` builds a project against the packed package.
- Side effects and purity are `ref effects` in RefTrace: it reads the compiled program, where one thing has one spelling.
  The 24 rules that tried it in source are on the branch `release/0.18.0`. In nami's 25 types without I/O or async they
  reported 123 places on 2026-12-22, and none was a bug.
- Roslyn stays at the version of the SDK in `global.json` and of Rider (`ANcpLua.Fprog.Analyzers.csproj` says why).

Done means `dotnet test --solution ancplua-fprog.slnx -c Release` and `./consumer.sh` pass. Work goes to `main`.
A release: raise `VersionPrefix` and the version in the README, push `main`, then push the tag `v<version>`. The tag
publishes to nuget.org through `.github/workflows/check.yml`; nuget.org trusts that file name and the environment `nuget`.
