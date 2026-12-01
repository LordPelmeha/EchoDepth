using NUnit.Framework;
using UnityEngine;

public class ListenerEchoWaveParamsTests
{
    [Test]
    public void Params_Patrolling_ExpectedValues()
    {
        var s = ScriptableObject.CreateInstance<ListenerEchoSettings>();
        var p = ListenerEchoWaveParamSelector.Get(ListenerAI.ListenerState.Patrolling, s);
        Assert.IsTrue(p.Emit);
        Assert.AreEqual(2f, p.StepDistance);
        Assert.AreEqual(4f, p.MaxRadius);
        Assert.AreEqual(0.5f, p.Power);
    }

    [Test]
    public void Params_ChasingSlow_ExpectedValues()
    {
        var s = ScriptableObject.CreateInstance<ListenerEchoSettings>();
        var p = ListenerEchoWaveParamSelector.Get(ListenerAI.ListenerState.ChasingSlow, s);
        Assert.IsTrue(p.Emit);
        Assert.AreEqual(1.5f, p.StepDistance);
        Assert.AreEqual(5f, p.MaxRadius);
        Assert.AreEqual(0.7f, p.Power);
    }

    [Test]
    public void Params_ChasingFast_ExpectedValues()
    {
        var s = ScriptableObject.CreateInstance<ListenerEchoSettings>();
        var p = ListenerEchoWaveParamSelector.Get(ListenerAI.ListenerState.ChasingFast, s);
        Assert.IsTrue(p.Emit);
        Assert.AreEqual(1f, p.StepDistance);
        Assert.AreEqual(6f, p.MaxRadius);
        Assert.AreEqual(1f, p.Power);
    }

    [Test]
    public void Params_Returning_ExpectedValues()
    {
        var s = ScriptableObject.CreateInstance<ListenerEchoSettings>();
        var p = ListenerEchoWaveParamSelector.Get(ListenerAI.ListenerState.Returning, s);
        Assert.IsTrue(p.Emit);
        Assert.AreEqual(2f, p.StepDistance);
        Assert.AreEqual(4f, p.MaxRadius);
        Assert.AreEqual(0.5f, p.Power);
    }
}
