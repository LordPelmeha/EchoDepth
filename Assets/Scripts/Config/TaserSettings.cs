using UnityEngine;

[CreateAssetMenu(fileName = "TaserSettings", menuName = "Echo Depth/Config/Taser Settings")]
public class TaserSettings : ScriptableObject
{
    [SerializeField] private int _maxCharges;
    [SerializeField] private float _rechargeTime;
    [SerializeField] private float _range;
    [SerializeField] private float _noiseRadius;
    [SerializeField] private bool _createEchoWave;
    [SerializeField] private float _beamDuration;
    [SerializeField] private SoundProfile _shotProfile;

    public int MaxCharges => _maxCharges;
    public float RechargeTime => _rechargeTime;
    public float Range => _range;
    public float NoiseRadius => _noiseRadius;
    public bool CreateEchoWave => _createEchoWave;
    public float BeamDuration => _beamDuration;
    public SoundProfile ShotProfile => _shotProfile;
}
