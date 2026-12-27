using UnityEngine;

public abstract class EnemyBaseSettings : ScriptableObject
{
    [SerializeField, Min(0.1f)] private float _navigationCell = 0.5f;
    [SerializeField, Min(1)] private int _nodesPerStep = 48;
    [SerializeField, Min(0f)] private float _repathInterval = 0.25f;
    [SerializeField] private float _stuckDistance;
    [SerializeField] private float _stuckTime;
    [SerializeField] private float _waitTimeMin;
    [SerializeField] private float _waitTimeMax;
    [SerializeField] private float _arrivalDistance;

    public float NavigationCell => _navigationCell;
    public int NodesPerStep => _nodesPerStep;
    public float RepathInterval => _repathInterval;
    public float StuckDistance => _stuckDistance;
    public float StuckTime => _stuckTime;
    public float WaitTimeMin => _waitTimeMin;
    public float WaitTimeMax => _waitTimeMax;
    public float ArrivalDistance => _arrivalDistance;
}
