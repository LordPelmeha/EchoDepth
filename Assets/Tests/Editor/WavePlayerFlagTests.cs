using NUnit.Framework;
using UnityEngine;

public class WavePlayerFlagTests
{
    [Test]
    public void IsPlayerWave_Null_ReturnsFalse()
    {
        Assert.IsFalse(EchoSystem.IsPlayerWave(null));
    }

    [Test]
    public void IsPlayerWave_PlayerWave_ReturnsTrue()
    {
        var w = new WaveFront { IsPlayerWave = true };
        Assert.IsTrue(EchoSystem.IsPlayerWave(w));
    }

    [Test]
    public void IsPlayerWave_EnemyWave_ReturnsFalse()
    {
        var w = new WaveFront { IsPlayerWave = false };
        Assert.IsFalse(EchoSystem.IsPlayerWave(w));
    }
}
