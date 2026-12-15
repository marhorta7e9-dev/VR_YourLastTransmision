using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using V3 = System.Numerics.Vector3;
using Q = System.Numerics.Quaternion;

namespace YLT.Mochila
{
    [DefaultExecutionOrder(700), DisallowMultipleComponent]
    public sealed class AccesoMochila : MonoBehaviour, IXRSelectFilter
    {
        public Transform cabeza;
        public Transform panel;
        [Tooltip("Near-Far Interactors del rig. Se ignoran los desactivados.")]
        public XRBaseInputInteractor[] manos;
        public bool abrirAlIniciar;
        [Header("Hombros en metros respecto al visor")]
        public Vector3 hombro = new Vector3(.20f, -.115f, -.045f);
        [Range(.09f,.28f)] public float radio = .19f;
        [Header("Asa y orientación respecto al mando")]
        public Vector3 centroAsa = new Vector3(0,.286f,.02f);
        public Vector3 toleranciaAsa = new Vector3(.117f,.064f,.094f);
        [Tooltip("Corrección en grados al sacar la mochila. Al retomar, se respeta el giro actual.")]
        public Vector3 giroEnMano = Vector3.zero;
        [Header("Solo para abrir centrada desde el Inspector o al iniciar")]
        [Range(.36f,.70f)] public float distancia = .49f;
        [Range(-.35f,.08f)] public float altura = -.19f;
        [Range(0,35)] public float inclinacion = 18f;
        [Header("Sonido 3D del asa")]
        [Range(0,1)] public float volumen = .82f;
        [Tooltip("Si dejas clips vacíos se usarán los WAV incluidos.")]
        public AudioClip cremallera, levantar, fijar, guardar;

        public bool Abierta => panel && panel.gameObject.activeSelf;
        public EstadoMochila Estado => control.Estado;
        public bool canProcess => isActiveAndEnabled && iniciado;
        readonly MovimientoMochila control = new MovimientoMochila();
        XRBaseInputInteractor portador;
        XRBaseInputInteractor[] conectados;
        XRBaseInputInteractor esperarSoltar;
        AudioSource fuente;
        bool iniciado;

        void Start()
        {
            if (!cabeza && Camera.main) cabeza = Camera.main.transform;
            if (!cabeza || !panel)
            {
                Debug.LogError("YLT: asigna Cabeza y Panel.",this);
                enabled = false;
                return;
            }
            if (manos == null || manos.Length == 0) manos = Detectar(cabeza);
            if (manos.Length == 0)
                Debug.LogWarning("YLT: asigna en Manos los Near-Far Interactors del XR Origin.",this);
            PrepararAudio();
            iniciado = true;
            Conectar();
            if (abrirAlIniciar) Centrar(false);
            else Ocultar(false);
        }

        public static XRBaseInputInteractor[] Detectar(Transform camara)
        {
            if (!camara) return new XRBaseInputInteractor[0];
            var todos = camara.root.GetComponentsInChildren<XRBaseInputInteractor>(true);
            return System.Array.FindAll(todos, x => x is NearFarInteractor || x is XRDirectInteractor);
        }

        void OnEnable() { if (iniciado) Conectar(); }

        void Conectar()
        {
            conectados = (XRBaseInputInteractor[])manos.Clone();
            foreach (var m in conectados)
                if (m) m.selectFilters.Add(this);
            Application.onBeforeRender += AntesDeDibujar;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= AntesDeDibujar;
            if (conectados != null)
                foreach (var m in conectados)
                    if (m) m.selectFilters.Remove(this);
            conectados = null;
            if (Estado == EstadoMochila.EnMano) control.Suspender(control.Panel);
            portador = esperarSoltar = null;
        }

        // La cabeza solo sirve para localizar los hombros y para el botón manual de centrar.
        Quaternion Rumbo()
        {
            Vector3 frente = Vector3.ProjectOnPlane(cabeza.forward,Vector3.up);
            if (frente.sqrMagnitude < .01f)
                frente = Vector3.Cross(cabeza.right,Vector3.up);
            return Quaternion.LookRotation(frente,Vector3.up);
        }

