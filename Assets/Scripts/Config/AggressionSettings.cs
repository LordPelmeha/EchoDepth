using UnityEngine;

[CreateAssetMenu(fileName = "AggressionSettings", menuName = "Echo Depth/Config/Aggression Settings")]
public class AggressionSettings : ScriptableObject
{
    [SerializeField] private float _decayRate;
    [SerializeField] private float _slowThreshold;
    [SerializeField] private float _fastThreshold;
    [SerializeField] private float _interestMax;
    [SerializeField] private float _aggressiveMultiplier;
    [SerializeField] private bool _blockByWalls;
    [SerializeField] private float _interestGainMultiplier;

    public float DecayRate => _decayRate;
    public float SlowThreshold => _slowThreshold;
    public float FastThreshold => _fastThreshold;
    public float InterestMax => _interestMax;
    public float AggressiveMultiplier => _aggressiveMultiplier;
    public bool BlockByWalls => _blockByWalls;
    public float InterestGainMultiplier => _interestGainMultiplier;
}
