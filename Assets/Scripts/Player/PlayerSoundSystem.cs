using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(AudioSource))]
public class PlayerSoundSystem : MonoBehaviour
{
    [System.Serializable]
    public class SoundSettings
    {
        [SerializeField] public AudioClip Clip;
        [SerializeField] public float MaxRadius;
        [SerializeField] public float EchoDistance;
        [SerializeField] public float Volume;
    }

    [Header("Sounds")]
    [SerializeField] private SoundSettings _Step = new SoundSettings { MaxRadius = 2f, EchoDistance = 1f, Volume = 0.3f };
    [SerializeField] private SoundSettings _Run = new SoundSettings { MaxRadius = 3.5f, EchoDistance = 0.75f, Volume = 0.6f };
    [SerializeField] private SoundSettings _Click = new SoundSettings { MaxRadius = 9f, Volume = 1f };

    [Header("Debug")]
    [SerializeField] private float _MinMoveThreshold = 0.0001f;

    private AudioSource _AudioSource;
    private Vector2 _MoveInput;
    private Vector3 _LastPosition;
    private float _AccumulatedDistance;

    private void Awake()
    {
        _AudioSource = GetComponent<AudioSource>();
        _LastPosition = transform.position;
    }

    private void OnMove(InputValue value)
    {
        _MoveInput = value.Get<Vector2>();
    }

    private void OnEcho(InputValue value)
    {
        if (!value.isPressed) return;
        PlaySound(_Click.Clip, _Click.Volume);
        EmitPlayerSound(_Click.Clip, _Click.MaxRadius, _Click.Volume, SoundType.Click, createEchoWave: true);
    }

    private bool IsSprinting()
    {
        var action = InputSystem.actions.FindAction("Sprint");
        return action != null && action.ReadValue<float>() > 0.5f;
    }

    private void Update()
    {
        float moved = Vector3.Distance(transform.position, _LastPosition);
        _LastPosition = transform.position;

        if (moved > _MinMoveThreshold)
        {
            var s = IsSprinting() ? _Run : _Step;
            _AccumulatedDistance += moved;
            while (_AccumulatedDistance >= s.EchoDistance)
            {
                _AccumulatedDistance -= s.EchoDistance;
                PlayStep(s);
            }
        }
    }

    private void PlayStep(SoundSettings s)
    {
        PlaySound(s.Clip, s.Volume);
        EmitPlayerSound(s.Clip, s.MaxRadius, s.Volume, SoundType.Step, createEchoWave: true);
    }

    private void PlaySound(AudioClip clip, float volume)
    {
        if (clip == null || _AudioSource == null) return;
        _AudioSource.PlayOneShot(clip, volume);
    }

    private void EmitPlayerSound(AudioClip clip, float radius, float volume, SoundType type, bool createEchoWave)
    {
        SoundManager sm = SoundManager.Instance;
        if (sm != null)
        {
            sm.EmitSound(transform.position, radius, volume, type, gameObject, clip, volume, createEchoWave);
        }
    }
}
