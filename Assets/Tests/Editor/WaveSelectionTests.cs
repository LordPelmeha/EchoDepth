using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WaveSelectionTests
{
    [Test]
    public void SelectForShader_MixedWaves_ReturnsUpTo8Each()
    {
        var src = new List<WaveFront>();
        for (int i = 1; i <= 10; i++)
            src.Add(new WaveFront { Id = i, IsPlayerWave = true });
        for (int i = 11; i <= 20; i++)
            src.Add(new WaveFront { Id = i, IsPlayerWave = false });

        var dst = new WaveFront[16];
        int count = EchoSystem.SelectForShader(src, dst);

        Assert.AreEqual(16, count);
    }
}
