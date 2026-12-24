using NUnit.Framework;

public class AfterglowEnergyContinuityTests
{
    [Test]
    public void EnergyCurve_ContinuousAtLifeTime()
    {
        float power = 1f;
        float maxRadius = 20f;
        float speed = 7f;
        float afterglowFloor = 0.25f;
        float afterglowDuration = 0.4f;
        float lifeTime = maxRadius / speed;
        float eps = 0.001f;

        float eBefore = WaveFront.ComputeEnergy(lifeTime - eps, maxRadius, speed, power, afterglowFloor, afterglowDuration);
        float eAfter = WaveFront.ComputeEnergy(lifeTime + eps, maxRadius, speed, power, afterglowFloor, afterglowDuration);

        Assert.AreEqual(eBefore, eAfter, 0.01f, "Energy must be continuous at lifeTime");
    }

    [Test]
    public void EnergyCurve_AtLifeTime_EqualsFloor()
    {
        float power = 1f;
        float maxRadius = 20f;
        float speed = 7f;
        float afterglowFloor = 0.25f;
        float afterglowDuration = 0.4f;
        float lifeTime = maxRadius / speed;

        float e = WaveFront.ComputeEnergy(lifeTime, maxRadius, speed, power, afterglowFloor, afterglowDuration);
        Assert.AreEqual(afterglowFloor * power, e, 0.001f);
    }

    [Test]
    public void EnergyCurve_ZeroAtEndOfAfterglow()
    {
        float power = 1f;
        float maxRadius = 20f;
        float speed = 7f;
        float afterglowFloor = 0.25f;
        float afterglowDuration = 0.4f;
        float lifeTime = maxRadius / speed;

        float e = WaveFront.ComputeEnergy(lifeTime + afterglowDuration, maxRadius, speed, power, afterglowFloor, afterglowDuration);
        Assert.LessOrEqual(e, 0.01f);
    }

    [Test]
    public void EnergyCurve_AtStart_EqualsPower()
    {
        float power = 0.8f;
        float maxRadius = 20f;
        float speed = 7f;
        float afterglowFloor = 0.25f;
        float afterglowDuration = 0.4f;

        float e = WaveFront.ComputeEnergy(0f, maxRadius, speed, power, afterglowFloor, afterglowDuration);
        Assert.AreEqual(power, e, 0.001f);
    }
}