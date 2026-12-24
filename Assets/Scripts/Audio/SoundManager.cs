using FMODUnity;
using System;
using System.Collections.Generic;
using UnityEngine;

public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Pool")]
    [SerializeField] private List<AudioSource> _audioSources;

    [Header("Debug")]
    [SerializeField] private bool _DrawGizmos = true;

    private readonly List<ISoundListener> _listeners = new List<ISoundListener>();
    private static readonly Collider2D[] s_Results = new Collider2D[64];

    private int _nextVoiceIndex;
    private bool _loggedAllBusy;
    private bool _loggedNullClip;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (_audioSources == null || _audioSources.Count == 0)
        {
            _audioSources = new List<AudioSource>();
            for (int i = 0; i < 8; i++)
            {
                GameObject go = new GameObject("Voice_" + i);
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                _audioSources.Add(src);
            }
            Debug.LogWarning("Пул AudioSource не назначен, создан автоматически. Назначь пул в инспекторе", this);
        }
    }

    public void EmitSound(SoundProfile profile, Vector3 position, GameObject source, SoundType type, bool createEchoWave, float highlightDuration)
    {
        EmitSoundInternal(profile.Clip, position, profile.MaxRadius, profile.Volume, type, source, profile.Volume, createEchoWave, highlightDuration);
    }

    private void EmitSoundInternal(AudioClip clip, Vector3 position, float radius, float loudness, SoundType type, GameObject source, float volume, bool createEchoWave, float highlightDuration)
    {
        if (clip != null && _audioSources != null && _audioSources.Count > 0)
        {
            AudioSource voice = null;
            for (int i = 0; i < _audioSources.Count; i++)
            {
                if (_audioSources[i] != null && !_audioSources[i].isPlaying)
                {
                    voice = _audioSources[i];
                    break;
                }
            }

            if (voice == null)
            {
                voice = _audioSources[_nextVoiceIndex % _audioSources.Count];
                _nextVoiceIndex = (_nextVoiceIndex + 1) % _audioSources.Count;
                if (!_loggedAllBusy)
                {
                    Debug.LogWarning("Все голоса заняты, используется round-robin", this);
                    _loggedAllBusy = true;
                }
            }

            if (voice != null)
            {
                voice.transform.position = position;
                voice.PlayOneShot(clip, volume);
            }
        }
        else if (clip == null && !_loggedNullClip)
        {
            Debug.LogWarning("EmitSoundInternal: clip is null — звук не проигрывается, эхо и SoundEvent отправляются без клипа.", this);
            _loggedNullClip = true;
        }

        if (createEchoWave)
        {
            EchoSystem echo = EchoSystem.Instance;
            if (echo != null)
            {
                echo.TriggerEcho((Vector2)position, radius, source, loudness, new Color(0f, 0f, 0f, 0f), highlightDuration);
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

    public void StopAllVoices()
    {
        if (_audioSources != null)
        {
            foreach (var src in _audioSources)
            {
                if (src != null) src.Stop();
            }
        }
        _nextVoiceIndex = 0;
    }

    //FMOD функция для плавного затухания всех звуков
    public void StopAllSounds()
    {
        FMOD.Studio.Bus masterBus = RuntimeManager.GetBus("bus:/");
        masterBus.stopAllEvents(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
    }
}