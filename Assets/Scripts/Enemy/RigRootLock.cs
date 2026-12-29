using UnityEngine;

// ============================================================
// RigRootLock — жёстко держит трансформ корня рига в нулях.
//
// Зачем: Animator (через кривые клипа ИЛИ через Write Defaults, который берёт
// значения из префаба) каждый кадр переписывает localPosition корня рига на
// координаты из старого проекта (-4, 10.93). Из-за этого паук уезжает с места,
// куда его поставили.
//
// Скрипт пишет в LateUpdate — ПОСЛЕ того как Animator отработал, — поэтому его
// значение всегда последнее. Всю подгонку держи на родителе (VisualOffset).
//
// Куда положить: Assets/Scripts/Enemy/RigRootLock.cs
// Навесить на: SpiderEnemy (рядом с SpiderAnimatorBridge)
// Rig Root: перетащи SpiderRig (если пусто — найдёт Animator сам)
// ============================================================

public class RigRootLock : MonoBehaviour
{
    [SerializeField] private Transform _rigRoot;

    [Header("Что блокировать")]
    [SerializeField] private bool _lockPosition = true;
    [SerializeField] private bool _lockRotation = false;
    [SerializeField] private bool _lockScale = true;

    [Header("Диагностика")]
    [Tooltip("Один раз написать в консоль, если Animator пытался сдвинуть риг")]
    [SerializeField] private bool _logWhenOverridden = true;

    private Vector3 _targetLocalPosition;
    private Quaternion _targetLocalRotation;
    private Vector3 _targetLocalScale;
    private bool _logged;

    private void Awake()
    {
        if (_rigRoot == null)
        {
            var anim = GetComponentInChildren<Animator>(true);
            if (anim != null) _rigRoot = anim.transform;
        }

        if (_rigRoot == null)
        {
            Debug.LogError("[RigRootLock] Не найден риг с Animator. Перетащи SpiderRig в поле Rig Root.", this);
            return;
        }

        // Запоминаем «правильный» трансформ — тот, что ты выставил вручную
        // (вызови Awake до первого кадра анимации: у Animator update mode = Normal,
        //  поэтому Awake отрабатывает раньше первого вычисления анимации).
        _targetLocalPosition = _rigRoot.localPosition;
        _targetLocalRotation = _rigRoot.localRotation;
        _targetLocalScale = _rigRoot.localScale;
    }

    private void LateUpdate()
    {
        if (_rigRoot == null) return;

        if (_lockPosition && _rigRoot.localPosition != _targetLocalPosition)
        {
            if (_logWhenOverridden && !_logged)
            {
                _logged = true;
                Debug.Log($"[RigRootLock] Animator сдвинул риг на {_rigRoot.localPosition}. " +
                          $"Возвращаю в {_targetLocalPosition}. " +
                          $"Причина: Write Defaults на состояниях или кривые корня в клипе.", this);
            }
            _rigRoot.localPosition = _targetLocalPosition;
        }

        if (_lockRotation && _rigRoot.localRotation != _targetLocalRotation)
            _rigRoot.localRotation = _targetLocalRotation;

        if (_lockScale && _rigRoot.localScale != _targetLocalScale)
            _rigRoot.localScale = _targetLocalScale;
    }
}
