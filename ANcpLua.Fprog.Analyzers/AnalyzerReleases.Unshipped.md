; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

 Rule ID | Category   | Severity | Notes
---------|------------|----------|-------------------------------------------------------------
 FP0304  | Functional | Warning  | Do not create the default ImmutableArray<T> in the functional core
 FP0405  | Functional | Warning  | Return a union instead of a flag tuple
 FP0901  | Functional | Error    | Switch rules off in .editorconfig, not in the source of the functional core
