using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Threading;

public struct Candidate
{
    public int Id;
    public float Energy;
}

[ExecuteAlways]
public class EchoSystem : MonoBehaviour
{
    public struct Candidate
    {
        public int Id;
        public float Energy;
    }

    public static EchoSystem Instance { get; private set; }

    private static int[] s_unpinnedBuffer;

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
    private IReadOnlyList<WaveFront> _frontsReadOnlyCache;
    private int _nextWaveId;
    public IReadOnlyList<WaveFront> GetActiveWaves()
    {
        if (_frontsReadOnlyCache == null) _frontsReadOnlyCache = _fronts.AsReadOnly();
        return _frontsReadOnlyCache;
    }

    public float EchoSpeed => _echoSettings != null ? _echoSettings.EchoSpeed : 0f;
    public IReadOnlyList<EchoHighlight> GetActiveHighlights() => _highlights;

    public int CopySelectedWavesForShader(List<WaveFront> dst)
    {
        if (dst == null) return 0;
        dst.Clear();
        int count = Mathf.Clamp(_selectedWaveCount, 0, _selectedForShader.Length);
        for (int i = 0; i < count; i++) dst.Add(_selectedForShader[i]);
        return count;
    }

    public int CopySelectedHighlightsForShader(List<EchoHighlight> dst)
    {
        if (dst == null) return 0;
        dst.Clear();
        int count = Mathf.Clamp(_selectedHighlightCount, 0, _selectedHighlightsForShader.Length);
        for (int i = 0; i < count; i++) dst.Add(_selectedHighlightsForShader[i]);
        return count;
    }

    private readonly List<EchoHighlight> _highlights = new List<EchoHighlight>();
    private int _nextHighlightId;

    private readonly EchoHighlight[] _selectedHighlightsForShader = new EchoHighlight[16];

    private readonly float[] _highlightCenters = new float[32];
    private readonly float[] _highlightRadii = new float[16];
    private readonly float[] _highlightDurations = new float[16];
    private readonly float[] _highlightAges = new float[16];
    private readonly float[] _highlightPowers = new float[16];
    private readonly Vector4[] _highlightColors = new Vector4[16];

    private readonly float[] _occluderData = new float[256];
    private int _occluderCount;
    private readonly List<Collider2D> _occluders = new List<Collider2D>();

    private readonly List<LineRenderer> _segments = new List<LineRenderer>();

    private readonly WaveFront[] _selectedForShader = new WaveFront[16];
    private int _selectedWaveCount;
    private int _selectedHighlightCount;

    // Sticky selection pinned ids (cap 8 per group)
    private readonly int[] _pinnedPlayerWaveIds = new int[8];
    private int _pinnedPlayerWaveCount;
    private readonly int[] _pinnedEnemyWaveIds = new int[8];
    private int _pinnedEnemyWaveCount;
    private readonly int[] _pinnedPlayerHighlightIds = new int[8];
    private int _pinnedPlayerHighlightCount;
    private readonly int[] _pinnedEnemyHighlightIds = new int[8];
    private int _pinnedEnemyHighlightCount;

    // Candidate buffers
    private Candidate[] _waveCandidatesPlayer;
    private Candidate[] _waveCandidatesEnemy;
    private Candidate[] _highlightCandidatesPlayer;
    private Candidate[] _highlightCandidatesEnemy;
    private readonly Candidate[] _waveSelectedPlayer = new Candidate[8];
    private readonly Candidate[] _waveSelectedEnemy = new Candidate[8];
    private readonly Candidate[] _highlightSelectedPlayer = new Candidate[8];
    private readonly Candidate[] _highlightSelectedEnemy = new Candidate[8];
    // Combined sticky selection (up to 16 waves/highlights total).
    private readonly int[] _pinnedWaveIds = new int[16];
    private int _pinnedWaveCount;
    private readonly int[] _pinnedHighlightIds = new int[16];
    private int _pinnedHighlightCount;
    private Candidate[] _waveCandidates;
    private Candidate[] _highlightCandidates;
    private readonly Candidate[] _selectedWaves = new Candidate[16];
    private readonly Candidate[] _selectedHighlights = new Candidate[16];
    private readonly float[] _waveCenters = new float[32];
    private readonly float[] _waveRadii = new float[16];
    private readonly float[] _waveEnergies = new float[16];
    private readonly Vector4[] _waveColors = new Vector4[16];

    private Vector3[] _ringPoints;
    private bool[] _radialVisibility;
    private bool[] _chordHidden;
    private bool[] _visibilityCache;
    private int[] _waveCacheRows;
    private bool[] _sourceInsideColliders;
    private int[] _runStarts;
    private int[] _runLengths;

    private const float DirectionEpsilon = 0.0001f;
    private const float InverseFallback = 1e10f;

    private bool _loggedNullSettings;
    private bool _loggedNullEchoSpeed;
    private readonly HashSet<int> _loggedInvalidHighlightOwners = new HashSet<int>();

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

         AllocateRingBuffers(
             Mathf.Max(0, _echoSettings.RingPointCount),
             Mathf.Max(0, _echoSettings.MaxRingSegments));
 
         RebuildOccluders();

        if (Application.isPlaying)
        {
            WallPolygonProvider.Capture();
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

        Shader.SetGlobalInt("_HighlightCount", 0);
    }

