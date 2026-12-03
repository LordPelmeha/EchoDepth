using UnityEngine;

[CreateAssetMenu(fileName = "PlayerHealthSettings", menuName = "Echo Depth/Config/Player Health Settings")]
public class PlayerHealthSettings : ScriptableObject
{
    [SerializeField] private int _maxHealth;

    public int MaxHealth => _maxHealth;
}
