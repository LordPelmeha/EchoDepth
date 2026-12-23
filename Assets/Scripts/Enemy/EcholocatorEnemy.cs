using UnityEngine;

public class EcholocatorEnemy : EnemyBase, IStunnable
{
    public enum EcholocatorState { Patrolling, ChasingSlow, Chasing, Stunned }
    public enum StunPhase { None, Rest, Awakening, Recovery }

    [Header("References")]
    [SerializeField] private EcholocatorSettings _settings;
    [SerializeField] private PatrolArea _patrolArea;
    [SerializeField] private EnemyAggression _aggression;
    [SerializeField] private PlayerHealth _playerHealth;

    private EcholocatorState _state = EcholocatorState.Patrolling;
    private StunPhase _stunPhase = StunPhase.None;
    private float _stunRemaining;
    private Vector3 _stunSource;

    private Vector2 _patrolTarget;
    private bool _hasPatrolTarget;
    private float _waitTimer;
    private float _clickTimer;

    private Vector2 _gizmoTarget;

    private MaterialPropertyBlock _mpb;
    private Color _originalColor;
    private bool _hasOriginalColor;

    private bool _pendingHit;
    private float _hitCooldownRemaining;

    private bool _postStun;
    private float _postStunTimer;
    private Vector2 _postStunTarget;
    private bool _hasPostStunTarget;
    private bool _postStunChaseGate;
    private int _postStunGainVersion;

    private bool _slowChaseEnabled = true;
    private bool _postStunWindowEnabled = true;
    private bool _postStunSpeedEnabled = true;
    private bool _postStunClickRadiusEnabled = true;
    private bool _loggedInvalidSlowChaseSpeed;
    private bool _loggedInvalidPostStunDuration;
    private bool _loggedInvalidPostStunSpeedMultiplier;
    private bool _loggedInvalidPostStunClickRadiusMultiplier;

    private Collider2D[] _neighborBuffer = new Collider2D[64];

    private bool _loggedNullSettings;
    private bool _loggedNullPatrolArea;
    private bool _loggedNullAggression;
    private bool _loggedNullPlayerHealth;

    protected override EnemyBaseSettings Settings => _settings;

    public StunPhase CurrentStunPhase => _stunPhase;
    public EcholocatorState CurrentState => _state;
    public float StunRemaining => _stunRemaining;
    public float HitCooldownRemaining => _hitCooldownRemaining;

    public bool IsActive()
    {
        if (_stunPhase != StunPhase.None) return false;
        if (_state == EcholocatorState.Stunned) return false;
        return true;
    }

    protected override void Awake()
    {
        base.Awake();
        if (_patrolArea == null) _patrolArea = GetComponent<PatrolArea>();
        if (_aggression == null) _aggression = GetComponent<EnemyAggression>();
        if (_SpriteRenderer != null)
        {
            _originalColor = _SpriteRenderer.color;
            _hasOriginalColor = true;
            _SpriteRenderer.SetPropertyBlock(null);
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _SpriteRenderer.GetPropertyBlock(_mpb);
            _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
            _SpriteRenderer.SetPropertyBlock(_mpb);
        }
        _mpb = new MaterialPropertyBlock();
        ValidateSettingsFields();
    }

