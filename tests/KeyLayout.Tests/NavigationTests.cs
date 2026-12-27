using KeyLayoutStudio;

namespace KeyLayout.Tests;

[TestClass]
public sealed class NavigationTests
{
    private static readonly KeyPosition[] Keys =
    [
        new(Key.Z, 0, 1.85), new(Key.X, 0, 2.85), new(Key.C, 0, 3.85),
        new(Key.NonConvert, 1, 3.925), new(Key.Space, 1, 7), new(Key.Convert, 1, 10.075)
    ];

    [TestMethod]
    public void HorizontalNavigationCrossesWideThumbKeys()
    {
        Assert.AreEqual(Key.Space, Keys[3].Move(Keys, Direction.Right));
        Assert.AreEqual(Key.Convert, Keys[4].Move(Keys, Direction.Right));
        Assert.AreEqual(Key.Space, Keys[5].Move(Keys, Direction.Left));
        Assert.AreEqual(Key.NonConvert, Keys[4].Move(Keys, Direction.Left));
        Assert.AreEqual(Key.NonConvert, Keys[5].Move(Keys, Direction.Home));
        Assert.AreEqual(Key.Convert, Keys[3].Move(Keys, Direction.End));
    }

    [TestMethod]
    public void AnEdgeKeepsFocusAndVerticalMovementUsesTheNearestCenter()
    {
        Assert.AreEqual(Key.Z, Keys[0].Move(Keys, Direction.Up));
        Assert.AreEqual(Key.Space, Keys[4].Move(Keys, Direction.Down));
        Assert.AreEqual(Key.Convert, Keys[5].Move(Keys, Direction.Right));
        Assert.AreEqual(Key.Z, Keys[0].Move(Keys, Direction.Left));
        Assert.AreEqual(Key.C, Keys[3].Move(Keys, Direction.Up));
        Assert.AreEqual(Key.NonConvert, Keys[2].Move(Keys, Direction.Down));
    }

    [TestMethod]
    public void ArrowKeysReachEveryPositionFromAnyStartingKey()
    {
        foreach (var keyboard in PhysicalCatalog.All)
        {
            var positions = keyboard.Keys.Where(k => k.Key != Key.None)
                .Select(k => new KeyPosition(k.Key, k.CenterY, k.CenterX)).ToArray();
            Direction[] arrows = [Direction.Left, Direction.Right, Direction.Up, Direction.Down];
            var edges = positions.SelectMany(position => arrows.Select(direction =>
                (From: position.Key, To: position.Move(positions, direction)))).ToArray();
            CheckReachability(edges.ToLookup(edge => edge.From, edge => edge.To));
            CheckReachability(edges.ToLookup(edge => edge.To, edge => edge.From));

            void CheckReachability(ILookup<Key, Key> graph)
            {
                var reached = new HashSet<Key> { positions[0].Key };
                var queue = new Queue<Key>(reached);
                while (queue.TryDequeue(out var item))
                {
                    foreach (var key in graph[item])
                    {
                        if (reached.Add(key)) queue.Enqueue(key);
                    }
                }
                string missing = string.Join(", ", positions.Where(p => !reached.Contains(p.Key)).Select(p => p.Key));
                Assert.AreEqual(positions.Length, reached.Count, $"{keyboard.Name} {missing}");
            }
        }
    }
}
