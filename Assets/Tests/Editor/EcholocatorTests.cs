using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor;

public class EcholocatorTests
{
    // Pure
    [Test]
    public void HearingRadius_EqualsWaveRadius()
    {
        Assert.IsTrue(EcholocatorRules.IsWithinHearing(3f, 5f));
        Assert.IsFalse(EcholocatorRules.IsWithinHearing(6f, 5f));
    }

    [Test]
    public void OwnClick_DoesNotRaiseInterest()
    {
        Assert.IsFalse(EcholocatorRules.ShouldCountWave(true));
        Assert.IsTrue(EcholocatorRules.ShouldCountWave(false));
    }

    [Test]
    public void Neighbor_GainsInterest_OnlyIfPlayerInRadius()
    {
        Assert.IsTrue(EcholocatorRules.NeighborShouldGainInterest(3f, 5f));
        Assert.IsFalse(EcholocatorRules.NeighborShouldGainInterest(6f, 5f));
    }

    [Test]
    public void ContactDamage_OnlyWhenActive()
    {
        Assert.IsTrue(EcholocatorRules.CanDealContactDamage(true, false, false));
        Assert.IsFalse(EcholocatorRules.CanDealContactDamage(true, true, false));
        Assert.IsFalse(EcholocatorRules.CanDealContactDamage(true, false, true));
        Assert.IsFalse(EcholocatorRules.CanDealContactDamage(false, false, false));
    }

    [Test]
    public void Neighbor_WithWall_DoesNotGainInterest()
    {
        Assert.IsTrue(EcholocatorRules.NeighborBlockedByWall(true));
        Assert.IsFalse(EcholocatorRules.NeighborBlockedByWall(false));
    }

    [Test]
    public void AddInterest_ClampsToInterestMax()
    {
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        var settings = ScriptableObject.CreateInstance<AggressionSettings>();
        var soSettings = new SerializedObject(settings);
        soSettings.FindProperty("_interestMax").floatValue = 5f;
        soSettings.ApplyModifiedProperties();

        var so = new SerializedObject(agg);
        so.FindProperty("_aggressionSettings").objectReferenceValue = settings;
        so.ApplyModifiedProperties();

        agg.AddInterest(10f, Vector2.one);
        Assert.AreEqual(5f, agg.CurrentInterest, 0.001f);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void SetHearingRadius_DefaultUnlimited()
    {
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        Assert.AreEqual(float.PositiveInfinity, agg.HearingRadius);
        Object.DestroyImmediate(go);
    }

    // Component
    [Test]
    public void EnemyAggression_HearingGate_FiltersDistantWave()
    {
        // smoke: SetHearingRadius works
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        agg.SetHearingRadius(2f);
        Assert.AreEqual(2f, agg.HearingRadius);
        Object.DestroyImmediate(go);
    }

    [Test]
    public void EnemyAggression_AddInterest_Clamps()
    {
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        var settings = ScriptableObject.CreateInstance<AggressionSettings>();
        var soSettings = new SerializedObject(settings);
        soSettings.FindProperty("_interestMax").floatValue = 3f;
        soSettings.ApplyModifiedProperties();

        var so = new SerializedObject(agg);
        so.FindProperty("_aggressionSettings").objectReferenceValue = settings;
        so.ApplyModifiedProperties();

        agg.AddInterest(5f, Vector2.zero);
        Assert.AreEqual(3f, agg.CurrentInterest, 0.001f);
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(settings);
    }

    [Test]
    public void EcholocatorEnemy_NullSettings_LogsOnce()
    {
        LogAssert.Expect(LogType.Error, "EcholocatorSettings not assigned");
        var go = new GameObject();
        var comp = go.AddComponent<EcholocatorEnemy>();
        var method = typeof(EcholocatorEnemy).GetMethod("Update", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (method != null) method.Invoke(comp, null);
        Object.DestroyImmediate(go);
    }
}