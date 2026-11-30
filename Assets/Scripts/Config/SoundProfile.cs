using UnityEngine;

[CreateAssetMenu(fileName = "SoundProfile", menuName = "Echo Depth/Config/Sound Profile")]
public class SoundProfile : ScriptableObject
{
    [SerializeField] private AudioClip _clip;
    [SerializeField] private float _maxRadius;
    [SerializeField] private float _distance;
    [SerializeField] private float _volume;
    [SerializeField] private float _cooldownSec;

    public AudioClip Clip => _clip;
    public float MaxRadius => _maxRadius;
    public float Distance => _distance;
    public float Volume => _volume;
    public float CooldownSec => _cooldownSec;
}