    private void ValidateSettingsFields()
    {
        if (_settings == null) return;

        if (_settings.SlowChaseSpeed <= 0f || float.IsNaN(_settings.SlowChaseSpeed))
        {
            if (!_loggedInvalidSlowChaseSpeed)
            {
                Debug.LogError("SlowChaseSpeed <= 0 or NaN, slow chase disabled", this);
                _loggedInvalidSlowChaseSpeed = true;
            }
            _slowChaseEnabled = false;
        }

        if (_settings.PostStunDuration <= 0f || float.IsNaN(_settings.PostStunDuration))
        {
            if (!_loggedInvalidPostStunDuration)
            {
                Debug.LogError("PostStunDuration <= 0 or NaN, post-stun window disabled", this);
                _loggedInvalidPostStunDuration = true;
            }
            _postStunWindowEnabled = false;
        }

        if (_settings.PostStunSpeedMultiplier <= 0f || float.IsNaN(_settings.PostStunSpeedMultiplier))
        {
            if (!_loggedInvalidPostStunSpeedMultiplier)
            {
                Debug.LogError("PostStunSpeedMultiplier <= 0 or NaN, post-stun speed boost disabled", this);
                _loggedInvalidPostStunSpeedMultiplier = true;
            }
            _postStunSpeedEnabled = false;
        }

        if (_settings.PostStunClickRadiusMultiplier <= 0f || float.IsNaN(_settings.PostStunClickRadiusMultiplier))
        {
            if (!_loggedInvalidPostStunClickRadiusMultiplier)
            {
                Debug.LogError("PostStunClickRadiusMultiplier <= 0 or NaN, post-stun click radius boost disabled", this);
                _loggedInvalidPostStunClickRadiusMultiplier = true;
            }
            _postStunClickRadiusEnabled = false;
        }
    }

    private float PostStunSpeedMultiplierEffective => _postStunSpeedEnabled && _settings != null ? _settings.PostStunSpeedMultiplier : 1f;

    private float PostStunClickMultiplierEffective => _postStunClickRadiusEnabled && _settings != null ? _settings.PostStunClickRadiusMultiplier : 1f;

    protected override void Update()
    {
        if (_settings == null)
        {
            if (!_loggedNullSettings)
            {
                Debug.LogError("EcholocatorSettings not assigned", this);
                _loggedNullSettings = true;
            }
            return;
        }
        base.Update();

        if (_patrolArea == null)
        {
            if (!_loggedNullPatrolArea)
            {
                Debug.LogError("PatrolArea not assigned", this);
                _loggedNullPatrolArea = true;
            }
            return;
        }
        if (_aggression == null)
        {
            if (!_loggedNullAggression)
            {
                Debug.LogError("EnemyAggression not assigned", this);
                _loggedNullAggression = true;
            }
            return;
        }
        if (_playerHealth == null)
        {
            if (!_loggedNullPlayerHealth)
            {
                Debug.LogError("PlayerHealth not assigned", this);
                _loggedNullPlayerHealth = true;
            }
            return;
        }

        if (_hitCooldownRemaining > 0f)
        {
            _hitCooldownRemaining -= Time.deltaTime;
            if (_hitCooldownRemaining < 0f) _hitCooldownRemaining = 0f;
        }

        Vector3 playerPos = _playerHealth.transform.position;
        float interest = _aggression.CurrentInterest;
        float slowThreshold = _aggression.EffectiveSlowThreshold;
        float fastThreshold = _aggression.EffectiveFastThreshold;
        bool isAlert = interest >= slowThreshold;

        if (_stunPhase == StunPhase.None && _postStun)
        {
            _postStunTimer -= Time.deltaTime;
            if (_postStunTimer <= 0f)
            {
                _postStun = false;
                _aggression.SetAggressive(false);
            }
        }

        if (_postStunChaseGate && ShouldReleaseChaseGate(interest, slowThreshold, _aggression.GainVersion, _postStunGainVersion))
            _postStunChaseGate = false;

        float baseWaveRadius = isAlert ? _settings.AlertWaveRadius : _settings.CalmWaveRadius;
        float currentWaveRadius = EcholocatorRules.GetEffectiveClickRadius(baseWaveRadius, _postStun, PostStunClickMultiplierEffective);
        float clickInterval = isAlert ? _settings.AlertClickInterval : _settings.CalmClickInterval;

        if (_stunPhase != StunPhase.None)
        {
            _aggression.SetHearingRadius(0f);
            _stunRemaining -= Time.deltaTime;

            switch (_stunPhase)
            {
                case StunPhase.Rest: SetVisualGray(); break;
                case StunPhase.Awakening: PulseVisual(); break;
                case StunPhase.Recovery: SetVisualRed(); break;
            }

            if (_stunRemaining <= 0f)
            {
                if (_stunPhase == StunPhase.Rest)
                {
                    _stunPhase = StunPhase.Awakening;
                    _stunRemaining = _settings.StunAwakeningDuration;
                }
                else if (_stunPhase == StunPhase.Awakening)
                {
                    _stunPhase = StunPhase.Recovery;
                    _stunRemaining = _settings.StunRecoveryDuration;
                }
                else if (_stunPhase == StunPhase.Recovery)
                {
                    EndStun();
                }
            }
            return;
        }

        _aggression.SetHearingRadius(currentWaveRadius);

        bool canChaseFromPatrol = _state != EcholocatorState.Patrolling || ShouldChaseFromPatrol(interest, slowThreshold, _postStunChaseGate);

        if (interest >= fastThreshold && canChaseFromPatrol)
            _state = EcholocatorState.Chasing;
        else if (_slowChaseEnabled && interest >= slowThreshold && _state != EcholocatorState.Chasing && canChaseFromPatrol)
            _state = EcholocatorState.ChasingSlow;
        else if (interest < slowThreshold && (_state == EcholocatorState.Chasing || _state == EcholocatorState.ChasingSlow))
            _state = EcholocatorState.Patrolling;

        if (IsStuck && (_state == EcholocatorState.Chasing || _state == EcholocatorState.ChasingSlow))
        {
            _state = EcholocatorState.Patrolling;
            ClearStuck();
        }

        _clickTimer -= Time.deltaTime;
        if (_clickTimer <= 0f)
        {
            DoClick(currentWaveRadius, playerPos);
            _clickTimer = clickInterval;
        }

        switch (_state)
        {
            case EcholocatorState.Patrolling:
                UpdatePatrolling();
                break;
            case EcholocatorState.ChasingSlow:
                UpdateChasingSlow();
                break;
            case EcholocatorState.Chasing:
                UpdateChasing();
                break;
        }
    }

