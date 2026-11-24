using System.Collections.Generic;
using UnityEngine;

public class EnemyHearing : MonoBehaviour, ISoundListener
{
    [Header("Hearing")]
    [SerializeField] private float _HearingRadius = 6f;
    [SerializeField] private List<SoundTypeSensitivity> _SensitivityMap = new List<SoundTypeSensitivity>();

    [System.Serializable]
    public class SoundTypeSensitivity
    {
        public SoundType Type;
        [Range(0f, 1f)] public float Sensitivity = 1f;
    }

    private EnemyAI _AI;

    private void Awake()
    {
        _AI = GetComponent<EnemyAI>();
    }

    private void OnEnable()
    {
        SoundManager sm = SoundManager.Instance;
        if (sm != null) sm.RegisterListener(this);
    }

    private void OnDisable()
    {
        SoundManager sm = SoundManager.Instance;
        if (sm != null) sm.UnregisterListener(this);
    }

    public void OnSoundHeard(SoundEvent evt)
    {
        if (_AI == null) return;

        float dist = Vector3.Distance(transform.position, evt.Position);
        if (dist > _HearingRadius) return;
        if (dist > evt.Radius) return;

        float sensitivity = GetSensitivityTo(evt.Type);
        if (sensitivity <= 0f) return;

        _AI.OnSoundHeard(evt);
    }

    private float GetSensitivityTo(SoundType type)
    {
        foreach (var entry in _SensitivityMap)
        {
            if (entry.Type == type) return entry.Sensitivity;
        }
        return 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, _HearingRadius);
    }
}
