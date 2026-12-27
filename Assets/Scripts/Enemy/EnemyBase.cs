using System.Collections.Generic;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour
{
    [Header("References")]
    [SerializeField] protected Rigidbody2D _Rigidbody;
    [SerializeField] protected SpriteRenderer _SpriteRenderer;
    [SerializeField] protected Collider2D _Collider;
    [SerializeField] private PhysicsLayers _physicsLayers;

    [Header("Debug Visual")]
    [SerializeField] private Color _DebugColor = Color.red;

    private readonly Dictionary<WaveFront, float> _revealHits = new Dictionary<WaveFront, float>();
    private readonly List<WaveFront> _expiredRevealHits = new List<WaveFront>();
    private MaterialPropertyBlock _revealProperties;
    private static readonly int EnemyRevealId = Shader.PropertyToID("_EnemyReveal");

    private float _bestDistance;
    private Vector2 _progressTarget;
    private bool _trackingProgress;
    private float _StuckTimer;
    private bool _loggedNullPhysicsLayers;
    private bool _loggedNullEnemyBaseSettings;

    private Vector3 _MoveTarget;
    private float _MoveSpeed;
    private bool _HasMoveTarget;

    protected abstract EnemyBaseSettings Settings { get; }

    public static Vector2 ComputePostStunTarget(Vector2 shotSource) => shotSource;

    public static bool ShouldChaseFromPatrol(float interest, float slowThreshold, bool chaseGateActive) => !chaseGateActive && interest >= slowThreshold;

    public static bool ShouldReleaseChaseGate(float interest, float slowThreshold, int gainVersionNow, int gainVersionAtStun) => gainVersionNow != gainVersionAtStun || interest < slowThreshold;

    public static bool WaveTouchesEnemy(float dist, float waveRadius, bool isOwnWave) => !isOwnWave && dist <= waveRadius;

    public static bool HighlightTouchesEnemy(float dist, float maxRadius, float age, float duration, float echoSpeed, bool isOwnWave) => !isOwnWave && echoSpeed > 0f && dist <= maxRadius && age >= dist / echoSpeed && age < duration;

    public bool IsStuck => Settings != null && _StuckTimer >= Settings.StuckTime;

    protected virtual void Awake()
    {
        if (_Rigidbody == null) _Rigidbody = GetComponent<Rigidbody2D>();
        if (_SpriteRenderer == null) _SpriteRenderer = GetComponent<SpriteRenderer>();
        if (_Collider == null) _Collider = GetComponent<Collider2D>();

        if (_SpriteRenderer != null && _SpriteRenderer.sprite == null)
        {
            var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int x = 0; x < 32; x++)
                for (int y = 0; y < 32; y++)
                    tex.SetPixel(x, y, _DebugColor);
            tex.Apply();
            _SpriteRenderer.sprite = Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f);
        }

        _trackingProgress = false;

        ClearReveal();
    }

    protected virtual void Update()
    {
        if (Settings == null)
        {
            if (!_loggedNullEnemyBaseSettings)
            {
                Debug.LogError("EnemyBaseSettings not assigned", this);
                _loggedNullEnemyBaseSettings = true;
            }
            return;
        }
        _HasMoveTarget = false;
    }

    protected virtual void LateUpdate()
    {
        if (Settings == null)
        {
            if (!_loggedNullEnemyBaseSettings)
            {
                Debug.LogError("EnemyBaseSettings not assigned", this);
                _loggedNullEnemyBaseSettings = true;
            }
            return;
        }
        UpdateVisibility();
    }

    protected virtual void FixedUpdate()
    {
        if (Settings == null)
        {
            if (!_loggedNullEnemyBaseSettings)
            {
                Debug.LogError("EnemyBaseSettings not assigned", this);
                _loggedNullEnemyBaseSettings = true;
            }
            return;
        }
        if (!_HasMoveTarget || _Rigidbody == null)
        {
            ClearStuck();
            return;
        }

        Vector3 current = _Rigidbody.position;
        Vector3 toTarget = _MoveTarget - current;
        if (toTarget.magnitude <= Settings.ArrivalDistance)
        {
            ClearStuck();
            return;
        }

        UpdateStuckDetection(_MoveTarget, toTarget.magnitude);
        Vector3 direction = toTarget.normalized;

        int wallMask;
        if (_physicsLayers == null)
        {
            if (!_loggedNullPhysicsLayers)
            {
                Debug.LogError("PhysicsLayers not assigned", this);
                _loggedNullPhysicsLayers = true;
            }
            wallMask = 0;
        }
        else
        {
            wallMask = _physicsLayers.WallMask;
        }
        RaycastHit2D hit = Physics2D.Raycast(current, direction, Settings.MoveRayLength, wallMask);
        if (hit.collider != null)
        {
            Vector3 leftDir = Quaternion.Euler(0, 0, Settings.AvoidanceAngle) * direction;
            Vector3 rightDir = Quaternion.Euler(0, 0, -Settings.AvoidanceAngle) * direction;

            bool leftClear = Physics2D.Raycast(current, leftDir, Settings.MoveRayLength, wallMask).collider == null;
            bool rightClear = Physics2D.Raycast(current, rightDir, Settings.MoveRayLength, wallMask).collider == null;

            if (leftClear)
                direction = leftDir;
            else if (rightClear)
                direction = rightDir;
            else
            {
                _HasMoveTarget = false;
                return;
            }
        }

        float step = Mathf.Min(toTarget.magnitude, _MoveSpeed * Time.fixedDeltaTime);
        Vector3 nextPos = current + direction * step;
        _Rigidbody.MovePosition(nextPos);

        if (_SpriteRenderer != null && direction.x != 0f)
        {
            _SpriteRenderer.flipX = direction.x < 0f;
        }
    }

    private void UpdateStuckDetection(Vector2 target, float distance)
    {
        if (!_trackingProgress || target != _progressTarget || _bestDistance - distance >= Settings.StuckDistance)
        {
            _trackingProgress = true;
            _progressTarget = target;
            _bestDistance = distance;
            _StuckTimer = 0f;
            return;
        }
        _StuckTimer += Time.fixedDeltaTime;
    }

    private static readonly List<EnemyBase> _allEnemies = new List<EnemyBase>();

    public static IReadOnlyList<EnemyBase> AllEnemies => _allEnemies;

    protected virtual void OnEnable()
    {
        if (!_allEnemies.Contains(this)) _allEnemies.Add(this);
    }

    protected virtual void OnDisable()
    {
        _allEnemies.Remove(this);
        ClearReveal();
    }

    public bool IsLitByWave(WaveFront wave)
    {
        if (wave == null || wave.Owner == gameObject) return false;
        Vector2 nearest = NearestSpritePoint(wave.Origin);
        float dist = Vector2.Distance(wave.Origin, nearest);
        if (dist > wave.MaxRadius) return false;
        if (IsWallBlocked(wave.Origin, nearest, dist)) return false;
        return true;
    }

    public bool IsLitByHighlight(EchoHighlight highlight)
    {
        if (highlight == null || highlight.Owner == gameObject) return false;
        Vector2 nearest = NearestSpritePoint(highlight.Origin);
        float dist = Vector2.Distance(highlight.Origin, nearest);
        if (dist > highlight.MaxRadius) return false;
        if (IsWallBlocked(highlight.Origin, nearest, dist)) return false;
        return true;
    }

    private Vector2 NearestSpritePoint(Vector2 origin)
    {
        if (_SpriteRenderer == null) return (Vector2)transform.position;
        Bounds b = _SpriteRenderer.bounds;
        return new Vector2(
            Mathf.Clamp(origin.x, b.min.x, b.max.x),
            Mathf.Clamp(origin.y, b.min.y, b.max.y));
    }

    public static float RevealBrightness(float power, float duration, float elapsed)
    {
        if (duration <= 0f || elapsed >= duration) return 0f;
        return Mathf.Clamp01(power) * (1f - Mathf.Clamp01(elapsed / duration));
    }

    private void UpdateVisibility()
    {
        var echo = EchoSystem.Instance;
        if (echo == null || !echo.isActiveAndEnabled)
        {
            ClearReveal();
            return;
        }

        float now = Time.time;
        var waves = echo.GetActiveWaves();
        foreach (var wave in waves)
        {
            if (wave == null || wave.Owner == gameObject || wave.HighlightDuration <= 0f ||
                wave.Power <= 0f || _revealHits.ContainsKey(wave)) continue;

            Vector2 nearest = NearestSpritePoint(wave.Origin);
            float distance = Vector2.Distance(wave.Origin, nearest);
            if (!WaveTouchesEnemy(distance, wave.Radius, false)) continue;
            if (IsWallBlocked(wave.Origin, nearest, distance)) continue;

            _revealHits.Add(wave, now);
        }

        float brightness = 0f;
        _expiredRevealHits.Clear();
        foreach (var hit in _revealHits)
        {
            var wave = hit.Key;
            float contribution = RevealBrightness(wave.Power, wave.HighlightDuration, now - hit.Value);
            brightness = Mathf.Max(brightness, contribution);

            // Keep the hit recorded until the wave disappears, even after its reveal expires.
            if (contribution > 0f) continue;
            bool waveActive = false;
            foreach (var activeWave in waves)
            {
                if (activeWave != wave) continue;
                waveActive = true;
                break;
            }
            if (!waveActive) _expiredRevealHits.Add(wave);
        }
        foreach (var wave in _expiredRevealHits)
            _revealHits.Remove(wave);

        ApplyReveal(brightness);
    }

    public void ClearReveal()
    {
        _revealHits.Clear();
        _expiredRevealHits.Clear();
        ApplyReveal(0f);
    }

    private void ApplyReveal(float brightness)
    {
        if (_SpriteRenderer == null) return;
        if (_revealProperties == null) _revealProperties = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_revealProperties);
        _revealProperties.SetVector(EnemyRevealId, new Vector4(1f, brightness, 0f, 0f));
        _SpriteRenderer.SetPropertyBlock(_revealProperties);
        _SpriteRenderer.enabled = brightness > 0f;
    }

    private bool IsWallBlocked(Vector2 origin, Vector2 target, float dist)
    {
        if (dist == 0f) return false;

        int wallMask;
        if (_physicsLayers == null)
        {
            if (!_loggedNullPhysicsLayers)
            {
                Debug.LogError("PhysicsLayers not assigned", this);
                _loggedNullPhysicsLayers = true;
            }
            wallMask = 0;
        }
        else
        {
            wallMask = _physicsLayers.WallMask;
        }
        if (wallMask == 0) return false;

        Vector2 direction = (target - origin) / dist;
        return Physics2D.Raycast(origin, direction, dist, wallMask).collider != null;
    }

    public void ClearStuck()
    {
        _HasMoveTarget = false;
        _StuckTimer = 0f;
        _trackingProgress = false;
    }

    public void MoveTowards(Vector3 target, float speed)
    {
        _MoveTarget = target;
        _MoveSpeed = speed;
        _HasMoveTarget = true;
    }
}
