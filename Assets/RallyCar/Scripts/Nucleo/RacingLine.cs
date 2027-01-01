using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Traçado ideal do circuito: abre antes da curva, toca por dentro e sai aberto. Para cada ponto guarda também a
    /// velocidade que a curva permite, já contando a freada até ela. É lógica pura, calculada uma vez por mapa.
    /// </summary>
    public class RacingLine
    {
        /// <summary>Quanto o carro pode sair do centro da estrada, em metros.</summary>
        const float Reach = 3.6f, HalfWidth = 0.7f, Top = 64f;

        public readonly float[] Offsets, Speeds;

        public RacingLine(TrackLayout track)
        {
            RoadPath.Sample[] s = track.Samples;
            int n = s.Length;
            Offsets = new float[n];
            Speeds = new float[n];
            // Procura a linha com menos curva, do desenho geral para o detalhe.
            int[] strides = { 20, 10, 5, 2 }, passes = { 60, 40, 30, 12 };
            for (int level = 0; level < strides.Length; level++)
                for (int pass = 0; pass < passes[level]; pass++)
                    for (int i = 0; i < n; i++)
                    {
                        int k = strides[level];
                        Vector3 a = At(s, i - k), b = At(s, i + k), c = At(s, i - 2 * k), d = At(s, i + 2 * k);
                        Vector3 goal = (a + b) * (4f / 6f) - (c + d) * (1f / 6f) - s[i].Position;
                        float want = goal.x * s[i].Right.x + goal.z * s[i].Right.z;
                        Offsets[i] = Mathf.Clamp(Mathf.Lerp(Offsets[i], want, 0.6f), -Reach, Reach);
                    }

            // Velocidade na curva e, de trás para a frente, a freada necessária.
            float step = track.Length / n;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = At(s, i) - At(s, i - 5), b = At(s, i + 5) - At(s, i);
                a.y = b.y = 0f;
                float turn = Vector3.Angle(a, b) * Mathf.Deg2Rad / Mathf.Max(1f, (a.magnitude + b.magnitude) * 0.5f);
                float hold = TrackLayout.Grip(track.RoadSurface(i * step - track.Start)) / 0.95f;
                Speeds[i] = Mathf.Min(Top, Mathf.Sqrt(5.1f * hold / Mathf.Max(turn, 0.0006f)));
            }
            for (int i = 2 * n - 1; i >= 0; i--)
            {
                float next = Speeds[(i + 1) % n];
                Speeds[i % n] = Mathf.Min(Speeds[i % n], Mathf.Sqrt(next * next + 2f * 3.3f * step));
            }
        }

        Vector3 At(RoadPath.Sample[] s, int i)
        {
            int n = s.Length;
            i = (i % n + n) % n;
            return s[i].Position + s[i].Right * Offsets[i];
        }

        /// <summary>Fita no chão. UV.x = de um lado ao outro, UV.y = distância em metros; o vermelho da cor é a velocidade.</summary>
        public MeshBuilder Ribbon(TrackLayout track)
        {
            MeshBuilder m = new MeshBuilder();
            RoadPath.Sample[] s = track.Samples;
            int n = s.Length;
            float step = track.Length / n;
            for (int i = 0; i <= n; i++)
            {
                RoadPath.Sample p = s[i % n];
                Color speed = new Color(Speeds[i % n] / Top, 0f, 0f, 1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = Offsets[i % n] + side * HalfWidth;
                    m.Vertex(p.Position + p.Right * x + Vector3.up * (track.RoadProfile(x) + 0.05f), Vector3.up, new Vector2(side * 0.5f + 0.5f, i * step - track.Start), speed);
                }
                if (i == n) break;
                int v = i * 2;
                m.Triangles.Add(v); m.Triangles.Add(v + 2); m.Triangles.Add(v + 1);
                m.Triangles.Add(v + 1); m.Triangles.Add(v + 2); m.Triangles.Add(v + 3);
            }
            return m;
        }

        public const float TopSpeed = Top;
    }
}
