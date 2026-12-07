using NUnit.Framework;

public class InventoryTests
{
    [Test]
    public void EmptyInventory_CountZero()
    {
        var inv = new Inventory();
        Assert.AreEqual(0, inv.Count);
    }

    [Test]
    public void Add_ReturnsTrueAndHasTrue()
    {
        var inv = new Inventory();
        Assert.IsTrue(inv.Add("keycard"));
        Assert.IsTrue(inv.Has("keycard"));
    }

    [Test]
    public void DuplicateAdd_ReturnsFalse()
    {
        var inv = new Inventory();
        inv.Add("keycard");
        Assert.IsFalse(inv.Add("keycard"));
    }

    [Test]
    public void CountUnchangedAfterDuplicate()
    {
        var inv = new Inventory();
        inv.Add("keycard");
        inv.Add("keycard");
        Assert.AreEqual(1, inv.Count);
    }

    [Test]
    public void Remove_ReturnsTrueAndHasFalse()
    {
        var inv = new Inventory();
        inv.Add("keycard");
        Assert.IsTrue(inv.Remove("keycard"));
        Assert.IsFalse(inv.Has("keycard"));
    }

    [Test]
    public void RemoveMissing_ReturnsFalse()
    {
        var inv = new Inventory();
        Assert.IsFalse(inv.Remove("nope"));
    }
}
