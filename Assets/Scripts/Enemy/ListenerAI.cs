using UnityEngine;

public class ListenerAI : EnemyBase, IStunnable
{
    public enum ListenerState { Patrolling, ChasingSlow, ChasingFast, Returning, Stunned, Waiting }

    [Header("References")]
    [SerializeField] private ListenerSettings _listenerSettings;
    [SerializeField] private ListenerEchoSettings _listenerEchoSettings;
    [SerializeField] private PatrolArea _patrolArea;
    [SerializeField] private EnemyAggression _aggression;
    [SerializeField] private PlayerHealth _playerHealth;

    public enum StunPhase { None, Rest, Awakening, Recovery }
    private StunPhase _stunPhase = StunPhase.None;
    private float _stunRemaining;
    private Vector3 _stunSource;
    private bool _postStun;
    private float _postStunTimer;
    private Vector2 _postStunTarget;
    private bool _hasPostStunTarget;
    private bool _postStunChaseGate;
    private int _postStunGainVersion;
    private bool _postStunHearingBoostEnabled = true;
    private bool _loggedInvalidPostStunHearingMultiplier;
    private MaterialPropertyBlock _mpb;
    private Color _originalColor;
    private bool _hasOriginalColor;

    private ListenerState _state = ListenerState.Patrolling;
    private ListenerState _stateBeforeWait = ListenerState.Patrolling;
    private Vector2 _patrolTarget;
    private bool _hasPatrolTarget;
    private float _waitTimer;
    private Vector2 _gizmoTarget;

    private bool _loggedNullListenerSettings;
    private bool _loggedNullPlayerHealth;

    private ListenerState _lastEchoState = ListenerState.Patrolling;
    private Vector3 _echoLastPosition;
    private float _echoAccumulatedDistance;
    private bool _loggedNullListenerEchoSettings;

    private bool _pendingHit;
    private float _hitCooldownRemaining;

    protected override EnemyBaseSettings Settings => _listenerSettings;

    public StunPhase CurrentStunPhase => _stunPhase;
    public ListenerState CurrentState => _state;
    public float StunRemaining => _stunRemaining;
    public float HitCooldownRemaining => _hitCooldownRemaining;
    public float WaitingTimer => _waitTimer;
    public float WaitTimer => _waitTimer;
    public float PostStunTimer => _postStunTimer;
    public ListenerState StateBeforeWait => _stateBeforeWait;

    public bool IsActive()
    {
        if (_stunPhase != StunPhase.None) return false;
        if (_state == ListenerState.Stunned) return false;
        return true;
    }

    protected override void Awake()
    {
        base.Awake();
        if (_patrolArea == null) _patrolArea = GetComponent<PatrolArea>();
        if (_aggression == null) _aggression = GetComponent<EnemyAggression>();
        if (_listenerSettings != null && _aggression != null)
            _aggression.SetBaseHearingRadius(_listenerSettings.HearingRadius);
        if (_listenerSettings != null)
        {
            float multiplier = _listenerSettings.PostStunHearingMultiplier;
            if (multiplier <= 0f || float.IsNaN(multiplier))
            {
                if (!_loggedInvalidPostStunHearingMultiplier)
                {
                    Debug.LogError("PostStunHearingMultiplier <= 0 or NaN, hearing boost disabled", this);
                    _loggedInvalidPostStunHearingMultiplier = true;
                }
                _postStunHearingBoostEnabled = false;
            }
        }
        if (_SpriteRenderer != null)
        {
            _originalColor = _SpriteRenderer.color;
            _hasOriginalColor = true;
            _SpriteRenderer.SetPropertyBlock(null);
        }
        _mpb = new MaterialPropertyBlock();
        if (_SpriteRenderer != null)
        {
            _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_ContourColor", Color.red);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
        }
        _echoLastPosition = transform.position;
        _lastEchoState = _state;
    }

