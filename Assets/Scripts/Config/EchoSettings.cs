using UnityEngine;

[CreateAssetMenu(fileName = "EchoSettings", menuName = "Echo Depth/Config/Echo Settings")]
public class EchoSettings : ScriptableObject
{
    [SerializeField] private float _echoSpeed = 7f;
    [SerializeField] private float _ringWidth = 0.2f;
    [SerializeField] private int _ringPointCount = 64;
    [SerializeField] private int _maxRingSegments = 96;

    public float EchoSpeed => _echoSpeed;
    public float RingWidth => _ringWidth;
    public int RingPointCount => _ringPointCount;
    public int MaxRingSegments => _maxRingSegments;
}