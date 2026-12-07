using UnityEngine;

public class SafeZoneSpawnCheck : MonoBehaviour
{
    private bool _loggedMissingPlayer;

    private void Awake()
    {
        if (FindFirstObjectByType<PlayerHealth>() == null && !_loggedMissingPlayer)
        {
            Debug.LogError("SafeZoneSpawnCheck: Player not found", this);
            _loggedMissingPlayer = true;
        }
    }
}
