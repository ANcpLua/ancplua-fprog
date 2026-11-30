using System.Text;

namespace Demo.Fp0302_ChangeThroughFreshLocal;

// Bug: the builder is new and nothing else holds it, but the member empties it between the test and the use.
// Clear sets Length to 0, so the division throws DivideByZeroException.
[Fprog.FunctionalCore]
public static class Report
{
    public static int ColumnsPerCharacter(string title, int columns)
    {
        var text = new StringBuilder(title);
        if (text.Length == 0)
            return 0;

        text.Clear();
        return columns / text.Length; // expect: FP0302
    }
}
