using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace YLT.Mochila
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public sealed class ObjetoMochila : MonoBehaviour
    {
        [Tooltip("Identificador de receta, independiente del nombre y de la malla.")]
        public string id = "objeto";
        public string etiqueta = "Objeto";
        [Tooltip("Ajusta solo la orientación de presentación al guardar.")]
        public Vector3 giroGuardado;
        XRGrabInteractable agarre;
        Rigidbody cuerpo;
        bool cinematica, gravedad, recuperarFisica;
        internal bool EnMano => agarre != null && agarre.isSelected;
        internal bool Apuntado => agarre != null && agarre.isHovered;
        internal Pose Origen { get; private set; }
        internal int HuecoAnterior { get; private set; } = -1;

        void Awake()
        {
            cuerpo = GetComponent<Rigidbody>();
            agarre = GetComponent<XRGrabInteractable>();
            // XRI debe soltar en el mundo aunque el objeto haya sido hijo de una ranura.
            agarre.retainTransformParent = false;
            cinematica = cuerpo.isKinematic;
            gravedad = cuerpo.useGravity;
        }

        void OnEnable()
        {
            agarre.selectEntered.AddListener(AlAgarrar);
            agarre.selectExited.AddListener(AlSoltar);
        }

        void OnDisable()
        {
            agarre.selectEntered.RemoveListener(AlAgarrar);
            agarre.selectExited.RemoveListener(AlSoltar);
        }

        void AlAgarrar(SelectEnterEventArgs evento)
        {
            if (agarre.interactorsSelecting.Count > 1) return;
            Origen = new Pose(transform.position, transform.rotation);
            var bolsa = MochilaVR.Actual;
            HuecoAnterior = bolsa != null ? bolsa.Retirar(this) : -1;
            if (bolsa != null && !(evento.interactorObject is XRSocketInteractor))
                bolsa.Seguir(this);
        }

        void AlSoltar(SelectExitEventArgs evento)
        {
            if (EnMano) return;
            // XRI ya ha restaurado el estado de la ranura. Recuperamos el del mundo.
            if (recuperarFisica)
            {
                cuerpo.isKinematic = cinematica;
                cuerpo.useGravity = gravedad;
                recuperarFisica = false;
            }
            var bolsa = MochilaVR.Actual;
            if (bolsa != null)
                bolsa.Soltar(this, evento.isCanceled || evento.interactorObject is XRSocketInteractor);
        }

        internal void Encajar(Transform punto)
        {
            if (!recuperarFisica)
            {
                cinematica = cuerpo.isKinematic;
                gravedad = cuerpo.useGravity;
            }
            recuperarFisica = true;
            Frenar();
            cuerpo.useGravity = false;
            cuerpo.isKinematic = true;
            transform.SetParent(punto, true);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.Euler(giroGuardado);
        }

        internal void VolverAlMundo(Pose pose)
        {
            transform.SetParent(null, true);
            cuerpo.isKinematic = cinematica;
            cuerpo.useGravity = gravedad;
            recuperarFisica = false;
            Frenar();
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            cuerpo.position = pose.position;
            cuerpo.rotation = pose.rotation;
        }

        void Frenar()
        {
            if (cuerpo.isKinematic) return;
            cuerpo.linearVelocity = Vector3.zero;
            cuerpo.angularVelocity = Vector3.zero;
        }

        void OnDestroy()
        {
            if (MochilaVR.Actual != null) MochilaVR.Actual.Retirar(this);
        }
    }
}