        public bool EnHombro(Vector3 p)
        {
            if (!cabeza) return false;
            Vector3 v = Quaternion.Inverse(Rumbo()) * (p-cabeza.position);
            return ReglasMochila.EnHombro(v.x,v.y,v.z,hombro.x,hombro.y,hombro.z,radio);
        }

        bool EnAsa(Vector3 p)
        {
            if (!Abierta) return false;
            Vector3 d = panel.InverseTransformPoint(p) - centroAsa;
            return Mathf.Abs(d.x) < toleranciaAsa.x && Mathf.Abs(d.y) < toleranciaAsa.y &&
                   Mathf.Abs(d.z) < toleranciaAsa.z;
        }

        static bool MismaMano(XRBaseInputInteractor a, XRBaseInputInteractor b)
        {
            return a && b && (a == b || (a.handedness != InteractorHandedness.None &&
                                         a.handedness == b.handedness));
        }

        static int Id(XRBaseInputInteractor mano)
        {
            // El índice lógico no depende de la posición del mando ni de la mirada.
            return mano.handedness == InteractorHandedness.Left ? 0 :
                   mano.handedness == InteractorHandedness.Right ? 1 :
                   2 + (mano.GetInstanceID() & 0x3fffffff);
        }

        // Evita que el rayo seleccione también una pieza situada detrás del asa.
        // La otra mano conserva las interacciones normales de la plantilla.
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            var m = interactor as XRBaseInputInteractor;
            if (!m || m.hasSelection) return true;
            if (MismaMano(m,portador) || (MismaMano(m,esperarSoltar) &&
                esperarSoltar.selectInput.ReadIsPerformed())) return false;
            if (Estado == EstadoMochila.EnMano) return true;
            Vector3 p = m.transform.position;
            return control.Proximo(Id(m),EnHombro(p),EnAsa(p)) == GestoMochila.Ninguno;
        }

        static V3 N(Vector3 p) => new V3(p.x,p.y,p.z);
        static Q N(Quaternion q) => new Q(q.x,q.y,q.z,q.w);
        static PoseBolsa PoseDe(Transform t) => new PoseBolsa(N(t.position),N(t.rotation));

        void Aplicar()
        {
            var p = control.Panel.posicion;
            var q = control.Panel.giro;
            panel.SetPositionAndRotation(new Vector3(p.X,p.Y,p.Z),new Quaternion(q.X,q.Y,q.Z,q.W));
        }

        void LateUpdate()
        {
            if (esperarSoltar && (!esperarSoltar.isActiveAndEnabled ||
                 !esperarSoltar.selectInput.ReadIsPerformed())) esperarSoltar = null;

            if (Estado == EstadoMochila.EnMano)
            {
                if (!portador || !portador.isActiveAndEnabled || portador.hasSelection)
                {
                    // Al desactivar el controlador se conserva la última pose válida.
                    control.Suspender(control.Panel);
                    portador = null;
                    return;
                }
                if (!MismaMano(portador,esperarSoltar) && portador.selectInput.ReadWasPerformedThisFrame())
                    Pulsar(portador);
                else Seguir();
                return;
            }

            // Incluso si la raíz se mueve con el rig, la suspensión conserva coordenadas mundiales.
            if (Estado == EstadoMochila.Suspendida) Aplicar();
            foreach (var m in manos)
            {
                if (!m || !m.isActiveAndEnabled || m.hasSelection || MismaMano(m,esperarSoltar) ||
                    !m.selectInput.ReadWasPerformedThisFrame()) continue;
                if (Pulsar(m)) break;
            }
        }

        bool Pulsar(XRBaseInputInteractor m)
        {
            Vector3 p = m.transform.position;
            var inicial = PoseBolsa.DesdeAsa(N(centroAsa),N(Quaternion.Euler(giroEnMano)));
            var gesto = control.Pulsar(Id(m),PoseDe(m.transform),EnHombro(p),EnAsa(p),inicial);
            if (gesto == GestoMochila.Ninguno) return false;
            esperarSoltar = m;
            portador = Estado == EstadoMochila.EnMano ? m : null;
            if (gesto == GestoMochila.Guardar) Ocultar(true);
            else
            {
                Aplicar();
                if (!Abierta) panel.gameObject.SetActive(true);
                Sonar(gesto == GestoMochila.Sacar ? cremallera :
                      gesto == GestoMochila.Retomar ? levantar : fijar);
            }
            m.SendHapticImpulse(gesto == GestoMochila.Fijar ? .15f : .28f,.05f);
            return true;
        }

