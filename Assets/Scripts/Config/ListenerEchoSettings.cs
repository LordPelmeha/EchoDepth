using UnityEngine;

[CreateAssetMenu(fileName = "ListenerEchoSettings", menuName = "Echo Depth/Config/Listener Echo Settings")]
public class ListenerEchoSettings : ScriptableObject
{
    [Header("Speed")]
    [SerializeField] private bool _overrideSpeed = false;
    [SerializeField] private float _echoSpeed = 7f;

    [Header("Highlight")]
    [SerializeField] private float _highlightDuration = 2f;

    [Header("Patrolling")]
    [SerializeField] private bool _patrolEmit = true;
    [SerializeField] private float _patrolStepDistance = 2f;
    [SerializeField] private float _patrolMaxRadius = 4f;
    [SerializeField] private float _patrolPower = 0.5f;

    [Header("Chasing Slow")]
    [SerializeField] private bool _chasingSlowEmit = true;
    [SerializeField] private float _chasingSlowStepDistance = 1.5f;
    [SerializeField] private float _chasingSlowMaxRadius = 5f;
    [SerializeField] private float _chasingSlowPower = 0.7f;

    [Header("Chasing Fast")]
    [SerializeField] private bool _chasingFastEmit = true;
    [SerializeField] private float _chasingFastStepDistance = 1f;
    [SerializeField] private float _chasingFastMaxRadius = 6f;
    [SerializeField] private float _chasingFastPower = 1f;

    [Header("Returning")]
    [SerializeField] private bool _returningEmit = true;
    [SerializeField] private float _returningStepDistance = 2f;
    [SerializeField] private float _returningMaxRadius = 4f;
    [SerializeField] private float _returningPower = 0.5f;

    public bool OverrideSpeed => _overrideSpeed;
    public float EchoSpeed => _echoSpeed;
    public float HighlightDuration => _highlightDuration;

    public bool PatrolEmit => _patrolEmit;
    public float PatrolStepDistance => _patrolStepDistance;
    public float PatrolMaxRadius => _patrolMaxRadius;
    public float PatrolPower => _patrolPower;

    public bool ChasingSlowEmit => _chasingSlowEmit;
    public float ChasingSlowStepDistance => _chasingSlowStepDistance;
    public float ChasingSlowMaxRadius => _chasingSlowMaxRadius;
    public float ChasingSlowPower => _chasingSlowPower;

    public bool ChasingFastEmit => _chasingFastEmit;
    public float ChasingFastStepDistance => _chasingFastStepDistance;
    public float ChasingFastMaxRadius => _chasingFastMaxRadius;
    public float ChasingFastPower => _chasingFastPower;

    public bool ReturningEmit => _returningEmit;
    public float ReturningStepDistance => _returningStepDistance;
    public float ReturningMaxRadius => _returningMaxRadius;
    public float ReturningPower => _returningPower;
}
