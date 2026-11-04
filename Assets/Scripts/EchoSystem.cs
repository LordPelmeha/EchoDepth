using UnityEngine;
using UnityEngine.InputSystem;

public class EchoSystem : MonoBehaviour
{
    public static EchoSystem Instance { get; private set; }

    [Header("Echo Settings")]
    [SerializeField] private float _EchoSpeed = 7f;
    [SerializeField] private float _FadeDuration = 2f;
    [SerializeField] private float _MaxRadius = 10f;

    [Header("References")]
    [SerializeField] private Transform _Player;
    [SerializeField] private LineRenderer _EchoRing;
    [SerializeField] private LayerMask _WallLayerMask;

    private Vector2 _EchoCenter;
    private float _EchoRadius = -1000f;
    private int _EchoActive;

    private void Awake()
    {
        Instance = this;
        _EchoRadius = -1000f;
        _EchoActive = 0;

        if (_EchoRing != null)
        {
            _EchoRing.gameObject.SetActive(false);
        }

        Shader.SetGlobalFloat("_EchoRadius", _EchoRadius);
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
                if (_EchoRing != null)
                {
                    _EchoRing.gameObject.SetActive(false);
                }
            }
        }

        if (_EchoRing != null && _EchoActive == 1)
        {
            _EchoRing.gameObject.SetActive(true);
            int segments = 90;
            _EchoRing.positionCount = segments;

            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

                RaycastHit2D hit = Physics2D.Raycast(_EchoCenter, dir, _EchoRadius, _WallLayerMask);

                Vector3 pos;
                if (hit.collider != null)
                {
                    pos = hit.point;
                }
                else
                {
                    pos = _EchoCenter + dir * _EchoRadius;
                }

                _EchoRing.SetPosition(i, pos);
            }
        }
        else if (_EchoRing != null)
        {
            _EchoRing.gameObject.SetActive(false);
        }

        Shader.SetGlobalVector("_EchoCenter", _EchoCenter);
        Shader.SetGlobalFloat("_EchoRadius", _EchoRadius);
        Shader.SetGlobalFloat("_EchoSpeed", _EchoSpeed);
        Shader.SetGlobalFloat("_FadeDuration", _FadeDuration);
        Shader.SetGlobalFloat("_WaveThickness", 1.5f);
    }

    public void TriggerEcho()
    {
        if (_EchoActive == 0 && _Player != null)
        {
            _EchoCenter = _Player.position;
            _EchoRadius = 0f;
            _EchoActive = 1;
            if (_EchoRing != null)
            {
                _EchoRing.gameObject.SetActive(true);
            }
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