    protected override void Update()
    {
        if (_listenerSettings == null)
        {
            if (!_loggedNullListenerSettings)
            {
                Debug.LogError("ListenerSettings not assigned", this);
                _loggedNullListenerSettings = true;
            }
            return;
        }

        base.Update();

        if (_patrolArea == null || _aggression == null) return;

        float interest = _aggression.CurrentInterest;
        float slowThreshold = _aggression.EffectiveSlowThreshold;
        float fastThreshold = _aggression.EffectiveFastThreshold;

        if (_hitCooldownRemaining > 0f)
        {
            _hitCooldownRemaining -= Time.deltaTime;
            if (_hitCooldownRemaining < 0f) _hitCooldownRemaining = 0f;
        }

        if (_stunPhase == StunPhase.None && _postStun)
        {
            _postStunTimer -= Time.deltaTime;
            if (_postStunTimer <= 0f)
            {
                _postStun = false;
                _aggression.SetAggressive(false);
                _aggression.SetHearingRadius(_aggression.BaseHearingRadius);
            }
        }

        if (_postStunChaseGate && ShouldReleaseChaseGate(interest, slowThreshold, _aggression.GainVersion, _postStunGainVersion))
            _postStunChaseGate = false;

        if (_stunPhase != StunPhase.None)
        {
            _stunRemaining -= Time.deltaTime;

            switch (_stunPhase)
            {
                case StunPhase.Rest:
                    SetVisualGray();
                    break;
                case StunPhase.Awakening:
                    PulseVisual();
                    break;
                case StunPhase.Recovery:
                    SetVisualRed();
                    break;
            }

            if (_stunRemaining <= 0f)
            {
                if (_stunPhase == StunPhase.Rest)
                {
                    _stunPhase = StunPhase.Awakening;
                    _stunRemaining = _listenerSettings.StunAwakeningDuration;
                }
                else if (_stunPhase == StunPhase.Awakening)
                {
                    _stunPhase = StunPhase.Recovery;
                    _stunRemaining = _listenerSettings.StunRecoveryDuration;
                }
                else if (_stunPhase == StunPhase.Recovery)
                {
                    EndStun();
                }
            }

            _echoLastPosition = transform.position;
            _echoAccumulatedDistance = 0f;
            return;
        }

        if (_state == ListenerState.Waiting)
        {
            _waitTimer -= Time.deltaTime;
            if (_waitTimer <= 0f)
            {
                _waitTimer = 0f;
                if (interest >= fastThreshold && ShouldChaseFromPatrol(interest, slowThreshold, _postStunChaseGate))
                    _state = ListenerState.ChasingFast;
                else if (interest >= slowThreshold && ShouldChaseFromPatrol(interest, slowThreshold, _postStunChaseGate))
                    _state = ListenerState.ChasingSlow;
                else if (_stateBeforeWait == ListenerState.ChasingSlow || _stateBeforeWait == ListenerState.ChasingFast || _stateBeforeWait == ListenerState.Returning)
                    _state = ListenerState.Returning;
                else
                    _state = ListenerState.Patrolling;
            }

            _echoLastPosition = transform.position;
            _echoAccumulatedDistance = 0f;
            return;
        }

        bool canChaseFromPatrol = _state != ListenerState.Patrolling || ShouldChaseFromPatrol(interest, slowThreshold, _postStunChaseGate);

        if (interest >= fastThreshold && _state != ListenerState.Stunned && canChaseFromPatrol)
            _state = ListenerState.ChasingFast;
        else if (interest >= slowThreshold && _state != ListenerState.ChasingFast && _state != ListenerState.Stunned && canChaseFromPatrol)
            _state = ListenerState.ChasingSlow;
        else if (interest < slowThreshold && (_state == ListenerState.ChasingSlow || _state == ListenerState.ChasingFast))
        {
            _state = ListenerState.Returning;
            _hasPostStunTarget = false;
        }

        if (IsStuck && (_state == ListenerState.ChasingSlow || _state == ListenerState.ChasingFast))
        {
            _state = ListenerState.Returning;
            _hasPostStunTarget = false;
            ClearStuck();
        }

        UpdateEchoEmission();

        float speedMult = _postStun ? _listenerSettings.PostStunSpeedMultiplier : 1f;

        switch (_state)
        {
            case ListenerState.Patrolling:
                UpdatePatrolling();
                break;
            case ListenerState.ChasingSlow:
                UpdateChasing(_listenerSettings.SlowChaseSpeed * speedMult);
                break;
            case ListenerState.ChasingFast:
                UpdateChasing(_listenerSettings.FastChaseSpeed * speedMult);
                break;
            case ListenerState.Returning:
                UpdateReturning();
                break;
            case ListenerState.Stunned:
                break;
            case ListenerState.Waiting:
                break;
        }
    }

    protected override void FixedUpdate()
    {
        if (_listenerSettings == null) return;

        if (_pendingHit)
        {
            _pendingHit = false;
            if (_playerHealth != null && !_playerHealth.IsDead && IsActive() && _waitTimer <= 0f && _hitCooldownRemaining <= 0f)
            {
                _playerHealth.TakeDamage(_listenerSettings.Damage);
                _stateBeforeWait = _state;
                _state = ListenerState.Waiting;
                _waitTimer = _listenerSettings.PostHitWaitDuration;
            }
        }

        base.FixedUpdate();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (_listenerSettings == null) return;
        if (_playerHealth == null) return;
        if (_playerHealth.IsDead) return;
        if (!IsActive()) return;
        if (_waitTimer > 0f) return;
        if (_hitCooldownRemaining > 0f) return;
        if (collision == null) return;

        PlayerHealth ph = null;
        if (collision.collider != null)
            ph = collision.collider.GetComponent<PlayerHealth>();
        if (ph == null && collision.gameObject != null)
            ph = collision.gameObject.GetComponent<PlayerHealth>();
        if (ph != _playerHealth) return;

        _pendingHit = true;
    }

