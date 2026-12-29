using UnityEngine;

// ============================================================
// SpiderStateLogger — печатает в консоль соответствие
// «логика врага ↔ текущая анимация». Нужен, чтобы объективно
// проверить, что все переходы Animator работают по нужным условиям.
//
// Куда положить: Assets/Scripts/Enemy/SpiderStateLogger.cs
// Навесить на: SpiderEnemy
// Поля оставь пустыми — найдёт сам (EcholocatorEnemy + Animator в детях).
//
// Пример строки в консоли:
//   [SPIDER] LOGIC=Patrolling STUN=None speed=1.42 | ANIM=Spider_Walk t=0.37
//
// Проверять по таблице из SPIDER_TEST_PLAN.md. Удалить после проверки.
// ============================================================

[DefaultExecutionOrder(200)]
public class SpiderStateLogger : MonoBehaviour
{
    [SerializeField] private EcholocatorEnemy _enemy;
    [SerializeField] private Animator _animator;
    [SerializeField] private float _interval = 0.4f;
    [Tooltip("Писать только при смене состояния (иначе — по таймеру)")]
    [SerializeField] private bool _onlyOnChange = true;

    private float _timer;
    private string _lastLine;

    private void Awake()
    {
        if (_enemy == null) _enemy = GetComponent<EcholocatorEnemy>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>(true);

        if (_enemy == null) Debug.LogError("[SPIDER] Нет EcholocatorEnemy на объекте", this);
        if (_animator == null) Debug.LogError("[SPIDER] Нет Animator в детях", this);
    }

    private void Update()
    {
        _timer -= Time.deltaTime;
        if (_timer > 0f) return;
        _timer = _interval;

        if (_enemy == null || _animator == null) return;

        string anim = "нет клипа";
        var infos = _animator.GetCurrentAnimatorClipInfo(0);
        if (infos != null && infos.Length > 0 && infos[0].clip != null)
            anim = $"{infos[0].clip.name} t={_animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f:F2}";

        if (_animator.IsInTransition(0)) anim += " (переход)";

        string line = $"[SPIDER] LOGIC={_enemy.CurrentState} STUN={_enemy.CurrentStunPhase} " +
                      $"speed={GetSpeed():F2} | ANIM={anim}";

        if (_onlyOnChange)
        {
            // сравниваем без «t=», иначе строка меняется каждый кадр
            string key = Strip(line);
            if (key == _lastLine) return;
            _lastLine = key;
        }

        Debug.Log(line, this);
    }

    private float GetSpeed()
    {
        var rb = GetComponent<Rigidbody2D>();
        return rb != null ? rb.linearVelocity.magnitude : 0f;
    }

    private static string Strip(string s)
    {
        int i = s.IndexOf(" t=");
        return i > 0 ? s.Substring(0, i) : s;
    }
}
