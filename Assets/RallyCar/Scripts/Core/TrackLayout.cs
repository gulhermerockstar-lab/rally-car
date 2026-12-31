using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>The closed rally stage: an evenly sampled spline plus the snow height field around it.</summary>
    public class TrackLayout
    {
        public struct Sample
        {
            public Vector3 Position;
            public Vector3 Forward;  // horizontal
            public Vector3 Right;    // horizontal
            public float Curvature;  // 1/m, positive turns right
        }

        public const float RoadHalfWidth = 5f;
        public const float BankWidth = 2.2f;
        public const float StartOffset = 24f;  // the start/finish gate
        const float Spacing = 4f;

        // Hand-drawn stage: fast start, forest esses, two hairpins and a flat-out ridge.
        static readonly Vector2[] Controls =
        {
            V(0, 0), V(0, 130), V(18, 250), V(90, 340), V(205, 345), V(275, 265), V(235, 165), V(290, 80),
            V(395, 95), V(455, 205), V(425, 330), V(490, 440), V(620, 435), V(690, 325), V(640, 205), V(670, 80),
            V(625, -45), V(510, -75), V(400, -20), V(290, -45), V(230, -150), V(110, -200), V(15, -125)
        };

        public readonly Sample[] Samples;
        public readonly float Length;
        public readonly float Step;
        public readonly float[] Checkpoints; // distance from the gate

        public TrackLayout()
        {
            List<Vector2> dense = new List<Vector2>();
            int n = Controls.Length;
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < 64; k++)
                {
                    dense.Add(CatmullRom(Controls[(i + n - 1) % n], Controls[i], Controls[(i + 1) % n], Controls[(i + 2) % n], k / 64f));
                }
            }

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

            SmoothHeights(10, 3);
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
                Vector3 a = Samples[(i + count - 2) % count].Forward, b = Samples[(i + 2) % count].Forward;
                float turn = Mathf.Asin(Mathf.Clamp(b.x * a.z - b.z * a.x, -1f, 1f));
                Samples[i].Curvature = turn / (4f * Step);
            }

            Checkpoints = new float[6];
            for (int i = 0; i < Checkpoints.Length; i++) Checkpoints[i] = Length * (i + 1) / Checkpoints.Length;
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

        /// <summary>Position and direction at a distance measured from the start gate.</summary>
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
            return s;
        }

        /// <summary>Projects a point onto the road.</summary>
        /// <param name="distance">Distance along the road from the start gate, 0..Length.</param>
        /// <param name="lateral">Signed offset from the centre line, positive to the right.</param>
        /// <param name="roadHeight">Road height at that point.</param>
        public void Project(float x, float z, out float distance, out float lateral, out float roadHeight)
        {
            int best = 0;
            float bestSq = float.MaxValue;
            const int stride = 4;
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

        /// <summary>Terrain height away from the road. The terrain dips under the road mesh, which covers it.</summary>
        public float TerrainHeight(float x, float z, out float lateral)
        {
            float distance, road;
            Project(x, z, out distance, out lateral, out road);
            float d = Mathf.Abs(lateral);
            float natural = BaseHeight(x, z) + Noise.SmoothStep(50f, 170f, d) * (16f + 14f * Noise.Smooth(x / 90f + 9f, z / 90f));
            float shoulder = road + 0.45f + 0.35f * Noise.Smooth(x / 9f, z / 9f);
            float h = shoulder + (natural - shoulder) * Noise.SmoothStep(13f, 60f, d);
            return h - 1.3f * (1f - Noise.SmoothStep(7f, 12.5f, d));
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
