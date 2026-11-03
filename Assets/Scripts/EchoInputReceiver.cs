using UnityEngine;
using UnityEngine.InputSystem;

public class EchoInputReceiver : MonoBehaviour
{
    [SerializeField] private EchoSystem _EchoSystem;

    private void OnEcho(InputValue value)
    {
        if (_EchoSystem == null)
        {
            _EchoSystem = EchoSystem.Instance;
        }
        _EchoSystem?.TriggerEcho();
    }
}
