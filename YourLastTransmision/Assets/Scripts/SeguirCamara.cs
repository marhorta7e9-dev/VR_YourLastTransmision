
using UnityEngine;

public class SeguirCamera : MonoBehaviour
{
    public Transform cameraVR;

    void LateUpdate()
    {
        transform.rotation = cameraVR.rotation;
    }
}
