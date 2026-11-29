using UnityEngine;
using UnityEngine.InputSystem;

public class Taser : MonoBehaviour
{
    [SerializeField] private float _range = 8f;
    [SerializeField] private int _maxCharges = 3;
    [SerializeField] private float _rechargeTime = 20f;
    [SerializeField] private LayerMask _hitMask;
    [SerializeField] private float _noiseRadius = 4f;
    [SerializeField] private bool _createEchoWave = true;
    [SerializeField] private AudioClip _shotClip;
    [SerializeField] private float _shotVolume = 0.5f;
    [SerializeField] private float _beamDuration = 0.15f;
    [SerializeField] private Color _beamColor = Color.cyan;

    private int _charges;
    private float _cooldownRemaining;
    private LineRenderer _beam;
    private float _beamTimer;

    private void Awake()
    {
        _beam = GetComponentInChildren<LineRenderer>();
        _charges = _maxCharges;
        if (_hitMask.value == 0)
        {
            _hitMask = LayerMask.GetMask("Walls", "Default");
        }
        if (_beam == null)
        {
            GameObject beamObj = new GameObject("TaserBeam");
            beamObj.transform.SetParent(transform, false);
            _beam = beamObj.AddComponent<LineRenderer>();
            _beam.positionCount = 0;
            _beam.useWorldSpace = true;
            var sh = Shader.Find("Sprites/Default");
            if (sh != null) _beam.material = new Material(sh);
        }
        if (_beam != null)
        {
            if (_beam.material == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh != null) _beam.material = new Material(sh);
            }
            _beam.enabled = false;
            _beam.startColor = _beamColor;
            _beam.endColor = _beamColor;
            _beam.startWidth = 0.05f;
            _beam.endWidth = 0.05f;
        }
    }

    private void Update()
    {
        if (_cooldownRemaining > 0f)
        {
            _cooldownRemaining -= Time.deltaTime;
            if (_cooldownRemaining <= 0f)
            {
                _cooldownRemaining = 0f;
                _charges = _maxCharges;
            }
        }

        if (_beamTimer > 0f)
        {
            _beamTimer -= Time.deltaTime;
            if (_beamTimer <= 0f && _beam != null)
            {
                _beam.enabled = false;
            }
        }
    }

    private void OnAttack(InputValue value)
    {
        if (!value.isPressed) return;
        if (_cooldownRemaining > 0f) return;
        if (_charges <= 0) return;

        Vector3 mouseScreen = transform.position;
        if (Mouse.current != null)
        {
            mouseScreen = Mouse.current.position.ReadValue();
        }

        Camera cam = Camera.main;
        Vector3 mouseWorld = cam != null ? cam.ScreenToWorldPoint(mouseScreen) : transform.position;
        mouseWorld.z = transform.position.z;

        Vector2 dir = (Vector2)(mouseWorld - transform.position);
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = Vector2.right;
        }
        dir.Normalize();

        SoundManager sm = SoundManager.Instance;
        if (sm != null)
        {
            sm.EmitSound(transform.position, _noiseRadius, 1f, SoundType.Taser, gameObject, _shotClip, _shotVolume, _createEchoWave);
        }
        else
        {
            if (_shotClip != null)
            {
                AudioSource.PlayClipAtPoint(_shotClip, transform.position, _shotVolume);
            }
            if (_createEchoWave)
            {
                EchoSystem echo = EchoSystem.Instance;
                if (echo != null)
                {
                    echo.TriggerEcho(_noiseRadius);
                }
            }
        }

        Vector3 endPoint = transform.position + (Vector3)(dir * _range);

        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, dir, _range, _hitMask);
        RaycastHit2D chosen = default;
        bool found = false;
        float bestDist = float.MaxValue;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].collider == null) continue;
            if (hits[i].collider.transform == transform) continue;
            if (hits[i].collider.gameObject == gameObject) continue;
            if (hits[i].distance < bestDist)
            {
                bestDist = hits[i].distance;
                chosen = hits[i];
                found = true;
            }
        }

        if (found)
        {
            endPoint = chosen.point;
            IStunnable stunnable = chosen.collider.GetComponent<IStunnable>();
            if (stunnable == null)
            {
                stunnable = chosen.collider.GetComponentInParent<IStunnable>();
            }
            if (stunnable != null)
            {
                stunnable.Stun(transform.position);
            }
        }

        if (_beam != null)
        {
            _beam.enabled = true;
            _beam.positionCount = 2;
            _beam.SetPosition(0, transform.position);
            _beam.SetPosition(1, endPoint);
            _beamTimer = _beamDuration;
        }

        _charges--;
        if (_charges <= 0)
        {
            _charges = 0;
            _cooldownRemaining = _rechargeTime;
        }
    }
}
