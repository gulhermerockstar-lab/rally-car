using UnityEngine;

namespace RallyCar
{
    /// <summary>Pórticos, balizas e placas de curva. Cada pedaço da estrada tem a sua malha, para sumir quando sai da tela.</summary>
    public static class Signs
    {
        public const float GateHalfWidth = 8.6f; // torres dos pórticos, para fora da pista
        static readonly Color Red = new Color(0.72f, 0.05f, 0.04f, 1f), White = new Color(0.88f, 0.88f, 0.86f, 1f), Black = new Color(0.03f, 0.03f, 0.035f, 1f),
                              Orange = new Color(0.95f, 0.30f, 0.03f, 1f), Steel = new Color(0.42f, 0.44f, 0.47f, 1f), Blue = new Color(0.05f, 0.18f, 0.55f, 1f);

        /// <summary>Pórtico de número "index": o último checkpoint é a própria largada.</summary>
        public static MeshBuilder GateMesh(TrackLayout track, int index)
        {
            MeshBuilder m = new MeshBuilder();
            bool start = index == track.Checkpoints.Length - 1;
            Gate(m, track, start ? 0f : track.Checkpoints[index], start ? "RALLY CAR" : "CHECK " + (index + 1), start ? Red : Blue);
            return m.Smoothed(30f);
        }

        /// <summary>Balizas a cada 24 m e setas do lado de fora das curvas fechadas, entre duas distâncias.</summary>
        public static MeshBuilder Roadside(TrackLayout track, float from, float to)
        {
            MeshBuilder m = new MeshBuilder();
            for (float d = Mathf.Ceil((from - 12f) / 24f) * 24f + 12f; d < to; d += 24f)
            {
                RoadPath.Sample s = track.At(d);
                if (track.CityDistance(s.Position.x, s.Position.z) < 12f) continue; // a cidade tem postes
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 b = s.Position + s.Right * (side * 8.3f) + Vector3.up * Mathf.Min(0.4f, track.Map.Berm * 0.55f);
                    m.Cylinder(b, b + Vector3.up * 1.25f, 0.035f, 0.03f, 4, Orange, Orange);
                    m.Cylinder(b + Vector3.up * 1.25f, b + Vector3.up * 1.5f, 0.037f, 0.037f, 4, White, White);
                }
            }
            float next = from;
            for (float d = Mathf.Ceil(from / 6f) * 6f; d < to; d += 6f)
            {
                RoadPath.Sample s = track.At(d);
                if (d < next || Mathf.Abs(s.Curvature) < 1f / 62f || track.CityDistance(s.Position.x, s.Position.z) < 12f) continue;
                next = d + 14f;
                float outside = -Mathf.Sign(s.Curvature);
                Vector3 b = s.Position + s.Right * (outside * 9.6f) + Vector3.up * 0.4f;
                Vector3 facing = (s.Forward * -0.8f - s.Right * (outside * 0.6f)).normalized; // olha para quem chega
                Chevron(m, b, facing, Mathf.Sign(s.Curvature));
            }
            return m.Smoothed(30f);
        }

        /// <param name="turn">+1 = seta para a direita de quem chega, -1 = para a esquerda.</param>
        static void Chevron(MeshBuilder m, Vector3 b, Vector3 facing, float turn)
        {
            // "right" é a direita de quem olha a placa de frente.
            Vector3 right = Vector3.Cross(Vector3.up, -facing);
            m.Cylinder(b - right * 0.55f, b - right * 0.55f + Vector3.up * 1.5f, 0.03f, 0.03f, 5, Steel, Steel);
            m.Cylinder(b + right * 0.55f, b + right * 0.55f + Vector3.up * 1.5f, 0.03f, 0.03f, 5, Steel, Steel);
            Vector3 c = b + Vector3.up * 1.15f;
            m.Box(c - facing * 0.03f, new Vector3(1.5f, 0.75f, 0.04f), right, Vector3.up, -facing, Red);
            for (int k = -1; k <= 1; k++)
            {
                Vector3 o = c + right * (k * 0.45f);
                Vector3 tip = right * (0.16f * turn), up = Vector3.up * 0.3f, w = right * 0.16f, f = facing * 0.004f;
                Quad2(m, o - tip + up + f, o + tip + f, w);
                Quad2(m, o + tip + f, o - tip - up + f, w);
            }
        }

        static void Quad2(MeshBuilder m, Vector3 top, Vector3 bottom, Vector3 width)
        {
            m.Quad(top - width * 0.5f, top + width * 0.5f, bottom + width * 0.5f, bottom - width * 0.5f, White);
        }

        static void Gate(MeshBuilder m, TrackLayout track, float distance, string text, Color color)
        {
            RoadPath.Sample s = track.At(distance);
            Vector3 right = s.Right, up = Vector3.up, fwd = s.Forward;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 b = s.Position + right * (side * GateHalfWidth);
                // Torre treliçada.
                for (int k = 0; k < 4; k++)
                {
                    Vector3 o = right * (k % 2 == 0 ? -0.28f : 0.28f) + fwd * (k < 2 ? -0.28f : 0.28f);
                    m.Cylinder(b + o, b + o + up * 6.4f, 0.045f, 0.045f, 5, Steel, Steel);
                }
                for (int k = 0; k < 8; k++)
                {
                    float y = 0.4f + k * 0.75f, flip = k % 2 == 0 ? 1f : -1f;
                    m.Cylinder(b + right * (0.28f * flip) - fwd * 0.28f + up * y, b - right * (0.28f * flip) - fwd * 0.28f + up * (y + 0.75f), 0.025f, 0.025f, 4, Steel, Steel);
                    m.Cylinder(b + right * (0.28f * flip) + fwd * 0.28f + up * y, b - right * (0.28f * flip) + fwd * 0.28f + up * (y + 0.75f), 0.025f, 0.025f, 4, Steel, Steel);
                }
                m.Box(b + up * 0.7f, new Vector3(1.1f, 1.4f, 1.1f), right, up, fwd, color);
            }
            Vector3 c = s.Position + up * 5.6f;
            m.Box(c, new Vector3(17.9f, 1.55f, 0.5f), right, up, fwd, color);
            m.Box(c + up * 0.83f, new Vector3(17.9f, 0.1f, 0.54f), right, up, fwd, White);
            m.Box(c - up * 0.83f, new Vector3(17.9f, 0.1f, 0.54f), right, up, fwd, White);
            StrokeText.Write(m, text, c - fwd * 0.262f, right, up, 0.105f, White);
            StrokeText.Write(m, text, c + fwd * 0.262f, right * -1f, up, 0.105f, White);
            // Linha quadriculada no chão da largada.
            if (distance != 0f) return;
            for (int i = 0; i < 24; i++)
            {
                for (int j = 0; j < 3; j++)
                {
                    float x = -6f + i * 0.5f;
                    Vector3 o = s.Position + right * (x + 0.25f) + fwd * (j * 0.5f) + up * (track.RoadProfile(x + 0.25f) + 0.012f);
                    m.Quad(o - right * 0.25f - fwd * 0.25f, o - right * 0.25f + fwd * 0.25f, o + right * 0.25f + fwd * 0.25f, o + right * 0.25f - fwd * 0.25f, (i + j) % 2 == 0 ? Black : White);
                }
            }
        }
    }
}
