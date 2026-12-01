; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

 Rule ID | Category   | Severity | Notes
---------|------------|----------|----------------------------------------------------------------------------
 FP0304  | Functional | Error    | Create an empty ImmutableArray<T> with [] or ImmutableArray<T>.Empty
 FP0405  | Functional | Error    | Return a union instead of a flag tuple
 FP0901  | Functional | Error    | Switch rules off in .editorconfig, not in the source of the functional core

### Changed Rules

 Rule ID | New Category | New Severity | Old Category | Old Severity | Notes
---------|--------------|--------------|--------------|--------------|------------------------------------------------------------------------------
 FP0101  | Functional   | Error        | Functional   | Warning      | Return a value in place of void in the functional core
 FP0102  | Functional   | Error        | Functional   | Warning      | Take every input of the functional core as an argument
 FP0103  | Functional   | Error        | Functional   | Warning      | Return every output as part of the result in the functional core
 FP0104  | Functional   | Error        | Functional   | Warning      | Return a changed copy instead of writing through a parameter
 FP0105  | Functional   | Error        | Functional   | Warning      | Keep state as constructed and return a new instance
 FP0106  | Functional   | Error        | Functional   | Warning      | Pass the culture or comparer explicitly
 FP0107  | Functional   | Error        | Functional   | Warning      | Use spans in place of pointers and unsafe code in the functional core
 FP0201  | Functional   | Error        | Functional   | Warning      | Keep fields and primary-constructor parameters immutable in the functional core
 FP0202  | Functional   | Error        | Functional   | Warning      | Use init or get-only properties in the functional core
 FP0203  | Functional   | Error        | Functional   | Warning      | Hold immutable collections in the functional core
 FP0301  | Functional   | Error        | Functional   | Warning      | Return failures as values in the functional core
 FP0302  | Functional   | Error        | Functional   | Warning      | Use total operations in the functional core
 FP0303  | Functional   | Error        | Functional   | Warning      | Represent missing results explicitly in the functional core
 FP0401  | Functional   | Error        | Functional   | Warning      | Declare a core class sealed, static or closed
 FP0403  | Unions       | Warning      | Functional   | Warning      | Declare a closed class case sealed or closed
 FP0404  | Unions       | Warning      | Functional   | Warning      | Construct a union from a case
 FP0501  | Unions       | Warning      | Functional   | Warning      | Write one arm or label per union case instead of a catch-all
 FP0502  | Unions       | Warning      | Functional   | Warning      | Handle every case of a union in a switch statement
 FP0503  | Unions       | Warning      | Functional   | Warning      | Match union cases in a switch
 FP0601  | Functional   | Error        | Functional   | Warning      | Work through the static type instead of testing the runtime type
 FP0701  | Functional   | Error        | Functional   | Warning      | Capture a variable that is assigned once, or pass the value in
 FP0801  | Functional   | Error        | Functional   | Warning      | Keep Shell types and locks outside the functional core
 FP0802  | Functional   | Error        | Functional   | Warning      | Keep asynchronous work outside the functional core
 FP0803  | Functional   | Error        | Functional   | Warning      | Keep implementations of core types in the functional core
