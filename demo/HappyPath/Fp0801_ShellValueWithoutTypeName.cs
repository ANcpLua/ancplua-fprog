namespace Demo.Edge
{
    // Correct: the cursor and the callback compute from their arguments alone, so they are marked as core types and
    // the core may use them. The cursor holds nothing to dispose, so it implements no IDisposable.
    [Fprog.FunctionalCore]
    public delegate int Read();

    [Fprog.FunctionalCore]
    public sealed class Cursor
    {
        public int this[int index] => index;
        public static int operator +(Cursor cursor, int n) => n;
        public System.Collections.Generic.List<int>.Enumerator GetEnumerator() => new System.Collections.Generic.List<int> { 1 }.GetEnumerator();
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
    [Fprog.FunctionalCore]
    public static class Report
    {
        public static int Read()
        {
            var cursor = Trusted.CursorSource.Open();
            var callback = Trusted.CursorSource.Callback();
            int total = cursor[0] + (cursor + 1);

            foreach (var entry in cursor)
                total += entry;

            return total + callback();
        }

        private static object Wrap(object value) => value;

        public static object Pass() => Wrap(Trusted.CursorSource.Open());
    }
}
