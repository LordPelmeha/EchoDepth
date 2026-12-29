using UnityEngine;

[CreateAssetMenu(fileName = "EcholocatorSettings", menuName = "Echo Depth/Config/Echolocator Settings")]
public class EcholocatorSettings : EnemyBaseSettings
{
    [SerializeField] private float _patrolSpeed;
    [SerializeField] private float _chaseSpeed;
    [SerializeField] private float _calmClickInterval;
    [SerializeField] private float _alertClickInterval;
    [SerializeField] private float _calmWaveRadius;
    [SerializeField] private float _alertWaveRadius;
    [SerializeField] private float _clickWavePower;
    [SerializeField] private float _neighborInterestGain;
    [SerializeField] private int _damage;
    [SerializeField] private float _stunRestDuration;
    [SerializeField] private float _stunAwakeningDuration;
    [SerializeField] private float _stunRecoveryDuration;
    [SerializeField] private float _postHitWaitDuration;
    [SerializeField] private float _highlightDuration = 2f;
    [SerializeField] private float _slowChaseSpeed;
    [SerializeField] private float _postStunDuration;
    [SerializeField] private float _postStunSpeedMultiplier;
    [SerializeField] private float _postStunClickRadiusMultiplier;

    public float PatrolSpeed => _patrolSpeed;
    public float ChaseSpeed => _chaseSpeed;
    public float CalmClickInterval => _calmClickInterval;
    public float AlertClickInterval => _alertClickInterval;
    public float CalmWaveRadius => _calmWaveRadius;
    public float AlertWaveRadius => _alertWaveRadius;
    public float ClickWavePower => _clickWavePower;
    public float NeighborInterestGain => _neighborInterestGain;
    public int Damage => _damage;
    public float StunRestDuration => _stunRestDuration;
    public float StunAwakeningDuration => _stunAwakeningDuration;
    public float StunRecoveryDuration => _stunRecoveryDuration;
    public float PostHitWaitDuration => _postHitWaitDuration;
    public float HighlightDuration => _highlightDuration;
    public float SlowChaseSpeed => _slowChaseSpeed;
    public float PostStunDuration => _postStunDuration;
    public float PostStunSpeedMultiplier => _postStunSpeedMultiplier;
    public float PostStunClickRadiusMultiplier => _postStunClickRadiusMultiplier;
}