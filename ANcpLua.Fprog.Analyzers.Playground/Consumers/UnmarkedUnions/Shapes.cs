namespace UnmarkedUnions;

// No type here carries the attribute. The union rules run on every union and report warnings by default, so
// `dotnet build` succeeds and shows the switch statement that misses Square.
public closed record Shape;

public sealed record Circle(double Radius) : Shape;

public sealed record Square(double Side) : Shape;

public static class Geometry
{
    public static double Area(Shape shape)
    {
        switch (shape) // expect: FP0502
        {
            case Circle circle:
                return Math.PI * circle.Radius * circle.Radius;
        }

        return 0;
    }
}
