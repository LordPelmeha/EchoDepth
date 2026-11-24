using UnityEngine;

public class PatrolPath : MonoBehaviour
{
    [SerializeField] private Transform[] _Waypoints;

    public Transform[] Waypoints => _Waypoints;

    private void OnDrawGizmosSelected()
    {
        if (_Waypoints == null || _Waypoints.Length < 2) return;
        Gizmos.color = Color.yellow;
        for (int i = 0; i < _Waypoints.Length; i++)
        {
            Transform a = _Waypoints[i];
            Transform b = _Waypoints[(i + 1) % _Waypoints.Length];
            if (a != null && b != null)
            {
                Gizmos.DrawLine(a.position, b.position);
                Gizmos.DrawSphere(a.position, 0.1f);
            }
        }
    }
}
