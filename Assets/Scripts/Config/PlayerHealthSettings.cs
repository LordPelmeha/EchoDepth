using UnityEngine;

[CreateAssetMenu(fileName = "PlayerHealthSettings", menuName = "Echo Depth/Config/Player Health Settings")]
public class PlayerHealthSettings : ScriptableObject
{
    [SerializeField] private int _maxHealth;

    [SerializeField, Min(0f)] private float _invulnerabilityDuration = 1f;
    public float InvulnerabilityDuration => _invulnerabilityDuration;

    public int MaxHealth => _maxHealth;
}
