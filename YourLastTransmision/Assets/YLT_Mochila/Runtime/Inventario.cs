using System;

namespace YLT.Mochila
{
    // Núcleo independiente de Unity. Cada hueco conserva una instancia real.
    public sealed class Inventario<T> where T : class
    {
        public const int Capacidad = 6;
        public const int Izquierda = Capacidad;
        public const int Derecha = Capacidad + 1;
        public const int Total = Capacidad + 2;
        readonly T[] objetos = new T[Total];
        public T this[int i] => objetos[i];

        public int Lugar(T objeto)
        {
            if (objeto != null)
                for (int i = 0; i < Total; ++i)
                    if (ReferenceEquals(objetos[i], objeto)) return i;
            return -1;
        }

        public int Libre()
        {
            for (int i = 0; i < Capacidad; ++i)
                if (objetos[i] == null) return i;
            return -1;
        }

        public bool Guardar(int i, T objeto)
        {
            if (i < 0 || i >= Total || objeto == null || objetos[i] != null || Lugar(objeto) >= 0)
                return false;
            objetos[i] = objeto;
            return true;
        }

        public bool Sacar(T objeto)
        {
            int i = Lugar(objeto);
            if (i < 0) return false;
            objetos[i] = null;
            return true;
        }

        // Las dos entradas solo se consumen si todavía son las previstas.
        public int Resolver(T a, T b, T resultado)
        {
            if (a == null || b == null || resultado == null || Lugar(resultado) >= 0 ||
                !ReferenceEquals(a, objetos[Izquierda]) || !ReferenceEquals(b, objetos[Derecha]))
                return -1;

            int destino = Libre();
            if (destino < 0) destino = Izquierda;
            objetos[Izquierda] = objetos[Derecha] = null;
            objetos[destino] = resultado;
            return destino;
        }
    }

    public static class ReglasMochila
    {
        public static bool Coinciden(string a, string b, string uno, string dos)
        {
            return !string.IsNullOrWhiteSpace(uno) && !string.IsNullOrWhiteSpace(dos) &&
                   ((a == uno && b == dos) || (a == dos && b == uno));
        }

        // Medidas en metros respecto a la cara del panel, con Z negativa hacia el jugador.
        // Las zonas de los bolsillos y las de montaje nunca se solapan.
        public static int Destino(float x, float y, float z)
        {
            if (z < -0.145f || z > 0.030f) return -1;
            if (Math.Abs(y + .139f) <= .061f && Math.Abs(Math.Abs(x) - .087f) <= .078f)
                return x < 0 ? 6 : 7;

            if (Math.Abs(x) > .198f || y < -.039f || y > .191f) return -1;
            int columna = x < -.066f ? 0 : (x > .066f ? 2 : 1);
            return (y >= .076f ? 0 : 3) + columna;
        }

        public static bool EnHombro(float x, float y, float z, float lateral, float altura,
                                    float fondo, float radio)
        {
            float dx = Math.Abs(x) - lateral, dy = y - altura, dz = z - fondo;
            return z < .115f && Math.Abs(x) > .075f && dx*dx + dy*dy + dz*dz <= radio*radio;
        }
    }
}
