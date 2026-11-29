using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;
using System.Threading;

[ExecuteAlways]
public class EchoSystem : MonoBehaviour
{
    public static EchoSystem Instance { get; private set; }

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
    private static void EditorInit()
    {
        Shader.SetGlobalFloat("_EditMode", 1f);
    }
#endif

    [Header("Echo Settings")]
    [SerializeField] private float _EchoSpeed = 7f;

    [Header("References")]
    [SerializeField] private Transform _Player;

    private readonly List<WaveFront> _fronts = new List<WaveFront>();
    private int _nextWaveId;
    public IReadOnlyList<WaveFront> GetActiveWaves() => _fronts.AsReadOnly();

    private readonly float[] _occluderData = new float[256];
    private int _occluderCount;

    private readonly List<LineRenderer> _segments = new List<LineRenderer>();
    private const int MaxSegments = 96;
    private const int RingPointCount = 64;

    private void Awake()
    {
        Instance = this;
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);

        Material mat = null;
        var sh = Shader.Find("Sprites/Default");
        mat = new Material(sh);
        mat.color = Color.white;

        if (Application.isPlaying)
        {
            for (int i = 0; i < MaxSegments; i++)
            {
                GameObject go = new GameObject("EchoSegment_" + i);
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.material = mat;
                lr.startColor = Color.white;
                lr.endColor = Color.white;
                lr.startWidth = 0.2f;
                lr.endWidth = 0.2f;
                lr.loop = true;
                lr.useWorldSpace = true;
                lr.alignment = LineAlignment.View;
                lr.sortingLayerName = "Default";
                lr.sortingOrder = 100;
                lr.positionCount = 0;
                go.SetActive(false);
                _segments.Add(lr);
            }
        }

        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
    }

    private void OnEnable()
    {
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            Shader.SetGlobalFloat("_EditMode", 1f);
        }
    }

    private void Update()
    {
        if (Instance == null) Instance = this;
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);

        if (!Application.isPlaying)
        {
            Shader.SetGlobalInt("_WaveCount", 0);
            Shader.SetGlobalFloat("_OccluderCount", 0f);
            return;
        }

        float dt = Time.deltaTime;

        for (int i = _fronts.Count - 1; i >= 0; i--)
        {
            WaveFront f = _fronts[i];
            f.Age += dt;
            f.Radius += _EchoSpeed * dt;
            float lifeTime = f.MaxRadius / _EchoSpeed;
            f.Energy = Mathf.Clamp01(1f - f.Age / lifeTime);

            if (f.Energy <= 0f)
            {
                _fronts.RemoveAt(i);
            }
        }

        _occluderCount = 0;
        int dataIdx = 0;
        foreach (var col in Object.FindObjectsOfType<Collider2D>())
        {
            var sr = col.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            // Dynamic entities (enemies) must not act as occluders: their movement
            // would otherwise make already-highlighted objects flicker/shift.
            if (col.GetComponent<EnemyBase>() != null) continue;
            if (col.GetComponent<ListenerAI>() != null) continue;
            if (col.gameObject.name.IndexOf("Enemy", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            var mat = sr.sharedMaterial;
            if (mat == null || mat.shader.name != "Echo Depth/EchoReveal") continue;
            if (dataIdx + 4 > _occluderData.Length) break;
            Bounds b = col.bounds;
            _occluderData[dataIdx++] = b.center.x;
            _occluderData[dataIdx++] = b.center.y;
            _occluderData[dataIdx++] = b.extents.x;
            _occluderData[dataIdx++] = b.extents.y;
        }
        _occluderCount = dataIdx / 4;

        int activeSegments = Mathf.Min(_fronts.Count, _segments.Count);
        for (int s = 0; s < _segments.Count; s++)
        {
            if (s < activeSegments)
            {
                WaveFront f = _fronts[s];
                LineRenderer lr = _segments[s];
                lr.positionCount = RingPointCount;
                var pts = new Vector3[RingPointCount];
                for (int i = 0; i < RingPointCount; i++)
                {
                    float angle = i * Mathf.PI * 2f / RingPointCount;
                    pts[i] = f.Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * f.Radius;
                }
                lr.SetPositions(pts);
                float e = Mathf.Clamp01(f.Energy);
                Color col = Color.white;
                col.a = e;
                lr.startColor = col;
                lr.endColor = col;
                float w = 0.2f * Mathf.Clamp(e, 0.1f, 1f);
                lr.startWidth = w;
                lr.endWidth = w;
                lr.gameObject.SetActive(true);
            }
            else
            {
                _segments[s].positionCount = 0;
                _segments[s].gameObject.SetActive(false);
            }
        }

        int waveCount = Mathf.Min(_fronts.Count, 16);
        float[] centers = new float[32];
        float[] radii = new float[16];
        float[] energies = new float[16];
        for (int i = 0; i < waveCount; i++)
        {
            centers[i * 2] = _fronts[i].Origin.x;
            centers[i * 2 + 1] = _fronts[i].Origin.y;
            radii[i] = _fronts[i].Radius;
            energies[i] = _fronts[i].Energy;
        }
        Shader.SetGlobalInt("_WaveCount", waveCount);
        Shader.SetGlobalFloatArray("_WaveCenters", centers);
        Shader.SetGlobalFloatArray("_WaveRadii", radii);
        Shader.SetGlobalFloatArray("_WaveEnergies", energies);
        Shader.SetGlobalFloat("_OccluderCount", _occluderCount);
        Shader.SetGlobalFloatArray("_OccluderData", _occluderData);
    }

    public void TriggerEcho(float maxRadius)
    {
        if (_Player == null) return;
        WaveFront f = new WaveFront
        {
            Origin = _Player.position,
            Radius = 0f,
            Speed = _EchoSpeed,
            Energy = 1f,
            Age = 0f,
            MaxRadius = maxRadius,
            Id = Interlocked.Increment(ref _nextWaveId)
        };
        _fronts.Add(f);
    }
}