    public void Stun(Vector3 sourcePosition)
    {
        if (_listenerSettings == null)
        {
            if (!_loggedNullListenerSettings)
            {
                Debug.LogError("ListenerSettings not assigned", this);
                _loggedNullListenerSettings = true;
            }
            return;
        }

        _waitTimer = 0f;
        _postStun = false;
        _postStunTimer = 0f;

        if (_aggression != null)
        {
            _aggression.SetInterestBlocked(true);
            _aggression.SetHearingRadius(0f);
            _aggression.SetAggressive(false);
        }

        if (_stunPhase != StunPhase.None)
        {
            _stunPhase = StunPhase.Rest;
            _stunRemaining = _listenerSettings.StunRestDuration;
            _stunSource = sourcePosition;
            _hasPostStunTarget = false;
            _state = ListenerState.Stunned;
            SetVisualGray();
            _echoAccumulatedDistance = 0f;
            _echoLastPosition = transform.position;
            return;
        }

        _state = ListenerState.Stunned;
        _hasPatrolTarget = false;
        _waitTimer = 0f;
        _hasPostStunTarget = false;

        _stunPhase = StunPhase.Rest;
        _stunRemaining = _listenerSettings.StunRestDuration;
        _stunSource = sourcePosition;

        ClearStuck();
        SetVisualGray();
        _echoAccumulatedDistance = 0f;
        _echoLastPosition = transform.position;
    }

    private void EndStun()
    {
        _stunPhase = StunPhase.None;
        RestoreVisual();
        ClearStuck();

        _aggression.SetInterestBlocked(false);
        float hearingMultiplier = _postStunHearingBoostEnabled ? _listenerSettings.PostStunHearingMultiplier : 1f;
        _aggression.SetHearingRadius(_aggression.BaseHearingRadius * hearingMultiplier);

        _postStunChaseGate = true;
        _postStunGainVersion = _aggression.GainVersion;
        _postStunTarget = _patrolArea.GetReachablePoint(ComputePostStunTarget((Vector2)_stunSource));
        _state = ListenerState.Patrolling;

        _hasPostStunTarget = true;
        _postStun = true;
        _postStunTimer = _listenerSettings.PostStunDuration;
        _aggression.SetAggressive(true);
        _hitCooldownRemaining = _listenerSettings.PostHitWaitDuration;
    }

    private void UpdatePatrolling()
    {
        if (_hasPostStunTarget)
        {
            float postStunDist = Vector2.Distance(transform.position, _postStunTarget);
            if (postStunDist < _listenerSettings.ArrivalDistance)
            {
                _hasPostStunTarget = false;
            }
            else
            {
                _gizmoTarget = _postStunTarget;
                MoveTowards(_postStunTarget, _listenerSettings.PatrolSpeed * (_postStun ? _listenerSettings.PostStunSpeedMultiplier : 1f));
                return;
            }
        }

        if (_waitTimer > 0f)
        {
            _waitTimer -= Time.deltaTime;
            if (_waitTimer <= 0f)
            {
                _waitTimer = 0f;
                _hasPatrolTarget = false;
            }
            _gizmoTarget = transform.position;
            return;
        }

        if (!_hasPatrolTarget)
        {
            _patrolTarget = _patrolArea.PickNextPoint();
            _hasPatrolTarget = true;
        }

        float dist = Vector2.Distance(transform.position, _patrolTarget);
        if (dist < _listenerSettings.ArrivalDistance)
        {
            _waitTimer = Random.Range(_listenerSettings.WaitTimeMin, _listenerSettings.WaitTimeMax);
            _gizmoTarget = _patrolTarget;
            return;
        }

        _gizmoTarget = _patrolTarget;
        MoveTowards(_patrolTarget, _listenerSettings.PatrolSpeed * (_postStun ? _listenerSettings.PostStunSpeedMultiplier : 1f));
    }

