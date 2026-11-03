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
    }

    private void Update()
    {
        if (_EchoActive == 1)
        {
            _EchoRadius += _EchoSpeed * Time.deltaTime;

            if (_EchoRing != null && _EchoRadius < _MaxRadius && _EchoRadius >= 0)
            {
                int segments = 50;
                _EchoRing.positionCount = segments + 1;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = i * Mathf.PI * 2f / segments;
                    float x = Mathf.Cos(angle) * _EchoRadius;
                    float y = Mathf.Sin(angle) * _EchoRadius;
                    _EchoRing.SetPosition(i, new Vector3(_EchoCenter.x + x, _EchoCenter.y + y, 0f));
                }
            }

            if (_EchoRing != null && _EchoRadius >= _MaxRadius)
            {
                _EchoRing.gameObject.SetActive(false);
            }

            if (_EchoRadius >= _MaxRadius + _EchoSpeed * _FadeDuration)
            {
                _EchoActive = 0;
                _EchoRadius = -1000f;
            }
        }

        Shader.SetGlobalVector("_EchoCenter", _EchoCenter);
        Shader.SetGlobalFloat("_EchoRadius", _EchoRadius);
        Shader.SetGlobalFloat("_EchoSpeed", _EchoSpeed);
        Shader.SetGlobalFloat("_FadeDuration", _FadeDuration);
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
}
