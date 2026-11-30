using UnityEngine;

public class PatrolArea : MonoBehaviour
{
    [SerializeField] private float _patrolRadius = 5f;
    [SerializeField] private float _minWaitTime = 2f;
    [SerializeField] private float _maxWaitTime = 5f;
    [SerializeField] private PhysicsLayers _physicsLayers;
    [SerializeField] private Transform _centerOverride;

    private Vector2 _center;
    public Vector2 Center => _center;
    public LayerMask WallMask
    {
        get
        {
            if (_physicsLayers == null)
            {
                if (!_loggedNullPhysicsLayers)
                {
                    Debug.LogError("PhysicsLayers not assigned", this);
                    _loggedNullPhysicsLayers = true;
                }
                return 0;
            }
            return _physicsLayers.WallMask;
        }
    }
    public float MinWaitTime => _minWaitTime;
    public float MaxWaitTime => _maxWaitTime;
    public float PatrolRadius => _patrolRadius;

    private bool _loggedNullPhysicsLayers;

    private void Awake()
    {
        _center = _centerOverride != null ? (Vector2)_centerOverride.position : (Vector2)transform.position;
    }

    public Vector2 PickNextPoint()
    {
        Vector2 pos = transform.position;
        Vector2 candidate = _center + Random.insideUnitCircle * _patrolRadius;
        Vector2 dir = (candidate - pos).normalized;
        float dist = Vector2.Distance(pos, candidate);
        var hit = Physics2D.Raycast(pos, dir, dist, WallMask);
        if (hit.collider == null) return candidate;
        return hit.point - dir * 0.5f;
    }

    public Vector2 GetReachablePoint(Vector2 target)
    {
        Vector2 pos = transform.position;
        Vector2 dir = (target - pos).normalized;
        float dist = Vector2.Distance(pos, target);
        var hit = Physics2D.Raycast(pos, dir, dist, WallMask);
        if (hit.collider == null) return target;
        return hit.point - dir * 0.5f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(_center, _patrolRadius);
    }
}
