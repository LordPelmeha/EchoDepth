using UnityEngine;
using UnityEngine.InputSystem;

public class InteractionController : MonoBehaviour
{
    [SerializeField] private Transform _playerTransform;

    private InputAction _interactAction;
    private bool _loggedNullPlayerTransform;

    private void Awake()
    {
        _interactAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Interact") : null;
    }

    private void Update()
    {
        if (_playerTransform == null)
        {
            if (!_loggedNullPlayerTransform)
            {
                Debug.LogError("InteractionController: _playerTransform not assigned", this);
                _loggedNullPlayerTransform = true;
            }
            return;
        }

        if (_interactAction == null) return;

        var nearest = InteractionRegistry.GetNearest(_playerTransform.position);
        if (nearest != null && _interactAction.WasPressedThisFrame())
        {
            nearest.Interact();
        }
    }
}
