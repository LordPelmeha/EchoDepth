using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

[ExecuteAlways]
public class EchoSystem : MonoBehaviour
{
    public static EchoSystem Instance { get; private set; }

    [Header("Echo Settings")]
    [SerializeField] private float _EchoSpeed = 7f;
    [SerializeField] private float _FadeDuration = 2f;
    [SerializeField] private float _MaxRadius = 10f;

    [Header("References")]
    [SerializeField] private Transform _Player;
    [SerializeField] private LineRenderer _EchoRingTemplate;
    [SerializeField] private LayerMask _WallLayerMask;

    private Vector2 _EchoCenter;
    private float _EchoRadius = -1000f;
    private int _EchoActive;

    private readonly float[] _wallData = new float[256];
    private int _wallDataCount;

    private readonly List<LineRenderer> _segments = new List<LineRenderer>();
    private const int MaxSegments = 32;

    private void Awake()
    {
        Instance = this;
        _EchoRadius = -1000f;
        _EchoActive = 0;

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

        for (int i = 0; i < MaxSegments; i++)
        {
            GameObject go = new GameObject("EchoSegment_" + i);
            go.transform.SetParent(transform, false);
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = mat;
            lr.startColor = Color.white;
            lr.endColor = Color.white;
            lr.startWidth = 0.08f;
            lr.endWidth = 0.08f;
            lr.loop = false;
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.sortingLayerName = "Default";
            lr.sortingOrder = 100;
            lr.positionCount = 0;
            go.SetActive(false);
            _segments.Add(lr);
        }

        Shader.SetGlobalFloat("_EchoRadius", _EchoRadius);
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
    }

    private void Update()
    {
        if (_EchoActive == 1)
        {
            _EchoRadius += _EchoSpeed * Time.deltaTime;

            if (_EchoRadius >= _MaxRadius + _EchoSpeed * _FadeDuration)
            {
                _EchoActive = 0;
                _EchoRadius = -1000f;
            }
        }

        if (_EchoActive == 1 && _segments.Count > 0)
        {
            // Collect continuous segments. Break when the ray jumps to a different
            // collider, transitions between hit/miss, or the gap is too large
            // (prevents "bridge" lines across narrow gaps).
            var segLists = new List<List<Vector3>>();
            var cur = new List<Vector3>();

            int segCount = 360;
            Collider2D prevCollider = null;
            float prevDist = 0f;
            Vector3 prevPos = Vector3.zero;
            bool hasPrev = false;

            // i <= segCount so the last ray (360 deg) duplicates the first,
            // closing the ring naturally without extra closing-segment logic.
            for (int i = 0; i <= segCount; i++)
            {
                float angle = i * Mathf.PI * 2f / segCount;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                RaycastHit2D hit = Physics2D.Raycast(_EchoCenter, dir, _EchoRadius, _WallLayerMask);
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
                    pos = _EchoCenter + (Vector2)(dir * _EchoRadius);
                    curDist = _EchoRadius;
                }

                if (hasPrev)
                {
                    bool colliderChanged = (curCollider != prevCollider);
                    bool hitStatusChanged = (curHit != (prevCollider != null));
                    float radialDelta = Mathf.Abs(curDist - prevDist);
                    float straightDist = Vector3.Distance(prevPos, pos);

                    // Dynamic threshold that scales with radius: on far walls the
                    // arc between adjacent points is larger, so a fixed threshold
                    // would wrongly break the line along long walls.
                    float dynThreshold = Mathf.Max(1.5f, _EchoRadius * 0.15f);

                    bool shouldBreak = colliderChanged || hitStatusChanged ||
                                       radialDelta > 1.0f ||
                                       straightDist > dynThreshold;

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

            if (cur.Count > 0)
            {
                segLists.Add(cur);
            }

            // Assign segments to pool renderers.
            int idx = 0;
            for (int s = 0; s < segLists.Count && idx < _segments.Count; s++)
            {
                var lr = _segments[idx];
                var pts = segLists[s];
                if (pts.Count < 2)
                {
                    lr.positionCount = 0;
                    lr.gameObject.SetActive(false);
                    continue;
                }
                lr.positionCount = pts.Count;
                lr.SetPositions(pts.ToArray());
                lr.gameObject.SetActive(true);
                idx++;
            }
            for (int s = idx; s < _segments.Count; s++)
            {
                _segments[s].positionCount = 0;
                _segments[s].gameObject.SetActive(false);
            }
        }
        else
        {
            for (int s = 0; s < _segments.Count; s++)
            {
                _segments[s].positionCount = 0;
                _segments[s].gameObject.SetActive(false);
            }
        }

        // Collect wall AABBs for shader-based occlusion (Variant B).
        // Each wall contributes 4 floats: cx, cy, hx, hy (world-space center + half-extents).
        _wallDataCount = 0;
        var walls = GameObject.FindGameObjectsWithTag("Untagged");
        // Find walls by layer instead.
        foreach (var go in GameObject.FindObjectsOfType<Collider2D>())
        {
            if (go.gameObject.layer != LayerMask.NameToLayer("Walls")) continue;
            if (_wallDataCount + 4 > _wallData.Length) break;
            Bounds b = go.bounds;
            _wallData[_wallDataCount++] = b.center.x;
            _wallData[_wallDataCount++] = b.center.y;
            _wallData[_wallDataCount++] = b.extents.x;
            _wallData[_wallDataCount++] = b.extents.y;
        }
        _wallDataCount /= 4;

        Shader.SetGlobalVector("_EchoCenter", _EchoCenter);
        Shader.SetGlobalFloat("_EchoRadius", _EchoRadius);
        Shader.SetGlobalFloat("_EditMode", Application.isPlaying ? 0f : 1f);
        Shader.SetGlobalFloat("_EchoSpeed", _EchoSpeed);
        Shader.SetGlobalFloat("_FadeDuration", _FadeDuration);
        Shader.SetGlobalFloat("_WaveThickness", 0.5f);
        Shader.SetGlobalFloat("_WallCount", _wallDataCount);
        Shader.SetGlobalFloatArray("_WallData", _wallData);
    }

    public void TriggerEcho()
    {
        if (_EchoActive == 0 && _Player != null)
        {
            _EchoCenter = _Player.position;
            _EchoRadius = 0f;
            _EchoActive = 1;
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