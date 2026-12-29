using UnityEngine;

// ============================================================
// SpiderFacing (v4)
//
// 1) Поворачивает визуал ВОКРУГ ЦЕНТРА ТЕЛА — без дуг и заметания стен.
// 2) Гасит flipX/flipY, которые EnemyBase ставит одному спрайту.
// 3) Крутит коллайдер вместе с пауком: коллайдер лежит на дочернем объекте
//    (Hitbox) с CapsuleCollider2D, и получает тот же угол, что и арт.
//    Позиция Hitbox держится в центре тела.
// 4) На старте подгоняет размер капсулы под габариты body.
//
// ПОЧЕМУ CapsuleCollider2D НА ДОЧЕРНЕМ ОБЪЕКТЕ:
// Collider2D не имеет собственного угла — он берёт поворот из трансформа.
// Корень SpiderEnemy вращать нельзя (там логика движения), поэтому коллайдер
// живёт на дочернем Hitbox. Rigidbody2D остаётся на корне — в 2D коллайдеры
// детей считаются частью того же тела, физика работает как обычно,
// а EcholocatorEnemy._Collider нужно переключить на эту капсулу.
//
// Порядок выполнения 1500 — после SpiderRevealSync (1000).
//
// Куда положить: Assets/Scripts/Enemy/SpiderFacing.cs
// Навесить на: SpiderEnemy
// ============================================================

[DefaultExecutionOrder(1500)]
public class SpiderFacing : MonoBehaviour
{
    [Header("Визуал")]
    [Tooltip("Обёртка визуала (VisualOffset), а не сам SpiderRig")]
    [SerializeField] private Transform _visualRoot;

    [Tooltip("Рендерер, вокруг центра которого крутим (обычно body)")]
    [SerializeField] private SpriteRenderer _pivotRenderer;

    [Header("Поворот")]
    [Tooltip("Куда смотрит арт в исходном положении: вниз = -90, вправо = 0, вверх = 90, влево = 180")]
    [SerializeField] private float _artForwardDegrees = -90f;

    [Tooltip("Скорость доворота, градусов в секунду. Меньше = плавнее")]
    [SerializeField] private float _turnSpeedDeg = 300f;

    [Tooltip("Ниже этой скорости направление не обновляется")]
    [SerializeField] private float _minMoveSpeed = 0.05f;

    [Header("Коллайдер на дочернем объекте")]
    [Tooltip("Дочерний объект с CapsuleCollider2D (например Hitbox). Пусто = не вращать коллайдер")]
    [SerializeField] private Transform _colliderRoot;

    [Tooltip("Подогнать размер капсулы под габариты body при старте")]
    [SerializeField] private bool _fitCapsuleOnStart = true;

    [Tooltip("Насколько капсула больше корпуса (1 = ровно по корпусу)")]
    [SerializeField] private Vector2 _capsulePadding = new Vector2(1.1f, 1.1f);

    [Tooltip("Вдоль какой оси вытянута капсула в исходной ориентации арта")]
    [SerializeField] private CapsuleDirection2D _capsuleDirection = CapsuleDirection2D.Vertical;

    [Header("Если коллайдер остался на корне (CircleCollider2D)")]
    [Tooltip("При старте совместить центр такого коллайдера с центром тела")]
    [SerializeField] private bool _alignRootColliderOnStart = false;

    private Vector3 _lastPosition;
    private Vector3 _pivotLocalFromEnemy;
    private Vector3 _offsetFromPivot;
    private float _angle;
    private float _targetAngle;
    private SpriteRenderer[] _renderers;

