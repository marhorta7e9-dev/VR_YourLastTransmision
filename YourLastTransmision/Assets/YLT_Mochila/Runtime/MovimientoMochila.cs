using System.Numerics;

namespace YLT.Mochila
{
    public enum EstadoMochila { Guardada, EnMano, Suspendida }
    public enum GestoMochila { Ninguno, Sacar, Retomar, Fijar, Guardar }

    // Pose rígida en metros. Se usan coordenadas y componentes XYZW, sin ángulos de Euler
    // durante el seguimiento. El cálculo también se puede probar fuera de Unity.
    public readonly struct PoseBolsa
    {
        public readonly Vector3 posicion;
        public readonly Quaternion giro;

        public PoseBolsa(Vector3 p, Quaternion q)
        {
            posicion = p;
            giro = Quaternion.Normalize(q);
        }

        public PoseBolsa Aplicar(PoseBolsa local) =>
            new PoseBolsa(posicion + Vector3.Transform(local.posicion, giro), giro * local.giro);

        public PoseBolsa RelativaA(PoseBolsa referencia)
        {
            Quaternion inversa = Quaternion.Conjugate(referencia.giro);
            return new PoseBolsa(Vector3.Transform(posicion - referencia.posicion, inversa), inversa * giro);
        }

        public static PoseBolsa DesdeAsa(Vector3 asa, Quaternion ajuste)
        {
            // El centro del asa, y no el centro de la mochila, coincide con la mano.
            return new PoseBolsa(-Vector3.Transform(asa, ajuste), ajuste);
        }
    }

    public sealed class MovimientoMochila
    {
        public EstadoMochila Estado { get; private set; }
        public PoseBolsa Panel { get; private set; }
        public int Mano { get; private set; } = -1;
        PoseBolsa agarre;

        public GestoMochila Proximo(int mano, bool hombro, bool asa)
        {
            if (mano < 0) return GestoMochila.Ninguno;
            if (Estado == EstadoMochila.EnMano)
                return mano == Mano ? GestoMochila.Fijar : GestoMochila.Ninguno;
            if (Estado == EstadoMochila.Suspendida && asa) return GestoMochila.Retomar;
            if (!hombro) return GestoMochila.Ninguno;
            return Estado == EstadoMochila.Guardada ? GestoMochila.Sacar : GestoMochila.Guardar;
        }

        // Llamar solo en el flanco de pulsación. Soltar el botón no cambia el estado.
        public GestoMochila Pulsar(int mano, PoseBolsa poseMano, bool hombro, bool asa, PoseBolsa inicial)
        {
            var gesto = Proximo(mano, hombro, asa);
            switch (gesto)
            {
                case GestoMochila.Sacar:
                case GestoMochila.Retomar:
                    // Al retomar, conservar tanto el giro como la distancia exacta al punto de contacto.
                    agarre = gesto == GestoMochila.Sacar ? inicial : Panel.RelativaA(poseMano);
                    Estado = EstadoMochila.EnMano;
                    Mano = mano;
                    Seguir(mano, poseMano);
                    break;
                case GestoMochila.Fijar:
                    Seguir(mano, poseMano);
                    Suspender(Panel);
                    break;
                case GestoMochila.Guardar:
                    Guardar();
                    break;
            }
            return gesto;
        }

        public void Seguir(int mano, PoseBolsa poseMano)
        {
            if (Estado == EstadoMochila.EnMano && mano == Mano)
                Panel = poseMano.Aplicar(agarre);
        }

        public void Suspender(PoseBolsa pose)
        {
            Panel = pose;
            Mano = -1;
            Estado = EstadoMochila.Suspendida;
        }

        public void Guardar()
        {
            Mano = -1;
            Estado = EstadoMochila.Guardada;
        }
    }
}
