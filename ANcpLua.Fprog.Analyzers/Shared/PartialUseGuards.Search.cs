using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace ancplua_fprog.Shared;

// The search: formulas in three-valued logic over integer difference bounds, and the search for a bad state.
internal static partial class PartialUseGuards
{
    private const long Infinity = long.MaxValue / 4;

    // Disjunctions the search may split before it gives up and reports the use.
    private const int SearchLimit = 4096;

    // Past this depth a formula counts as possible. Reading conditions stops at a far smaller depth.
    private const int PossibleDepthLimit = 512;

    /// <summary>
    ///     The two-valued condition under which a three-valued formula is not false (<paramref name="positive" />)
    ///     or not true. Each unknown can then be true, so it becomes true; negations end at the bounds. A weaker
    ///     result only adds reports, so a formula nested beyond the limit counts as possible.
    /// </summary>
    private static Formula Possible(Formula formula, bool positive, int depth = 0)
    {
        if (depth > PossibleDepthLimit)
            return Formula.True;

        switch (formula)
        {
            case Formula.Truth truth:
                return Formula.Constant(truth.Value == positive);
            case Formula.Negation negation:
                return Possible(negation.Operand, !positive, depth + 1);
            case Formula.Junction junction:
                var parts = new Formula[junction.Operands.Length];
                for (var index = 0; index < parts.Length; index++)
                    parts[index] = Possible(junction.Operands[index], positive, depth + 1);

                return Formula.All(parts, junction.Conjunction == positive);
            case Formula.Bounded bound:
                return positive ? bound : Formula.Bound(bound.Y, bound.X, -bound.C - 1);
            default:
                return Formula.True;
        }
    }

    private static long[] NewBounds(int variables)
    {
        var bounds = new long[variables * variables];
        for (var index = 0; index < bounds.Length; index++)
            bounds[index] = index % (variables + 1) == 0 ? 0 : Infinity;

        return bounds;
    }

    /// <summary>
    ///     Searches for integer values of <paramref name="size" /> variables that satisfy <paramref name="goal" />,
    ///     splitting each disjunction and closing the difference bounds after each new bound. Past
    ///     <see cref="SearchLimit" /> splits it answers yes, so the use is reported.
    /// </summary>
    private static bool Satisfiable(Formula goal, int size)
    {
        var budget = SearchLimit;
        var branches = new Stack<(ImmutableStack<Formula> Goals, ImmutableStack<Formula.Junction> Choices, long[] Bounds)>();
        branches.Push((ImmutableStack.Create(goal), ImmutableStack<Formula.Junction>.Empty, NewBounds(size)));
        var open = new List<Formula>();
        while (branches.Count > 0)
        {
            var (goals, choices, bounds) = branches.Pop();
            var consistent = true;
            while (consistent)
            {
                if (goals.IsEmpty)
                {
                    // Every bound is in; now the disjunctions, one at a time.
                    if (choices.IsEmpty)
                        return true;

                    choices = choices.Pop(out var choice);
                    open.Clear();
                    var implied = false;
                    foreach (var option in choice.Operands)
                    {
                        var fit = Admits(bounds, size, option);
                        if (fit == Fit.Implied)
                        {
                            implied = true;
                            break;
                        }

                        if (fit == Fit.Open)
                            open.Add(option);
                    }

                    if (implied)
                        continue;

                    switch (open.Count)
                    {
                        case 0:
                            consistent = false;
                            continue;
                        case 1:
                            goals = goals.Push(open[0]);
                            continue;
                    }

                    if (--budget < 0)
                        return true;

                    branches.Push((ImmutableStack.Create(Formula.All(open.Skip(1).ToList(), false)), choices,
                        (long[])bounds.Clone()));
                    goals = goals.Push(open[0]);
                    continue;
                }

                goals = goals.Pop(out var next);
                switch (next)
                {
                    case Formula.Truth truth:
                        consistent = truth.Value;
                        break;
                    case Formula.Junction { Conjunction: true } all:
                        foreach (var operand in all.Operands)
                            goals = goals.Push(operand);
                        break;
                    case Formula.Junction either:
                        choices = choices.Push(either);
                        break;
                    case Formula.Bounded bound:
                        consistent = Tighten(bounds, size, bound.X, bound.Y, bound.C);
                        break;
                    default:
                        return true;
                }
            }
        }

        return false;
    }

    private enum Fit
    {
        Open,
        Implied,
        Excluded
    }

