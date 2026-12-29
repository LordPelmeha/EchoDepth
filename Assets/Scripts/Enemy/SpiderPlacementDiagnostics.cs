using UnityEngine;

// ============================================================
// SpiderPlacementDiagnostics — временный отладочный скрипт.
// Кладёшь на SpiderEnemy, жмёшь Play, смотришь консоль.
// Он скажет, КТО сдвигает паука с места, куда ты его поставил:
//   [ANIMATION] — Animator переписывает localPosition рига
//   [PHYSICS]   — Rigidbody2D едет (Dynamic + гравитация / выталкивание из стены)
//   [LOGIC]     — EcholocatorEnemy / EnemyBase уводят корень по патрулю
//   [SCRIPT]    — какой-то другой скрипт двигает Transform
//
// Удалить после диагностики.
// ============================================================

public class SpiderPlacementDiagnostics : MonoBehaviour
{
    [SerializeField] private Transform _rigRoot;
    [SerializeField] private float _moveThreshold = 0.01f;
    [SerializeField] private int _framesToWatch = 180;

    private Rigidbody2D _rb;
    private Vector3 _enemyStart;
    private Vector3 _rigStartLocal;
    private int _frame;
    private bool _reportedRoot, _reportedRig, _reportedVel;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _enemyStart = transform.position;

        if (_rigRoot == null)
        {
            var anim = GetComponentInChildren<Animator>(true);
            if (anim != null) _rigRoot = anim.transform;
        }
        if (_rigRoot != null) _rigStartLocal = _rigRoot.localPosition;

        Debug.Log($"[SPIDER-DIAG] Старт. SpiderEnemy.position = {_enemyStart}\n" +
                  $"  Rig.localPosition = {_rigStartLocal}\n" +
                  $"  Rig.scale = {(_rigRoot != null ? _rigRoot.localScale.ToString() : "нет рига")}\n" +
                  $"  Rigidbody2D: {(_rb == null ? "НЕТ" : _rb.bodyType + ", gravityScale=" + _rb.gravityScale + ", velocity=" + _rb.linearVelocity)}\n" +
                  $"  Collider offset = {(GetComponent<Collider2D>() != null ? GetComponent<Collider2D>().offset.ToString() : "нет")}", this);
    }

    private void Update()
    {
        if (_frame >= _framesToWatch) return;
        _frame++;

        // 1) Корень врага сдвинулся -> физика или логика
        Vector3 enemyDelta = transform.position - _enemyStart;
        if (!_reportedRoot && enemyDelta.magnitude > _moveThreshold)
        {
            _reportedRoot = true;
            float speed = _rb != null ? _rb.linearVelocity.magnitude : 0f;
            string verdict;
            if (_rb != null && _rb.bodyType == RigidbodyType2D.Dynamic)
                verdict = "<color=#ff8844>[PHYSICS] Rigidbody2D = Dynamic. Гравитация/выталкивание из стены двигает паука. " +
                          "Поставь Body Type = Kinematic.</color>";
            else if (speed > _moveThreshold)
                verdict = "<color=#44aaff>[PHYSICS/LOGIC] Скорость не нулевая — тело реально движется.</color>";
            else
                verdict = "<color=#ffcc00>[LOGIC] Корень уводит скрипт (EcholocatorEnemy/EnemyBase: патруль, " +
                          "push-out из коллайдера). Телепорт или плавное движение — смотри ниже.</color>";

            Debug.Log($"[SPIDER-DIAG] SpiderEnemy уехал на {enemyDelta} за {_frame} кадров " +
                      $"({_enemyStart} -> {transform.position}). velocity={speed:F3}. {verdict}", this);
        }

        // 2) Риг сдвинулся относительно родителя -> Animator
        if (_rigRoot != null && !_reportedRig)
        {
            Vector3 rigDelta = _rigRoot.localPosition - _rigStartLocal;
            if (rigDelta.magnitude > _moveThreshold)
            {
                _reportedRig = true;
                Debug.Log($"<color=#ff5555>[ANIMATION] Animator переписал localPosition рига!</color> " +
                          $"{_rigStartLocal} -> {_rigRoot.localPosition} (сдвиг {rigDelta}). " +
                          $"Значит в активном клипе остались кривые на корень. Решение: вынести визуал в " +
                          $"промежуточный объект VisualOffset — анимация его не трогает.", this);
            }
        }

        // 3) Скорость появилась, но позиция почти не изменилась (толкается в стену)
        if (!_reportedVel && _rb != null && _rb.linearVelocity.magnitude > 0.2f && _reportedRoot == false && _frame > 30)
        {
            _reportedVel = true;
            Debug.Log($"[SPIDER-DIAG] Rigidbody2D имеет скорость {_rb.linearVelocity} (тип {_rb.bodyType}). " +
                      "Если паук дрожит у стены — коллайдер вдавлен в стену.", this);
        }
    }
}
