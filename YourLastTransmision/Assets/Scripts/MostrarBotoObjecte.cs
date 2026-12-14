using UnityEngine;

public class MostrarBotoObjecte : MonoBehaviour
{
    public GameObject Boto;

    void Start()
    {
        Boto.SetActive(false);
    }

    public void Mostrar()
    {
        Boto.SetActive(true);
    }

    public void Amagar()
    {
        Boto.SetActive(false);
    }
}
