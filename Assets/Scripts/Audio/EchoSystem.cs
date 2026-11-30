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
    [SerializeField] private EchoSettings _echoSettings;

    [Header("References")]
    [SerializeField] private Transform _Player;

    private readonly List<WaveFront> _fronts = new List<WaveFront>();
    private int _nextWaveId;
    public IReadOnlyList<WaveFront> GetActiveWaves() => _fronts.AsReadOnly();

    private readonly float[] _occluderData = new float[256];
    private int _occluderCount;

    private readonly List<LineRenderer> _segments = new List<LineRenderer>();

    private readonly WaveFront[] _selectedForShader = new WaveFront[16];
    private readonly float[] _waveCenters = new float[32];
    private readonly float[] _waveRadii = new float[16];
    private readonly float[] _waveEnergies = new float[16];

    private Vector3[] _ringPoints;

    private bool _loggedNullSettings;

    private void Awake()
    {
        Instance = this;
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);

        if (_echoSettings == null)
        {
            if (!_loggedNullSettings)
            {
                Debug.LogError("EchoSettings not assigned", this);
                _loggedNullSettings = true;
            }
            enabled = false;
            return;
        }

        Material mat = null;
        var sh = Shader.Find("Sprites/Default");
        mat = new Material(sh);
        mat.color = Color.white;

        _ringPoints = new Vector3[_echoSettings.RingPointCount];

        if (Application.isPlaying)
        {
            for (int i = 0; i < _echoSettings.MaxRingSegments; i++)
            {
                GameObject go = new GameObject("EchoSegment_" + i);
                go.transform.SetParent(transform, false);
                LineRenderer lr = go.AddComponent<LineRenderer>();
                lr.material = mat;
                lr.startColor = Color.white;
                lr.endColor = Color.white;
                lr.startWidth = _echoSettings.RingWidth;
                lr.endWidth = _echoSettings.RingWidth;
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

        if (_echoSettings == null) return;

        float dt = Time.deltaTime;

        for (int i = _fronts.Count - 1; i >= 0; i--)
        {
            WaveFront f = _fronts[i];
            f.Age += dt;
            f.Radius += _echoSettings.EchoSpeed * dt;
            float lifeTime = f.MaxRadius / _echoSettings.EchoSpeed;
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

        int ringPointCount = _echoSettings.RingPointCount;
        int activeSegments = Mathf.Min(_fronts.Count, _segments.Count);
        for (int s = 0; s < _segments.Count; s++)
        {
            if (s < activeSegments)
            {
                WaveFront f = _fronts[s];
                LineRenderer lr = _segments[s];
                lr.positionCount = ringPointCount;
                for (int i = 0; i < ringPointCount; i++)
                {
                    float angle = i * Mathf.PI * 2f / ringPointCount;
                    _ringPoints[i] = f.Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * f.Radius;
                }
                lr.SetPositions(_ringPoints);
                float e = Mathf.Clamp01(f.Energy);
                Color col = Color.white;
                col.a = e;
                lr.startColor = col;
                lr.endColor = col;
                float w = _echoSettings.RingWidth * Mathf.Clamp(e, 0.1f, 1f);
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

        int count = SelectForShader(_fronts, _selectedForShader);
        for (int i = 0; i < count; i++)
        {
            _waveCenters[i * 2] = _selectedForShader[i].Origin.x;
            _waveCenters[i * 2 + 1] = _selectedForShader[i].Origin.y;
            _waveRadii[i] = _selectedForShader[i].Radius;
            _waveEnergies[i] = _selectedForShader[i].Energy;
        }
        Shader.SetGlobalInt("_WaveCount", count);
        Shader.SetGlobalFloatArray("_WaveCenters", _waveCenters);
        Shader.SetGlobalFloatArray("_WaveRadii", _waveRadii);
        Shader.SetGlobalFloatArray("_WaveEnergies", _waveEnergies);
        Shader.SetGlobalFloat("_OccluderCount", _occluderCount);
        Shader.SetGlobalFloatArray("_OccluderData", _occluderData);
    }

    public static int SelectForShader(IReadOnlyList<WaveFront> src, WaveFront[] dst)
    {
        if (src == null || dst == null || dst.Length == 0) return 0;
        int count = src.Count;
        int k = dst.Length;
        if (count <= k)
        {
            for (int i = 0; i < count; i++) dst[i] = src[i];
            return count;
        }

        for (int i = 0; i < k; i++) dst[i] = src[i];
        for (int j = k; j < count; j++)
        {
            int minIdx = 0;
            for (int m = 1; m < k; m++)
            {
                if (dst[m].Id < dst[minIdx].Id) minIdx = m;
            }
            if (src[j].Id > dst[minIdx].Id) dst[minIdx] = src[j];
        }

        for (int i = 1; i < k; i++)
        {
            WaveFront key = dst[i];
            int j = i - 1;
            while (j >= 0 && dst[j].Id > key.Id)
            {
                dst[j + 1] = dst[j];
                j--;
            }
            dst[j + 1] = key;
        }

        return k;
    }

    public void TriggerEcho(float maxRadius)
    {
        if (_echoSettings == null || !enabled) return;
        if (_Player == null) return;
        WaveFront f = new WaveFront
        {
            Origin = _Player.position,
            Radius = 0f,
            Speed = _echoSettings.EchoSpeed,
            Energy = 1f,
            Age = 0f,
            MaxRadius = maxRadius,
            Id = Interlocked.Increment(ref _nextWaveId)
        };
        _fronts.Add(f);
    }
}