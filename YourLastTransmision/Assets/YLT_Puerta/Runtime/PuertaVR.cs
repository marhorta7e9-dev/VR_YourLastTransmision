using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using YLT.Mochila;
using Q = System.Numerics.Quaternion;
using V = System.Numerics.Vector3;

namespace YLT.Puerta
{
    [DisallowMultipleComponent, DefaultExecutionOrder(900)]
    public sealed class PuertaVR : MonoBehaviour, IXRSelectFilter
    {
        [Header("Montaje")]
        public Rigidbody bisagra;
        [Tooltip("El eje Z azul apunta al interior de la puerta. No gira con la llave.")]
        public Transform ranura;
        public Transform bombin;
        public XRBaseInputInteractor[] manos;
        [Header("Llave de la mochila")]
        public string idLlave = "llave_completa";
        [Range(.04f,.16f)] public float radioEncaje = .085f;
        [Range(.10f,.25f)] public float radioMano = .18f;
        [Tooltip("Metros en el espacio del bombín.")]
        public Vector3 posicionLlave = new Vector3(0,0,-.013f);
        [Tooltip("Orienta el vástago hacia el interior. El modelo original apunta a +X.")]
        public Vector3 giroLlave = new Vector3(0,-90,0);
        [Header("Giro de muñeca")]
        [Range(10,150)] public int gradosGiro = 60;
        [Tooltip("Desde la placa de la cerradura, Antihorario abre a la izquierda y Horario a la derecha. Hay un tope en 0°.")]
        public SentidoGiro sentido = SentidoGiro.Antihorario;
        [Header("Apertura automática")]
        [Range(-150f,150f)] public float anguloPuerta = -96f;
        [Range(.25f,4f)] public float duracion = 1.15f;
        [Header("Sonido y eventos")]
        public AudioSource fuente;
        public AudioClip encaje, pestillo, abrir;
        [Range(0,1)] public float volumen = .8f;
        public UnityEvent alDesbloquear = new UnityEvent();
        public UnityEvent alAbrir = new UnityEvent();

        public EstadoPuerta Estado => giro == null ? EstadoPuerta.Cerrada : giro.Estado;
        public float Grados => giro == null ? 0f : giro.Grados;
        public bool EnTope => giro != null && giro.EnTope;
        public bool canProcess => isActiveAndEnabled && giro != null;

        GiroCerradura giro;
        Quaternion cerrada, reposo;
        XRBaseInputInteractor[] conectados;
        XRBaseInputInteractor mano, esperarSoltar;

        // Compatibilidad con el panel generado por las versiones 1 y 2.
        // Limitar la búsqueda a la hoja evita intervenir en otros lienzos del juego.
        public GameObject PanelAnterior
        {
            get
            {
                if (!bisagra) return null;
                var eje = bisagra.transform;
                for (int i=0; i<eje.childCount; i++)
                {
                    var t = eje.GetChild(i);
                    if (!(t is RectTransform) || !t.GetComponent<Canvas>()) continue;
                    if (t.name == "UI - Cerradura" ||
                        (t.Find("Estado") && t.Find("Giro") && t.Find("Guía") && t.Find("Fondo")))
                        return t.gameObject;
                }
                return null;
            }
        }

        void Awake()
        {
            var panel = PanelAnterior;
            if (panel) panel.SetActive(false);
        }

        void OnValidate() => sentido = GiroCerradura.Normalizar(sentido);

        void Start()
        {
            if (!bisagra || !ranura || !bombin || !ranura.IsChildOf(bisagra.transform) ||
                bombin.parent != ranura || ranura == bisagra.transform || string.IsNullOrWhiteSpace(idLlave))
            {
                Debug.LogError("YLT: revisa Bisagra, Ranura, Bombin e ID en la puerta.",this);
                enabled = false;
                return;
            }
            if (manos == null || manos.Length == 0)
            {
                var mochila = MochilaVR.Actual;
                if (mochila && mochila.acceso) manos = mochila.acceso.manos;
                if ((manos == null || manos.Length == 0) && Camera.main)
                    manos = AccesoMochila.Detectar(Camera.main.transform);
            }
            if (manos == null) manos = new XRBaseInputInteractor[0];
            if (manos.Length == 0) Debug.LogWarning("YLT: asigna los Near-Far Interactors en Manos.",this);
            bisagra.isKinematic = true;
            bisagra.useGravity = false;
            cerrada = bisagra.transform.localRotation;
            reposo = bombin.localRotation;
            sentido = GiroCerradura.Normalizar(sentido);
            giro = new GiroCerradura(gradosGiro,sentido);
            Conectar();
        }

