using UnityEngine;

[CreateAssetMenu(fileName = "PlayerMovementSettings", menuName = "Echo Depth/Config/Player Movement Settings")]
public class PlayerMovementSettings : ScriptableObject
{
    [SerializeField] private float _walkSpeed = 5f;
    [SerializeField] private float _runSpeed = 8f;

    public float WalkSpeed => _walkSpeed;
    public float RunSpeed => _runSpeed;
}