    protected override void FixedUpdate()
    {
        if (_settings == null) return;

        if (_pendingHit)
        {
            _pendingHit = false;
            if (_playerHealth != null && !_playerHealth.IsDead && IsActive() && _hitCooldownRemaining <= 0f)
            {
                _playerHealth.TakeDamage(_settings.Damage);
                _hitCooldownRemaining = _settings.PostHitWaitDuration;
            }
        }

        base.FixedUpdate();
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (_settings == null) return;
        if (_playerHealth == null) return;
        if (_playerHealth.IsDead) return;
        if (!IsActive()) return;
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
        if (_settings == null)
        {
            if (!_loggedNullSettings)
            {
                Debug.LogError("EcholocatorSettings not assigned", this);
                _loggedNullSettings = true;
            }
            return;
        }

        _state = EcholocatorState.Stunned;
        _hasPatrolTarget = false;
        _hasPostStunTarget = false;
        _waitTimer = 0f;
        _postStun = false;
        _postStunTimer = 0f;

        if (_aggression != null)
        {
            _aggression.SetInterestBlocked(true);
            _aggression.SetHearingRadius(0f);
            _aggression.SetAggressive(false);
        }

        _stunPhase = StunPhase.Rest;
        _stunRemaining = _settings.StunRestDuration;
        _stunSource = sourcePosition;

        ClearStuck();
        SetVisualGray();
    }

    private void EndStun()
    {
        _stunPhase = StunPhase.None;
        RestoreVisual();
        ClearStuck();

        if (_aggression != null)
        {
            _aggression.SetInterestBlocked(false);
            _postStunChaseGate = true;
            _postStunGainVersion = _aggression.GainVersion;
        }

        _postStunTarget = _patrolArea.GetReachablePoint(ComputePostStunTarget((Vector2)_stunSource));
        _hasPostStunTarget = true;
        _state = EcholocatorState.Patrolling;
        _hasPatrolTarget = false;
        _waitTimer = 0f;
        _clickTimer = 0f;

        if (_postStunWindowEnabled && _aggression != null)
        {
            _postStun = true;
            _postStunTimer = _settings.PostStunDuration;
            _aggression.SetAggressive(true);
        }
    }