        void OnEnable() { if (giro != null) Conectar(); }

        void Conectar()
        {
            conectados = (XRBaseInputInteractor[])manos.Clone();
            foreach (var m in conectados) if (m) m.selectFilters.Add(this);
        }

        void OnDisable()
        {
            if (conectados != null)
                foreach (var m in conectados) if (m) m.selectFilters.Remove(this);
            conectados = null;
            mano = esperarSoltar = null;
            giro?.Soltar();
#if UNITY_EDITOR
            simulando = false;
#endif
        }

        static V N(Vector3 p) => new V(p.x,p.y,p.z);
        static Q N(Quaternion q) => new Q(q.x,q.y,q.z,q.w);
        Q Muneca(XRBaseInputInteractor m) => N(Quaternion.Inverse(ranura.rotation) * m.transform.rotation);
        bool Cerca(Transform t,float radio) =>
            GiroCerradura.Cerca(N(ranura.InverseTransformPoint(t.position)),radio);

        // Al ocupar la cerradura, esa pulsación no puede agarrar otro objeto
        // con el rayo. No se toca la selección de la mano libre.
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            var m = interactor as XRBaseInputInteractor;
            if (!m || m.hasSelection) return true;
            if (m == mano || (m == esperarSoltar && m.selectInput.ReadIsPerformed())) return false;
            return Estado != EstadoPuerta.Insertada || giro.Agarrada || !Cerca(m.transform,radioMano);
        }

        void LateUpdate()
        {
            if (esperarSoltar && (!esperarSoltar.isActiveAndEnabled ||
                 !esperarSoltar.selectInput.ReadIsPerformed())) esperarSoltar = null;
            if (Estado == EstadoPuerta.Cerrada) BuscarLlave();
            else if (Estado == EstadoPuerta.Insertada)
            {
#if UNITY_EDITOR
                if (simulando) return;
#endif
                if (giro.Agarrada)
                {
                    if (!mano || !mano.isActiveAndEnabled || !mano.selectInput.ReadIsPerformed() ||
                        mano.hasSelection || !Cerca(mano.transform,radioMano+.065f))
                        Dejar();
                    else Girar(Muneca(mano));
                }
                else
                {
                    foreach (var m in conectados)
                    {
                        if (!m || !m.isActiveAndEnabled || m.hasSelection || m == esperarSoltar ||
                            !m.selectInput.ReadWasPerformedThisFrame() || !Cerca(m.transform,radioMano)) continue;
                        if (giro.Tomar(Muneca(m)))
                        {
                            mano = m;
                            m.SendHapticImpulse(.14f,.035f);
                            break;
                        }
                    }
                }
            }
        }

        void BuscarLlave()
        {
            foreach (var m in conectados)
            {
                if (!m || !m.isActiveAndEnabled || !m.hasSelection || !Cerca(m.transform,radioMano)) continue;
                var seleccion = m.interactablesSelected;
                for (int i=0; i<seleccion.Count; ++i)
                {
                    var g = seleccion[i] as XRGrabInteractable;
                    if (!g || g.interactorsSelecting.Count != 1 || !Cerca(g.transform,radioEncaje) ||
                        !g.TryGetComponent(out ObjetoMochila objeto)) continue;
                    if (!GiroCerradura.EsLaLlave(objeto.id,idLlave)) continue;
                    if (!g.interactionManager || !g.TryGetComponent(out Rigidbody rb)) continue;
                    // Cancelar en XRI evita una entrega normal a la mochila. ObjetoMochila
                    // retira la selección sin volver a almacenar la pieza al soltar.
                    var inicio = Muneca(m);
                    g.interactionManager.SelectCancel((IXRSelectInteractor)m,(IXRSelectInteractable)g);
                    if (!g || !rb || !objeto || g.isSelected || !g.gameObject.activeInHierarchy) return;
                    if (!Insertar(objeto,g,rb)) return;
                    // El mando actual ya está apretado. No se exige otra pulsación.
                    if (m && m.isActiveAndEnabled && m.selectInput.ReadIsPerformed() && giro.Tomar(inicio))
                        mano = m;
                    if (m) m.SendHapticImpulse(.32f,.065f);
                    return;
                }
            }
        }

