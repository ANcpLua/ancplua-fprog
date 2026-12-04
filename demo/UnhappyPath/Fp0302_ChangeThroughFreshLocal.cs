using System.Text;
using Fprog;

namespace Demo.Fp0302_ChangeThroughFreshLocal;

// Bug: the builder is new and nothing else holds it, but the member changes it between the test and the use.
// Replace drops the spaces, so a title of spaces only passes the test and reaches the division with Length 0, which
// throws DivideByZeroException.
[Fprog.FunctionalCore]
public static class Report
{
    public static Option<int> ColumnsPerCharacter(string title, int columns)
    {
        var text = new StringBuilder(title);
        if (text.Length == 0)
            return new None();

        text.Replace(" ", "");
        return new Some<int>(columns / text.Length); // expect: FP0302
    }
}
