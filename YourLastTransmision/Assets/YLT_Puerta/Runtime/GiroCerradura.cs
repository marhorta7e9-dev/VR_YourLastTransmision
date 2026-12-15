using System;
using System.Numerics;

namespace YLT.Puerta
{
    // El valor 0 de las escenas antiguas era Ambos. Ahora abre a la izquierda.
    public enum SentidoGiro { Antihorario = 0, Horario = 1 }
    public enum EstadoPuerta { Cerrada, Insertada, Abriendo, Abierta }

    // Lógica independiente del visor. Las poses se expresan en el espacio de la
    // ranura, con el eje +Z entrando en la hoja y +Y hacia arriba.
    public sealed class GiroCerradura
    {
        public EstadoPuerta Estado { get; private set; }
        public bool Agarrada { get; private set; }
        public float Recorrido { get; private set; }
        public float Grados => Recorrido == 0 ? 0 : signo * Recorrido;
        public bool EnTope { get; private set; }
        public SentidoGiro Sentido { get; }
        public float Meta { get; private set; }
        public float Progreso => Recorrido / Meta;
        public float Apertura { get; private set; }

        readonly int signo;
        Quaternion referencia;
        float inicial, tiempo;
        double previo, acumulado;
        const double AGrados = 360.0 / Math.PI;
        const double Epsilon = .0001;

        // También acepta el valor 2 con el que antes se guardaba Antihorario.
        public static SentidoGiro Normalizar(SentidoGiro sentido) =>
            sentido == SentidoGiro.Horario ? SentidoGiro.Horario : SentidoGiro.Antihorario;

        public GiroCerradura(float meta, SentidoGiro sentido)
        {
            Meta = Math.Max(10f, Math.Min(150f,meta));
            Sentido = Normalizar(sentido);
            signo = Sentido == SentidoGiro.Horario ? -1 : 1;
        }

        public static bool EsLaLlave(string id, string requerido) =>
            !string.IsNullOrWhiteSpace(requerido) &&
            string.Equals(id,requerido,StringComparison.Ordinal);

        // Se comprueban tanto la mano como la pieza para excluir el agarre a distancia.
        public static bool Cerca(Vector3 p, float radio) =>
            radio > 0 && p.Z <= .04f && p.LengthSquared() <= radio*radio;

        public bool Insertar(string id, string requerido)
        {
            if (Estado != EstadoPuerta.Cerrada || !EsLaLlave(id,requerido)) return false;
            Estado = EstadoPuerta.Insertada;
            return true;
        }

        static bool Valida(Quaternion q) => q.LengthSquared() > .001f && q.LengthSquared() < 4f;

        public bool Tomar(Quaternion manoLocal)
        {
            if (Estado != EstadoPuerta.Insertada || Agarrada || !Valida(manoLocal)) return false;
            referencia = Quaternion.Conjugate(Quaternion.Normalize(manoLocal));
            inicial = Recorrido;
            previo = acumulado = 0;
            EnTope = false;
            Agarrada = true;
            return true;
        }

        public void Soltar()
        {
            Agarrada = false;
            EnTope = false;
        }

        // Extrae la torsión de la muñeca sobre el eje fijo de la cerradura.
        // No suma los cabeceos del mando. q y -q dan el mismo resultado.
        public bool Girar(Quaternion manoLocal)
        {
            if (!Agarrada || Estado != EstadoPuerta.Insertada || !Valida(manoLocal)) return false;
            Quaternion delta = Quaternion.Normalize(manoLocal) * referencia;
            if (delta.W * delta.W + delta.Z * delta.Z < .01f)
            {
                Soltar(); // Orientación degenerada. Se puede retomar sin perder el progreso.
                return false;
            }
            double actual = Math.Atan2(delta.Z,delta.W) * AGrados;
            double paso = (actual - previo) % 360.0;
            if (paso > 180f) paso -= 360f;
            if (paso < -180f) paso += 360f;
            // Una discontinuidad de seguimiento no debe resolver el puzle.
            if (Math.Abs(paso) > 100f) { Soltar(); return false; }
            previo = actual;
            acumulado += paso;
            // La muñeca puede pasar de cero, pero el bombín no. Conservar su
            // referencia evita abrir al volver del lado bloqueado hasta el centro.
            double intento = inicial + signo * acumulado;
            Recorrido = intento <= Epsilon ? 0f : (float)Math.Min(Meta,intento);

            // El tope mecánico es de 0°. Los umbrales solo evitan que vibren
            // los mandos continuamente por pequeñas oscilaciones del sensor.
            if (intento <= -3.0) EnTope = true;
            else if (intento >= -1.0) EnTope = false;
            if (intento + Epsilon < Meta) return false;
            Recorrido = Meta;
            Soltar();
            Estado = EstadoPuerta.Abriendo;
            return true; // Únicamente en la transición.
        }

        // Curva suave con velocidad cero en ambos extremos.
        public bool Avanzar(float segundos, float duracion)
        {
            if (Estado != EstadoPuerta.Abriendo || segundos <= 0f) return false;
            tiempo = Math.Min(1f,tiempo + segundos / Math.Max(.1f,duracion));
            Apertura = tiempo*tiempo*(3f - 2f*tiempo);
            if (tiempo < .999999f) return false;
            Apertura = 1f;
            Estado = EstadoPuerta.Abierta;
            return true;
        }
    }
}
