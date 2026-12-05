using System;
using System.Collections.Generic;

namespace Demo.Fp0105_LambdaInConstructorRunsLater;

// Bug: the lambda is written in the constructor and runs on the first read of Trimmed, long after construction. It
// empties the entries that First reads, so a caller that tested First() before sees -1 afterwards.
[Fprog.FunctionalCore]
public sealed class Ledger
{
    private readonly List<int> _entries = [1, 2, 3]; // expect: FP0203
    private readonly Lazy<int> _trimmed;

    public Ledger()
    {
        _trimmed = new Lazy<int>(() =>
        {
            _entries.Clear(); // expect: FP0105
            return 0;
        });
    }

    public int Trimmed => _trimmed.Value; // expect: FP0105, FP0302

    public int First() => _entries.Count > 0 ? _entries[0] : -1;
}
