using System;
using System.Collections.Generic;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Debug")]
    [SerializeField] private bool _DrawGizmos = true;

    private readonly List<ISoundListener> _listeners = new List<ISoundListener>();
    private static readonly Collider2D[] s_Results = new Collider2D[64];

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public void EmitSound(Vector3 position, float radius, float loudness, SoundType type, GameObject source, AudioClip clip, float volume, bool createEchoWave)
    {
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, position, volume);
        }

        if (createEchoWave)
        {
            EchoSystem echo = EchoSystem.Instance;
            if (echo != null)
            {
                echo.TriggerEcho(radius);
            }
        }

        var evt = new SoundEvent
        {
            Position = position,
            Radius = radius,
            Loudness = loudness,
            Type = type,
            Source = source,
            Time = Time.time
        };

        HashSet<ISoundListener> notified = new HashSet<ISoundListener>();

        int count = Physics2D.OverlapCircleNonAlloc(position, radius, s_Results);
        for (int i = 0; i < count; i++)
        {
            var listener = s_Results[i].GetComponent<ISoundListener>();
            if (listener != null && notified.Add(listener))
            {
                listener.OnSoundHeard(evt);
            }
        }

        foreach (var listener in _listeners)
        {
            if (notified.Contains(listener)) continue;
            MonoBehaviour mb = listener as MonoBehaviour;
            if (mb != null && Vector3.Distance(position, mb.transform.position) <= radius)
            {
                notified.Add(listener);
                listener.OnSoundHeard(evt);
            }
        }
    }

    public void RegisterListener(ISoundListener listener)
    {
        if (listener != null && !_listeners.Contains(listener))
        {
            _listeners.Add(listener);
        }
    }

    public void UnregisterListener(ISoundListener listener)
    {
        _listeners.Remove(listener);
    }

    private void OnDrawGizmosSelected()
    {
        if (!_DrawGizmos) return;
    }
}