    private void Awake()
    {
        if (_visualRoot == null)
        {
            var anim0 = GetComponentInChildren<Animator>(true);
            if (anim0 != null && anim0.transform.parent != null) _visualRoot = anim0.transform.parent;
        }

        if (_pivotRenderer == null)
        {
            var anim1 = GetComponentInChildren<Animator>(true);
            if (anim1 != null) _pivotRenderer = anim1.GetComponentInChildren<SpriteRenderer>(true);
        }

        if (_visualRoot == null || _pivotRenderer == null)
        {
            Debug.LogError("[SpiderFacing] Нужны Visual Root и Pivot Renderer (body). Перетащи оба из Hierarchy.", this);
            enabled = false;
            return;
        }

        // Нулевой угол обязателен: все замеры делаем в исходной ориентации
        _visualRoot.localRotation = Quaternion.identity;
        _angle = 0f;
        _targetAngle = 0f;

        Vector3 pivotWorld = _pivotRenderer.bounds.center;
        _pivotLocalFromEnemy = pivotWorld - transform.position;
        _offsetFromPivot = pivotWorld - _visualRoot.position;

        SetupCollider();

        _renderers = GetComponentsInChildren<SpriteRenderer>(true);
        _lastPosition = transform.position;
    }

    private void SetupCollider()
    {
        if (_colliderRoot != null)
        {
            // Капсула живёт в центре тела и вращается вместе с ним
            _colliderRoot.localPosition = _pivotLocalFromEnemy;

            var capsule = _colliderRoot.GetComponent<CapsuleCollider2D>();
            if (capsule == null)
                capsule = _colliderRoot.GetComponentInChildren<CapsuleCollider2D>(true);

            if (capsule != null)
            {
                capsule.offset = Vector2.zero;
                capsule.direction = _capsuleDirection;

                if (_fitCapsuleOnStart)
                {
                    Vector2 size = _pivotRenderer.bounds.size; // габариты корпуса в мире
                    Vector3 lossy = capsule.transform.lossyScale;
                    float sx = Mathf.Max(Mathf.Abs(lossy.x), 0.0001f);
                    float sy = Mathf.Max(Mathf.Abs(lossy.y), 0.0001f);

                    capsule.size = new Vector2(
                        size.x * _capsulePadding.x / sx,
                        size.y * _capsulePadding.y / sy);
                }
            }
            else
            {
                Debug.LogWarning("[SpiderFacing] На Collider Root нет CapsuleCollider2D.", this);
            }

            return;
        }

        // Фолбэк: коллайдер остался на корне (например круг) — просто центруем
        if (_alignRootColliderOnStart)
        {
            var rootCollider = GetComponent<Collider2D>();
            if (rootCollider != null)
            {
                Vector3 local = transform.InverseTransformPoint(_pivotRenderer.bounds.center);
                rootCollider.offset = new Vector2(local.x, local.y);
            }
        }
    }

    private void LateUpdate()
    {
        if (_visualRoot == null || _pivotRenderer == null) return;

        // 1) Гасим зеркалирование от EnemyBase
        if (_renderers != null)
        {
            for (int i = 0; i < _renderers.Length; i++)
            {
                var r = _renderers[i];
                if (r == null) continue;
                if (r.flipX) r.flipX = false;
                if (r.flipY) r.flipY = false;
            }
        }

        // 2) Направление движения
        Vector3 delta = transform.position - _lastPosition;
        _lastPosition = transform.position;

        float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        if (speed >= _minMoveSpeed)
            _targetAngle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg - _artForwardDegrees;

        // 3) Плавный доворот — тем же углом крутим и коллайдер
        _angle = Mathf.MoveTowardsAngle(_angle, _targetAngle, _turnSpeedDeg * Time.deltaTime);

        Quaternion rot = Quaternion.Euler(0f, 0f, _angle);
        Vector3 pivotWorldNow = transform.position + _pivotLocalFromEnemy;
        _visualRoot.SetPositionAndRotation(pivotWorldNow - rot * _offsetFromPivot, rot);

        // 4) Коллайдер вращается синхронно с артом (капсула вытянута вдоль тела)
        if (_colliderRoot != null)
        {
            _colliderRoot.localRotation = rot;
            _colliderRoot.localPosition = _pivotLocalFromEnemy;
        }
    }
}
