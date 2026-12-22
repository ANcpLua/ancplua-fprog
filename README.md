# ANcpLua.Fprog.Analyzers

Three Roslyn rules for C# 15 `union` types and `closed` classes. When a case is added, the build shows every place
that has to deal with it. The rules make sure that no place hides from that.

```xml
<PackageReference Include="ANcpLua.Fprog.Analyzers" Version="1.0.0" PrivateAssets="all" />
```

## Rules

| Rule | Reports | Write instead |
| --- | --- | --- |
| FP0501 | An arm or label that would also take a case added later: `_`, `default:`, `var x`, `object`, `not Cat`, in any spelling | The cases it stands for. The message lists them, ready to paste |
| FP0502 | A `switch` statement with no label for a case. The compiler checks only `switch` expressions (CS8509) | A label for the case, with an empty body where nothing is to do |
| FP0404 | A union made by `default` or `new()`. It holds no case, so a switch that names every case throws on it | One of the cases, or `Pet?` and `null` for nothing |

```csharp
public union Pet(Cat, Dog, Fish);

static string Sound(Pet pet) => pet switch
{
    Cat => "meow",
    _ => "",   // FP0501: A case added to 'Pet' later would land here unnoticed. Write what it stands for: Dog or Fish.
};
```

Not reported, because nothing goes unnoticed there:

- an arm that throws
- an arm with a `when` guard: the compiler still asks for an arm that takes the rest
- `pet is Cat`: it asks for one case and means one
- a switch over something else, such as a pair of unions or an `object`
- `default` for an `out` parameter

The rules are warnings and run in every project that references the package, .NET 11 SDK 11.0.100 or later.
`dotnet_diagnostic.FP0501.severity = none` in `.editorconfig` switches one off.
