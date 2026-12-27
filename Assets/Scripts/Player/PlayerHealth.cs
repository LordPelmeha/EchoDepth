using FMODUnity;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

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
    [SerializeField] private StudioEventEmitter _deathEmitter;

    private int _currentHealth;
    private bool _isDead;
    private bool _pendingCleanup;
    private bool _loggedNullHealthSettings;
    private bool _loggedNullTaser;
    private bool _loggedNullPlayerSoundSystem;
    private bool _loggedNullPlayerMovement;
    private bool _loggedNullSoundManager;
    private Coroutine _cleanupCoroutine;
    private bool _loggedNullDeathEmitter;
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

        if (_taser == null && !_loggedNullTaser)
        {
            Debug.LogError("PlayerHealth: _taser not assigned", this);
            _loggedNullTaser = true;
        }
        if (_playerSoundSystem == null && !_loggedNullPlayerSoundSystem)
        {
            Debug.LogError("PlayerHealth: _playerSoundSystem not assigned", this);
            _loggedNullPlayerSoundSystem = true;
        }
        if (_playerMovement == null && !_loggedNullPlayerMovement)
        {
            Debug.LogError("PlayerHealth: _playerMovement not assigned", this);
            _loggedNullPlayerMovement = true;
        }
        if (_soundManager == null && !_loggedNullSoundManager)
        {
            Debug.LogError("PlayerHealth: _soundManager not assigned", this);
            _loggedNullSoundManager = true;
        }

        if (_deathEmitter == null && !_loggedNullDeathEmitter)
        {
            Debug.LogError("PlayerHealth: _deathEmitter not assigned", this);
            _loggedNullDeathEmitter = true;
        }

        if (_healthSettings == null)
        {
            if (!_loggedNullHealthSettings)
            {
                Debug.LogError("PlayerHealthSettings not assigned", this);
                _loggedNullHealthSettings = true;
            }
            return;
        }

        _protectedUntil = 0;
        _currentHealth = _healthSettings.MaxHealth;
        _isDead = false;
    }

    private double _protectedUntil;

    public void TakeDamage(int amount) => TryTakeDamage(amount);

    public static bool CanAcceptHit(bool dead, int amount, double now, double protectedUntil)
        => !dead && amount > 0 && now >= protectedUntil;

    public bool TryTakeDamage(int amount)
    {
        double now = Time.timeAsDouble;
        if (!CanAcceptHit(_isDead, amount, now, _protectedUntil)) return false;
        if (_healthSettings == null)
        {
            if (!_loggedNullHealthSettings)
            {
                Debug.LogError("PlayerHealthSettings not assigned", this);
                _loggedNullHealthSettings = true;
            }
            return false;
        }
        _protectedUntil = now + _healthSettings.InvulnerabilityDuration;

        _currentHealth -= amount;
        if (_currentHealth < 0) _currentHealth = 0;

        if (_currentHealth <= 0)
        {
            _isDead = true;
            _pendingCleanup = true;
            if (OnDeath != null) OnDeath();
            if (Died != null) Died();
            if (OnDied != null) OnDied();
            PlayDeathSound();
            SceneManager.LoadScene("MainMenu");
        }
        return true;
    }

    private void PlayDeathSound()
    {
        if (_deathEmitter == null) return; // лог уже выдан в Awake
        _deathEmitter.Play();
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
        if (_soundManager != null) //_soundManager.StopAllVoices();
            _soundManager.StopAllSounds();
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
        _protectedUntil = 0;
        _currentHealth = _healthSettings.MaxHealth;
    }

    public void ResetState()
    {
        ResetHealth();
        _isDead = false;
        _pendingCleanup = false;
    }
}
