using UnityEngine;
using UnityEngine.InputSystem;

public class EchoInputReceiver : MonoBehaviour
{
    [SerializeField] private EchoSystem _EchoSystem;

    private void OnEcho()
    {
        if (_EchoSystem == null)
        {
            _EchoSystem = EchoSystem.Instance;
        }
        _EchoSystem?.TriggerEcho();
    }

    private void OnEcho(float value)
    {
        OnEcho();
    }

    private void OnEcho(InputValue value)
    {
        OnEcho();
    }
}
