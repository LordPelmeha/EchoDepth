using UnityEngine;

// ============================================================
// SpiderAnimatorBridge (v4)
//
// Что нового относительно v3:
//  * Скорость считается по ОКНУ времени, а не по одному кадру.
//    Причина: EnemyBase двигает тело через Rigidbody2D.MovePosition в FixedUpdate,
//    поэтому между физическими шагами transform.position не меняется — покадровый
//    расчёт даёт 0/двойную скорость, и Animator дёргает Walk↔Idle.
//  * Гистерезис: в Walk входим при скорости > _walkEnterSpeed, выходим < _walkExitSpeed.
//    Это убирает «дребезг» на границе порога.
//  * Атака — по контакту с игроком (в enemy2 урон идёт через TryTakeDamage,
//    который может вернуть false из-за i-frames, поэтому кулдаун не годится как сигнал).
//
// Параметры Animator: Speed (Float), StunPhase (Int), Attack (Trigger).
//
// Куда положить: Assets/Scripts/Enemy/SpiderAnimatorBridge.cs
// Навесить на: SpiderEnemy
// ============================================================

[DefaultExecutionOrder(100)]
public class SpiderAnimatorBridge : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private EcholocatorEnemy _enemy;
    [Tooltip("Если пусто — найдётся в детях (риг spider)")]
    [SerializeField] private Animator _animator;
    [Tooltip("Если пусто — найдётся на сцене автоматически")]
    [SerializeField] private PlayerHealth _playerHealth;

    [Header("Скорость (Walk/Idle)")]
    [Tooltip("Входим в Walk, когда скорость выше этого значения")]
    [SerializeField] private float _walkEnterSpeed = 0.25f;
    [Tooltip("Выходим в Idle, когда скорость ниже этого значения")]
    [SerializeField] private float _walkExitSpeed = 0.08f;
    [Tooltip("Окно усреднения скорости, сек. Больше = стабильнее, но чуть запаздывает")]
    [SerializeField] private float _sampleWindow = 0.15f;

    [Header("Атака")]
    [Tooltip("Минимальный интервал между анимациями атаки, сек")]
    [SerializeField] private float _attackAnimCooldown = 0.8f;

    private Vector3 _windowStartPosition;
    private float _windowTimer;
    private float _speed;
    private bool _isWalking;
    [SerializeField] private FMODUnity.StudioEventEmitter _stepEmitter;
    [SerializeField] private FMODUnity.StudioEventEmitter _walkEmitter;
    [SerializeField] private FMODUnity.StudioEventEmitter _mandiblesEmitter;
    private static readonly int WalkHash = Animator.StringToHash("Walk");
    private int _lastWalkCycle = -1;
    private float _attackTimer;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int StunPhaseHash = Animator.StringToHash("StunPhase");
    private static readonly int AttackHash = Animator.StringToHash("Attack");

    private void Awake()
    {
        if (_enemy == null) _enemy = GetComponent<EcholocatorEnemy>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>(true);
        if (_playerHealth == null) _playerHealth = FindFirstObjectByType<PlayerHealth>();

        _windowStartPosition = transform.position;
        _windowTimer = 0f;

        if (_animator == null)
            Debug.LogError("[SpiderAnimatorBridge] Animator не найден в детях. Риг SpiderRig должен лежать внутри SpiderEnemy.", this);

        if (_animator != null && _animator.runtimeAnimatorController == null)
            Debug.LogError("[SpiderAnimatorBridge] У Animator не назначен Controller (SpiderController).", this);
    }

    private void Update()
    {
        if (_attackTimer > 0f) _attackTimer -= Time.deltaTime;
        if (_animator == null || _enemy == null) return;

        // --- скорость усредняем по окну ---
        _windowTimer += Time.deltaTime;
        if (_windowTimer >= _sampleWindow)
        {
            float distance = Vector3.Distance(transform.position, _windowStartPosition);
            float instant = distance / _windowTimer;

            // сглаживание, чтобы одиночный «прыжок» физики не пробивал порог
            _speed = Mathf.Lerp(_speed, instant, 0.7f);

            _windowStartPosition = transform.position;
            _windowTimer = 0f;
        }

        // --- гистерезис ---
        if (!_isWalking && _speed > _walkEnterSpeed) _isWalking = true;
        else if (_isWalking && _speed < _walkExitSpeed) _isWalking = false;

        // В Walk подаём значение гарантированно выше порога аниматора,
        // в Idle — ноль. Так переход не «дребезжит» даже при равных порогах в контроллере.
        float reportedSpeed = _isWalking ? Mathf.Max(_speed, _walkEnterSpeed + 0.01f) : 0f;

        _animator.SetFloat(SpeedHash, reportedSpeed);
        var state = _animator.GetCurrentAnimatorStateInfo(0);
        if (!_isWalking || state.shortNameHash != WalkHash ||
            _enemy.CurrentStunPhase != EcholocatorEnemy.StunPhase.None)
            _lastWalkCycle = -1;
        else
        {
            int cycle = Mathf.FloorToInt(state.normalizedTime);
            if (cycle != _lastWalkCycle)
            {
                if (_stepEmitter != null) _stepEmitter.Play();
                if (_walkEmitter != null) _walkEmitter.Play();
            }
            _lastWalkCycle = cycle;
        }
        _animator.SetInteger(StunPhaseHash, (int)_enemy.CurrentStunPhase);
    }

    private void OnCollisionEnter2D(Collision2D collision) => TryAttack(collision);
    private void OnCollisionStay2D(Collision2D collision) => TryAttack(collision);

    private void TryAttack(Collision2D collision)
    {
        if (_animator == null || _attackTimer > 0f) return;
        if (_enemy != null && !_enemy.IsActive()) return;     // в стане не атакуем
        if (_playerHealth == null || _playerHealth.IsDead) return;

        PlayerHealth hit = collision.collider != null
            ? collision.collider.GetComponent<PlayerHealth>()
            : null;
        if (hit == null && collision.gameObject != null)
            hit = collision.gameObject.GetComponent<PlayerHealth>();
        if (hit != _playerHealth) return;

        _animator.SetTrigger(AttackHash);
        if (_mandiblesEmitter != null) _mandiblesEmitter.Play();
        _attackTimer = _attackAnimCooldown;
    }
}