        bool Insertar(ObjetoMochila pieza, XRGrabInteractable g, Rigidbody rb)
        {
            if (!giro.Insertar(pieza.id,idLlave)) return false;
            g.enabled = false;
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.useGravity = false;
            rb.isKinematic = true;
            rb.detectCollisions = false;
            rb.interpolation = RigidbodyInterpolation.None;
            var t = pieza.transform;
            t.SetParent(bombin,true);
            t.localPosition = posicionLlave;
            t.localRotation = Quaternion.Euler(giroLlave);
            Sonar(encaje);
            return true;
        }

        void Dejar()
        {
            giro.Soltar();
            esperarSoltar = mano && mano.isActiveAndEnabled && mano.selectInput.ReadIsPerformed() ? mano : null;
            mano = null;
        }

        void Girar(Q orientacion)
        {
            bool estabaEnTope = giro.EnTope;
            bool abre = giro.Girar(orientacion);
            bombin.localRotation = giro.Recorrido == 0 ? reposo :
                reposo * Quaternion.AngleAxis(giro.Grados,Vector3.forward);
            if (mano && !estabaEnTope && giro.EnTope)
                mano.SendHapticImpulse(.20f,.045f);
            if (abre)
            {
                if (mano) mano.SendHapticImpulse(.55f,.095f);
                Sonar(pestillo);
                Sonar(abrir,.78f);
                Dejar();
                alDesbloquear.Invoke();
            }
            else if (!giro.Agarrada) Dejar();
        }

        void FixedUpdate()
        {
            if (Estado != EstadoPuerta.Abriendo) return;
            bool fin = giro.Avanzar(Time.fixedDeltaTime,duracion);
            Quaternion local = cerrada * Quaternion.AngleAxis(anguloPuerta*giro.Apertura,Vector3.up);
            var padre = bisagra.transform.parent;
            bisagra.MoveRotation(padre ? padre.rotation*local : local);
            if (fin) alAbrir.Invoke();
        }

        void Sonar(AudioClip clip,float escala=1f)
        {
            if (fuente && clip && volumen>0) fuente.PlayOneShot(clip,volumen*escala);
        }

        void OnDrawGizmosSelected()
        {
            if (!ranura) return;
            Gizmos.color = new Color(1f,.68f,.18f);
            Gizmos.DrawWireSphere(ranura.position,radioEncaje);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(ranura.position,radioMano);
            Gizmos.DrawLine(ranura.position,ranura.position+.18f*ranura.forward);
        }

#if UNITY_EDITOR
        [HideInInspector] public ObjetoMochila prefabPrueba;
        bool simulando;
        float simAngulo;
        public bool Simulando => simulando && giro != null && giro.Agarrada;
        // Herramientas exclusivas del editor. No crean una segunda llave en la partida.
        public bool SimularInsercion()
        {
            if (!prefabPrueba || giro == null || Estado != EstadoPuerta.Cerrada ||
                !GiroCerradura.EsLaLlave(prefabPrueba.id,idLlave)) return false;
            var pieza = Instantiate(prefabPrueba,ranura.position,ranura.rotation);
            if (!pieza.TryGetComponent(out XRGrabInteractable g) || !pieza.TryGetComponent(out Rigidbody rb) ||
                !Insertar(pieza,g,rb))
            {
                Destroy(pieza.gameObject);
                return false;
            }
            SimularAgarre();
            return true;
        }

        public void SimularAgarre()
        {
            if (giro == null || Estado != EstadoPuerta.Insertada || mano) return;
            if (Simulando) { simulando = false; Dejar(); return; }
            simAngulo = 0;
            simulando = giro.Tomar(Q.Identity);
        }

        public void SimularGiro(float grados)
        {
            if (!Simulando) return;
            simAngulo += grados;
            Girar(N(Quaternion.AngleAxis(simAngulo,Vector3.forward)));
            if (!giro.Agarrada) simulando = false;
        }
#endif
    }
}
