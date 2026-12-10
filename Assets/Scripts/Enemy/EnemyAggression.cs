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

    private float _hearingRadius = float.PositiveInfinity;

    private bool _loggedNullAggressionSettings;
    private bool _loggedNullPhysicsLayers;

    public float CurrentInterest => _currentInterest;
    public Vector2 LastHeardPos => _lastHeardPos;
    public float HearingRadius => _hearingRadius;
    public float SlowChaseThreshold => _aggressionSettings != null ? _aggressionSettings.SlowThreshold : 0f;
    public float FastChaseThreshold => _aggressionSettings != null ? _aggressionSettings.FastThreshold : 0f;
    public bool IsAggressive { get; private set; }
    public void SetAggressive(bool value) => IsAggressive = value;
    public bool BlockByWalls => _aggressionSettings != null && _aggressionSettings.BlockByWalls;
    public float EffectiveSlowThreshold => IsAggressive ? SlowChaseThreshold * (_aggressionSettings != null ? _aggressionSettings.AggressiveMultiplier : 1f) : SlowChaseThreshold;
    public float EffectiveFastThreshold => IsAggressive ? FastChaseThreshold * (_aggressionSettings != null ? _aggressionSettings.AggressiveMultiplier : 1f) : FastChaseThreshold;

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

        _currentInterest = Mathf.Max(0f, _currentInterest - _aggressionSettings.DecayRate * Time.deltaTime);

        var echo = EchoSystem.Instance;
        if (echo == null) return;

        var waves = echo.GetActiveWaves();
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

            _currentInterest = Mathf.Min(_currentInterest + wave.Energy, _aggressionSettings.InterestMax);
            _lastHeardPos = wave.Origin;
            _countedWaves.Add(wave.Id);
        }

        _countedWaves.RemoveWhere(id => !waves.Any(w => w.Id == id));
    }

    public void SetHearingRadius(float radius)
    {
        _hearingRadius = radius;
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

        _currentInterest = Mathf.Min(_currentInterest + amount, _aggressionSettings.InterestMax);
        _lastHeardPos = source;
    }

    public void ResetState()
    {
        _currentInterest = 0f;
        _lastHeardPos = transform.position;
        _countedWaves.Clear();
        SetAggressive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(_lastHeardPos, 0.15f);
    }
}
