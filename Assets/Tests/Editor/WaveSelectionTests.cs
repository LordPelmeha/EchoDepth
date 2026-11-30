using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class WaveSelectionTests
{
    [Test]
    public void SelectForShader_20Fronts_ReturnsIds5To20()
    {
        var src = new List<WaveFront>();
        for (int i = 1; i <= 20; i++)
        {
            src.Add(new WaveFront { Id = i });
        }

        var dst = new WaveFront[16];
        int count = EchoSystem.SelectForShader(src, dst);

        Assert.AreEqual(16, count);
        for (int i = 0; i < 16; i++)
        {
            Assert.AreEqual(i + 5, dst[i].Id);
        }
    }
}