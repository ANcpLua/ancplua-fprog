namespace Demo.Edge
{
    public delegate int Read();

    public sealed class Cursor : System.IDisposable
    {
        public int this[int index] => index;
        public static int operator +(Cursor cursor, int n) => n;
        public System.Collections.Generic.List<int>.Enumerator GetEnumerator() => new System.Collections.Generic.List<int> { 1 }.GetEnumerator();
        public void Dispose() { }
    }
}

namespace Demo.Trusted
{
    public static class CursorSource
    {
        public static Edge.Cursor Open() => new();
        public static Edge.Read Callback() => () => 1;
    }
}

namespace Demo.Fp0801_ShellValueWithoutTypeName
{
    using System.Collections.Immutable;
    using System.Linq;

    // Correct: the cursor is a resource of the shell, so the shell reads it, runs the callback and disposes the
    // cursor; the core adds up the values it hands in and passes the cursor on as the object it was given.
    [Fprog.FunctionalCore]
    public static class Report
    {
        public static int Read(int first, int next, ImmutableArray<int> entries, int called)
            => first + next + entries.Sum() + called;

        private static object Wrap(object value) => value;

        public static object Pass(object cursor) => Wrap(cursor);
    }
}