    private void UpdateChasing(float speed)
    {
        if (_hasPostStunTarget)
        {
            float interest = _aggression.CurrentInterest;
            if (Vector2.Distance(_aggression.LastHeardPos, _postStunTarget) > _listenerSettings.PostStunTargetUpdateDistance && interest > _aggression.EffectiveSlowThreshold)
            {
                _postStunTarget = _aggression.LastHeardPos;
            }

            Vector2 target = _patrolArea.GetReachablePoint(_postStunTarget);
            _gizmoTarget = target;
            float dist = Vector2.Distance(transform.position, target);
            if (dist < _listenerSettings.ArrivalDistance)
            {
                _hasPostStunTarget = false;
            }
            else
            {
                MoveTowards(target, speed);
                return;
            }
        }

        Vector2 normalTarget = _patrolArea.GetReachablePoint(_aggression.LastHeardPos);
        _gizmoTarget = normalTarget;
        MoveTowards(normalTarget, speed);
    }

    private void UpdateReturning()
    {
        Vector2 center = _patrolArea.Center;
        _gizmoTarget = center;
        float dist = Vector2.Distance(transform.position, center);
        if (dist < _listenerSettings.ArrivalDistance)
        {
            _state = ListenerState.Patrolling;
            _hasPatrolTarget = false;
            _waitTimer = 0f;
            return;
        }
        MoveTowards(center, _listenerSettings.PatrolSpeed * (_postStun ? _listenerSettings.PostStunSpeedMultiplier : 1f));
    }

    private void SetVisualGray()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_ContourColor", Color.gray);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void SetVisualRed()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_ContourColor", Color.red);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void PulseVisual()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        float t = Mathf.PingPong(Time.time * 2f, 1f);
        _mpb.SetColor("_ContourColor", Color.Lerp(Color.gray, Color.white, t));
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void RestoreVisual()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void UpdateEchoEmission()
    {
        if (_listenerEchoSettings == null)
        {
            if (!_loggedNullListenerEchoSettings)
            {
                Debug.LogError("ListenerEchoSettings not assigned", this);
                _loggedNullListenerEchoSettings = true;
            }
            return;
        }

        if (_lastEchoState != _state)
        {
            _lastEchoState = _state;
            _echoAccumulatedDistance = 0f;
            _echoLastPosition = transform.position;
        }

        if (_stunPhase != StunPhase.None)
        {
            _echoLastPosition = transform.position;
            _echoAccumulatedDistance = 0f;
            return;
        }

        if (_state == ListenerState.Waiting)
        {
            _echoLastPosition = transform.position;
            _echoAccumulatedDistance = 0f;
            return;
        }

        float moved = Vector2.Distance(_echoLastPosition, transform.position);
        _echoLastPosition = transform.position;

        var p = ListenerEchoWaveParamSelector.Get(_state, _listenerEchoSettings);
        if (moved <= 0f || !p.Emit || p.StepDistance <= 0f) return;

        _echoAccumulatedDistance += moved;
        while (_echoAccumulatedDistance >= p.StepDistance)
        {
            _echoAccumulatedDistance -= p.StepDistance;
            EmitListenerEcho(p.MaxRadius, p.Power);
        }
    }

    private void EmitListenerEcho(float maxRadius, float power)
    {
        var echo = EchoSystem.Instance;
        if (echo == null) return;
        echo.TriggerEcho(transform.position, maxRadius, gameObject, power, new Color(1f, 0f, 0f, 1f), _listenerEchoSettings.HighlightDuration);
    }

    public void ResetState()
    {
        _state = ListenerState.Patrolling;
        _stateBeforeWait = ListenerState.Patrolling;
        _stunRemaining = 0f;
        _stunPhase = StunPhase.None;
        _postStun = false;
        _postStunTimer = 0f;
        _hasPostStunTarget = false;
        _postStunChaseGate = false;
        _postStunGainVersion = 0;
        if (_aggression != null)
        {
            _aggression.SetInterestBlocked(false);
            _aggression.SetHearingRadius(_aggression.BaseHearingRadius);
        }
        _hasPatrolTarget = false;
        _waitTimer = 0f;
        _waitTimer = 0f;
        _hitCooldownRemaining = _listenerSettings != null ? _listenerSettings.PostHitWaitDuration : 0f;
        _echoAccumulatedDistance = 0f;
        _echoLastPosition = transform.position;
        _lastEchoState = ListenerState.Patrolling;
        RestoreVisual();
        ClearStuck();
    }

    private void OnDrawGizmosSelected()
    {
        Color c;
        switch (_state)
        {
            case ListenerState.Patrolling: c = Color.yellow; break;
            case ListenerState.ChasingSlow: c = new Color(1f, 0.5f, 0f); break;
            case ListenerState.ChasingFast: c = Color.red; break;
            case ListenerState.Returning: c = Color.gray; break;
            case ListenerState.Waiting: c = Color.magenta; break;
            default: c = Color.white; break;
        }
        Gizmos.color = c;
        Gizmos.DrawLine(transform.position, _gizmoTarget);
    }
}
