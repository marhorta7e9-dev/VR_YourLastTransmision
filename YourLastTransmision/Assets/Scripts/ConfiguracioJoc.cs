using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.InputSystem;

using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

public class ConfiguracioJoc : MonoBehaviour
{
    [Header("UI")]
    public GameObject panelConfiguracio;
    public Slider sliderVolum;
    public Slider sliderBrillo;

    [Header("Velocitat")]
    public float velocitatVolum = 0.5f;
    public float velocitatBrillo = 0.5f;

    private float volum = 1f;
    private float brillo = 1f;

    private bool configuracioActiva = false;

    private InputDevice comandamentEsquerre;
    private InputDevice comandamentDret;

    private bool botoBAnterior = false;

    private void Start()
    {
        panelConfiguracio.SetActive(false);

        sliderVolum.minValue = 0f;
        sliderVolum.maxValue = 1f;
        sliderVolum.value = volum;

        sliderBrillo.minValue = 0f;
        sliderBrillo.maxValue = 2f;
        sliderBrillo.value = brillo;

        AudioListener.volume = volum;
        RenderSettings.ambientIntensity = brillo;

        comandamentEsquerre =
            InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);

        comandamentDret =
            InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
    }

    private void Update()
    {
        // Recuperar comandaments si no son validos
        if (!comandamentEsquerre.isValid)
        {
            comandamentEsquerre =
                InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
        }

        if (!comandamentDret.isValid)
        {
            comandamentDret =
                InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        // Tecla B del teclat (simulador)
        bool teclaB = Keyboard.current != null &&
                      Keyboard.current.bKey.wasPressedThisFrame;

        // Boto B del comandament dret (Meta Quest)
        bool botoB = false;

        comandamentDret.TryGetFeatureValue(
            CommonUsages.secondaryButton, out botoB);

        bool botoBJustPressionat = botoB && !botoBAnterior;

        botoBAnterior = botoB;

        // Obrir o tancar UI
        if (teclaB || botoBJustPressionat)
        {
            configuracioActiva = !configuracioActiva;

            panelConfiguracio.SetActive(configuracioActiva);

            Debug.Log("UI configuracio: " + configuracioActiva);
        }

        if (!configuracioActiva)
            return;

        // Joystick esquerre: volum
        Vector2 joystickVolum;

        if (comandamentEsquerre.TryGetFeatureValue(
            CommonUsages.primary2DAxis, out joystickVolum))
        {
            volum += joystickVolum.y *
                     velocitatVolum *
                     Time.deltaTime;

            volum = Mathf.Clamp(volum, 0f, 1f);

            AudioListener.volume = volum;
            sliderVolum.value = volum;
        }

        // Joystick dret: brillantor
        Vector2 joystickBrillo;

        if (comandamentDret.TryGetFeatureValue(
            CommonUsages.primary2DAxis, out joystickBrillo))
        {
            brillo += joystickBrillo.y *
                      velocitatBrillo *
                      Time.deltaTime;

            brillo = Mathf.Clamp(brillo, 0f, 2f);

            RenderSettings.ambientIntensity = brillo;
            sliderBrillo.value = brillo;
        }
    }
}
