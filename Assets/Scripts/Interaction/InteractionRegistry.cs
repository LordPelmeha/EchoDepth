using System.Collections.Generic;
using UnityEngine;

public static class InteractionRegistry
{
    private static readonly List<IInteractable> _interactables = new List<IInteractable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        _interactables.Clear();
    }

    public static void Register(IInteractable interactable)
    {
        if (interactable == null) return;
        if (!_interactables.Contains(interactable))
            _interactables.Add(interactable);
    }

    public static void Unregister(IInteractable interactable)
    {
        _interactables.Remove(interactable);
    }

    public static IInteractable GetNearest(Vector3 position)
    {
        for (int i = _interactables.Count - 1; i >= 0; i--)
        {
            var mono = _interactables[i] as MonoBehaviour;
            if (mono == null)
            {
                _interactables.RemoveAt(i);
                continue;
            }
            if (mono.gameObject == null)
            {
                _interactables.RemoveAt(i);
            }
        }

        IInteractable nearest = null;
        float best = float.MaxValue;
        for (int i = 0; i < _interactables.Count; i++)
        {
            var it = _interactables[i];
            if (it == null) continue;
            var mono = it as MonoBehaviour;
            if (mono == null) continue;
            float d = (mono.transform.position - position).sqrMagnitude;
            if (d < best)
            {
                best = d;
                nearest = it;
            }
        }
        return nearest;
    }
}
