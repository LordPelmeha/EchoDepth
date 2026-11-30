using NUnit.Framework;

public class PlayerSoundClickCooldownTests
{
    [Test]
    public void ClickCooldown_FirstTryStart_ReturnsTrueAndSetsRemaining()
    {
        var c = new ClickCooldown();
        Assert.IsTrue(c.TryStart(3f));
        Assert.AreEqual(3f, c.Remaining);
    }

    [Test]
    public void ClickCooldown_SecondTryStartDuringCooldown_ReturnsFalse()
    {
        var c = new ClickCooldown();
        c.TryStart(3f);
        Assert.IsFalse(c.TryStart(3f));
    }

    [Test]
    public void ClickCooldown_Tick_ReducesRemainingNotBelowZero()
    {
        var c = new ClickCooldown();
        c.TryStart(3f);
        c.Tick(3f);
        Assert.AreEqual(0f, c.Remaining);
        c.Tick(100f);
        Assert.AreEqual(0f, c.Remaining);
    }

    [Test]
    public void ClickCooldown_AfterCooldownExpires_TryStartReturnsTrue()
    {
        var c = new ClickCooldown();
        c.TryStart(3f);
        c.Tick(3f);
        Assert.IsTrue(c.TryStart(3f));
    }
}
