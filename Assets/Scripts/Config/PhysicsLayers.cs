using UnityEngine;

[CreateAssetMenu(fileName = "PhysicsLayers", menuName = "Echo Depth/Config/Physics Layers")]
public class PhysicsLayers : ScriptableObject
{
    [SerializeField] private LayerMask _wallMask;
    [SerializeField] private LayerMask _echoHitMask;

    public LayerMask WallMask => _wallMask;
    public LayerMask EchoHitMask => _echoHitMask;
}