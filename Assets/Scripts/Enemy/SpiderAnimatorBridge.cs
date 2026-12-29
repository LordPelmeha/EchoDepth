using UnityEngine;

// ============================================================
// SpiderAnimatorBridge (v2 — Animator находится в дочернем риге паука)
// Мост между логикой EcholocatorEnemy и Animator паука с костной анимацией.
//
// Куда положить: Assets/Scripts/Enemy/SpiderAnimatorBridge.cs
// Навесить на: КОРЕНЬ SpiderEnemy (там EcholocatorEnemy + Rigidbody2D).
// Animator НЕ вешать на корень! Он уже есть внутри рига spider (1) из старого проекта.
// Скрипт сам найдёт его через GetComponentInChildren.
//
// AnimatorController должен иметь параметры:
//   Speed      (float)  — скорость движения (0 = стоит)
//   StunPhase  (int)    — 0=None, 1=Rest, 2=Awakening, 3=Recovery
//   Attack     (Trigger)— удар по игроку
//
// Состояния контроллера: Idle, Walk, Attack, Stun, Recovery
// Переходы:
//   Idle  -> Walk     : Speed > 0.1
//   Walk  -> Idle     : Speed < 0.1
//   Any   -> Stun     : StunPhase == 1
//   Stun  -> Recovery : StunPhase >= 2
//   Recovery -> Idle/Walk : StunPhase == 0
//   Walk/Chasing -> Attack : Trigger Attack; Attack -> Walk (Exit Time)
//
// ВАЖНО: все SpriteRenderer паука (head, body, leg_*, mandible_*) должны
// использовать материал с шейдером Echo Depth/EchoReveal (например Mat_Enemy).
// ============================================================

[RequireComponent(typeof(EcholocatorEnemy))]
public class SpiderAnimatorBridge : MonoBehaviour
{
    [SerializeField] private EcholocatorEnemy _enemy;
    [Tooltip("Если пусто — Animator найдётся автоматически в дочернем риге spider (1)")]
    [SerializeField] private Animator _animator;

    private Vector3 _lastPosition;
    private float _lastHitCooldown;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int StunPhaseHash = Animator.StringToHash("StunPhase");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    private void Awake()
    {
        if (_animator == null) _animator = GetComponentInChildren<Animator>();
        if (_enemy == null) _enemy = GetComponent<EcholocatorEnemy>();
        _lastPosition = transform.position;

        if (_animator == null)
        {
            Debug.LogError("[SpiderAnimatorBridge] Animator не найден в детях! Убедись, что риг spider (1) с Animator лежит внутри SpiderEnemy.", this);
        }
    }

    private void Update()
    {
        if (_animator == null || _enemy == null) return;

        float speed = 0f;
        if (Time.deltaTime > 0f)
        {
            speed = Vector3.Distance(transform.position, _lastPosition) / Time.deltaTime;
        }
        _lastPosition = transform.position;

        _animator.SetFloat(SpeedHash, speed);
        _animator.SetInteger(StunPhaseHash, (int)_enemy.CurrentStunPhase);

        float cooldown = _enemy.HitCooldownRemaining;
        if (_lastHitCooldown <= 0f && cooldown > 0f)
        {
            _animator.SetTrigger(AttackHash);
        }
        _lastHitCooldown = cooldown;
    }
}
