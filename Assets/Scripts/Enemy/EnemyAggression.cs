using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class EnemyAggression : MonoBehaviour
{
    [SerializeField] private float _decayRate = 0.4f;
    [SerializeField] private float _slowChaseThreshold = 1.0f;
    [SerializeField] private float _fastChaseThreshold = 3.0f;
    [SerializeField] private float _interestMax = 4.5f;
    [SerializeField] private bool _blockByWalls = true;
    [SerializeField] private LayerMask _wallMask;

    private float _currentInterest;
    private Vector2 _lastHeardPos;
    private readonly HashSet<int> _countedWaves = new HashSet<int>();

    public float CurrentInterest => _currentInterest;
    public Vector2 LastHeardPos => _lastHeardPos;
    public float SlowChaseThreshold => _slowChaseThreshold;
    public float FastChaseThreshold => _fastChaseThreshold;
    public bool IsAggressive { get; private set; }
    public void SetAggressive(bool value) => IsAggressive = value;
    public float EffectiveSlowThreshold => IsAggressive ? _slowChaseThreshold * 0.7f : _slowChaseThreshold;
    public float EffectiveFastThreshold => IsAggressive ? _fastChaseThreshold * 0.7f : _fastChaseThreshold;

    private void Update()
    {
        _currentInterest = Mathf.Max(0f, _currentInterest - _decayRate * Time.deltaTime);

        var echo = EchoSystem.Instance;
        if (echo == null) return;

        var waves = echo.GetActiveWaves();
        foreach (var wave in waves)
        {
            if (_countedWaves.Contains(wave.Id)) continue;

            Vector2 pos = transform.position;
            float dist = Vector2.Distance(wave.Origin, pos);
            if (wave.Radius < dist) continue;

            if (_blockByWalls)
            {
                Vector2 dir = (pos - wave.Origin).normalized;
                if (Physics2D.Raycast(wave.Origin, dir, dist, _wallMask).collider != null)
                    continue;
            }

            _currentInterest = Mathf.Min(_currentInterest + wave.Energy, _interestMax);
            _lastHeardPos = wave.Origin;
            _countedWaves.Add(wave.Id);
        }

        _countedWaves.RemoveWhere(id => !waves.Any(w => w.Id == id));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(_lastHeardPos, 0.15f);
    }
}
