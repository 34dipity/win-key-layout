using KeyLayout.Probe;

namespace KeyLayout.Tests;

[TestClass]
public sealed class CompositionTests
{
    [TestMethod]
    public void InputMethodCanFinishBeforeOrAfterTextDelivery()
    {
        Assert.IsTrue(CompositionCheck.Accepts(["pending other", "pending ho", "end"], "pending ho", null));
        Assert.IsTrue(CompositionCheck.Accepts(
            ["pending other", "pending other", "pending ino", "end", "text other", "text ino"], "pending ino", "text ino"));
        Assert.IsTrue(CompositionCheck.Accepts(["pending ino", "text ino", "end"], "pending ino", "text ino"));
    }

    [TestMethod]
    public void RequiresAPendingValueAnEndAndTheIntendedResult()
    {
        Assert.IsFalse(CompositionCheck.Accepts(["pending ino", "text ino"], "pending ino", "text ino"));
        Assert.IsFalse(CompositionCheck.Accepts(["end", "pending ino", "text ino"], "pending ino", "text ino"));
        Assert.IsFalse(CompositionCheck.Accepts(["text ino", "end"], "pending ino", "text ino"));
        Assert.IsFalse(CompositionCheck.Accepts(["pending ino", "end"], "pending ino", "text ino"));
        Assert.IsFalse(CompositionCheck.Accepts(["pending ho", "text ho", "end"], "pending ho", null));
        Assert.IsFalse(CompositionCheck.Accepts(["pending ho", "text direct", "end"], "pending ho", null));
    }
}
