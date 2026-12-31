using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>O que o pneu está pisando.</summary>
    public enum Surface { PackedSnow, Ice, DeepSnow }

    /// <summary>
    /// A especial de rally: curva fechada amostrada a cada 2 m, com saltos, trechos de gelo e um lago congelado.
    /// Também responde qual é a altura do terreno e a superfície em qualquer ponto do mapa.
    /// </summary>
    public class TrackLayout
    {
        public struct Sample
        {
            public Vector3 Position;
            public Vector3 Forward;  // horizontal
            public Vector3 Right;    // horizontal
            public float Curvature;  // 1/m, positivo = curva para a direita
        }

        public const float RoadHalfWidth = 6f;
        public const float RoadMeshHalfWidth = 10.5f;
        public const float StartOffset = 24f;      // distância do pórtico na curva
        public const int CheckpointCount = 6;
        const float Spacing = 2f;

        // Lago congelado no meio do circuito.
        public static readonly Vector2 LakeCenter = new Vector2(352f, 214f);
        public static readonly Vector2 LakeRadius = new Vector2(62f, 66f);

        // Saltos: distância do pico a partir do pórtico, e altura.
        static readonly float[] JumpAt = { 250f, 955f, 1850f, 2470f };
        static readonly float[] JumpHeight = { 1.2f, 1.45f, 1.7f, 1.4f };

        // Traçado desenhado à mão: largada rápida, "esses" na floresta, dois grampos e uma crista de pé embaixo.
        static readonly Vector2[] Controls =
        {
            V(0, 0), V(0, 130), V(18, 250), V(90, 340), V(205, 345), V(275, 265), V(235, 165), V(290, 80),
            V(395, 95), V(455, 205), V(425, 330), V(490, 440), V(620, 435), V(690, 325), V(640, 205), V(670, 80),
            V(625, -45), V(510, -75), V(400, -20), V(290, -45), V(230, -150), V(110, -200), V(15, -125)
        };

        public readonly Sample[] Samples;
        public readonly float Length;
        public readonly float Step;
        public readonly float[] Checkpoints; // distâncias a partir do pórtico; o último é a própria chegada
        public readonly float LakeLevel;

        public TrackLayout()
        {
            List<Vector2> dense = new List<Vector2>();
            int n = Controls.Length;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 64; k++)
                    dense.Add(CatmullRom(Controls[(i + n - 1) % n], Controls[i], Controls[(i + 1) % n], Controls[(i + 2) % n], k / 64f));

            float total = 0f;
            for (int i = 0; i < dense.Count; i++) total += (dense[(i + 1) % dense.Count] - dense[i]).magnitude;
            int count = Mathf.RoundToInt(total / Spacing);
            Length = total;
            Step = total / count;
            Samples = new Sample[count];

            int seg = 0;
            float segStart = 0f;
            for (int i = 0; i < count; i++)
            {
                float d = i * Step;
                float segLen = (dense[(seg + 1) % dense.Count] - dense[seg]).magnitude;
                while (segStart + segLen < d && seg < dense.Count - 1)
                {
                    segStart += segLen;
                    seg++;
                    segLen = (dense[(seg + 1) % dense.Count] - dense[seg]).magnitude;
                }
                Vector2 p = dense[seg] + (dense[(seg + 1) % dense.Count] - dense[seg]) * ((d - segStart) / segLen);
                Samples[i].Position = new Vector3(p.x, BaseHeight(p.x, p.y), p.y);
            }

            SmoothHeights(20, 3);
            for (int i = 0; i < count; i++) Samples[i].Position.y += Jump(i * Step - StartOffset);

            for (int i = 0; i < count; i++)
            {
                Vector3 f = Samples[(i + 1) % count].Position - Samples[(i + count - 1) % count].Position;
                f.y = 0f;
                f = f.normalized;
                Samples[i].Forward = f;
                Samples[i].Right = new Vector3(f.z, 0f, -f.x);
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 a = Samples[(i + count - 4) % count].Forward, b = Samples[(i + 4) % count].Forward;
                float turn = Mathf.Asin(Mathf.Clamp(b.x * a.z - b.z * a.x, -1f, 1f));
                Samples[i].Curvature = turn / (8f * Step);
            }

            Checkpoints = new float[CheckpointCount];
            for (int i = 0; i < CheckpointCount; i++) Checkpoints[i] = Length * (i + 1) / CheckpointCount;

            // O lago fica um pouco abaixo do trecho mais baixo da estrada em volta dele.
            LakeLevel = float.MaxValue;
            for (int i = 0; i < count; i++)
                if (LakeDistance(Samples[i].Position.x, Samples[i].Position.z) < 2.2f)
                    LakeLevel = Mathf.Min(LakeLevel, Samples[i].Position.y - 1.6f);
        }

        /// <summary>Rampa de 24 m subindo devagar e 10 m descendo rápido: o carro decola no pico.</summary>
        static float Jump(float distance)
        {
            float h = 0f;
            for (int i = 0; i < JumpAt.Length; i++)
            {
                float d = distance - JumpAt[i];
                if (d > -26f && d <= 0f) { float t = 1f + d / 26f; h += JumpHeight[i] * t * t * (1.6f - 0.6f * t); }
                else if (d > 0f && d < 12f) h += JumpHeight[i] * (1f - Noise.SmoothStep(0f, 12f, d));
            }
            return h;
        }

        void SmoothHeights(int radius, int passes)
        {
            int count = Samples.Length;
            float[] h = new float[count];
            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 0; i < count; i++)
                {
                    float sum = 0f;
                    for (int k = -radius; k <= radius; k++) sum += Samples[(i + k + count) % count].Position.y;
                    h[i] = sum / (radius * 2 + 1);
                }
                for (int i = 0; i < count; i++) Samples[i].Position.y = h[i];
            }
        }

        /// <summary>Posição e direção a uma distância medida a partir do pórtico de largada.</summary>
        public Sample At(float distanceFromGate)
        {
            float d = Mathf.Repeat(distanceFromGate + StartOffset, Length) / Step;
            int i = (int)d % Samples.Length;
            int j = (i + 1) % Samples.Length;
            float t = d - Mathf.Floor(d);
            Sample s = Samples[i];
            s.Position += (Samples[j].Position - s.Position) * t;
            s.Forward = (s.Forward + (Samples[j].Forward - s.Forward) * t).normalized;
            s.Right = new Vector3(s.Forward.z, 0f, -s.Forward.x);
            s.Curvature += (Samples[j].Curvature - s.Curvature) * t;
            return s;
        }

        /// <summary>Projeta um ponto na estrada.</summary>
        /// <param name="distance">Distância ao longo da estrada a partir do pórtico, de 0 a Length.</param>
        /// <param name="lateral">Afastamento do centro, positivo para a direita.</param>
        /// <param name="roadHeight">Altura da estrada naquele ponto.</param>
        public void Project(float x, float z, out float distance, out float lateral, out float roadHeight)
        {
            const int stride = 8;
            int best = 0;
            float bestSq = float.MaxValue;
            for (int i = 0; i < Samples.Length; i += stride)
            {
                float sq = SqDistance(i, x, z);
                if (sq < bestSq) { bestSq = sq; best = i; }
            }
            int coarse = best;
            for (int k = -stride + 1; k < stride; k++)
            {
                int i = (coarse + k + Samples.Length) % Samples.Length;
                float sq = SqDistance(i, x, z);
                if (sq < bestSq) { bestSq = sq; best = i; }
            }

            Sample s = Samples[best];
            float dx = x - s.Position.x, dz = z - s.Position.z;
            float along = Mathf.Clamp(dx * s.Forward.x + dz * s.Forward.z, -Step, Step);
            float side = dx * s.Right.x + dz * s.Right.z;
            lateral = Mathf.Sqrt(Mathf.Max(0f, bestSq - along * along)) * (side < 0f ? -1f : 1f);
            distance = Mathf.Repeat(best * Step + along - StartOffset, Length);
            int next = (best + (along >= 0f ? 1 : Samples.Length - 1)) % Samples.Length;
            roadHeight = s.Position.y + (Samples[next].Position.y - s.Position.y) * Mathf.Abs(along) / Step;
        }

        /// <summary>Altura do terreno fora da estrada. Perto dela o terreno afunda, porque a malha da estrada cobre o vão.</summary>
        public float TerrainHeight(float x, float z, out float lateral)
        {
            float distance, road;
            Project(x, z, out distance, out lateral, out road);
            float d = Mathf.Abs(lateral);
            float natural = BaseHeight(x, z)
                + Noise.SmoothStep(60f, 190f, d) * (18f + 15f * Noise.Smooth(x / 90f + 9f, z / 90f))
                + 0.35f * Noise.Smooth(x / 17f, z / 17f);
            float shoulder = road + 0.35f + 0.3f * Noise.Smooth(x / 9f, z / 9f);
            float h = shoulder + (natural - shoulder) * Noise.SmoothStep(14f, 62f, d);

            float lake = LakeDistance(x, z);
            if (lake < 2f)
            {
                h = Mathf.Max(h, LakeLevel + 0.9f * Mathf.Clamp(lake - 0.9f, 0f, 0.4f) / 0.4f);
                h = LakeLevel - 1.6f + (h - LakeLevel + 1.6f) * Noise.SmoothStep(0.72f, 1.16f, lake);
            }
            return h - 1.5f * (1f - Noise.SmoothStep(7f, 11.5f, d));
        }

        /// <summary>Distância normalizada ao centro do lago, com margem irregular: menor que 1 = dentro dele.</summary>
        public static float LakeDistance(float x, float z)
        {
            float dx = (x - LakeCenter.x) / LakeRadius.x, dz = (z - LakeCenter.y) / LakeRadius.y;
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            return r * (1f + 0.13f * Noise.Smooth(x / 24f + 40f, z / 24f));
        }

        /// <summary>Quanto de gelo aparece na estrada, de 0 a 1. O shader e a física usam a mesma função.</summary>
        public static float RoadIce(float distance, float lateral)
        {
            float n = Noise.Smooth(distance / 21f + 5f, lateral / 5f + 2f) * 0.7f + Noise.Smooth(distance / 6f, lateral / 2.5f) * 0.3f;
            return Noise.SmoothStep(0.22f, 0.42f, n) * (1f - Noise.SmoothStep(4.5f, 6f, Mathf.Abs(lateral)));
        }

        public Surface SurfaceAt(float distance, float lateral, float x, float z)
        {
            if (Mathf.Abs(lateral) <= RoadHalfWidth + 0.6f) return RoadIce(distance, lateral) > 0.5f ? Surface.Ice : Surface.PackedSnow;
            return LakeDistance(x, z) < 0.93f ? Surface.Ice : Surface.DeepSnow;
        }

        /// <summary>Perfil da estrada: pista levemente abaulada, trilhas gastas e barranco de neve na borda.</summary>
        public static float RoadProfile(float lateral)
        {
            float d = Mathf.Abs(lateral);
            float crown = -0.012f * Mathf.Min(d, RoadHalfWidth);
            float berm = 0.72f * Noise.SmoothStep(6f, 8.3f, d) - 2.7f * Noise.SmoothStep(9.1f, RoadMeshHalfWidth, d);
            return crown + berm;
        }

        static float BaseHeight(float x, float z)
        {
            return 13f * Noise.Smooth(x / 210f + 3.7f, z / 210f + 1.3f) + 4f * Noise.Smooth(x / 75f, z / 75f);
        }

        float SqDistance(int i, float x, float z)
        {
            float dx = x - Samples[i].Position.x, dz = z - Samples[i].Position.z;
            return dx * dx + dz * dz;
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        static Vector2 CatmullRom(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
        }
    }
}
