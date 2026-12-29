using UnityEngine;

// ============================================================
// SpiderRevealSync (v3)
// Синхронизирует на ВЕСЬ риг то, что EnemyBase/EcholocatorEnemy делают
// с ОДНИМ рендерером (_SpriteRenderer):
//   * _EnemyReveal      — «проявление от эха» (EnemyBase.ApplyReveal)
//   * _ContourColor     — серый / пульс / красный во время стана
//   * _SelfId           — id объекта для шейдера
//   * enabled           — враг невидим в темноте
//   * flipX / flipY     — переворот (если не используется SpiderFacing)
//
// Почему копируем блок ЦЕЛИКОМ: MaterialPropertyBlock содержит только те
// свойства, которые кто-то явно выставил. Копируя его, мы получаем ровно
// тот же набор оверрайдов, что у мастера — без риска «затереть» материал
// дефолтными значениями (например, сделать контур белым вне стана).
//
// DefaultExecutionOrder(1000) — гарантия, что отрабатываем ПОСЛЕ EnemyBase.
// Скрипт SpiderFacing (1500) при необходимости отработает уже после нас.
//
// Куда положить: Assets/Scripts/Enemy/SpiderRevealSync.cs
// Навесить на: SpiderEnemy
// Master Renderer: тот же рендерер, что в EcholocatorEnemy._SpriteRenderer (body)
// ============================================================

[DefaultExecutionOrder(1000)]
public class SpiderRevealSync : MonoBehaviour
{
    [Tooltip("Рендерер, которым управляет EnemyBase/EcholocatorEnemy (обычно body)")]
    [SerializeField] private SpriteRenderer _master;

    [Header("Что синхронизировать")]
    [SerializeField] private bool _syncEnabled = true;
    [Tooltip("Выключи, если переворотом занимается SpiderFacing")]
    [SerializeField] private bool _syncFlip = false;

    private SpriteRenderer[] _others;
    private MaterialPropertyBlock _block;

    private void Awake()
    {
        if (_master == null)
        {
            var anim = GetComponentInChildren<Animator>(true);
            if (anim != null) _master = anim.GetComponentInChildren<SpriteRenderer>(true);
        }

        if (_master == null)
        {
            Debug.LogError("[SpiderRevealSync] Master Renderer не назначен. Перетащи child 'body' из Hierarchy.", this);
            return;
        }

        var all = GetComponentsInChildren<SpriteRenderer>(true);
        var list = new System.Collections.Generic.List<SpriteRenderer>(all.Length);
        foreach (var r in all)
            if (r != _master) list.Add(r);
        _others = list.ToArray();

        _block = new MaterialPropertyBlock();
    }

    private void LateUpdate()
    {
        if (_master == null || _others == null || _others.Length == 0) return;

        _master.GetPropertyBlock(_block);

        bool enabledState = _syncEnabled ? _master.enabled : true;
        bool flipX = _master.flipX;
        bool flipY = _master.flipY;

        for (int i = 0; i < _others.Length; i++)
        {
            var r = _others[i];
            if (r == null) continue;

            r.SetPropertyBlock(_block);
            if (_syncEnabled) r.enabled = enabledState;
            if (_syncFlip) { r.flipX = flipX; r.flipY = flipY; }
        }
    }
}
