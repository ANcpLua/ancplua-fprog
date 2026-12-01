using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Fprog;

namespace Demo.Fp0302_MethodGroup;

// Correct: a text that is no number gives None, and so does an empty sequence for Head.
[Fprog.FunctionalCore]
public static class Quantities
{
    public static Option<ImmutableArray<int>> All(ImmutableArray<string> texts)
    {
        var numbers = ImmutableArray.CreateBuilder<int>(texts.Length);
        foreach (var text in texts)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
                return new None();

            numbers.Add(number);
        }

        return new Some<ImmutableArray<int>>(numbers.ToImmutable());
    }

    public static Func<string, Option<int>> Parser() => Parse;

    public static Func<IEnumerable<int>, Option<int>> Head() => First;

    private static Option<int> Parse(string text)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            ? new Some<int>(number)
            : new None();

    private static Option<int> First(IEnumerable<int> values)
    {
        foreach (var value in values)
            return new Some<int>(value);

        return new None();
    }
}
