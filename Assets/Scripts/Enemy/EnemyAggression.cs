using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class EnemyAggression : MonoBehaviour
{
    [SerializeField] private AggressionSettings _aggressionSettings;
    [SerializeField] private PhysicsLayers _physicsLayers;

    private float _currentInterest;
    private Vector2 _lastHeardPos;
    private readonly HashSet<int> _countedWaves = new HashSet<int>();

    private float _baseHearingRadius;
    private float _hearingRadius;
    private bool _interestBlocked;
    private int _gainVersion;
    private bool _gainDisabled;
    private bool _gainMultiplierValidated;

    private bool _loggedNullAggressionSettings;
    private bool _loggedNullPhysicsLayers;
    private bool _loggedInvalidBaseHearingRadius;
    private bool _loggedInvalidGainMultiplier;

    public float CurrentInterest => _currentInterest;
    public Vector2 LastHeardPos => _lastHeardPos;
    public float HearingRadius => _hearingRadius;
    public float BaseHearingRadius => _baseHearingRadius;
    public bool IsInterestBlocked => _interestBlocked;
    public int GainVersion => _gainVersion;
    public float SlowChaseThreshold => _aggressionSettings != null ? _aggressionSettings.SlowThreshold : 0f;
    public float FastChaseThreshold => _aggressionSettings != null ? _aggressionSettings.FastThreshold : 0f;
    public bool IsAggressive { get; private set; }
    public void SetAggressive(bool value) => IsAggressive = value;
    public void SetInterestBlocked(bool value) => _interestBlocked = value;
    public bool BlockByWalls => _aggressionSettings != null && _aggressionSettings.BlockByWalls;
    public float EffectiveSlowThreshold => EffectiveThreshold(SlowChaseThreshold, _aggressionSettings != null ? _aggressionSettings.AggressiveMultiplier : 1f, IsAggressive);
    public float EffectiveFastThreshold => EffectiveThreshold(FastChaseThreshold, _aggressionSettings != null ? _aggressionSettings.AggressiveMultiplier : 1f, IsAggressive);

    public static float ComputeInterestGain(float energy, float multiplier) => Mathf.Clamp01(energy) * multiplier;

    public static float EffectiveThreshold(float threshold, float aggressiveMultiplier, bool isAggressive) => isAggressive ? threshold * aggressiveMultiplier : threshold;

    private void Awake()
    {
        ValidateGainMultiplier();
    }

    private void ValidateGainMultiplier()
    {
        if (_gainMultiplierValidated || _aggressionSettings == null) return;

        float multiplier = _aggressionSettings.InterestGainMultiplier;
        if (multiplier <= 0f || float.IsNaN(multiplier))
        {
            if (!_loggedInvalidGainMultiplier)
            {
                Debug.LogError("InterestGainMultiplier <= 0 or NaN, interest gains disabled", this);
                _loggedInvalidGainMultiplier = true;
            }
            _gainDisabled = true;
        }
        else
        {
            _gainDisabled = false;
        }
        _gainMultiplierValidated = true;
    }

    private void Update()
    {
        if (_aggressionSettings == null || _physicsLayers == null)
        {
            if (_aggressionSettings == null && !_loggedNullAggressionSettings)
            {
                Debug.LogError("AggressionSettings not assigned", this);
                _loggedNullAggressionSettings = true;
            }
            if (_physicsLayers == null && !_loggedNullPhysicsLayers)
            {
                Debug.LogError("PhysicsLayers not assigned", this);
                _loggedNullPhysicsLayers = true;
            }
            return;
        }

        ValidateGainMultiplier();

        _currentInterest = Mathf.Max(0f, _currentInterest - _aggressionSettings.DecayRate * Time.deltaTime);

        var echo = EchoSystem.Instance;
        if (echo == null) return;

        var waves = echo.GetActiveWaves();
        if (!_interestBlocked && !_gainDisabled)
        {
            foreach (var wave in waves)
            {
                if (!wave.IsPlayerWave) continue;
                if (_countedWaves.Contains(wave.Id)) continue;

                Vector2 pos = transform.position;
                float dist = Vector2.Distance(wave.Origin, pos);
                if (dist > _hearingRadius) continue;
                if (wave.Radius < dist) continue;

                if (_aggressionSettings.BlockByWalls)
                {
                    Vector2 dir = (pos - wave.Origin).normalized;
                    if (Physics2D.Raycast(wave.Origin, dir, dist, _physicsLayers.WallMask).collider != null)
                        continue;
                }

                float gain = ComputeInterestGain(wave.Energy, _aggressionSettings.InterestGainMultiplier);
                float newInterest = Mathf.Min(_currentInterest + gain, _aggressionSettings.InterestMax);
                if (newInterest > _currentInterest)
                {
                    _currentInterest = newInterest;
                    _lastHeardPos = wave.Origin;
                    _gainVersion++;
                }
                _countedWaves.Add(wave.Id);
            }
        }

        _countedWaves.RemoveWhere(id => !waves.Any(w => w.Id == id));
    }

    public void SetHearingRadius(float radius)
    {
        _hearingRadius = radius;
    }

    public void SetBaseHearingRadius(float radius)
    {
        if (radius <= 0f || float.IsNaN(radius))
        {
            if (!_loggedInvalidBaseHearingRadius)
            {
                Debug.LogError("Base hearing radius <= 0 or NaN, enemy is deaf", this);
                _loggedInvalidBaseHearingRadius = true;
            }
            _baseHearingRadius = 0f;
        }
        else
        {
            _baseHearingRadius = radius;
        }
        _hearingRadius = _baseHearingRadius;
    }

    public void AddInterest(float amount, Vector2 source)
    {
        if (_aggressionSettings == null)
        {
            if (!_loggedNullAggressionSettings)
            {
                Debug.LogError("AggressionSettings not assigned", this);
                _loggedNullAggressionSettings = true;
            }
            return;
        }

        ValidateGainMultiplier();

        if (_interestBlocked || _gainDisabled) return;

        float newInterest = Mathf.Min(_currentInterest + amount, _aggressionSettings.InterestMax);
        if (newInterest > _currentInterest)
        {
            _currentInterest = newInterest;
            _lastHeardPos = source;
            _gainVersion++;
        }
    }

    public void ResetState()
    {
        _currentInterest = 0f;
        _lastHeardPos = transform.position;
        _countedWaves.Clear();
        SetAggressive(false);
        _interestBlocked = false;
        _hearingRadius = _baseHearingRadius;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(_lastHeardPos, 0.15f);
    }
}
