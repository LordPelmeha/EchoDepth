using FMODUnity;
using UnityEngine;
using UnityEngine.InputSystem;

public class Taser : MonoBehaviour
{
    [SerializeField] private TaserSettings _taserSettings;
    [SerializeField] private PhysicsLayers _physicsLayers;
    [SerializeField] private Color _beamColor = Color.cyan;

    [SerializeField] private StudioEventEmitter TazerEmitter;

    private int _charges;
    private float _cooldownRemaining;
    private LineRenderer _beam;
    private float _beamTimer;
    private bool _settingsLoggedMissing;
    private bool _shotProfileLoggedMissing;
    private bool _soundManagerLoggedMissing;
    private PlayerHealth _playerHealth;

    private void Awake()
    {
        _beam = GetComponentInChildren<LineRenderer>();
        _playerHealth = GetComponent<PlayerHealth>();

        if ((_taserSettings == null || _physicsLayers == null) && !_settingsLoggedMissing)
        {
            Debug.LogError("Taser: TaserSettings или PhysicsLayers не назначены", this);
            _settingsLoggedMissing = true;
        }
        else if (_taserSettings != null && _taserSettings.ShotProfile == null && !_shotProfileLoggedMissing)
        {
            Debug.LogError("Taser: ShotProfile не назначен", this);
            _shotProfileLoggedMissing = true;
        }

        _charges = _taserSettings != null ? _taserSettings.MaxCharges : 0;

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
            _beamTimer = _taserSettings != null ? _taserSettings.BeamDuration : 0f;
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
                _charges = _taserSettings != null ? _taserSettings.MaxCharges : 0;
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
        if (_playerHealth != null && _playerHealth.IsDead) return;
        if (_cooldownRemaining > 0f) return;
        if (_charges <= 0) return;

        TazerEmitter.Play();
        if (_taserSettings == null || _physicsLayers == null)
        {
            if (!_settingsLoggedMissing)
            {
                Debug.LogError("Taser: TaserSettings или PhysicsLayers не назначены", this);
                _settingsLoggedMissing = true;
            }
            return;
        }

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

        if (_taserSettings.ShotProfile == null)
        {
            if (!_shotProfileLoggedMissing)
            {
                Debug.LogError("Taser: ShotProfile не назначен", this);
                _shotProfileLoggedMissing = true;
            }
        }
        else
        {
            SoundManager sm = SoundManager.Instance;
            if (sm == null)
            {
                if (!_soundManagerLoggedMissing)
                {
                    Debug.LogError("SoundManager.Instance == null", this);
                    _soundManagerLoggedMissing = true;
                }
            }
            else
            {
                sm.EmitSound(_taserSettings.ShotProfile, transform.position, gameObject, SoundType.Taser, _taserSettings.CreateEchoWave, _taserSettings.ShotProfile.HighlightDuration);
            }
        }

        Vector3 endPoint = transform.position + (Vector3)(dir * _taserSettings.Range);

        RaycastHit2D[] hits = Physics2D.RaycastAll(transform.position, dir, _taserSettings.Range, _physicsLayers.ShotHitMask);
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
            _beamTimer = _taserSettings.BeamDuration;
        }

        _charges--;
        if (_charges <= 0)
        {
            _charges = 0;
            _cooldownRemaining = _taserSettings.RechargeTime;
        }
    }

    public void ResetState()
    {
        _charges = _taserSettings != null ? _taserSettings.MaxCharges : 0;
        _cooldownRemaining = 0f;
        _beamTimer = 0f;
        if (_beam != null)
        {
            _beam.enabled = false;
            _beam.positionCount = 0;
        }
    }
}
