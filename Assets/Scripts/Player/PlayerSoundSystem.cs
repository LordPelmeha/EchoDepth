using UnityEngine;
using UnityEngine.InputSystem;
using FMODUnity;

public class PlayerSoundSystem : MonoBehaviour
{
    [Header("Sounds")]
    [SerializeField] private SoundProfile _StepProfile;
    [SerializeField] private SoundProfile _RunProfile;
    [SerializeField] private SoundProfile _ClickProfile;

    [Header("FMOD")]
    [SerializeField] private StudioEventEmitter _StepEmitter;
    [SerializeField] private StudioEventEmitter _SprintStepEmitter;
    [SerializeField] private StudioEventEmitter _ClickEmitter;

    [Header("Debug")]
    [SerializeField] private bool _loggedNullStepProfile;
    [SerializeField] private bool _loggedNullRunProfile;
    [SerializeField] private bool _loggedNullClickProfile;

    private ClickCooldown _click;
    private Vector3 _LastPosition;
    private float _AccumulatedDistance;
    private bool _stepUsable;
    private bool _runUsable;
    private bool _clickUsable;
    private PlayerHealth _playerHealth;

    private void Awake()
    {
        _LastPosition = transform.position;
        _click = new ClickCooldown();
        _playerHealth = GetComponent<PlayerHealth>();
        ValidateProfile(_StepProfile, ref _stepUsable, ref _loggedNullStepProfile);
        ValidateProfile(_RunProfile, ref _runUsable, ref _loggedNullRunProfile);
        ValidateProfile(_ClickProfile, ref _clickUsable, ref _loggedNullClickProfile);
    }

    private void ValidateProfile(SoundProfile profile, ref bool usable, ref bool loggedFlag)
    {
        usable = profile != null && profile.Distance > 0f;
        if (!usable && !loggedFlag)
        {
            Debug.LogError("PlayerSoundSystem: SoundProfile не назначен или Distance <= 0 (защита от зацикливания while). Назначьте ассет профиля с Distance > 0.", this);
            loggedFlag = true;
        }
    }

    private void OnEcho(InputValue value)
    {
        if (!value.isPressed) return;
        if (_playerHealth != null && _playerHealth.IsDead) return;
        if (_ClickProfile == null)
        {
            if (!_loggedNullClickProfile)
            {
                Debug.LogError("PlayerSoundSystem: SoundProfile не назначен или Distance <= 0 (защита от зацикливания while). Назначьте ассет профиля с Distance > 0.", this);
                _loggedNullClickProfile = true;
            }
            return;
        }
        if (_click.TryStart(_ClickProfile.CooldownSec))
        {
            if (_ClickEmitter != null) _ClickEmitter.Play();
            EmitPlayerSound(_ClickProfile, SoundType.Click);
        }
    }

    private bool IsSprinting()
    {
        var action = InputSystem.actions.FindAction("Sprint");
        return action != null && action.ReadValue<float>() > 0.5f;
    }

    private void Update()
    {
        if (_playerHealth != null && _playerHealth.IsDead) return;

        _click.Tick(Time.deltaTime);

        float moved = Vector2.Distance(_LastPosition, transform.position);
        _LastPosition = transform.position;

        if (moved > 0f)
        {
            bool sprinting = IsSprinting();
            SoundProfile s = sprinting ? _RunProfile : _StepProfile;
            bool usable = sprinting ? _runUsable : _stepUsable;
            if (usable && s != null)
            {
                _AccumulatedDistance += moved;
                while (_AccumulatedDistance >= s.Distance)
                {
                    _AccumulatedDistance -= s.Distance;
                    PlayFootstep(s);
                }
            }
        }
    }

    private void PlayFootstep(SoundProfile profile)
    {
        if (profile == _StepProfile)
            _StepEmitter.Play();
        else if (profile == _RunProfile)
            _SprintStepEmitter.Play();
        EmitPlayerSound(profile, SoundType.Step);
    }

    private void EmitPlayerSound(SoundProfile profile, SoundType type)
    {
        if (profile == null)
        {
            Debug.LogError("PlayerSoundSystem: профиль не назначен", this);
            return;
        }
        SoundManager sm = SoundManager.Instance;
        if (sm == null)
        {
            Debug.LogError("SoundManager.Instance == null", this);
            return;
        }
        sm.EmitSound(profile, transform.position, gameObject, type, true, profile.HighlightDuration);
    }

    public void ResetState()
    {
        if (_click != null) _click.Remaining = 0f;
        _AccumulatedDistance = 0f;
        _LastPosition = transform.position;
    }
}
