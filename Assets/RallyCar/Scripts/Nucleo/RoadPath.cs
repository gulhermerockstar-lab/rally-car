using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Linha central de uma estrada, amostrada a cada 2 m. A busca do ponto mais próximo usa uma grade:
    /// cada célula guarda só as amostras que podem ser a mais próxima, calculadas na primeira consulta.
    /// </summary>
    public class RoadPath
    {
        public struct Sample
        {
            public Vector3 Position;
            public Vector3 Forward;  // horizontal
            public Vector3 Right;    // horizontal
            public float Curvature;  // 1/m, positivo = curva para a direita
        }

        /// <summary>
        /// Metros a mais de cada lado, nas rodovias. Quem mede o afastamento lateral recebe a pista "encolhida" para a largura
        /// comum: 6 é sempre a borda do asfalto. Out faz o caminho de volta, para metros de verdade.
        /// </summary>
        public float Wide { get; protected set; }
        public float Out(float lateral)
        {
            float a = Mathf.Abs(lateral);
            return Wide <= 0f ? lateral : a <= Edge ? lateral * (Edge + Wide) / Edge : lateral + Mathf.Sign(lateral) * Wide;
        }
        float In(float metres)
        {
            float a = Mathf.Abs(metres);
            return Wide <= 0f ? metres : a <= Edge + Wide ? metres * Edge / (Edge + Wide) : metres - Mathf.Sign(metres) * Wide;
        }
        const float Edge = 6f;

        const float Spacing = 2f, CellSize = 40f;
        const int Stride = 4;

        public Sample[] Samples { get; protected set; }
        public float Length { get; protected set; }
        public float Step { get; protected set; }
        public bool Closed { get; private set; }
        /// <summary>Onde fica a distância zero, em metros a partir da primeira amostra.</summary>
        public float Start { get; protected set; }

        readonly Dictionary<long, int[]> grid = new Dictionary<long, int[]>();
        static readonly List<int> found = new List<int>();

        /// <summary>Distribui amostras com espaço igual em uma linha densa. As alturas são preenchidas depois.</summary>
        protected void Resample(List<Vector2> dense, bool closed)
        {
            Closed = closed;
            int segments = closed ? dense.Count : dense.Count - 1;
            float total = 0f;
            for (int i = 0; i < segments; i++) total += (dense[(i + 1) % dense.Count] - dense[i]).magnitude;
            int count = Mathf.RoundToInt(total / Spacing);
            Length = total;
            Step = total / count;
            Samples = new Sample[closed ? count : count + 1];
            int seg = 0;
            float segStart = 0f;
            for (int i = 0; i < Samples.Length; i++)
            {
                float d = i * Step;
                float segLen = (dense[(seg + 1) % dense.Count] - dense[seg]).magnitude;
                while (segStart + segLen < d && seg < segments - 1)
                {
                    segStart += segLen;
                    seg++;
                    segLen = (dense[(seg + 1) % dense.Count] - dense[seg]).magnitude;
                }
                Vector2 p = dense[seg] + (dense[(seg + 1) % dense.Count] - dense[seg]) * (segLen > 0f ? (d - segStart) / segLen : 0f);
                Samples[i].Position = new Vector3(p.x, 0f, p.y);
            }
        }

        protected int Index(int i)
        {
            int n = Samples.Length;
            return Closed ? (i % n + n) % n : Mathf.Clamp(i, 0, n - 1);
        }

        protected void SmoothHeights(int radius, int passes)
        {
            int count = Samples.Length;
            float[] h = new float[count];
            for (int pass = 0; pass < passes; pass++)
            {
                // Soma corrida: o custo não depende do raio.
                float sum = 0f;
                for (int k = -radius; k <= radius; k++) sum += Samples[Index(k)].Position.y;
                for (int i = 0; i < count; i++)
                {
                    h[i] = sum / (radius * 2 + 1);
                    sum += Samples[Index(i + radius + 1)].Position.y - Samples[Index(i - radius)].Position.y;
                }
                for (int i = 0; i < count; i++) Samples[i].Position.y = h[i];
            }
        }

        protected void Orient()
        {
            int count = Samples.Length;
            for (int i = 0; i < count; i++)
            {
                Vector3 f = Samples[Index(i + 1)].Position - Samples[Index(i - 1)].Position;
                f.y = 0f;
                f = f.normalized;
                Samples[i].Forward = f;
                Samples[i].Right = new Vector3(f.z, 0f, -f.x);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 a = Samples[Index(i - 4)].Forward, b = Samples[Index(i + 4)].Forward;
                Samples[i].Curvature = Mathf.Asin(Mathf.Clamp(b.x * a.z - b.z * a.x, -1f, 1f)) / (8f * Step);
            }
        }

        /// <summary>Linha que liga os pontos com cantos arredondados.</summary>
        protected static List<Vector2> Fillet(Vector2[] p, float[] radii, bool closed)
        {
            List<Vector2> o = new List<Vector2>();
            int n = p.Length;
            // Começa no meio do trecho que chega ao primeiro ponto: largada sempre em reta.
            if (closed) o.Add((p[n - 1] + p[0]) * 0.5f);
            for (int i = 0; i < n; i++)
            {
                if (!closed && (i == 0 || i == n - 1)) { o.Add(p[i]); continue; }
                Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n];
                Vector2 u = a - b, w = c - b;
                float lu = u.magnitude, lw = w.magnitude;
                u = u * (1f / lu); w = w * (1f / lw);
                float half = Mathf.Acos(Mathf.Clamp(u.x * w.x + u.y * w.y, -1f, 1f)) * 0.5f;
                float cut = Mathf.Min(radii[i] / Mathf.Tan(half), Mathf.Min(lu, lw) * 0.48f), r = cut * Mathf.Tan(half);
                Vector2 mid = u + w;
                mid = b + mid * (r / Mathf.Sin(half) / Mathf.Max(mid.magnitude, 1e-5f));
                Vector2 from = b + u * cut - mid, to = b + w * cut - mid;
                float sweep = Mathf.PI - 2f * half, side = from.x * to.y - from.y * to.x < 0f ? -1f : 1f;
                int steps = Mathf.Max(3, Mathf.CeilToInt(sweep * r / 1.5f));
                for (int k = 0; k <= steps; k++)
                {
                    float t = side * sweep * k / steps, cs = Mathf.Cos(t), sn = Mathf.Sin(t);
                    o.Add(mid + new Vector2(from.x * cs - from.y * sn, from.x * sn + from.y * cs));
                }
            }
            return o;
        }

        /// <summary>Posição e direção a uma distância medida a partir do início (o pórtico de largada, no circuito).</summary>
        public Sample At(float distance)
        {
            float d = (Closed ? Mathf.Repeat(distance + Start, Length) : Mathf.Clamp(distance + Start, 0f, Length)) / Step;
            int i = Index((int)d), j = Index((int)d + 1);
            float t = d - Mathf.Floor(d);
            Sample s = Samples[i];
            s.Position += (Samples[j].Position - s.Position) * t;
            s.Forward = (s.Forward + (Samples[j].Forward - s.Forward) * t).normalized;
            s.Right = new Vector3(s.Forward.z, 0f, -s.Forward.x);
            s.Curvature += (Samples[j].Curvature - s.Curvature) * t;
            return s;
        }

        /// <summary>Projeta um ponto na estrada.</summary>
        /// <param name="distance">Distância ao longo da estrada a partir do início.</param>
        /// <param name="lateral">Afastamento do centro, positivo para a direita.</param>
        /// <param name="roadHeight">Altura da estrada naquele ponto.</param>
        public void Project(float x, float z, out float distance, out float lateral, out float roadHeight)
        {
            int[] near = Candidates(x, z);
            int coarse = near[0], best;
            float bestSq = float.MaxValue;
            for (int k = 0; k < near.Length; k++)
            {
                float sq = SqDistance(near[k], x, z);
                if (sq < bestSq) { bestSq = sq; coarse = near[k]; }
            }
            best = coarse;
            for (int k = 1 - Stride; k < Stride; k++)
            {
                int i = Index(coarse + k);
                float sq = SqDistance(i, x, z);
                if (sq < bestSq) { bestSq = sq; best = i; }
            }

            Sample s = Samples[best];
            float dx = x - s.Position.x, dz = z - s.Position.z;
            float along = Mathf.Clamp(dx * s.Forward.x + dz * s.Forward.z, -Step, Step);
            float side = dx * s.Right.x + dz * s.Right.z;
            lateral = Mathf.Sqrt(Mathf.Max(0f, bestSq - along * along)) * (side < 0f ? -1f : 1f);
            lateral = In(lateral);
            distance = best * Step + along - Start;
            if (Closed) distance = Mathf.Repeat(distance, Length);
            int next = Index(best + (along >= 0f ? 1 : -1));
            roadHeight = s.Position.y + (Samples[next].Position.y - s.Position.y) * Mathf.Abs(along) / Step;
        }

        /// <summary>Falso quando a estrada passa com certeza mais longe do que "range": bem mais barato que Project.</summary>
        public bool Near(float x, float z, float range)
        {
            // Com muitas estradas no mapa, quase sempre basta a caixa em volta dela.
            if (!boxed) Box();
            float out0 = range + Wide;
            if (x < low.x - out0 || z < low.y - out0 || x > high.x + out0 || z > high.y + out0) return false;
            int cx = Mathf.FloorToInt(x / CellSize), cz = Mathf.FloorToInt(z / CellSize);
            long key = ((long)cx << 32) ^ (uint)cz;
            float min;
            if (!reach.TryGetValue(key, out min))
            {
                float mx = (cx + 0.5f) * CellSize, mz = (cz + 0.5f) * CellSize;
                min = float.MaxValue;
                for (int i = 0; i < Samples.Length; i += Stride) min = Mathf.Min(min, SqDistance(i, mx, mz));
                reach[key] = min = Mathf.Sqrt(min) - CellSize * 0.7072f - Stride * Step;
            }
            return min < out0;
        }

        bool boxed;
        Vector2 low, high;
        void Box()
        {
            low = new Vector2(float.MaxValue, float.MaxValue);
            high = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < Samples.Length; i++)
            {
                Vector3 p = Samples[i].Position;
                low.x = Mathf.Min(low.x, p.x); low.y = Mathf.Min(low.y, p.z);
                high.x = Mathf.Max(high.x, p.x); high.y = Mathf.Max(high.y, p.z);
            }
            boxed = true;
        }
        readonly Dictionary<long, float> reach = new Dictionary<long, float>();

        int[] Candidates(float x, float z)
        {
            int cx = Mathf.FloorToInt(x / CellSize), cz = Mathf.FloorToInt(z / CellSize);
            long key = ((long)cx << 32) ^ (uint)cz;
            int[] list;
            if (grid.TryGetValue(key, out list)) return list;
            float mx = (cx + 0.5f) * CellSize, mz = (cz + 0.5f) * CellSize, min = float.MaxValue;
            for (int i = 0; i < Samples.Length; i += Stride) min = Mathf.Min(min, SqDistance(i, mx, mz));
            // Nenhum ponto da célula pode ter como vizinho mais próximo algo além desta distância.
            float reach = Mathf.Sqrt(min) + CellSize * 1.4143f + Stride * Step;
            found.Clear();
            for (int i = 0; i < Samples.Length; i += Stride) if (SqDistance(i, mx, mz) <= reach * reach) found.Add(i);
            list = found.ToArray();
            grid[key] = list;
            return list;
        }

        float SqDistance(int i, float x, float z)
        {
            float dx = x - Samples[i].Position.x, dz = z - Samples[i].Position.z;
            return dx * dx + dz * dz;
        }
    }
}
