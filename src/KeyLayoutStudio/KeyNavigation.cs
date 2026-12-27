using KeyLayout.Core;

namespace KeyLayoutStudio;

internal enum Direction { Up, Down, Left, Right, Home, End }

internal readonly record struct KeyPosition(Key Key, double Row, double Center)
{
    internal Key Move(IEnumerable<KeyPosition> positions, Direction direction)
    {
        double best = double.PositiveInfinity;
        Key choice = Key;
        foreach (var position in positions)
        {
            double x = position.Center - Center;
            double y = position.Row - Row;
            double cost = direction switch
            {
                Direction.Home when Math.Abs(y) < 0.51 => x,
                Direction.End when Math.Abs(y) < 0.51 => -x,
                Direction.Up => Score(-y, x),
                Direction.Down => Score(y, x),
                Direction.Left => Score(-x, y),
                Direction.Right => Score(x, y),
                _ => double.PositiveInfinity
            };
            if (cost >= best) continue;
            choice = position.Key;
            best = cost;
        }
        return choice;
    }

    private static double Score(double forward, double sideways) =>
        forward < 0.48 ? double.PositiveInfinity : forward + 2.5 * Math.Abs(sideways);
}
