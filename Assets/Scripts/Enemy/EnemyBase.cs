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

    private readonly List<WaveFront> _visibilityWaves = new List<WaveFront>();
    private readonly List<EchoHighlight> _visibilityHighlights = new List<EchoHighlight>();

    private Vector3 _LastPosition;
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

        _LastPosition = _Rigidbody != null ? _Rigidbody.position : transform.position;

        if (_SpriteRenderer != null) _SpriteRenderer.enabled = false;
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
        UpdateStuckDetection();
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
        if (!_HasMoveTarget || _Rigidbody == null) return;

        Vector3 current = _Rigidbody.position;
        Vector3 toTarget = _MoveTarget - current;
        if (toTarget.sqrMagnitude < 0.0001f)
        {
            _HasMoveTarget = false;
            return;
        }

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

        Vector3 nextPos = current + direction * _MoveSpeed * Time.fixedDeltaTime;
        _Rigidbody.MovePosition(nextPos);

        _HasMoveTarget = false;

        if (_SpriteRenderer != null && direction.x != 0f)
        {
            _SpriteRenderer.flipX = direction.x < 0f;
        }
    }

    private void UpdateStuckDetection()
    {
        Vector3 current = _Rigidbody != null ? _Rigidbody.position : transform.position;
        if (Vector3.Distance(current, _LastPosition) < Settings.StuckDistance)
        {
            _StuckTimer += Time.deltaTime;
        }
        else
        {
            _StuckTimer = 0f;
        }
        _LastPosition = current;
    }

    private MaterialPropertyBlock _mpb;
    private int _visibilityGraceFrames;
    private bool _wasLitLastFrame;

    private static readonly List<EnemyBase> _allEnemies = new List<EnemyBase>();

    public static IReadOnlyList<EnemyBase> AllEnemies => _allEnemies;

    protected virtual void OnEnable()
    {
        if (!_allEnemies.Contains(this)) _allEnemies.Add(this);
    }

    protected virtual void OnDisable()
    {
        _allEnemies.Remove(this);
    }

    public bool IsLitByWave(WaveFront wave)
    {
        if (wave == null || wave.Owner == gameObject) return false;
        float dist = Vector2.Distance(wave.Origin, _Rigidbody != null ? _Rigidbody.position : (Vector2)transform.position);
        if (!WaveTouchesEnemy(dist, wave.Radius, false)) return false;
        if (IsWallBlocked(wave.Origin, transform.position, dist)) return false;
        return true;
    }

    public bool IsLitByHighlight(EchoHighlight highlight)
    {
        if (highlight == null || highlight.Owner == gameObject) return false;
        float dist = Vector2.Distance(highlight.Origin, _Rigidbody != null ? _Rigidbody.position : (Vector2)transform.position);
        float echoSpeed = EchoSystem.Instance != null ? EchoSystem.Instance.EchoSpeed : 0f;
        if (echoSpeed <= 0f) return false;
        if (!HighlightTouchesEnemy(dist, highlight.MaxRadius, highlight.Age, highlight.HighlightDuration, echoSpeed, false)) return false;
        if (IsWallBlocked(highlight.Origin, transform.position, dist)) return false;
        return true;
    }

    private void ApplySelfId()
    {
        if (_SpriteRenderer == null) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        _SpriteRenderer.GetPropertyBlock(_mpb);
        _mpb.SetFloat("_SelfId", gameObject.GetInstanceID());
        _SpriteRenderer.SetPropertyBlock(_mpb);
    }

    private void UpdateVisibility()
    {
        var echo = EchoSystem.Instance;
        if (echo == null)
        {
        if (_SpriteRenderer != null) _SpriteRenderer.enabled = false;
        ApplySelfId();
            return;
        }

        bool lit = false;
        Vector2 pos = _Rigidbody != null ? _Rigidbody.position : (Vector2)transform.position;
        const float hysteresis = 0.15f;

        foreach (var wave in echo.GetActiveWaves())
        {
            if (wave == null) continue;
            if (wave.Owner == gameObject) continue;
            float dist = Vector2.Distance(wave.Origin, pos);
            float waveRadius = _wasLitLastFrame ? wave.Radius + hysteresis : wave.Radius;
            if (dist > waveRadius) continue;
            if (IsWallBlocked(wave.Origin, pos, dist)) continue;
            lit = true;
            break;
        }

        if (!lit)
        {
            float echoSpeed = echo.EchoSpeed;
            foreach (var highlight in echo.GetActiveHighlights())
            {
                if (highlight == null) continue;
                if (highlight.Owner == gameObject) continue;

                float dist = Vector2.Distance(highlight.Origin, pos);
                float maxRadius = _wasLitLastFrame ? highlight.MaxRadius + hysteresis : highlight.MaxRadius;
                if (dist > maxRadius) continue;
                if (echoSpeed <= 0f) continue;
                float arrivalDist = _wasLitLastFrame ? Mathf.Max(0f, dist - hysteresis) : dist;
                float hitTime = arrivalDist / echoSpeed;
                if (highlight.Age < hitTime) continue;
                if (highlight.Age >= highlight.HighlightDuration) continue;
                if (IsWallBlocked(highlight.Origin, pos, dist)) continue;
                lit = true;
                break;
            }
        }

        if (lit) _visibilityGraceFrames = 6;
        else if (_visibilityGraceFrames > 0)
        {
            _visibilityGraceFrames--;
            lit = true;
        }
        _wasLitLastFrame = lit;

        if (_SpriteRenderer != null) _SpriteRenderer.enabled = lit;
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
        _StuckTimer = 0f;
        _LastPosition = _Rigidbody != null ? _Rigidbody.position : transform.position;
    }

    public void MoveTowards(Vector3 target, float speed)
    {
        _MoveTarget = target;
        _MoveSpeed = speed;
        _HasMoveTarget = true;
    }
}
