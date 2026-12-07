using UnityEngine;

public interface IInteractable
{
    bool IsAvailable { get; }
    void Interact();
}
