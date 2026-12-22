using System.Text;
using Fprog;

namespace Demo.Fp0302_ChangeThroughFreshLocal;

// Correct: the length is tested after Replace changed it, so a title of spaces only gives None, as an empty title does.
[Fprog.FunctionalCore]
public static class Report
{
    public static Option<int> ColumnsPerCharacter(string title, int columns)
    {
        var text = new StringBuilder(title);
        text.Replace(" ", "");
        return text.Length == 0 ? new None() : new Some<int>(columns / text.Length);
    }
}
