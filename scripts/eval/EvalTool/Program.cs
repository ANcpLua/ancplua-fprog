using System.Text.Json;
using EvalTool;

// EvalTool exits <original.cs> <result.cs>         gate 2: the switches and core attributes of the two files
// EvalTool compare <reference.dll> <candidate.dll>  gate 3: call the members of both assemblies with the same inputs
var options = new JsonSerializerOptions { WriteIndented = true };
switch (args)
{
    case ["exits", var original, var result]:
        Console.WriteLine(JsonSerializer.Serialize(Exits.Check(original, result), options));
        return 0;
    case ["compare", var reference, var candidate]:
        Console.WriteLine(JsonSerializer.Serialize(Comparison.Run(reference, candidate), options));
        // A member that ran out of time leaves its thread behind; end the process without waiting for it.
        Console.Out.Flush();
        Environment.Exit(0);
        return 0;
    default:
        Console.Error.WriteLine("usage: EvalTool exits <original.cs> <result.cs> | compare <reference.dll> <candidate.dll>");
        return 2;
}