    private void UpdatePatrolling()
    {
        if (_hasPostStunTarget)
        {
            float postStunDist = Vector2.Distance(transform.position, _postStunTarget);
            if (postStunDist < _settings.ArrivalDistance)
            {
                _hasPostStunTarget = false;
            }
            else
            {
                _gizmoTarget = _postStunTarget;
                MoveTowards(_postStunTarget, _settings.PatrolSpeed * (_postStun ? PostStunSpeedMultiplierEffective : 1f));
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
        if (dist < _settings.ArrivalDistance)
        {
            _waitTimer = Random.Range(_settings.WaitTimeMin, _settings.WaitTimeMax);
            _gizmoTarget = _patrolTarget;
            return;
        }

        _gizmoTarget = _patrolTarget;
        MoveTowards(_patrolTarget, _settings.PatrolSpeed * (_postStun ? PostStunSpeedMultiplierEffective : 1f));
    }

    private void UpdateChasingSlow()
    {
        Vector2 target = _patrolArea.GetReachablePoint(_aggression.LastHeardPos);
        _gizmoTarget = target;
        MoveTowards(target, _settings.SlowChaseSpeed * (_postStun ? PostStunSpeedMultiplierEffective : 1f));
    }

    private void UpdateChasing()
    {
        Vector2 target = _patrolArea.GetReachablePoint(_aggression.LastHeardPos);
        _gizmoTarget = target;
        MoveTowards(target, _settings.ChaseSpeed * (_postStun ? PostStunSpeedMultiplierEffective : 1f));
    }

    private void DoClick(float waveRadius, Vector3 playerPos)
    {
        var echo = EchoSystem.Instance;
        if (echo != null)
        {
            echo.TriggerEcho(transform.position, waveRadius, gameObject, _settings.ClickWavePower, Color.red, _settings.HighlightDuration);
        }

        float playerDistance = Vector2.Distance(transform.position, playerPos);
        if (playerDistance > waveRadius) return;

        int count = Physics2D.OverlapCircleNonAlloc(transform.position, waveRadius, _neighborBuffer);
        for (int i = 0; i < count; i++)
        {
            var col = _neighborBuffer[i];
            if (col == null) continue;
            var neighborAgg = col.GetComponent<EnemyAggression>();
            if (neighborAgg == null) continue;
            if (neighborAgg == _aggression) continue;
            if (neighborAgg.IsInterestBlocked) continue;

            Vector2 neighborPos = col.transform.position;
            float playerToNeighbor = Vector2.Distance(playerPos, neighborPos);
            if (!EcholocatorRules.NeighborShouldGainInterest(playerToNeighbor, neighborAgg.HearingRadius)) continue;

            if (neighborAgg.BlockByWalls)
            {
                int wallMask = _patrolArea.WallMask;

                Vector2 from = transform.position;
                float d = Vector2.Distance(from, neighborPos);
                Vector2 dir = (neighborPos - from).normalized;
                var hit = Physics2D.Raycast(from, dir, d, wallMask);
                if (hit.collider != null) continue;

                float playerWallDist = Vector2.Distance(playerPos, neighborPos);
                Vector2 playerDir = (neighborPos - (Vector2)playerPos).normalized;
                var playerHit = Physics2D.Raycast(playerPos, playerDir, playerWallDist, wallMask);
                if (playerHit.collider != null) continue;
            }

            neighborAgg.AddInterest(_settings.NeighborInterestGain, (Vector2)playerPos);
        }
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

    private void SetVisualRed()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_ContourColor", Color.red);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void RestoreVisual()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetColor("_ContourColor", Color.red);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, _gizmoTarget);
    }
}