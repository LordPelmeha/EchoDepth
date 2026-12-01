using UnityEngine;

public struct ListenerEchoWaveParams
{
    public bool Emit;
    public float StepDistance;
    public float MaxRadius;
    public float Power;
}

public static class ListenerEchoWaveParamSelector
{
    public static ListenerEchoWaveParams Get(ListenerAI.ListenerState state, ListenerEchoSettings settings)
    {
        var result = new ListenerEchoWaveParams();
        if (settings == null) return result;

        switch (state)
        {
            case ListenerAI.ListenerState.Patrolling:
                result.Emit = settings.PatrolEmit;
                result.StepDistance = settings.PatrolStepDistance;
                result.MaxRadius = settings.PatrolMaxRadius;
                result.Power = settings.PatrolPower;
                break;
            case ListenerAI.ListenerState.ChasingSlow:
                result.Emit = settings.ChasingSlowEmit;
                result.StepDistance = settings.ChasingSlowStepDistance;
                result.MaxRadius = settings.ChasingSlowMaxRadius;
                result.Power = settings.ChasingSlowPower;
                break;
            case ListenerAI.ListenerState.ChasingFast:
                result.Emit = settings.ChasingFastEmit;
                result.StepDistance = settings.ChasingFastStepDistance;
                result.MaxRadius = settings.ChasingFastMaxRadius;
                result.Power = settings.ChasingFastPower;
                break;
            case ListenerAI.ListenerState.Returning:
                result.Emit = settings.ReturningEmit;
                result.StepDistance = settings.ReturningStepDistance;
                result.MaxRadius = settings.ReturningMaxRadius;
                result.Power = settings.ReturningPower;
                break;
            default:
                result.Emit = false;
                result.StepDistance = 0f;
                result.MaxRadius = 0f;
                result.Power = 0f;
                break;
        }
        return result;
    }
}

public static class ListenerEchoParams
{
    public static ListenerEchoWaveParams Get(ListenerAI.ListenerState state, ListenerEchoSettings settings)
        => ListenerEchoWaveParamSelector.Get(state, settings);
}
