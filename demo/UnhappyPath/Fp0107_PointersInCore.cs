namespace Demo.Fp0107_PointersInCore;

[Fprog.FunctionalCore]
public static class Cells
{
    public static int Sum(int[] values)
    {
        unsafe // expect: FP0107
        {
            fixed (int* start = values) // expect: FP0107, FP0107
                return SumRange(start, values.Length);
        }
    }

    private static unsafe int SumRange(int* start, int length) // expect: FP0107, FP0107
    {
        var total = 0;
        for (var i = 0; i < length; i++)
            total += start[i];
        return total;
    }

    public static unsafe int Copy(int value) => *(&value); // expect: FP0107, FP0107

    public static unsafe bool IsEmpty(int[] values) // expect: FP0107
    {
        fixed (int* start = values) // expect: FP0107, FP0107
            return start == null;
    }
}
