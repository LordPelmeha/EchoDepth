using UnityEngine;

[System.Obsolete("ListenerAI now inherits EnemyBase directly.")]
public abstract class EnemyAI : EnemyBase
{
    public enum AIState { Patrolling, Investigating, ReturningToPatrol, Stunned }

    protected AIState _CurrentState = AIState.Patrolling;
    protected SoundEvent _LastSoundEvent;
    protected float _InvestigationTimer;

    [Header("AI")]
    [SerializeField] protected PatrolPath _PatrolPath;
    protected int _CurrentWaypointIndex;

    protected virtual void Start()
    {
        if (_PatrolPath == null)
            _PatrolPath = GetComponent<PatrolPath>();
    }

    public abstract float GetHearingRadius();
    public abstract float GetMoveSpeed();
    public abstract float GetInvestigateWaitTime();
    public abstract float GetSensitivityTo(SoundType type);
    public abstract void OnSoundHeard(SoundEvent evt);

    protected override void Update()
    {
        base.Update();

        if (_CurrentState != AIState.Stunned && IsStuck && _CurrentState != AIState.ReturningToPatrol)
        {
            _CurrentState = AIState.ReturningToPatrol;
            ClearStuck();
            return;
        }

        switch (_CurrentState)
        {
            case AIState.Patrolling:
                UpdatePatrolling();
                break;
            case AIState.Investigating:
                UpdateInvestigating();
                break;
            case AIState.ReturningToPatrol:
                UpdateReturningToPatrol();
                break;
            case AIState.Stunned:
                break;
        }
    }

    protected virtual void UpdatePatrolling()
    {
        if (_PatrolPath == null)
            _PatrolPath = GetComponent<PatrolPath>();
        if (_PatrolPath == null || _PatrolPath.Waypoints == null || _PatrolPath.Waypoints.Length == 0)
            return;

        Transform target = _PatrolPath.Waypoints[_CurrentWaypointIndex];
        MoveTowards(target.position, GetMoveSpeed());

        if (Vector3.Distance(transform.position, target.position) < 0.2f)
        {
            _CurrentWaypointIndex = (_CurrentWaypointIndex + 1) % _PatrolPath.Waypoints.Length;
        }
    }

    protected virtual void UpdateInvestigating()
    {
        _InvestigationTimer -= Time.deltaTime;

        if (_LastSoundEvent.Source != null)
        {
            MoveTowards(_LastSoundEvent.Position, GetMoveSpeed());
        }

        if (_InvestigationTimer <= 0f)
        {
            _CurrentState = AIState.ReturningToPatrol;
            ClearStuck();
        }
    }

    protected virtual void UpdateReturningToPatrol()
    {
        Transform target = GetNearestWaypoint();
        if (target != null)
        {
            MoveTowards(target.position, GetMoveSpeed());
            if (Vector3.Distance(transform.position, target.position) < 0.2f)
            {
                _CurrentState = AIState.Patrolling;
                _CurrentWaypointIndex = GetWaypointIndex(target);
            }
        }
        else
        {
            _CurrentState = AIState.Patrolling;
        }
    }

    protected virtual Transform GetNearestWaypoint()
    {
        if (_PatrolPath == null || _PatrolPath.Waypoints == null || _PatrolPath.Waypoints.Length == 0)
            return null;

        Transform nearest = null;
        float nearestDist = float.MaxValue;
        foreach (var wp in _PatrolPath.Waypoints)
        {
            if (wp == null) continue;
            float d = Vector3.Distance(transform.position, wp.position);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearest = wp;
            }
        }
        return nearest;
    }

    protected virtual int GetWaypointIndex(Transform target)
    {
        if (_PatrolPath == null || _PatrolPath.Waypoints == null) return 0;
        for (int i = 0; i < _PatrolPath.Waypoints.Length; i++)
        {
            if (_PatrolPath.Waypoints[i] == target) return i;
        }
        return 0;
    }

    protected void EnterInvestigating(SoundEvent evt)
    {
        _LastSoundEvent = evt;
        _CurrentState = AIState.Investigating;
        _InvestigationTimer = GetInvestigateWaitTime();
        ClearStuck();
    }

    public AIState CurrentState => _CurrentState;
}
