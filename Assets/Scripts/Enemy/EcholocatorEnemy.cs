using UnityEngine;

public class EcholocatorEnemy : EnemyBase, IStunnable
{
    public enum EcholocatorState { Patrolling, ChasingSlow, Stunned }
    public enum StunPhase { None, Rest, Awakening, Recovery }

    [Header("References")]
    [SerializeField] private FMODUnity.StudioEventEmitter _clickEmitter;
    [SerializeField] private FMODUnity.StudioEventEmitter _stunEmitter;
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
    private bool _chaseBlocked;
    private int _blockedSignalVersion;

    private bool _slowChaseEnabled = true;
    private bool _postStunWindowEnabled = true;
    private bool _postStunSpeedEnabled = true;
    private bool _postStunClickRadiusEnabled = true;
    private bool _loggedInvalidSlowChaseSpeed;
    private bool _loggedInvalidPostStunDuration;
    private bool _loggedInvalidPostStunSpeedMultiplier;
    private bool _loggedInvalidPostStunClickRadiusMultiplier;

    private readonly System.Collections.Generic.HashSet<WaveFront> _resolvedClicks = new();
    private Rigidbody2D _playerBody;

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
        if (_playerHealth != null) _playerBody = _playerHealth.GetComponent<Rigidbody2D>();
        if (_patrolArea == null) _patrolArea = GetComponent<PatrolArea>();
        if (_aggression == null) _aggression = GetComponent<EnemyAggression>();
        if (_SpriteRenderer != null)
        {
            _originalColor = _SpriteRenderer.color;
            _hasOriginalColor = true;
            _SpriteRenderer.SetPropertyBlock(null);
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

        float interest = _aggression.CurrentInterest;
        float slowThreshold = _aggression.EffectiveSlowThreshold;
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

        if (_chaseBlocked && ShouldReleaseChaseGate(interest, slowThreshold, _aggression.GainVersion, _blockedSignalVersion))
            _chaseBlocked = false;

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

        if (IsStuck)
        {
            _chaseBlocked = _state == EcholocatorState.ChasingSlow || _chaseBlocked;
            _blockedSignalVersion = _aggression.GainVersion;
            _hasPatrolTarget = false;
            _hasPostStunTarget = false;
            _waitTimer = 0f;
            ClearStuck();
            _state = EcholocatorState.Patrolling;
        }

        bool canChaseFromPatrol = !_chaseBlocked;

        if (_slowChaseEnabled && isAlert && canChaseFromPatrol)
        {
            _state = EcholocatorState.ChasingSlow;
            _hasPostStunTarget = false;
            _waitTimer = 0f;
        }
        else
            _state = EcholocatorState.Patrolling;

        if (isAlert) _clickTimer = Mathf.Min(_clickTimer, clickInterval);
        _clickTimer -= Time.deltaTime;
        if (_clickTimer <= 0f)
        {
            DoClick(currentWaveRadius);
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
        }
    }

    protected override void FixedUpdate()
    {
        if (_settings == null) return;

        if (_pendingHit)
        {
            _pendingHit = false;
            if (_playerHealth != null && !_playerHealth.IsDead && IsActive() && _hitCooldownRemaining <= 0f &&
                _playerHealth.TryTakeDamage(_settings.Damage))
            {
                _hitCooldownRemaining = _settings.PostHitWaitDuration;
            }
        }

        base.FixedUpdate();
    }

    private void OnCollisionEnter2D(Collision2D collision) => QueueContact(collision);
    private void OnCollisionStay2D(Collision2D collision) => QueueContact(collision);

    private void QueueContact(Collision2D collision)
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

        if (_state != EcholocatorState.Stunned && _stunEmitter != null)
            _stunEmitter.Play();
        _state = EcholocatorState.Stunned;
        _hasPatrolTarget = false;
        _hasPostStunTarget = false;
        _waitTimer = 0f;
        _pendingHit = false;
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
            _chaseBlocked = true;
            _blockedSignalVersion = _aggression.GainVersion;
        }

        _postStunTarget = ComputePostStunTarget((Vector2)_stunSource);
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
            if (postStunDist <= _settings.ArrivalDistance)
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
        if (dist <= _settings.ArrivalDistance)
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
        Vector2 target = _aggression.LastHeardPos;
        _gizmoTarget = target;
        MoveTowards(target, _settings.SlowChaseSpeed * (_postStun ? PostStunSpeedMultiplierEffective : 1f));
    }

    private void DoClick(float waveRadius)
    {
        if (_clickEmitter != null) _clickEmitter.Play();
        var echo = EchoSystem.Instance;
        if (echo != null)
        {
            echo.TriggerEcho(transform.position, waveRadius, gameObject, _settings.ClickWavePower, Color.red, _settings.HighlightDuration);
        }

    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        var echo = EchoSystem.Instance;
        if (echo == null || !_playerBody || !_aggression || !_patrolArea || !_settings) return;

        var waves = echo.GetActiveWaves();
        _resolvedClicks.RemoveWhere(click => !System.Linq.Enumerable.Contains(waves, click));
        Vector2 player = _playerBody.position;
        foreach (var wave in waves)
        {
            if (wave.Owner != gameObject || _resolvedClicks.Contains(wave)) continue;
            bool reached = Vector2.Distance(wave.Origin, player) <= wave.Radius;
            if (!reached && wave.Radius < wave.MaxRadius && IsActive()) continue;

            // Resolve once, even when the player was still or shielded at the front.
            _resolvedClicks.Add(wave);
            if (!reached || !IsActive() || _playerHealth.IsDead ||
                !EcholocatorRules.DetectsMovement(_playerBody.linearVelocity.sqrMagnitude)) continue;
            if (Physics2D.Linecast(wave.Origin, player, _patrolArea.WallMask)) continue;

            _aggression.AddInterest(_aggression.EffectiveSlowThreshold + _settings.NeighborInterestGain, player);
            foreach (var enemy in AllEnemies)
            {
                if (enemy == this || !enemy.TryGetComponent<EnemyAggression>(out var neighbor) ||
                    neighbor.IsInterestBlocked) continue;

                Vector2 position = enemy.transform.position;
                if (Vector2.Distance(wave.Origin, position) > wave.MaxRadius ||
                    !EcholocatorRules.NeighborShouldGainInterest(Vector2.Distance(player, position), neighbor.HearingRadius))
                    continue;
                if (neighbor.BlockByWalls && (Physics2D.Linecast(wave.Origin, position, _patrolArea.WallMask) ||
                    Physics2D.Linecast(player, position, _patrolArea.WallMask))) continue;
                neighbor.AddInterest(_settings.NeighborInterestGain, player);
            }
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
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void RestoreVisual()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);

        // сохраняем то, что выставляет EnemyBase (проявление от эха) и шейдер
        Vector4 reveal = _mpb.GetVector("_EnemyReveal");
        float selfId = _mpb.GetFloat("_SelfId");

        _mpb.Clear();
        _mpb.SetVector("_EnemyReveal", reveal);
        _mpb.SetFloat("_SelfId", selfId);
        _SpriteRenderer.SetPropertyBlock(_mpb);   // _ContourColor снова берётся из материала
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(transform.position, _gizmoTarget);
    }
}
