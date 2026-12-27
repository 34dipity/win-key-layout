using System.Numerics;

namespace KeyLayout.Tests;

[TestClass]
public sealed class GeometryTests
{
    [TestMethod]
    public void GeneratedRotatedRectanglesAgreeWithPolygonClipping()
    {
        int overlaps = 0;
        for (int seed = 0; seed < 2048; seed++)
        {
            var random = new Random(seed);
            Keycap Cap(Key key) => new(key, null, random.NextDouble() * 5, random.NextDouble() * 5,
                0.5 + random.NextDouble() * 4, 0.5 + random.NextDouble() * 4, random.Next(-180, 181));
            var a = Cap(Key.A);
            var b = Cap(Key.B);
            bool intersects = IntersectionArea(a, b) > 1e-9;
            if (intersects) overlaps++;
            Assert.AreEqual(intersects, Rejected(a, b), $"Seed {seed}");
            Assert.AreEqual(intersects, Rejected(b, a), $"Order, seed {seed}");
            Assert.AreEqual(intersects, Rejected(Turn(a), Turn(b)), $"Quarter turn, seed {seed}");
            Assert.AreEqual(intersects, Rejected(Mirror(a), Mirror(b)), $"Mirror, seed {seed}");
            if (intersects) continue;
            var board = new PhysicalKeyboard("Pair", Board.Us, [a, b]);
            var json = KeyboardFile.Write(board);
            Assert.AreEqual(json, KeyboardFile.Write(KeyboardFile.Read(json)), $"Round trip, seed {seed}");
        }
        Assert.IsTrue(overlaps is > 400 and < 1648);
    }

    [TestMethod]
    [DataRow(0.889998, true)]
    [DataRow(0.889999, false)]
    [DataRow(0.89, false)]
    [DataRow(1, false)]
    public void EdgeContactRespectsTheVisibleGap(double distance, bool overlaps)
    {
        Assert.AreEqual(overlaps, Rejected(new(Key.A, null, 0, 0), new(Key.B, null, distance, 0)));
    }

    [TestMethod]
    public void RotatedKeysAtTheExtentLimitsRemainReadableAfterNormalization()
    {
        for (int angle = 1; angle < 90; angle++)
        {
            var corner = new Keycap(Key.A, null, 0, 0, Angle: angle);
            var opposite = new Keycap(Key.B, null, 47 + corner.Left, 23 + corner.Top);
            var board = new PhysicalKeyboard("Boundary", Board.Us, [corner, opposite]);
            Assert.AreEqual(48d, board.Width, 1e-8);
            Assert.AreEqual(24d, board.Height, 1e-8);
            var json = KeyboardFile.Write(board);
            Assert.AreEqual(json, KeyboardFile.Write(KeyboardFile.Read(json)), $"Angle {angle}");
        }
    }

    [TestMethod]
    [DataRow(47.0000001, 0)]
    [DataRow(0, 23.0000001)]
    public void ExcessSizeBeyondTheCoordinatePrecisionIsRejected(double x, double y)
    {
        Assert.IsTrue(Rejected(new(Key.A, null, 0, 0), new(Key.B, null, x, y)));
    }

    [TestMethod]
    public void AFullKeyCountCannotBeExtendedEvenWithFreeSpace()
    {
        var positions = Enumerable.Range(0, 256).Select(i => i == 0 ? new Keycap(Key.A, null, 0, 0)
            : new Keycap(Key.None, "Fn", i % 16, i / 16));
        var board = new PhysicalKeyboard("Grid", Board.Us, positions);
        var editor = new KeyboardEditor(board);
        Assert.Throws<ArgumentException>(() => editor.Add());
        Assert.IsFalse(editor.CanUndo);
        Assert.AreSame(board, editor.Current);
        Assert.HasCount(256, KeyboardFile.Read(KeyboardFile.Write(board)).Keys);
    }

    [TestMethod]
    public void AnEditorCanUseFreeSpaceWhenBothOutsideEdgesAreFull()
    {
        var board = new PhysicalKeyboard("Corners", Board.Us, [new(Key.A, null, 0, 0), new(Key.B, null, 47, 23)]);
        var editor = new KeyboardEditor(board);
        int added = editor.Add();
        Assert.AreEqual(2, added);
        Assert.AreEqual(Key.None, editor.Current.Keys[added].Key);
        CollectionAssert.AreEqual(board.Keys.ToArray(), editor.Current.Keys.Take(2).ToArray());
        editor.Undo();
        Assert.AreSame(board, editor.Current);
    }

    [TestMethod]
    public void AFullBoardRejectsAddWithoutAdvancingHistory()
    {
        var caps = from x in Enumerable.Range(0, 4)
                   from y in Enumerable.Range(0, 2)
                   select x + y == 0 ? new Keycap(Key.Q, null, 0, 0, 12, 12)
                       : new Keycap(Key.None, "Fn", x * 12, y * 12, 12, 12);
        var board = new PhysicalKeyboard("Filled", Board.Us, caps);
        var editor = new KeyboardEditor(board);
        Assert.Throws<ArgumentException>(() => editor.Add());
        Assert.IsFalse(editor.CanUndo);
        Assert.AreSame(board, editor.Current);
    }

    private static Keycap Turn(Keycap cap) => cap with
    {
        X = -cap.CenterY - cap.Width / 2,
        Y = cap.CenterX - cap.Height / 2,
        Angle = cap.Angle + 90
    };

    private static Keycap Mirror(Keycap cap) => cap with { X = -cap.X - cap.Width, Angle = -cap.Angle };

    private static bool Rejected(Keycap a, Keycap b)
    {
        try
        {
            _ = new PhysicalKeyboard("Pair", Board.Us, [a, b]);
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }

    private static List<Complex> Corners(Keycap cap)
    {
        var center = new Complex(cap.X + cap.Width / 2, cap.Y + cap.Height / 2);
        var rotation = Complex.FromPolarCoordinates(1, cap.Angle * Math.PI / 180);
        var x = (cap.Width - 0.11) / 2 * rotation;
        var y = (cap.Height - 0.11) / 2 * Complex.ImaginaryOne * rotation;
        return [center - x - y, center + x - y, center + x + y, center - x + y];
    }

    private static double Cross(Complex a, Complex b) => a.Real * b.Imaginary - b.Real * a.Imaginary;

    private static double IntersectionArea(Keycap a, Keycap b)
    {
        var polygon = Corners(a);
        var clip = Corners(b);
        for (int i = 0; i < clip.Count && polygon.Count > 0; i++)
        {
            Complex start = clip[i], edge = clip[(i + 1) % clip.Count] - start;
            var output = new List<Complex>();
            Complex previous = polygon[^1];
            double from = Cross(edge, previous - start);
            foreach (var point in polygon)
            {
                double to = Cross(edge, point - start);
                if ((from < 0) != (to < 0)) output.Add(previous + (point - previous) * (from / (from - to)));
                if (to >= 0) output.Add(point);
                previous = point;
                from = to;
            }
            polygon = output;
        }
        double area = 0;
        for (int i = 0; i < polygon.Count; i++) area += Cross(polygon[i], polygon[(i + 1) % polygon.Count]);
        return Math.Abs(area) / 2;
    }
}