        void Seguir()
        {
            control.Seguir(Id(portador),PoseDe(portador.transform));
            Aplicar();
        }

        [BeforeRenderOrder(200)]
        void AntesDeDibujar()
        {
            if (!panel) return;
            if (portador && portador.isActiveAndEnabled && Estado == EstadoMochila.EnMano) Seguir();
            else if (Estado == EstadoMochila.Suspendida) Aplicar();
            if (fuente && fuente.isPlaying && Abierta) fuente.transform.position = panel.TransformPoint(centroAsa);
        }

        public void Abrir() => Centrar(true);
        public void Cerrar() => Ocultar(true);

        void Centrar(bool sonido)
        {
            if (!cabeza || !panel) return;
            bool estabaCerrada = !Abierta;
            portador = null;
            var yaw = Rumbo();
            var posicion = cabeza.position + yaw * new Vector3(0,altura,distancia);
            control.Suspender(new PoseBolsa(N(posicion),N(yaw*Quaternion.Euler(inclinacion,0,0))));
            Aplicar();
            panel.gameObject.SetActive(true);
            if (sonido && estabaCerrada) Sonar(cremallera);
        }

        void Ocultar(bool sonido)
        {
            if (sonido && Abierta) Sonar(guardar);
            control.Guardar();
            portador = null;
            if (panel) panel.gameObject.SetActive(false);
        }

        void PrepararAudio()
        {
            if (!cremallera) cremallera = Resources.Load<AudioClip>("YLT_Mochila/Abrir");
            if (!levantar) levantar = Resources.Load<AudioClip>("YLT_Mochila/Asa");
            if (!fijar) fijar = Resources.Load<AudioClip>("YLT_Mochila/Fijar");
            if (!guardar) guardar = Resources.Load<AudioClip>("YLT_Mochila/Guardar");
            // Una fuente independiente para que el cierre siga sonando al desactivar el panel.
            var go = new GameObject("Audio - Mochila");
            go.transform.SetParent(transform,false);
            fuente = go.AddComponent<AudioSource>();
            fuente.playOnAwake = false;
            fuente.loop = false;
            fuente.spatialBlend = .68f;
            fuente.dopplerLevel = 0f;
            fuente.rolloffMode = AudioRolloffMode.Linear;
            fuente.minDistance = .45f;
            fuente.maxDistance = 3.5f;
            if (!cremallera || !levantar || !fijar || !guardar)
                Debug.LogWarning("YLT: falta sonido. Revisa Resources/YLT_Mochila o asigna tus clips en Acceso Mochila.",this);
        }

        void Sonar(AudioClip clip)
        {
            if (!fuente || !clip || volumen <= 0f) return;
            fuente.transform.position = panel.TransformPoint(centroAsa);
            fuente.PlayOneShot(clip,volumen);
        }

#if UNITY_EDITOR
        public void ProbarSonido(AudioClip clip)
        {
            if (Abierta) { Sonar(clip); return; }
            if (!clip || !fuente || !cabeza) return;
            fuente.transform.position = cabeza.position + cabeza.forward * .35f;
            fuente.PlayOneShot(clip,volumen);
        }
#endif

        void OnDrawGizmosSelected()
        {
            if (!cabeza) return;
            var yaw = Rumbo();
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(cabeza.position + yaw*hombro,radio);
            Gizmos.DrawWireSphere(cabeza.position + yaw*new Vector3(-hombro.x,hombro.y,hombro.z),radio);
            if (!Abierta) return;
            var previo = Gizmos.matrix;
            Gizmos.matrix = panel.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(centroAsa,2f*toleranciaAsa);
            Gizmos.matrix = previo;
        }
    }
}