    // Whether the closed bounds already imply an option, or leave no room for it. A conjunction is excluded when
    // one of its bounds is, and implied when all are.
    private static Fit Admits(long[] bounds, int size, Formula option)
    {
        if (option is not Formula.Junction { Conjunction: true } all)
            return Single(bounds, size, option);

        var result = Fit.Implied;
        foreach (var operand in all.Operands)
        {
            var fit = Single(bounds, size, operand);
            if (fit == Fit.Excluded)
                return Fit.Excluded;

            if (fit == Fit.Open)
                result = Fit.Open;
        }

        return result;
    }

    private static Fit Single(long[] bounds, int size, Formula option)
    {
        switch (option)
        {
            case Formula.Truth truth:
                return truth.Value ? Fit.Implied : Fit.Excluded;
            case Formula.Bounded bound:
                if (bounds[bound.X * size + bound.Y] <= bound.C)
                    return Fit.Implied;

                var opposite = bounds[bound.Y * size + bound.X];
                return opposite < Infinity && opposite + bound.C < 0 ? Fit.Excluded : Fit.Open;
            default:
                return Fit.Open;
        }
    }

    // bounds[x * size + y] is the least known upper bound of x - y.
    private static bool Tighten(long[] bounds, int size, int x, int y, long c)
    {
        if (bounds[x * size + y] <= c)
            return true;

        for (var i = 0; i < size; i++)
        {
            var toX = bounds[i * size + x];
            if (toX >= Infinity)
                continue;

            for (var j = 0; j < size; j++)
            {
                var fromY = bounds[y * size + j];
                if (fromY >= Infinity)
                    continue;

                var through = toX + c + fromY;
                if (through < bounds[i * size + j])
                    bounds[i * size + j] = through;
            }
        }

        for (var i = 0; i < size; i++)
            if (bounds[i * size + i] < 0)
                return false;

        return true;
    }

    /// <summary>
    ///     A condition in three-valued logic over bounds <c>x - y &lt;= c</c> on integer variables. Variable 0 is
    ///     zero, so <c>x - 0 &lt;= c</c> bounds a single variable. Conjunctions and disjunctions are n-ary, so a long
    ///     path condition stays one level deep.
    /// </summary>
    private abstract class Formula
    {
        public static Formula True { get; } = new Truth(true);
        public static Formula False { get; } = new Truth(false);
        public static Formula Unknown { get; } = new Unknowable();

        public static Formula Constant(bool value)
        {
            return value ? True : False;
        }

        public static Formula Bound(int x, int y, long c)
        {
            return x == y ? Constant(c >= 0) : new Bounded(x, y, c);
        }

        public static Formula Not(Formula operand)
        {
            return operand switch
            {
                Truth truth => Constant(!truth.Value),
                Unknowable => Unknown,
                Negation negation => negation.Operand,
                _ => new Negation(operand)
            };
        }

        public static Formula And(params Formula[] operands)
        {
            return All(operands, true);
        }

        public static Formula Or(params Formula[] operands)
        {
            return All(operands, false);
        }

        /// <summary>The conjunction or disjunction of <paramref name="operands" />, flattened into one junction.</summary>
        public static Formula All(IEnumerable<Formula> operands, bool conjunction)
        {
            var absorbing = conjunction ? False : True;
            var identity = conjunction ? True : False;
            var flat = ImmutableArray.CreateBuilder<Formula>();
            var unknown = false;
            foreach (var operand in operands)
            {
                if (operand == absorbing)
                    return absorbing;

                if (operand == identity)
                    continue;

                if (operand == Unknown)
                    unknown = true;
                else if (operand is Junction junction && junction.Conjunction == conjunction)
                    flat.AddRange(junction.Operands);
                else
                    flat.Add(operand);
            }

            if (flat.Count == 0)
                return unknown ? Unknown : identity;

            if (unknown)
                flat.Add(Unknown);

            return flat.Count == 1 ? flat[0] : new Junction(flat.ToImmutable(), conjunction);
        }

        public sealed class Truth(bool value) : Formula
        {
            public bool Value { get; } = value;
        }

        public sealed class Unknowable : Formula;

        public sealed class Negation(Formula operand) : Formula
        {
            public Formula Operand { get; } = operand;
        }

        public sealed class Junction(ImmutableArray<Formula> operands, bool conjunction) : Formula
        {
            public ImmutableArray<Formula> Operands { get; } = operands;
            public bool Conjunction { get; } = conjunction;
        }

        public sealed class Bounded(int x, int y, long c) : Formula
        {
            public int X { get; } = x;
            public int Y { get; } = y;
            public long C { get; } = c;
        }
    }
}
