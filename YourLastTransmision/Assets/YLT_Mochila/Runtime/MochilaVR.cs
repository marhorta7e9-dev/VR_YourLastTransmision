using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Bolsa = YLT.Mochila.Inventario<YLT.Mochila.ObjetoMochila>;

namespace YLT.Mochila
{
    [Serializable]
    public sealed class Ranura
    {
        public Transform ancla;
        public Image borde;
        public Text titulo;
    }

    [Serializable]
    public sealed class Receta
    {
        public string primero = "llave_a";
        public string segundo = "llave_b";
        public ObjetoMochila resultado;
    }

    [RequireComponent(typeof(AccesoMochila))]
    [DisallowMultipleComponent, DefaultExecutionOrder(800)]
    public sealed class MochilaVR : MonoBehaviour
    {
        public static MochilaVR Actual { get; private set; }
        public AccesoMochila acceso;
        public Ranura[] ranuras;
        public Text contador, estado;
        public Receta[] recetas;
        public bool guardarPorHombro = true;
        public UnityEvent<ObjetoMochila> alFusionar = new UnityEvent<ObjetoMochila>();
        readonly Bolsa datos = new Bolsa();
        readonly List<ObjetoMochila> agarrados = new List<ObjetoMochila>(2);
        readonly List<Entrega> pendientes = new List<Entrega>(2);
        float mensajeHasta;
        bool sucio = true;

        struct Entrega
        {
            public ObjetoMochila objeto;
            public int destino;
            public bool hombro;
        }

        static readonly Color neutro = new Color32(99,125,133,255);
        static readonly Color montaje = new Color32(226,168,85,255);
        static readonly Color lleno = new Color32(92,185,173,255);
        static readonly Color foco = new Color32(170,255,219,255);
        static readonly Color error = new Color32(255,123,98,255);

        void Awake()
        {
            if (Actual != null && Actual != this)
            {
                Debug.LogError("YLT: deja una sola MochilaVR activa en la escena.",this);
                enabled = false;
                return;
            }
            if (!acceso) acceso = GetComponent<AccesoMochila>();
            if (!acceso.panel || ranuras == null || ranuras.Length != Bolsa.Total ||
                !contador || !estado || Array.Exists(ranuras, r => r == null || !r.ancla || !r.borde || !r.titulo))
            {
                Debug.LogError("YLT: faltan el panel, la UI o las ocho ranuras. Revisa MochilaVR.",this);
                enabled = false;
                return;
            }
            Actual = this;
        }

        void OnDestroy() { if (Actual == this) Actual = null; }
        public ObjetoMochila Contenido(int posicion) => datos[posicion];

        internal int Retirar(ObjetoMochila objeto)
        {
            agarrados.Remove(objeto);
            int i = datos.Lugar(objeto);
            if (i >= 0)
            {
                datos.Sacar(objeto);
                sucio = true;
                mensajeHasta = 0;
            }
            return i;
        }

        internal void Seguir(ObjetoMochila objeto)
        {
            if (!agarrados.Contains(objeto)) agarrados.Add(objeto);
        }

        int Apuntar(Vector3 posicion)
        {
            if (!acceso.Abierta) return -1;
            Vector3 p = acceso.panel.InverseTransformPoint(posicion);
            return ReglasMochila.Destino(p.x,p.y,p.z);
        }

        internal void Soltar(ObjetoMochila objeto, bool cancelado)
        {
            agarrados.Remove(objeto);
            if (cancelado || !isActiveAndEnabled) return;
            Vector3 p = objeto.transform.position;
            int destino = Apuntar(p);
            bool hombro = destino < 0 && guardarPorHombro && acceso.EnHombro(p);
            if (destino < 0 && !hombro) return; // Al soltar fuera, XRI gestiona la caída.
            pendientes.Add(new Entrega { objeto = objeto, destino = destino, hombro = hombro });
        }

        void LateUpdate()
        {
            // XRI termina el lanzamiento en LateUpdate. Solo después se fija el Rigidbody.
            for (int j = 0; j < pendientes.Count; j++)
            {
                Entrega e = pendientes[j];
                var o = e.objeto;
                if (!o || !o.isActiveAndEnabled || o.EnMano || datos.Lugar(o) >= 0) continue;
                int i = e.hombro ? datos.Libre() : e.destino;
                if (Colocar(o,i)) continue;

                // Nunca sobrescribir una pieza. Si se puede, devolverla a su lugar anterior.
                if (o.HuecoAnterior >= 0 && datos.Guardar(o.HuecoAnterior,o))
                {
                    o.Encajar(ranuras[o.HuecoAnterior].ancla);
                    sucio = true;
                }
                else o.VolverAlMundo(o.Origen);
                if (e.hombro && !acceso.Abierta) acceso.Abrir();
                Aviso(e.hombro ? "Mochila llena" : "Hueco ocupado", true);
            }
            pendientes.Clear();
            if (!acceso.Abierta) return;
            if (sucio) Refrescar();
            Resaltar();
        }

