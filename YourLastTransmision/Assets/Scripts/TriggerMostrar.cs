using UnityEngine;

public class TriggerMostrar : MonoBehaviour
{
 public MostrarBotoObjecte mostrarBotoObjecte;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            mostrarBotoObjecte.Mostrar();
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            mostrarBotoObjecte.Amagar();
        }
    }
}