    private void OnEnable()
    {
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

     private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
     {
         if (Application.isPlaying) WallPolygonProvider.Capture();
         RebuildOccluders();
     }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            Shader.SetGlobalFloat("_EditMode", 1f);
        }
    }

    private void OnDisable()
    {
        Shader.SetGlobalInt("_HighlightCount", 0);
        _pinnedPlayerWaveCount = 0;
        _pinnedEnemyWaveCount = 0;
        _pinnedPlayerHighlightCount = 0;
        _pinnedEnemyHighlightCount = 0;
        _pinnedWaveCount = 0;
        _pinnedHighlightCount = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        Shader.SetGlobalInt("_HighlightCount", 0);
        _pinnedPlayerWaveCount = 0;
        _pinnedEnemyWaveCount = 0;
        _pinnedPlayerHighlightCount = 0;
        _pinnedEnemyHighlightCount = 0;
        _pinnedWaveCount = 0;
        _pinnedHighlightCount = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void RebuildOccluders()
    {
        _occluders.Clear();
        foreach (var col in Object.FindObjectsOfType<Collider2D>())
        {
            var sr = col.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            if (col.GetComponent<EnemyBase>() != null) continue;
            if (col.GetComponent<ListenerAI>() != null) continue;
            if (col.gameObject.name.IndexOf("Enemy", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            var mat = sr.sharedMaterial;
            if (mat == null || mat.shader.name != "Echo Depth/EchoReveal") continue;
            _occluders.Add(col);
        }
        _occluders.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
    }

    private void Update()
    {
        if (Instance == null) Instance = this;
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);

        if (!Application.isPlaying)
        {
            _selectedWaveCount = 0;
            _selectedHighlightCount = 0;
            _pinnedWaveCount = 0;
            _pinnedHighlightCount = 0;
            _pinnedPlayerWaveCount = 0;
            _pinnedEnemyWaveCount = 0;
            _pinnedPlayerHighlightCount = 0;
            _pinnedEnemyHighlightCount = 0;
            Shader.SetGlobalInt("_WaveCount", 0);
            Shader.SetGlobalInt("_HighlightCount", 0);
            Shader.SetGlobalFloat("_OccluderCount", 0f);
            return;
        }

        if (_echoSettings == null) return;

        float dt = Time.deltaTime;

        for (int i = _fronts.Count - 1; i >= 0; i--)
        {
            WaveFront f = _fronts[i];
            f.Age += dt;
            float lifeTime = f.MaxRadius / _echoSettings.EchoSpeed;
            bool afterglow = f.Age > lifeTime;
            if (!afterglow)
            {
                f.Radius += _echoSettings.EchoSpeed * dt;
                if (f.Radius > f.MaxRadius) f.Radius = f.MaxRadius;
            }
            else
            {
                f.Radius = f.MaxRadius;
            }
            f.Energy = WaveFront.ComputeEnergy(f.Age, f.MaxRadius, _echoSettings.EchoSpeed, f.Power,
                _echoSettings.AfterglowFloor, _echoSettings.AfterglowDuration > 0f ? _echoSettings.AfterglowDuration : f.AfterglowDuration);

            if (f.Energy <= 0.01f)
            {
                _fronts.RemoveAt(i);
            }
        }

        RemoveExpiredHighlights(_highlights, dt);

        // Protected: highlights/waves that currently light any enemy must stay selected.
        var protectedHighlightIds = new HashSet<int>();
        var protectedWaveIds = new HashSet<int>();
        foreach (var enemy in EnemyBase.AllEnemies)
        {
            if (enemy == null) continue;
            foreach (var w in _fronts)
            {
                if (w != null && enemy.IsLitByWave(w)) protectedWaveIds.Add(w.Id);
            }
            foreach (var h in _highlights)
            {
                if (h != null && enemy.IsLitByHighlight(h)) protectedHighlightIds.Add(h.Id);
            }
        }

        _occluderCount = 0;
        int dataIdx = 0;
        for (int i = _occluders.Count - 1; i >= 0; i--)
        {
            var col = _occluders[i];
            if (col == null)
            {
                _occluders.RemoveAt(i);
                continue;
            }
            var sr = col.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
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

        UpdateRingRenderers();

        // Sticky selection for highlights (combined pool of 16).
        if (_highlightCandidates == null || _highlightCandidates.Length < _highlights.Count)
        {
            _highlightCandidates = new Candidate[Mathf.Max(_highlights.Count, 16)];
        }
        int hCount = 0;
        for (int i = 0; i < _highlights.Count; i++)
        {
            var h = _highlights[i];
            if (h == null) continue;
            float brightness = (h.HighlightDuration > 0f) ? h.Power * (1f - h.Age / h.HighlightDuration) : 0f;
            if (protectedHighlightIds.Contains(h.Id)) brightness = float.MaxValue;
            _highlightCandidates[hCount++] = new Candidate { Id = h.Id, Energy = brightness };
        }

        // Merge protected ids into pinned list (protected first).
        {
            var oldPinned = new List<int>();
            for (int i = 0; i < _pinnedHighlightCount; i++) oldPinned.Add(_pinnedHighlightIds[i]);

            int nc = 0;
            foreach (var h in _highlights)
            {
                if (h == null || !protectedHighlightIds.Contains(h.Id)) continue;
                if (nc >= 16) break;
                _pinnedHighlightIds[nc++] = h.Id;
            }
            foreach (int id in oldPinned)
            {
                if (nc >= 16) break;
                bool exists = false;
                for (int j = 0; j < nc; j++) if (_pinnedHighlightIds[j] == id) { exists = true; break; }
                if (!exists) _pinnedHighlightIds[nc++] = id;
            }
            _pinnedHighlightCount = nc;
        }

        SelectSticky(_highlightCandidates, hCount, _pinnedHighlightIds, _pinnedHighlightCount,
            16, _selectedHighlights, _pinnedHighlightIds, out _pinnedHighlightCount);

        // Map pinned ids back to highlights
        int highlightCount = 0;
        for (int p = 0; p < _pinnedHighlightCount && highlightCount < _selectedHighlightsForShader.Length; p++)
        {
            int id = _pinnedHighlightIds[p];
            for (int i = 0; i < _highlights.Count; i++)
            {
                if (_highlights[i] != null && _highlights[i].Id == id)
                {
                    _selectedHighlightsForShader[highlightCount] = _highlights[i];
                    highlightCount++;
                    break;
                }
            }
        }
        _selectedHighlightCount = highlightCount;
        for (int i = 0; i < highlightCount; i++)
        {
            _highlightCenters[i * 2] = _selectedHighlightsForShader[i].Origin.x;
            _highlightCenters[i * 2 + 1] = _selectedHighlightsForShader[i].Origin.y;
            _highlightRadii[i] = _selectedHighlightsForShader[i].MaxRadius;
            _highlightDurations[i] = _selectedHighlightsForShader[i].HighlightDuration;
            _highlightAges[i] = _selectedHighlightsForShader[i].Age;
            _highlightPowers[i] = _selectedHighlightsForShader[i].Power;
            _highlightColors[i] = _selectedHighlightsForShader[i].Color;
        }
        for (int i = highlightCount; i < 16; i++)
        {
            _highlightColors[i] = Vector4.zero;
        }

        // Sticky selection for waves (combined pool of 16).
        if (_waveCandidates == null || _waveCandidates.Length < _fronts.Count)
        {
            _waveCandidates = new Candidate[Mathf.Max(_fronts.Count, 16)];
        }
        int wCount = 0;
        for (int i = 0; i < _fronts.Count; i++)
        {
            var w = _fronts[i];
            if (w == null) continue;
            float energy = w.Energy;
            if (protectedWaveIds.Contains(w.Id)) energy = float.MaxValue;
            else if (w.Age > (w.MaxRadius / _echoSettings.EchoSpeed)) energy *= 0.1f; // afterglow: lower priority
            _waveCandidates[wCount++] = new Candidate { Id = w.Id, Energy = energy };
        }

        {
            var oldPinned = new List<int>();
            for (int i = 0; i < _pinnedWaveCount; i++) oldPinned.Add(_pinnedWaveIds[i]);

            int nc = 0;
            foreach (var w in _fronts)
            {
                if (w == null || !protectedWaveIds.Contains(w.Id)) continue;
                if (nc >= 16) break;
                _pinnedWaveIds[nc++] = w.Id;
            }
            foreach (int id in oldPinned)
            {
                if (nc >= 16) break;
                bool exists = false;
                for (int j = 0; j < nc; j++) if (_pinnedWaveIds[j] == id) { exists = true; break; }
                if (!exists) _pinnedWaveIds[nc++] = id;
            }
            _pinnedWaveCount = nc;
        }

        // Afterglow waves: lower priority, max 3 in selected.
        {
            int afterglowCount = 0;
            int nc = _pinnedWaveCount;
            foreach (var w in _fronts)
            {
                if (w == null || protectedWaveIds.Contains(w.Id)) continue;
                float lifeTime = w.MaxRadius / _echoSettings.EchoSpeed;
                if (w.Age <= lifeTime) continue;
                if (afterglowCount >= 3) break;
                if (nc >= 16) break;
                bool exists = false;
                for (int j = 0; j < nc; j++) if (_pinnedWaveIds[j] == w.Id) { exists = true; break; }
                if (!exists) { _pinnedWaveIds[nc++] = w.Id; afterglowCount++; }
            }
            _pinnedWaveCount = nc;
        }

        SelectSticky(_waveCandidates, wCount, _pinnedWaveIds, _pinnedWaveCount,
            16, _selectedWaves, _pinnedWaveIds, out _pinnedWaveCount);

        int count = 0;
        for (int p = 0; p < _pinnedWaveCount && count < _selectedForShader.Length; p++)
        {
            int id = _pinnedWaveIds[p];
            for (int i = 0; i < _fronts.Count; i++)
            {
                if (_fronts[i] != null && _fronts[i].Id == id)
                {
                    _selectedForShader[count] = _fronts[i];
                    count++;
                    break;
                }
            }
        }
        _selectedWaveCount = count;
        for (int i = 0; i < count; i++)
        {
            _waveCenters[i * 2] = _selectedForShader[i].Origin.x;
            _waveCenters[i * 2 + 1] = _selectedForShader[i].Origin.y;
            _waveRadii[i] = _selectedForShader[i].Radius;
            _waveEnergies[i] = _selectedForShader[i].Energy;
            _waveColors[i] = _selectedForShader[i].Color;
        }
        for (int i = count; i < 16; i++)
        {
            _waveColors[i] = Vector4.zero;
        }
        Shader.SetGlobalInt("_WaveCount", count);
        Shader.SetGlobalFloatArray("_WaveCenters", _waveCenters);
        Shader.SetGlobalFloatArray("_WaveRadii", _waveRadii);
        Shader.SetGlobalFloatArray("_WaveEnergies", _waveEnergies);
        Shader.SetGlobalVectorArray("_WaveColors", _waveColors);
        Shader.SetGlobalFloat("_OccluderCount", _occluderCount);
        Shader.SetGlobalFloatArray("_OccluderData", _occluderData);

        Shader.SetGlobalInt("_HighlightCount", highlightCount);
        Shader.SetGlobalFloatArray("_HighlightCenters", _highlightCenters);
        Shader.SetGlobalFloatArray("_HighlightRadii", _highlightRadii);
        Shader.SetGlobalFloatArray("_HighlightDurations", _highlightDurations);
        Shader.SetGlobalFloatArray("_HighlightAges", _highlightAges);
        Shader.SetGlobalFloatArray("_HighlightPowers", _highlightPowers);
        Shader.SetGlobalVectorArray("_HighlightColors", _highlightColors);
        Shader.SetGlobalFloat("_EchoSpeed", _echoSettings.EchoSpeed);
    }

    private void AllocateRingBuffers(int ringPointCount, int poolSize)
    {
        _ringPoints = new Vector3[ringPointCount];
        _radialVisibility = new bool[ringPointCount];
        _chordHidden = new bool[ringPointCount];
        _visibilityCache = new bool[poolSize * ringPointCount];
        _waveCacheRows = new int[64];
        for (int i = 0; i < _waveCacheRows.Length; i++) _waveCacheRows[i] = -1;
        _sourceInsideColliders = new bool[64];
        _runStarts = new int[ringPointCount];
        _runLengths = new int[ringPointCount];
    }

    private void EnsureWaveCacheRows(int count)
    {
        if (_waveCacheRows == null)
        {
            _waveCacheRows = new int[Mathf.Max(count, 64)];
            for (int i = 0; i < _waveCacheRows.Length; i++) _waveCacheRows[i] = -1;
            return;
        }
        if (_waveCacheRows.Length < count)
        {
            int oldLength = _waveCacheRows.Length;
            System.Array.Resize(ref _waveCacheRows, Mathf.Max(count, oldLength * 2));
            for (int i = oldLength; i < _waveCacheRows.Length; i++) _waveCacheRows[i] = -1;
        }
    }

    private void EnsureSourceInsideCapacity(int count)
    {
        if (_sourceInsideColliders == null)
        {
            _sourceInsideColliders = new bool[Mathf.Max(count, 1)];
        }
        else if (_sourceInsideColliders.Length < count)
        {
            System.Array.Resize(ref _sourceInsideColliders, count);
        }
    }

    private void UpdateRingRenderers()
    {
        int ringPointCount = _echoSettings.RingPointCount;
        if (ringPointCount <= 0 || _segments.Count == 0)
        {
            DisableSegmentsFrom(0);
            return;
        }
        if (_ringPoints == null || _ringPoints.Length != ringPointCount ||
            _visibilityCache == null || _radialVisibility == null || _chordHidden == null ||
            _runStarts == null || _runLengths == null)
        {
            AllocateRingBuffers(ringPointCount, Mathf.Max(0, _echoSettings.MaxRingSegments));
        }

        int rowLimit = Mathf.Min(_segments.Count, _visibilityCache.Length / ringPointCount);
        EnsureWaveCacheRows(_fronts.Count);
        for (int i = 0; i < _fronts.Count; i++) _waveCacheRows[i] = -1;

        int rendererIdx = 0;
        int cacheRowsUsed = 0;

        // Проход 1: от новейших волн к старейшим — по одному рендереру каждой
        // волне под самую длинную дугу. Видимость считается здесь один раз
        // и сохраняется в кэш по волнам.
        for (int wi = _fronts.Count - 1; wi >= 0 && rendererIdx < _segments.Count; wi--)
        {
            if (cacheRowsUsed >= rowLimit) break;
            WaveFront f = _fronts[wi];
            if (f == null) continue;

            ComputeWaveVisibility(f, cacheRowsUsed);
            _waveCacheRows[wi] = cacheRowsUsed;
            cacheRowsUsed++;

            int runCount = BuildVisibleRunsCore(
                _visibilityCache, cacheRowsUsed - 1, ringPointCount,
                _runStarts, _runLengths, ringPointCount);
            int mainRun = FindMainRun(runCount);
            if (mainRun >= 0)
            {
                DrawRun(f, _segments[rendererIdx++],
                    _runStarts[mainRun], _runLengths[mainRun], ringPointCount);
            }
        }

        // Проход 2: дополнительные дуги, снова от новейших к старейшим.
        // Только кэш видимости — радиальная и хордная проверки не повторяются.
        for (int wi = _fronts.Count - 1; wi >= 0 && rendererIdx < _segments.Count; wi--)
        {
            int row = wi < _waveCacheRows.Length ? _waveCacheRows[wi] : -1;
            if (row < 0) continue;
            WaveFront f = _fronts[wi];
            if (f == null) continue;

            int runCount = BuildVisibleRunsCore(
                _visibilityCache, row, ringPointCount,
                _runStarts, _runLengths, ringPointCount);
            int mainRun = FindMainRun(runCount);
            for (int r = 0; r < runCount && rendererIdx < _segments.Count; r++)
            {
                if (r == mainRun) continue;
                if (_runLengths[r] < 2) continue;
                DrawRun(f, _segments[rendererIdx++],
                    _runStarts[r], _runLengths[r], ringPointCount);
            }
        }

        DisableSegmentsFrom(rendererIdx);
    }

    private int FindMainRun(int runCount)
    {
        int best = -1;
        int bestLength = 1;
        for (int r = 0; r < runCount; r++)
        {
            if (_runLengths[r] > bestLength)
            {
                bestLength = _runLengths[r];
                best = r;
            }
        }
        return best;
    }

    private void DrawRun(WaveFront f, LineRenderer lr, int start, int length, int ringPointCount)
    {
        for (int k = 0; k < length; k++)
        {
            int idx = (start + k) % ringPointCount;
            float angle = idx * Mathf.PI * 2f / ringPointCount;
            _ringPoints[k] = f.Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * f.Radius;
        }
        lr.positionCount = length;
        for (int k = 0; k < length; k++)
        {
            lr.SetPosition(k, _ringPoints[k]);
        }
        lr.loop = length == ringPointCount;
        float e = Mathf.Clamp01(f.Energy);
        Color col = f.Color.a > 0.5f ? f.Color : Color.white;
        col.a = e;
        lr.startColor = col;
        lr.endColor = col;
        float w = _echoSettings.RingWidth * Mathf.Clamp(e, 0.1f, 1f);
        lr.startWidth = w;
        lr.endWidth = w;
        lr.gameObject.SetActive(true);
    }

    private void DisableSegmentsFrom(int start)
    {
        for (int s = start; s < _segments.Count; s++)
        {
            if (_segments[s] != null)
            {
                _segments[s].positionCount = 0;
                _segments[s].gameObject.SetActive(false);
            }
        }
    }

    private void ComputeWaveVisibility(WaveFront f, int cacheRow)
    {
        int ringPointCount = _echoSettings.RingPointCount;
        float[] edges = WallPolygonProvider.Edges;
        float[] edgeAabbs = WallPolygonProvider.EdgeAabbs;
        float[] colliderAabbs = WallPolygonProvider.ColliderAabbs;
        int[] colliderEdgeStarts = WallPolygonProvider.ColliderEdgeStarts;
        int colliderCount = WallPolygonProvider.ColliderCount;

        EnsureSourceInsideCapacity(colliderCount);
        for (int c = 0; c < colliderCount; c++)
        {
            if (c + 1 >= colliderEdgeStarts.Length) break;
            _sourceInsideColliders[c] = WallPolygonProvider.SourceInsideCollider(
                f.Origin, edges, colliderEdgeStarts[c], colliderEdgeStarts[c + 1]);
        }

        for (int i = 0; i < ringPointCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ringPointCount;
            _ringPoints[i] = f.Origin + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * f.Radius;
        }

        for (int i = 0; i < ringPointCount; i++)
        {
            Vector2 point = _ringPoints[i];
            bool blockedByWalls = WallPolygonProvider.IsSegmentBlockedByPolygons(
                f.Origin, point, f.Origin, WallPolygonProvider.SourceEpsilon,
                edges, edgeAabbs, colliderAabbs, colliderEdgeStarts, colliderCount,
                _sourceInsideColliders);
            bool blockedBySprites = IsSegmentBlockedBySpriteAabbs(
                f.Origin, point, _occluderData, _occluderCount);
            _radialVisibility[i] = !blockedByWalls && !blockedBySprites;
        }

        for (int i = 0; i < ringPointCount; i++) _chordHidden[i] = false;
        for (int i = 0; i < ringPointCount; i++)
        {
            int j = (i + 1) % ringPointCount;
            if (!_radialVisibility[i] && !_radialVisibility[j]) continue;
            Vector2 a = _ringPoints[i];
            Vector2 b = _ringPoints[j];
            if (WallPolygonProvider.IsSegmentBlockedByPolygons(
                    a, b, f.Origin, 0f,
                    edges, edgeAabbs, colliderAabbs, colliderEdgeStarts, colliderCount,
                    _sourceInsideColliders))
            {
                _chordHidden[i] = true;
                _chordHidden[j] = true;
            }
        }

        int rowOffset = cacheRow * ringPointCount;
        for (int i = 0; i < ringPointCount; i++)
        {
            _visibilityCache[rowOffset + i] = _radialVisibility[i] && !_chordHidden[i];
        }
    }

    /// <summary>
    /// Источник B (спрайтовые окклюдеры, _occluderData = центр+полуразмер на
    /// окклюдер): существующий slab-тест отрезка источник→точка. Окклюдер,
    /// содержащий источник волны, пропускается целиком. Точка скрыта, если
    /// вход в AABB по параметру t лежит строго между источником и точкой.
    /// </summary>
    public static bool IsSegmentBlockedBySpriteAabbs(Vector2 origin, Vector2 point,
        float[] occluderData, int occluderCount)
    {
        if (occluderData == null) return false;
        int count = Mathf.Clamp(occluderCount, 0, occluderData.Length / 4);

        float dx = point.x - origin.x;
        float dy = point.y - origin.y;
        if (dx == 0f && dy == 0f) return false;
        float invDx = Mathf.Abs(dx) > DirectionEpsilon ? 1f / dx : InverseFallback;
        float invDy = Mathf.Abs(dy) > DirectionEpsilon ? 1f / dy : InverseFallback;

        for (int w = 0; w < count; w++)
        {
            int i = w * 4;
            float minX = occluderData[i] - occluderData[i + 2];
            float minY = occluderData[i + 1] - occluderData[i + 3];
            float maxX = occluderData[i] + occluderData[i + 2];
            float maxY = occluderData[i + 1] + occluderData[i + 3];

            if (origin.x >= minX && origin.x <= maxX &&
                origin.y >= minY && origin.y <= maxY)
                continue;

            float t1x = (minX - origin.x) * invDx;
            float t2x = (maxX - origin.x) * invDx;
            float t1y = (minY - origin.y) * invDy;
            float t2y = (maxY - origin.y) * invDy;
            float tMin = Mathf.Max(Mathf.Min(t1x, t2x), Mathf.Min(t1y, t2y));
            float tMax = Mathf.Min(Mathf.Max(t1x, t2x), Mathf.Max(t1y, t2y));

            if (tMin < tMax && tMin > WallPolygonProvider.SourceEpsilon && tMin < 1f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Контракт разбиения на дуги: обход начинается с самой первой по
    /// возрастанию индекса видимой точки, у которой предыдущая по кругу
    /// невидима (все видимы — начало 0; видимых нет — 0 дуг). Дуга —
    /// (старт, длина) с индексами по модулю числа точек, заворот через
    /// конец массива отдельной записью не выделяется.
    /// </summary>
    public static int BuildVisibleRuns(bool[] visible, int count, int[] starts, int[] lengths)
    {
        return BuildVisibleRunsCore(visible, 0, count, starts, lengths, count);
    }

    private static int BuildVisibleRunsCore(bool[] visible, int rowIndex, int count,
        int[] starts, int[] lengths, int expectedCount)
    {
        if (visible == null || starts == null || lengths == null) return 0;
        if (count <= 0 || expectedCount <= 0) return 0;
        int offset = rowIndex * expectedCount;
        if (offset < 0 || offset + count > visible.Length) return 0;

        int cap = Mathf.Min(starts.Length, lengths.Length);
        if (cap == 0) return 0;

        bool anyVisible = false;
        for (int i = 0; i < count; i++)
        {
            if (visible[offset + i]) { anyVisible = true; break; }
        }
        if (!anyVisible) return 0;

        int startIdx = -1;
        for (int i = 0; i < count; i++)
        {
            int prev = (i - 1 + count) % count;
            if (visible[offset + i] && !visible[offset + prev])
            {
                startIdx = i;
                break;
            }
        }
        if (startIdx < 0) startIdx = 0;

        int runs = 0;
        int visited = 0;
        while (visited < count && runs < cap)
        {
            while (visited < count && !visible[offset + (startIdx + visited) % count])
                visited++;
            if (visited >= count) break;

            int runStart = (startIdx + visited) % count;
            int runLength = 0;
            while (visited < count && visible[offset + (startIdx + visited) % count])
            {
                runLength++;
                visited++;
            }
            starts[runs] = runStart;
            lengths[runs] = runLength;
            runs++;
        }
        return runs;
    }

    public static int SelectSticky(global::Candidate[] candidates, int candidateCount,
        int[] pinnedIds, int pinnedCount,
        int cap,
        global::Candidate[] outSelected,
        int[] outPinnedIds, out int outPinnedCount)
    {
        return SelectStickyCoreGlobal(candidates, candidateCount, pinnedIds, pinnedCount, cap, outSelected, outPinnedIds, out outPinnedCount);
    }

    private static int SelectStickyCoreGlobal(global::Candidate[] candidates, int candidateCount,
        int[] pinnedIds, int pinnedCount,
        int cap,
        global::Candidate[] outSelected,
        int[] outPinnedIds, out int outPinnedCount)
    {
        outPinnedCount = 0;
        if (candidates == null || outSelected == null || outPinnedIds == null) return 0;
        if (candidateCount < 0) candidateCount = 0;
        if (candidateCount > candidates.Length) candidateCount = candidates.Length;
        if (pinnedCount < 0) pinnedCount = 0;
        if (pinnedCount > pinnedIds.Length) pinnedCount = pinnedIds.Length;
        if (cap <= 0) { outPinnedCount = 0; return 0; }
        if (cap > outSelected.Length) cap = outSelected.Length;
        if (cap > outPinnedIds.Length) cap = outPinnedIds.Length;

        // 1. Remove expired pinned (keep only those present in candidates with Energy > 0)
        int newPinnedCount = 0;
        for (int p = 0; p < pinnedCount; p++)
        {
            int pid = pinnedIds[p];
            bool alive = false;
            float energy = 0f;
            for (int i = 0; i < candidateCount; i++)
            {
                if (candidates[i].Id == pid)
                {
                    alive = candidates[i].Energy > 0f;
                    energy = candidates[i].Energy;
                    break;
                }
            }
            if (alive)
            {
                if (newPinnedCount < outPinnedIds.Length)
                {
                    outPinnedIds[newPinnedCount++] = pid;
                }
            }
        }

        // Helper to get energy by id
        System.Func<int, float> energyOf = (id) =>
        {
            for (int i = 0; i < candidateCount; i++)
                if (candidates[i].Id == id) return candidates[i].Energy;
            return float.MinValue;
        };

        // 2. Collect unpinned candidates
        if (s_unpinnedBuffer == null || s_unpinnedBuffer.Length < candidateCount)
            s_unpinnedBuffer = new int[Mathf.Max(candidateCount, 16)];
        int[] unpinned = s_unpinnedBuffer;
        int unpinnedCount = 0;
        for (int i = 0; i < candidateCount; i++)
        {
            int cid = candidates[i].Id;
            bool isPinned = false;
            for (int pp = 0; pp < newPinnedCount; pp++)
                if (outPinnedIds[pp] == cid) { isPinned = true; break; }
            if (!isPinned) unpinned[unpinnedCount++] = i;
        }

        // Sort unpinned indices by candidate Id descending (insertion sort)
        for (int i = 1; i < unpinnedCount; i++)
        {
            int key = unpinned[i];
            int j = i - 1;
            while (j >= 0 && candidates[unpinned[j]].Id < candidates[key].Id)
            {
                unpinned[j + 1] = unpinned[j];
                j--;
            }
            unpinned[j + 1] = key;
        }

        // 3. Process candidates
        for (int u = 0; u < unpinnedCount; u++)
        {
            int ci = unpinned[u];
            global::Candidate cand = candidates[ci];

            if (newPinnedCount < cap)
            {
                if (newPinnedCount < outPinnedIds.Length)
                {
                    outPinnedIds[newPinnedCount++] = cand.Id;
                }
            }
            else
            {
                // find pinned with min energy
                int minPos = -1;
                float minEnergy = float.MaxValue;
                for (int pp = 0; pp < newPinnedCount; pp++)
                {
                    float e = energyOf(outPinnedIds[pp]);
                    if (e < minEnergy)
                    {
                        minEnergy = e;
                        minPos = pp;
                    }
                }
                if (minPos >= 0 && cand.Energy > minEnergy)
                {
                    // remove minPos
                    for (int pp = minPos; pp < newPinnedCount - 1; pp++)
                        outPinnedIds[pp] = outPinnedIds[pp + 1];
                    newPinnedCount--;
                    if (newPinnedCount < outPinnedIds.Length)
                        outPinnedIds[newPinnedCount++] = cand.Id;
                }
            }
        }

        // 4. Trim to cap
        if (newPinnedCount > cap) newPinnedCount = cap;

        outPinnedCount = newPinnedCount;

        // 5. Build outSelected in pinned order
        int selectedCount = 0;
        for (int pp = 0; pp < newPinnedCount && selectedCount < outSelected.Length; pp++)
        {
            int pid = outPinnedIds[pp];
            for (int i = 0; i < candidateCount; i++)
            {
                if (candidates[i].Id == pid)
                {
                    outSelected[selectedCount++] = candidates[i];
                    break;
                }
            }
        }

        return selectedCount;
    }

    public static int SelectSticky(Candidate[] candidates, int candidateCount,
        int[] pinnedIds, int pinnedCount,
        int cap,
        Candidate[] outSelected,
        int[] outPinnedIds, out int outPinnedCount)
    {
        outPinnedCount = 0;
        if (candidates == null || outSelected == null || outPinnedIds == null) return 0;
        if (candidateCount < 0) candidateCount = 0;
        if (candidateCount > candidates.Length) candidateCount = candidates.Length;
        if (pinnedCount < 0) pinnedCount = 0;
        if (pinnedCount > pinnedIds.Length) pinnedCount = pinnedIds.Length;
        if (cap <= 0) { outPinnedCount = 0; return 0; }
        if (cap > outSelected.Length) cap = outSelected.Length;
        if (cap > outPinnedIds.Length) cap = outPinnedIds.Length;

        int newPinnedCount = 0;
        for (int p = 0; p < pinnedCount; p++)
        {
            int pid = pinnedIds[p];
            bool alive = false;
            for (int i = 0; i < candidateCount; i++)
            {
                if (candidates[i].Id == pid)
                {
                    alive = candidates[i].Energy > 0f;
                    break;
                }
            }
            if (alive)
            {
                if (newPinnedCount < outPinnedIds.Length)
                {
                    outPinnedIds[newPinnedCount++] = pid;
                }
            }
        }

        System.Func<int, float> energyOf = (id) =>
        {
            for (int i = 0; i < candidateCount; i++)
                if (candidates[i].Id == id) return candidates[i].Energy;
            return float.MinValue;
        };

        if (s_unpinnedBuffer == null || s_unpinnedBuffer.Length < candidateCount)
            s_unpinnedBuffer = new int[Mathf.Max(candidateCount, 16)];
        int[] unpinned = s_unpinnedBuffer;
        int unpinnedCount = 0;
        for (int i = 0; i < candidateCount; i++)
        {
            int cid = candidates[i].Id;
            bool isPinned = false;
            for (int pp = 0; pp < newPinnedCount; pp++)
                if (outPinnedIds[pp] == cid) { isPinned = true; break; }
            if (!isPinned) unpinned[unpinnedCount++] = i;
        }

        for (int i = 1; i < unpinnedCount; i++)
        {
            int key = unpinned[i];
            int j = i - 1;
            while (j >= 0 && candidates[unpinned[j]].Id < candidates[key].Id)
            {
                unpinned[j + 1] = unpinned[j];
                j--;
            }
            unpinned[j + 1] = key;
        }

        for (int u = 0; u < unpinnedCount; u++)
        {
            int ci = unpinned[u];
            Candidate cand = candidates[ci];

            if (newPinnedCount < cap)
            {
                if (newPinnedCount < outPinnedIds.Length)
                {
                    outPinnedIds[newPinnedCount++] = cand.Id;
                }
            }
            else
            {
                int minPos = -1;
                float minEnergy = float.MaxValue;
                for (int pp = 0; pp < newPinnedCount; pp++)
                {
                    float e = energyOf(outPinnedIds[pp]);
                    if (e < minEnergy)
                    {
                        minEnergy = e;
                        minPos = pp;
                    }
                }
                if (minPos >= 0 && cand.Energy > minEnergy)
                {
                    for (int pp = minPos; pp < newPinnedCount - 1; pp++)
                        outPinnedIds[pp] = outPinnedIds[pp + 1];
                    newPinnedCount--;
                    if (newPinnedCount < outPinnedIds.Length)
                        outPinnedIds[newPinnedCount++] = cand.Id;
                }
            }
        }

        if (newPinnedCount > cap) newPinnedCount = cap;

        outPinnedCount = newPinnedCount;

        int selectedCount = 0;
        for (int pp = 0; pp < newPinnedCount && selectedCount < outSelected.Length; pp++)
        {
            int pid = outPinnedIds[pp];
            for (int i = 0; i < candidateCount; i++)
            {
                if (candidates[i].Id == pid)
                {
                    outSelected[selectedCount++] = candidates[i];
                    break;
                }
            }
        }

        return selectedCount;
    }

    public static int SelectForShader(IReadOnlyList<WaveFront> src, WaveFront[] dst)
    {
        if (src == null || dst == null || dst.Length == 0) return 0;
        int k = dst.Length;
        int playerCap = Mathf.Min(8, k);
        int enemyCap = Mathf.Min(8, k - playerCap);
        if (enemyCap < 0) enemyCap = 0;

        // Gather newest player waves and newest enemy waves separately.
        var playerWaves = new List<WaveFront>();
        var enemyWaves = new List<WaveFront>();
        for (int i = 0; i < src.Count; i++)
        {
            var w = src[i];
            if (w == null) continue;
            if (w.IsPlayerWave) playerWaves.Add(w);
            else enemyWaves.Add(w);
        }

        // Select up to cap newest by Id for each group.
        var selPlayer = SelectNewest(playerWaves, playerCap);
        var selEnemy = SelectNewest(enemyWaves, enemyCap);

        int idx = 0;
        for (int i = 0; i < selPlayer.Count && idx < k; i++) dst[idx++] = selPlayer[i];
        for (int i = 0; i < selEnemy.Count && idx < k; i++) dst[idx++] = selEnemy[i];

        // Sort combined by Id ascending for stable output.
        for (int i = 1; i < idx; i++)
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

        return idx;
    }

    private static List<WaveFront> SelectNewest(List<WaveFront> src, int cap)
    {
        var result = new List<WaveFront>();
        if (cap <= 0 || src.Count == 0) return result;

        // Simple selection of newest by Id.
        for (int i = 0; i < src.Count; i++)
        {
            result.Add(src[i]);
            // keep size <= cap by removing oldest
            if (result.Count > cap)
            {
                int minIdx = 0;
                for (int m = 1; m < result.Count; m++)
                {
                    if (result[m].Id < result[minIdx].Id) minIdx = m;
                }
                result.RemoveAt(minIdx);
            }
        }
        return result;
    }

    public void TriggerEcho(Vector2 origin, float maxRadius, GameObject owner, float power, Color color, float highlightDuration)
    {
        if (_echoSettings == null || !enabled) return;
        WaveFront f = new WaveFront
        {
            Origin = origin,
            Radius = 0f,
            Speed = _echoSettings.EchoSpeed,
            Energy = Mathf.Clamp01(power),
            Age = 0f,
            MaxRadius = maxRadius,
            Id = Interlocked.Increment(ref _nextWaveId),
            Owner = owner,
            Power = Mathf.Clamp01(power),
            Color = color,
            IsPlayerWave = (owner != null && _Player != null && owner == _Player.gameObject),
            HighlightDuration = highlightDuration > 0f
                ? highlightDuration
                : (_echoSettings.EchoSpeed > 0f ? maxRadius / _echoSettings.EchoSpeed : 0f),
            AfterglowDuration = _echoSettings.AfterglowDuration,
            AfterglowFloor = _echoSettings.AfterglowFloor
        };
        _fronts.Add(f);

        // Highlight checks
        if (_echoSettings.EchoSpeed <= 0f)
        {
            if (!_loggedNullEchoSpeed)
            {
                Debug.LogError("EchoSpeed <= 0", this);
                _loggedNullEchoSpeed = true;
            }
            return;
        }

        if (_echoSettings.EchoSpeed > 0f && maxRadius > 0f)
        {
            float minDuration = maxRadius / _echoSettings.EchoSpeed;
            if (highlightDuration < minDuration) highlightDuration = minDuration;
        }

        if (!ShouldCreateHighlight(highlightDuration, _echoSettings.EchoSpeed))
        {
            return;
        }

        if (!IsHighlightDurationValid(highlightDuration, maxRadius, _echoSettings.EchoSpeed))
        {
            int key = owner != null ? owner.GetInstanceID() : 0;
            if (!_loggedInvalidHighlightOwners.Contains(key))
            {
                _loggedInvalidHighlightOwners.Add(key);
                string ownerName = owner != null ? owner.name : "null";
                Debug.LogWarning($"HighlightDuration {highlightDuration} < MaxRadius/EchoSpeed ({maxRadius / _echoSettings.EchoSpeed}) for owner {ownerName}", this);
            }
        }

        EchoHighlight h = new EchoHighlight
        {
            Id = Interlocked.Increment(ref _nextHighlightId),
            Origin = origin,
            MaxRadius = maxRadius,
            HighlightDuration = highlightDuration,
            Power = Mathf.Clamp01(power),
            Age = 0f,
            Color = color,
            IsPlayerWave = (owner != null && _Player != null && owner == _Player.gameObject),
            Owner = owner
        };
        _highlights.Add(h);
    }

    public static bool IsPlayerWave(WaveFront wave)
    {
        return wave != null && wave.IsPlayerWave;
    }

    public static bool ShouldCreateHighlight(float highlightDuration, float echoSpeed)
    {
        if (highlightDuration <= 0f) return false;
        if (echoSpeed <= 0f) return false;
        return true;
    }

    public static void RemoveExpiredHighlights(List<EchoHighlight> src, float dt)
    {
        if (src == null) return;
        for (int i = src.Count - 1; i >= 0; i--)
        {
            var h = src[i];
            if (h == null)
            {
                src.RemoveAt(i);
                continue;
            }
            h.Age += dt;
            if (h.Age >= h.HighlightDuration)
            {
                src.RemoveAt(i);
            }
        }
    }

    public static bool IsHighlightDurationValid(float highlightDuration, float maxRadius, float echoSpeed)
    {
        if (echoSpeed <= 0f) return false;
        return highlightDuration >= maxRadius / echoSpeed;
    }

    public static int SelectHighlightsForShader(IReadOnlyList<EchoHighlight> src, EchoHighlight[] dst)
    {
        if (src == null || dst == null || dst.Length == 0) return 0;
        int k = dst.Length;
        int playerCap = Mathf.Min(8, k);
        int enemyCap = Mathf.Min(8, k - playerCap);
        if (enemyCap < 0) enemyCap = 0;

        var playerHighlights = new List<EchoHighlight>();
        var enemyHighlights = new List<EchoHighlight>();
        for (int i = 0; i < src.Count; i++)
        {
            var h = src[i];
            if (h == null) continue;
            if (h.IsPlayerWave) playerHighlights.Add(h);
            else enemyHighlights.Add(h);
        }

        var selPlayer = SelectNewestHighlight(playerHighlights, playerCap);
        var selEnemy = SelectNewestHighlight(enemyHighlights, enemyCap);

        int idx = 0;
        for (int i = 0; i < selPlayer.Count && idx < k; i++) dst[idx++] = selPlayer[i];
        for (int i = 0; i < selEnemy.Count && idx < k; i++) dst[idx++] = selEnemy[i];

        for (int i = 1; i < idx; i++)
        {
            EchoHighlight key = dst[i];
            int j = i - 1;
            while (j >= 0 && dst[j].Id > key.Id)
            {
                dst[j + 1] = dst[j];
                j--;
            }
            dst[j + 1] = key;
        }

        return idx;
    }

    private static List<EchoHighlight> SelectNewestHighlight(List<EchoHighlight> src, int cap)
    {
        var result = new List<EchoHighlight>();
        if (cap <= 0 || src.Count == 0) return result;

        for (int i = 0; i < src.Count; i++)
        {
            result.Add(src[i]);
            if (result.Count > cap)
            {
                int minIdx = 0;
                for (int m = 1; m < result.Count; m++)
                {
                    if (result[m].Id < result[minIdx].Id) minIdx = m;
                }
                result.RemoveAt(minIdx);
            }
        }
        return result;
    }

    public void ClearAllWaves()
    {
        foreach (var enemy in EnemyBase.AllEnemies)
            if (enemy != null) enemy.ClearReveal();
        _fronts.Clear();
        _nextWaveId = 0;
        _highlights.Clear();
        _nextHighlightId = 0;
        _selectedWaveCount = 0;
        _selectedHighlightCount = 0;
        _pinnedPlayerWaveCount = 0;
        _pinnedEnemyWaveCount = 0;
        _pinnedPlayerHighlightCount = 0;
        _pinnedEnemyHighlightCount = 0;
        _pinnedWaveCount = 0;
        _pinnedHighlightCount = 0;
        for (int i = 0; i < _segments.Count; i++)
        {
            if (_segments[i] != null)
            {
                _segments[i].positionCount = 0;
                _segments[i].gameObject.SetActive(false);
            }
        }
        Shader.SetGlobalInt("_WaveCount", 0);
        Shader.SetGlobalInt("_HighlightCount", 0);
    }
}
