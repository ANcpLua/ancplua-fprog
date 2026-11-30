using System.Text;

namespace Demo.Fp0302_ChangeThroughFreshLocal;

// Correct: the width is read once, tested and used; clearing the builder afterwards does not change it.
[Fprog.FunctionalCore]
public static class Report
{
    public static int ColumnsPerCharacter(string title, int columns)
    {
        var text = new StringBuilder(title);
        var width = text.Length;
        text.Clear();
        return width == 0 ? 0 : columns / width;
    }
}
