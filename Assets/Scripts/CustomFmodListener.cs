using UnityEngine;
using FMODUnity;

public class CustomFmodListener : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;
    private int listenerIndex = 0;

    void Update()
    {
        if (playerTransform == null) return;

        FMOD.ATTRIBUTES_3D attributes = new FMOD.ATTRIBUTES_3D();
        attributes.position = FMODUnity.RuntimeUtils.ToFMODVector(transform.position);
        attributes.forward = FMODUnity.RuntimeUtils.ToFMODVector(transform.forward);
        attributes.up = FMODUnity.RuntimeUtils.ToFMODVector(transform.up);
        attributes.velocity = new FMOD.VECTOR();

        FMOD.VECTOR attenuationPosition = FMODUnity.RuntimeUtils.ToFMODVector(playerTransform.position);

        FMODUnity.RuntimeManager.StudioSystem.setListenerAttributes(listenerIndex, attributes, attenuationPosition);
    }
}