using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealthSettings _healthSettings;
    [SerializeField] private Taser _taser;
    [SerializeField] private PlayerSoundSystem _playerSoundSystem;
    [SerializeField] private PlayerMovement _playerMovement;
    [SerializeField] private ListenerAI _listener;
    [SerializeField] private EnemyAggression _aggression;
    [SerializeField] private EchoSystem _echoSystem;
    [SerializeField] private SoundManager _soundManager;

    private int _currentHealth;
    private bool _isDead;
    private bool _pendingCleanup;
    private bool _loggedNullHealthSettings;
    private Coroutine _cleanupCoroutine;

    private Vector3 _initialPlayerPosition;
    private Vector3 _initialEnemyPosition;

    public bool IsDead => _isDead;
    public int CurrentHealth => _currentHealth;
    public int MaxHealth => _healthSettings != null ? _healthSettings.MaxHealth : 0;

    public event System.Action OnDeath;
    public event System.Action Died;
    public event System.Action OnDied;

    private void Awake()
    {
        _initialPlayerPosition = transform.position;
        if (_listener != null)
            _initialEnemyPosition = _listener.transform.position;

        if (_healthSettings == null)
        {
            if (!_loggedNullHealthSettings)
            {
                Debug.LogError("PlayerHealthSettings not assigned", this);
                _loggedNullHealthSettings = true;
            }
            return;
        }

        _currentHealth = _healthSettings.MaxHealth;
        _isDead = false;
    }

    public void TakeDamage(int amount)
    {
        if (_healthSettings == null)
        {
            if (!_loggedNullHealthSettings)
            {
                Debug.LogError("PlayerHealthSettings not assigned", this);
                _loggedNullHealthSettings = true;
            }
            return;
        }
        if (_isDead) return;

        _currentHealth -= amount;
        if (_currentHealth < 0) _currentHealth = 0;

        if (_currentHealth <= 0)
        {
            _isDead = true;
            _pendingCleanup = true;
            if (OnDeath != null) OnDeath();
            if (Died != null) Died();
            if (OnDied != null) OnDied();
            if (_cleanupCoroutine == null)
                _cleanupCoroutine = StartCoroutine(DeathCleanupRoutine());
        }
    }

    private IEnumerator DeathCleanupRoutine()
    {
        yield return new WaitForFixedUpdate();
        _cleanupCoroutine = null;
        if (_isDead && _pendingCleanup)
            PerformDeathCleanup();
    }

    private void PerformDeathCleanup()
    {
        if (_soundManager != null) _soundManager.StopAllVoices();
        if (_echoSystem != null) _echoSystem.ClearAllWaves();

        transform.position = _initialPlayerPosition;
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = Vector2.zero;

        if (_playerMovement != null) _playerMovement.ResetState();

        if (_listener != null)
        {
            _listener.transform.position = _initialEnemyPosition;
            var erb = _listener.GetComponent<Rigidbody2D>();
            if (erb != null) erb.linearVelocity = Vector2.zero;
            _listener.ResetState();
        }

        if (_aggression != null) _aggression.ResetState();
        if (_taser != null) _taser.ResetState();
        if (_playerSoundSystem != null) _playerSoundSystem.ResetState();

        ResetHealth();
        _isDead = false;
        _pendingCleanup = false;
    }

    public void ResetHealth()
    {
        if (_healthSettings == null)
        {
            if (!_loggedNullHealthSettings)
            {
                Debug.LogError("PlayerHealthSettings not assigned", this);
                _loggedNullHealthSettings = true;
            }
            return;
        }
        _currentHealth = _healthSettings.MaxHealth;
    }

    public void ResetState()
    {
        ResetHealth();
        _isDead = false;
        _pendingCleanup = false;
    }
}
