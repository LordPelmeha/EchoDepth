using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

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
    [SerializeField] private float _FadeDuration = 2f;
    [SerializeField] private float _MaxRadius = 10f;
    [SerializeField] private float _WaveThickness = 1.5f;
    [SerializeField] private float _SpeedDecay = 0.3f;
    [SerializeField] private float _ReflectionSpeedMult = 0.85f;
    [SerializeField] private float _MinEnergy = 0.1f;
    [SerializeField] private int _MaxFronts = 16;
    [SerializeField] private int _MaxGeneration = 2;

    [Header("References")]
    [SerializeField] private Transform _Player;
    [SerializeField] private LineRenderer _EchoRingTemplate;
    [SerializeField] private LayerMask _WallLayerMask;

    private readonly List<WaveFront> _fronts = new List<WaveFront>();

    private readonly float[] _wallData = new float[256];
    private int _wallDataCount;

    private readonly List<LineRenderer> _segments = new List<LineRenderer>();
    private const int MaxSegments = 96;

    private struct SegEntry
    {
        public List<Vector3> Points;
        public WaveFront Front;
    }

    private void Awake()
    {
        Instance = this;
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);

        Material mat = null;
        if (_EchoRingTemplate != null)
        {
            mat = _EchoRingTemplate.sharedMaterial;
            _EchoRingTemplate.gameObject.SetActive(false);
        }
        if (mat == null)
        {
            var sh = Shader.Find("Sprites/Default");
            mat = new Material(sh);
            mat.color = Color.white;
        }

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
                lr.loop = false;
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
            Shader.SetGlobalFloat("_EchoLifetime", _FadeDuration * _EchoSpeed);
            Shader.SetGlobalFloat("_WallCount", 0f);
            return;
        }

        float dt = Time.deltaTime;

        for (int i = _fronts.Count - 1; i >= 0; i--)
        {
            WaveFront f = _fronts[i];
            f.Age += dt;
            f.Radius += f.Speed * dt;
            f.Energy = f.InitialEnergy * (1f - f.Radius / f.MaxRadius);
            if (f.Energy < 0f) f.Energy = 0f;
            f.Speed = f.InitialSpeed * (1f - _SpeedDecay * (f.Radius / f.MaxRadius));
            if (f.Speed < 0.1f) f.Speed = 0.1f;

            if (f.Energy < _MinEnergy || f.Radius >= f.MaxRadius)
            {
                _fronts.RemoveAt(i);
            }
        }

        _wallDataCount = 0;
        foreach (var col in GameObject.FindObjectsOfType<Collider2D>())
        {
            if (col.gameObject.layer != LayerMask.NameToLayer("Walls")) continue;
            if (_wallDataCount + 4 > _wallData.Length) break;
            Bounds b = col.bounds;
            _wallData[_wallDataCount++] = b.center.x;
            _wallData[_wallDataCount++] = b.center.y;
            _wallData[_wallDataCount++] = b.extents.x;
            _wallData[_wallDataCount++] = b.extents.y;
        }
        _wallDataCount /= 4;

        var allSegments = new List<SegEntry>();
        int frontSnapshot = _fronts.Count;
        for (int fi = 0; fi < frontSnapshot; fi++)
        {
            if (fi >= _fronts.Count) break;
            WaveFront front = _fronts[fi];
            int rayCount = front.Generation == 0 ? 360 : 90;

            var segLists = new List<List<Vector3>>();
            var cur = new List<Vector3>();

            Collider2D prevCollider = null;
            float prevDist = 0f;
            Vector3 prevPos = Vector3.zero;
            bool hasPrev = false;

            for (int i = 0; i <= rayCount; i++)
            {
                float angle = i * Mathf.PI * 2f / rayCount;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                RaycastHit2D hit = Physics2D.Raycast(front.Origin, dir, front.Radius, _WallLayerMask);
                Collider2D curCollider = hit.collider;
                bool curHit = curCollider != null;

                Vector3 pos;
                float curDist;
                if (curHit)
                {
                    pos = hit.point;
                    curDist = hit.distance;
                }
                else
                {
                    pos = front.Origin + (Vector2)(dir * front.Radius);
                    curDist = front.Radius;
                }

                if (curHit)
                {
                    bool isNew = (curCollider != front.SourceCollider) && !front.ReflectedColliders.Contains(curCollider);
                    if (isNew)
                    {
                        bool canSpawnThisFrame = front.Generation == 0 || (Time.frameCount % 2 == 0);
                        EchoReflector reflector = curCollider.GetComponent<EchoReflector>();
                        float reflectivity = reflector != null ? reflector.Reflectivity : 0.8f;
                        bool canReflect = reflector != null ? reflector.CanReflect : true;
                        float spawnedEnergy = front.Energy * reflectivity;
                        bool permanentSkip = !canReflect || reflectivity <= 0f || front.Generation >= _MaxGeneration || spawnedEnergy < _MinEnergy;
                        bool blockedByLimits = front.Generation >= _MaxGeneration || _fronts.Count >= _MaxFronts || spawnedEnergy < _MinEnergy || !canReflect || reflectivity <= 0f;

                        if (canSpawnThisFrame && !blockedByLimits)
                        {
                            front.ReflectedColliders.Add(curCollider);
                            WaveFront child = new WaveFront
                            {
                                Origin = hit.point + hit.normal * 0.15f,
                                Radius = 0f,
                                Speed = front.Speed * _ReflectionSpeedMult,
                                InitialSpeed = front.Speed * _ReflectionSpeedMult,
                                Energy = spawnedEnergy,
                                InitialEnergy = spawnedEnergy,
                                Generation = front.Generation + 1,
                                Age = 0f,
                                SourceCollider = curCollider,
                                MaxRadius = _MaxRadius * 0.8f
                            };
                            _fronts.Add(child);
                        }
                        else if (permanentSkip)
                        {
                            front.ReflectedColliders.Add(curCollider);
                        }
                    }
                }

                if (hasPrev)
                {
                    bool colliderChanged = (curCollider != prevCollider);
                    bool hitStatusChanged = (curHit != (prevCollider != null));
                    float radialDelta = Mathf.Abs(curDist - prevDist);
                    float straightDist = Vector3.Distance(prevPos, pos);
                    float dynThreshold = Mathf.Max(1.5f, front.Radius * 0.15f);
                    bool shouldBreak = colliderChanged || hitStatusChanged || radialDelta > 1.0f || straightDist > dynThreshold;
                    if (shouldBreak && cur.Count > 0)
                    {
                        segLists.Add(cur);
                        cur = new List<Vector3>();
                    }
                }

                cur.Add(pos);
                prevCollider = curCollider;
                prevDist = curDist;
                prevPos = pos;
                hasPrev = true;
            }

            if (cur.Count > 0) segLists.Add(cur);

            foreach (var seg in segLists)
            {
                if (seg.Count < 2) continue;
                allSegments.Add(new SegEntry { Points = seg, Front = front });
            }
        }

        allSegments.Sort((a, b) => b.Front.Energy.CompareTo(a.Front.Energy));

        for (int s = 0; s < _segments.Count; s++)
        {
            _segments[s].positionCount = 0;
            _segments[s].gameObject.SetActive(false);
        }

        int idx = 0;
        foreach (var entry in allSegments)
        {
            if (idx >= _segments.Count) break;
            LineRenderer lr = _segments[idx];
            List<Vector3> pts = entry.Points;
            if (pts.Count < 2) { idx++; continue; }
            lr.positionCount = pts.Count;
            lr.SetPositions(pts.ToArray());

            Color col;
            switch (entry.Front.Generation)
            {
                case 0: col = Color.white; break;
                case 1: col = new Color(0.7f, 0.85f, 1f, 1f); break;
                default: col = new Color(0.5f, 0.7f, 1f, 1f); break;
            }
            float e = Mathf.Clamp01(entry.Front.Energy);
            col.a = e;
            lr.startColor = col;
            lr.endColor = col;
            float w = 0.2f * Mathf.Clamp(e, 0.2f, 1f);
            lr.startWidth = w;
            lr.endWidth = w;
            lr.gameObject.SetActive(true);
            idx++;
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
        Shader.SetGlobalFloat("_EchoLifetime", _FadeDuration * _EchoSpeed);
        Shader.SetGlobalFloat("_WaveThickness", _WaveThickness);
        Shader.SetGlobalFloat("_WallCount", _wallDataCount);
        Shader.SetGlobalFloatArray("_WallData", _wallData);
    }

    public void TriggerEcho()
    {
        if (_Player != null && _fronts.Count < _MaxFronts)
        {
            WaveFront f = new WaveFront
            {
                Origin = _Player.position,
                Radius = 0f,
                Speed = _EchoSpeed,
                InitialSpeed = _EchoSpeed,
                Energy = 1f,
                InitialEnergy = 1f,
                Generation = 0,
                Age = 0f,
                SourceCollider = null,
                MaxRadius = _MaxRadius
            };
            _fronts.Add(f);
        }
    }

    private void OnEcho(InputValue value)
    {
        TriggerEcho();
    }

    private void OnEcho()
    {
        TriggerEcho();
    }

    private void OnEcho(float value)
    {
        TriggerEcho();
    }
}