        bool Colocar(ObjetoMochila o, int i)
        {
            if (!o || o.EnMano || !datos.Guardar(i,o)) return false;
            o.Encajar(ranuras[i].ancla);
            sucio = true;
            if (i >= Bolsa.Izquierda) IntentarFusion();
            else Aviso("Guardado en " + (i + 1));
            return true;
        }

        void IntentarFusion()
        {
            var a = datos[Bolsa.Izquierda];
            var b = datos[Bolsa.Derecha];
            if (!a || !b) { Aviso("Falta otra pieza"); return; }
            if (a.EnMano || b.EnMano) return;
            Receta receta = recetas == null ? null : Array.Find(recetas,
                r => r != null && ReglasMochila.Coinciden(a.id,b.id,r.primero,r.segundo));
            if (receta == null) { Aviso("No encajan. Retira una pieza",true); return; }

            var modelo = receta.resultado;
            if (!modelo || !modelo.gameObject.activeSelf || !modelo.enabled ||
                !modelo.TryGetComponent(out UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grab)
                || !grab.enabled || !modelo.GetComponentInChildren<Collider>())
            {
                Aviso("Revisa el prefab de la receta",true);
                Debug.LogWarning("YLT: falta un resultado activo, con agarre y collider. Se conservan las piezas.",this);
                return;
            }

            // Crear y validar primero evita destruir las mitades si falta el prefab.
            var nuevo = Instantiate(modelo, a.transform.position, a.transform.rotation);
            int destino = datos.Resolver(a,b,nuevo);
            if (destino < 0) { Destroy(nuevo.gameObject); return; }
            nuevo.Encajar(ranuras[destino].ancla);
            a.gameObject.SetActive(false);
            b.gameObject.SetActive(false);
            Destroy(a.gameObject);
            Destroy(b.gameObject);
            sucio = true;
            Aviso(nuevo.etiqueta + (destino < Bolsa.Capacidad ? " en " + (destino+1) : " abajo a la izquierda"));
            alFusionar.Invoke(nuevo);
        }

        void Aviso(string texto, bool fallo = false)
        {
            estado.text = texto;
            estado.color = fallo ? error : foco;
            mensajeHasta = Time.unscaledTime + 2.8f;
        }

        void Refrescar()
        {
            int cantidad = 0;
            for (int i = 0; i < Bolsa.Total; ++i)
            {
                if (datos[i] && i < Bolsa.Capacidad) cantidad++;
                ranuras[i].titulo.text = datos[i] ? datos[i].etiqueta :
                    (i < Bolsa.Capacidad ? "0" + (i+1) : "Pieza " + (i-5));
            }
            contador.text = cantidad + " / 6";
            sucio = false;
        }

        void Resaltar()
        {
            bool incompatibles = datos[6] && datos[7];
            int primero = -1, segundo = -1;
            for (int j = agarrados.Count-1; j >= 0; --j)
            {
                var o = agarrados[j];
                if (!o || !o.EnMano) { agarrados.RemoveAt(j); continue; }
                int destino = Apuntar(o.transform.position);
                if (primero < 0) primero = destino;
                else segundo = destino;
            }
            for (int i = 0; i < Bolsa.Total; ++i)
            {
                bool entrar = i == primero || i == segundo;
                var o = datos[i];
                Color c = i >= 6 ? montaje : neutro;
                if (o) c = i >= 6 && incompatibles ? error : lleno;
                if (o && o.Apuntado) c = foco;
                if (entrar) c = o ? error : foco;
                if (ranuras[i].borde.color != c) ranuras[i].borde.color = c;
            }
            if (Time.unscaledTime < mensajeHasta) return;
            bool ocupado = primero >= 0 && datos[primero];
            estado.color = ocupado || incompatibles ? error : Color.white;
            estado.text = ocupado ? "Hueco ocupado" : primero >= 0 ? "Suelta para colocar" :
                incompatibles ? "Revisa las dos piezas" : datos[6] || datos[7] ? "Añade la otra pieza" :
                acceso.Estado == EstadoMochila.EnMano ? "Pulsa el agarre para fijar" : "Junta dos piezas aquí";
        }

#if UNITY_EDITOR
        // Atajos del Inspector. Usan las mismas reglas de colocación y fusión.
        public bool ProbarColocacion(ObjetoMochila o, int i)
        {
            if (!o || o.EnMano || !o.gameObject.activeInHierarchy || i < 0 || i >= Bolsa.Total || datos[i]) return false;
            Retirar(o);
            return Colocar(o,i);
        }

        public void ProbarExtraccion(ObjetoMochila o, Pose destino)
        {
            if (o && !o.EnMano && Retirar(o) >= 0) o.VolverAlMundo(destino);
        }
#endif
    }
}
