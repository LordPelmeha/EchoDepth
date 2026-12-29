using UnityEngine;

// ============================================================
// SpiderVisualAligner (v2)
// Совмещает КОРПУС паука с коллайдером. Лапы специально НЕ учитываются —
// коллайдер в top-down игре должен быть по туловищу, иначе паук цепляется
// за стены в узких проходах.
//
// Куда положить: Assets/Scripts/Enemy/SpiderVisualAligner.cs
// Навесить на: корень SpiderEnemy (там CircleCollider2D)
//
// НАСТРОЙКА:
//   Body Renderer  — перетащи сюда SpriteRenderer корпуса (child "body" внутри SpiderRig)
//   Rig Root       — дочерний SpiderRig (нужен только для режима Move Rig)
//   Mode           — что двигать:
//        MoveCollider (по умолчанию) — сдвигает CircleCollider2D.Offset под спрайт.
//                                      Паук остаётся на месте. Рекомендуется.
//        MoveRig                     — сдвигает риг так, чтобы корпус попал в центр коллайдера.
//   Fit Radius     — подогнать радиус круга под размер корпуса (лапы не в счёт)
//
// ИСПОЛЬЗОВАНИЕ: ПКМ по заголовку компонента -> "Align Body To Collider".
// Делай это в позе Idle (и в Play Mode тоже имеет смысл проверить:
// анимация слегка покачивает корпус).
// ============================================================

[RequireComponent(typeof(Collider2D))]
public class SpiderVisualAligner : MonoBehaviour
{
    public enum AlignMode { MoveCollider, MoveRig }

    [Header("Что выравниваем")]
    [Tooltip("SpriteRenderer корпуса (child 'body' внутри SpiderRig)")]
    [SerializeField] private SpriteRenderer _bodyRenderer;
    [SerializeField] private AlignMode _mode = AlignMode.MoveCollider;

    [Header("Риг (нужен для режима Move Rig)")]
    [SerializeField] private Transform _rigRoot;

    [Header("Габариты")]
    [Tooltip("Подогнать радиус коллайдера под размер корпуса")]
    [SerializeField] private bool _fitRadius = true;
    [Tooltip("Насколько больше корпуса делать коллайдер (1 = ровно по корпусу)")]
    [SerializeField] private float _radiusPadding = 1.0f;

    private Collider2D _collider;

    private void Awake()
    {
        _collider = GetComponent<Collider2D>();
    }

    [ContextMenu("Align Body To Collider")]
    public void AlignBodyToCollider()
    {
        if (_bodyRenderer == null)
        {
            Debug.LogWarning("[SpiderVisualAligner] Не назначен Body Renderer. Перетащи child 'body' из SpiderRig.", this);
            return;
        }

        if (_collider == null) _collider = GetComponent<Collider2D>();

        Bounds bodyBounds = _bodyRenderer.bounds;
        Vector3 bodyCenterWorld = bodyBounds.center;

        if (_mode == AlignMode.MoveCollider)
        {
            // Offset коллайдера задаётся в локальных координатах объекта
            Vector3 local = transform.InverseTransformPoint(bodyCenterWorld);
            _collider.offset = new Vector2(local.x, local.y);
        }
        else
        {
            if (_rigRoot == null)
            {
                Debug.LogWarning("[SpiderVisualAligner] Для режима Move Rig нужен Rig Root.", this);
                return;
            }

            Vector3 colliderCenterWorld = _collider.bounds.center;
            Vector3 delta = colliderCenterWorld - bodyCenterWorld;
            delta.z = 0f;
            _rigRoot.position += delta;
        }

        if (_fitRadius)
        {
            Vector2 size = bodyBounds.size;
            float worldRadius = Mathf.Max(size.x, size.y) * 0.5f * _radiusPadding;

            // Переводим мировой радиус в локальный (учитываем масштаб корня)
            Vector3 lossy = transform.lossyScale;
            float scale = Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y));
            if (scale < 0.0001f) scale = 1f;
            float localRadius = worldRadius / scale;

            if (_collider is CircleCollider2D circle)
            {
                circle.radius = localRadius;
            }
            else if (_collider is CapsuleCollider2D capsule)
            {
                capsule.size = new Vector2(localRadius * 2f, localRadius * 2f);
            }
        }

        Debug.Log($"[SpiderVisualAligner] Готово. Режим: {_mode}. Центр корпуса (мир): {bodyCenterWorld}", this);
    }

    // Переворот всего рига по направлению движения (замена flipX для скелетного рига)
    public void FaceDirection(Vector2 direction)
    {
        if (_rigRoot == null || Mathf.Abs(direction.x) < 0.01f) return;
        Vector3 s = _rigRoot.localScale;
        s.x = Mathf.Abs(s.x) * (direction.x < 0f ? -1f : 1f);
        _rigRoot.localScale = s;
    }
}
