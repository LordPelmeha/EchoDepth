using UnityEngine;

[CreateAssetMenu(fileName = "ListenerSettings", menuName = "Echo Depth/Config/Listener Settings")]
public class ListenerSettings : EnemyBaseSettings
{
    [SerializeField] private float _patrolSpeed;
    [SerializeField] private float _slowChaseSpeed;
    [SerializeField] private float _fastChaseSpeed;
    [SerializeField] private float _stunRestDuration;
    [SerializeField] private float _stunAwakeningDuration;
    [SerializeField] private float _stunRecoveryDuration;
    [SerializeField] private float _postStunDuration;
    [SerializeField] private float _postStunSpeedMultiplier;
    [SerializeField] private float _postStunTargetUpdateDistance;
    [SerializeField] private int _damage;
    [SerializeField] private float _postHitWaitDuration;
    [SerializeField] private float _hearingRadius;
    [SerializeField] private float _postStunHearingMultiplier;

    public float PatrolSpeed => _patrolSpeed;
    public float SlowChaseSpeed => _slowChaseSpeed;
    public float FastChaseSpeed => _fastChaseSpeed;
    public float StunRestDuration => _stunRestDuration;
    public float StunAwakeningDuration => _stunAwakeningDuration;
    public float StunRecoveryDuration => _stunRecoveryDuration;
    public float PostStunDuration => _postStunDuration;
    public float PostStunSpeedMultiplier => _postStunSpeedMultiplier;
    public float PostStunTargetUpdateDistance => _postStunTargetUpdateDistance;
    public int Damage => _damage;
    public float PostHitWaitDuration => _postHitWaitDuration;
    public float HearingRadius => _hearingRadius;
    public float PostStunHearingMultiplier => _postStunHearingMultiplier;
}
