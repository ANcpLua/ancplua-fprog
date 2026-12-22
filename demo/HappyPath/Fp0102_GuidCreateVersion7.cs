using System;

namespace Demo.Fp0102_GuidCreateVersion7;

// Correct: the shell creates the id once and passes it in; a retry with the same id gives the same order. Creating
// an id from the clock and random bits is the shell's job, so the core keeps no generator of its own.
[Fprog.FunctionalCore]
public static class Orders
{
    public static (Guid Id, string Sku) Create(Guid id, string sku) => (id, sku);
}
