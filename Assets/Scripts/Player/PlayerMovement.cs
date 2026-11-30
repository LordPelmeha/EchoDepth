using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private PlayerMovementSettings _movementSettings;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private bool _settingsLoggedMissing;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        if (_movementSettings == null && !_settingsLoggedMissing)
        {
            Debug.LogError("PlayerMovementSettings not assigned", this);
            _settingsLoggedMissing = true;
        }
    }

    private void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
    }

    private bool IsSprinting()
    {
        var action = InputSystem.actions.FindAction("Sprint");
        return action != null && action.ReadValue<float>() > 0.5f;
    }

    private void FixedUpdate()
    {
        if (_movementSettings == null) return;
        float speed = IsSprinting() ? _movementSettings.RunSpeed : _movementSettings.WalkSpeed;
        rb.linearVelocity = moveInput.normalized * speed;
    }
}
