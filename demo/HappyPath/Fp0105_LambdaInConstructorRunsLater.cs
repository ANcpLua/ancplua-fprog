using System;
using System.Collections.Immutable;

namespace Demo.Fp0105_LambdaInConstructorRunsLater;

// Correct: the lambda computes a new, trimmed list when asked; the entries stay as constructed.
[Fprog.FunctionalCore]
public sealed class Ledger
{
    private readonly ImmutableList<int> _entries = [1, 2, 3];
    private readonly Lazy<ImmutableList<int>> _trimmed;

    public Ledger() => _trimmed = new Lazy<ImmutableList<int>>(() => _entries.Clear());

    public int Trimmed => _trimmed.Value.Count;

    public int First() => _entries.Count > 0 ? _entries[0] : -1;
}
