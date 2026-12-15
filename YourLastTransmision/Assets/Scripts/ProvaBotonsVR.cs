
using UnityEngine;
using UnityEngine.XR;

public class ProvaBotonsVR : MonoBehaviour
{
    private InputDevice comandamentDret;

    private void Start()
    {
        comandamentDret =
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
    }

    private void Update()
    {
        if (!comandamentDret.isValid)
        {
            comandamentDret =
                InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        bool primary;
        bool secondary;

        comandamentDret.TryGetFeatureValue(
            CommonUsages.primaryButton, out primary);

        comandamentDret.TryGetFeatureValue(
            CommonUsages.secondaryButton, out secondary);

        if (primary)
            Debug.Log("PRIMARY BUTTON");

        if (secondary)
            Debug.Log("SECONDARY BUTTON");
    }
}
