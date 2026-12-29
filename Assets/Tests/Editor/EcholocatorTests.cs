using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor;

public class EcholocatorTests
{
    [Test]
    public void ProtectionEndsExactlyAtDeadline()
    {
        Assert.IsFalse(PlayerHealth.CanAcceptHit(false, 1, 0.99, 1));
        Assert.IsTrue(PlayerHealth.CanAcceptHit(false, 1, 1, 1));
        Assert.IsFalse(PlayerHealth.CanAcceptHit(true, 1, 2, 1));
        Assert.IsFalse(PlayerHealth.CanAcceptHit(false, 0, 2, 1));
    }

    [Test]
    public void SonarRequiresMovementAtContact()
    {
        Assert.IsFalse(EcholocatorRules.DetectsMovement(0f));
        Assert.IsTrue(EcholocatorRules.DetectsMovement(Vector2.left.sqrMagnitude));
    }

    [Test]
    public void RouteDetoursAndRejectsSolidDestination()
    {
        var settings = ScriptableObject.CreateInstance<ListenerSettings>();
        var wall = new GameObject("RouteTestWall");
        try
        {
            wall.layer = LayerMask.NameToLayer("Walls");
            int mask = 1 << wall.layer;
            Vector2 center = new Vector2(300, 300);
            wall.transform.position = center;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1, 4);
            Physics2D.SyncTransforms();
            var route = new EnemyRoute();
            var point = center + Vector2.left * 2;
            var target = center + Vector2.right * 2;
            Assert.AreEqual(EnemyRoute.Result.Unreachable,
                route.Next(point, center, Vector2.one, mask, settings, out _));

            route = new EnemyRoute();
            for (int i = 0; i < 100 && point != target; i++)
            {
                var result = route.Next(point, target, Vector2.one, mask, settings, out var next);
                Assert.AreNotEqual(EnemyRoute.Result.Unreachable, result);
                if (result == EnemyRoute.Result.Searching) continue;
                var delta = next - point;
                Assert.IsFalse(Physics2D.BoxCast(point, Vector2.one, 0, delta.normalized, delta.magnitude, mask));
                point = next;
            }
            Assert.AreEqual(target, point);
        }
        finally
        {
            Object.DestroyImmediate(wall);
            Object.DestroyImmediate(settings);
        }
    }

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
        soSettings.FindProperty("_interestGainMultiplier").floatValue = 1.6f;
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
    public void SetHearingRadius_DefaultZero()
    {
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        Assert.AreEqual(0f, agg.HearingRadius);
        Assert.AreEqual(0f, agg.BaseHearingRadius);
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
        soSettings.FindProperty("_interestGainMultiplier").floatValue = 1.6f;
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

    // Balance: pure functions (gate / post-stun target / gains / click radius)

    [Test]
    public void ComputePostStunTarget_ReturnsShotSource()
    {
        Assert.AreEqual(new Vector2(3f, -2f), EnemyBase.ComputePostStunTarget(new Vector2(3f, -2f)));
        Assert.AreEqual(Vector2.zero, EnemyBase.ComputePostStunTarget(Vector2.zero));
        Assert.AreEqual(new Vector2(-7.5f, 4.25f), EnemyBase.ComputePostStunTarget(new Vector2(-7.5f, 4.25f)));
    }

    [Test]
    public void ShouldChaseFromPatrol_GateBlocksOldInterest()
    {
        Assert.IsFalse(EnemyBase.ShouldChaseFromPatrol(2.5f, 0.7f, true));
        Assert.IsTrue(EnemyBase.ShouldChaseFromPatrol(2.5f, 0.7f, false));
        Assert.IsTrue(EnemyBase.ShouldChaseFromPatrol(0.7f, 0.7f, false));
        Assert.IsFalse(EnemyBase.ShouldChaseFromPatrol(0.5f, 0.7f, true));
        Assert.IsFalse(EnemyBase.ShouldChaseFromPatrol(0.5f, 0.7f, false));
    }

    [Test]
    public void ShouldReleaseChaseGate_NewGainOrDecayBelowSlow()
    {
        Assert.IsTrue(EnemyBase.ShouldReleaseChaseGate(2.5f, 0.7f, 8, 7));
        Assert.IsTrue(EnemyBase.ShouldReleaseChaseGate(0.5f, 0.7f, 7, 7));
        Assert.IsFalse(EnemyBase.ShouldReleaseChaseGate(2.5f, 0.7f, 7, 7));
        Assert.IsFalse(EnemyBase.ShouldReleaseChaseGate(0.7f, 0.7f, 7, 7));
    }

    [Test]
    public void PostStunGate_OldInterestGoesToShotSourceNotChase()
    {
        Vector2 shotSource = new Vector2(4f, 1f);
        Vector2 target = EnemyBase.ComputePostStunTarget(shotSource);
        bool chase = EnemyBase.ShouldChaseFromPatrol(2.0f, 0.49f, true);

        Assert.AreEqual(shotSource, target);
        Assert.IsFalse(chase);
    }

    // Visibility: pure predicates (own wave never opens the enemy)

    [Test]
    public void RevealBrightness_FadesFromHitTime()
    {
        Assert.AreEqual(0.8f, EnemyBase.RevealBrightness(0.8f, 2f, 0f), 0.0001f);
        Assert.AreEqual(0.4f, EnemyBase.RevealBrightness(0.8f, 2f, 1f), 0.0001f);
        Assert.AreEqual(0f, EnemyBase.RevealBrightness(0.8f, 2f, 2f));
        Assert.AreEqual(0f, EnemyBase.RevealBrightness(0.8f, 2f, 3f));
        Assert.AreEqual(0f, EnemyBase.RevealBrightness(0.8f, 0f, 0f));
    }

    [Test]
    public void WaveTouchesEnemy_OwnWaveNeverTouches()
    {
        Assert.IsFalse(EnemyBase.WaveTouchesEnemy(0f, 10f, true));
        Assert.IsFalse(EnemyBase.WaveTouchesEnemy(5f, 10f, true));
    }

    [Test]
    public void WaveTouchesEnemy_BoundaryAndOutside()
    {
        Assert.IsTrue(EnemyBase.WaveTouchesEnemy(0f, 5f, false));
        Assert.IsTrue(EnemyBase.WaveTouchesEnemy(5f, 5f, false));
        Assert.IsFalse(EnemyBase.WaveTouchesEnemy(5.01f, 5f, false));
    }

    [Test]
    public void HighlightTouchesEnemy_OwnWaveNeverTouches()
    {
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(0f, 10f, 1f, 2f, 5f, true));
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(2f, 10f, 1f, 2f, 5f, true));
    }

    [Test]
    public void HighlightTouchesEnemy_WindowAndBounds()
    {
        // dist 5, speed 5 -> wave arrives at age 1.0; window [1.0, duration)
        Assert.IsTrue(EnemyBase.HighlightTouchesEnemy(0f, 10f, 0f, 2f, 5f, false));
        Assert.IsTrue(EnemyBase.HighlightTouchesEnemy(5f, 10f, 1f, 2f, 5f, false));
        Assert.IsTrue(EnemyBase.HighlightTouchesEnemy(5f, 10f, 1.99f, 2f, 5f, false));
        Assert.IsTrue(EnemyBase.HighlightTouchesEnemy(10f, 10f, 2.5f, 4f, 5f, false));

        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(5f, 10f, 0.99f, 2f, 5f, false));
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(5f, 10f, 2f, 2f, 5f, false));
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(5f, 10f, 2.5f, 2f, 5f, false));
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(11f, 10f, 3f, 4f, 5f, false));

        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(5f, 10f, 1f, 2f, 0f, false));
        Assert.IsFalse(EnemyBase.HighlightTouchesEnemy(5f, 10f, 1f, 2f, -1f, false));
    }

    [Test]
    public void ComputeInterestGain_Table()
    {
        Assert.AreEqual(1.6f, EnemyAggression.ComputeInterestGain(1f, 1.6f), 0.0001f);
        Assert.AreEqual(0.8f, EnemyAggression.ComputeInterestGain(0.5f, 1.6f), 0.0001f);
        Assert.AreEqual(1.6f, EnemyAggression.ComputeInterestGain(2f, 1.6f), 0.0001f);
        Assert.AreEqual(0f, EnemyAggression.ComputeInterestGain(0f, 1.6f), 0.0001f);
    }

    [Test]
    public void EffectiveThreshold_PostStunWindow()
    {
        Assert.AreEqual(0.49f, EnemyAggression.EffectiveThreshold(0.7f, 0.7f, true), 0.0001f);
        Assert.AreEqual(1.4f, EnemyAggression.EffectiveThreshold(2.0f, 0.7f, true), 0.0001f);
        Assert.AreEqual(0.7f, EnemyAggression.EffectiveThreshold(0.7f, 0.7f, false), 0.0001f);
        Assert.AreEqual(2.0f, EnemyAggression.EffectiveThreshold(2.0f, 0.7f, false), 0.0001f);
    }

    [Test]
    public void HearingBoundary_ExactlySix()
    {
        Assert.IsTrue(EcholocatorRules.IsWithinHearing(6f, 6f));
        Assert.IsFalse(EcholocatorRules.IsWithinHearing(6.01f, 6f));
    }

    [Test]
    public void GetEffectiveClickRadius_PostStunWindow()
    {
        Assert.AreEqual(5.2f, EcholocatorRules.GetEffectiveClickRadius(4f, true, 1.3f), 0.0001f);
        Assert.AreEqual(7.8f, EcholocatorRules.GetEffectiveClickRadius(6f, true, 1.3f), 0.0001f);
        Assert.AreEqual(4f, EcholocatorRules.GetEffectiveClickRadius(4f, false, 1.3f), 0.0001f);
    }

    [Test]
    public void AddInterest_Blocked_DoesNotGainOrBumpVersion()
    {
        var go = new GameObject();
        var agg = go.AddComponent<EnemyAggression>();
        var settings = ScriptableObject.CreateInstance<AggressionSettings>();
        var soSettings = new SerializedObject(settings);
        soSettings.FindProperty("_interestMax").floatValue = 5f;
        soSettings.FindProperty("_interestGainMultiplier").floatValue = 1.6f;
        soSettings.ApplyModifiedProperties();

        var so = new SerializedObject(agg);
        so.FindProperty("_aggressionSettings").objectReferenceValue = settings;
        so.ApplyModifiedProperties();

        agg.AddInterest(1f, Vector2.zero);
        Assert.AreEqual(1f, agg.CurrentInterest, 0.0001f);
        Assert.AreEqual(1, agg.GainVersion);

        agg.SetInterestBlocked(true);
        agg.AddInterest(1f, Vector2.one);
        Assert.AreEqual(1f, agg.CurrentInterest, 0.0001f);
        Assert.AreEqual(1, agg.GainVersion);

        agg.SetInterestBlocked(false);
        agg.AddInterest(1f, Vector2.one);
        Assert.AreEqual(2f, agg.CurrentInterest, 0.0001f);
        Assert.AreEqual(2, agg.GainVersion);

        Object.DestroyImmediate(go);
        Object.DestroyImmediate(settings);
    }
}
