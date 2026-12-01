using UnityEngine;

public abstract class EnemyBaseSettings : ScriptableObject
{
    [SerializeField] private float _moveRayLength;
    [SerializeField] private float _avoidanceAngle;
    [SerializeField] private float _stuckDistance;
    [SerializeField] private float _stuckTime;
    [SerializeField] private float _waitTimeMin;
    [SerializeField] private float _waitTimeMax;
    [SerializeField] private float _arrivalDistance;

    public float MoveRayLength => _moveRayLength;
    public float AvoidanceAngle => _avoidanceAngle;
    public float StuckDistance => _stuckDistance;
    public float StuckTime => _stuckTime;
    public float WaitTimeMin => _waitTimeMin;
    public float WaitTimeMax => _waitTimeMax;
    public float ArrivalDistance => _arrivalDistance;
}
