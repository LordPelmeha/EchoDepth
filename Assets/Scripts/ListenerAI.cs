using UnityEngine;

public class ListenerAI : EnemyAI
{
    [Header("Listener Settings")]
    [SerializeField] private float _HearingRadius = 6f;
    [SerializeField] private float _MoveSpeed = 2f;
    [SerializeField] private float _InvestigateWaitMin = 5f;
    [SerializeField] private float _InvestigateWaitMax = 10f;

    [Header("Sensitivity")]
    [SerializeField] private bool _SensitiveToStep = true;
    [SerializeField] private bool _SensitiveToRun = true;
    [SerializeField] private bool _SensitiveToClick = true;
    [SerializeField] private bool _SensitiveToThrow = true;

    public override float GetHearingRadius() => _HearingRadius;
    public override float GetMoveSpeed() => _MoveSpeed;
    public override float GetInvestigateWaitTime() => Random.Range(_InvestigateWaitMin, _InvestigateWaitMax);

    public override float GetSensitivityTo(SoundType type)
    {
        return type switch
        {
            SoundType.Step => _SensitiveToStep ? 1f : 0f,
            SoundType.Run => _SensitiveToRun ? 1f : 0f,
            SoundType.Click => _SensitiveToClick ? 1f : 0f,
            SoundType.Throw => _SensitiveToThrow ? 1f : 0f,
            _ => 0f
        };
    }

    public override void OnSoundHeard(SoundEvent evt)
    {
        EnterInvestigating(evt);
    }
}
