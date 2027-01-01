using UnityEngine;

namespace RallyCar
{
    /// <summary>Checkpoints, balizas e placas de curva. Cada pedaço da estrada tem a sua malha, para sumir quando sai da tela.</summary>
    public static class Signs
    {
        static readonly Color Red = new Color(0.72f, 0.05f, 0.04f, 1f), White = new Color(0.88f, 0.88f, 0.86f, 1f), Black = new Color(0.03f, 0.03f, 0.035f, 1f),
                              Orange = new Color(0.95f, 0.30f, 0.03f, 1f), Steel = new Color(0.42f, 0.44f, 0.47f, 1f), Blue = new Color(0.05f, 0.18f, 0.55f, 1f);

        /// <summary>Checkpoint de número "index": o último checkpoint é a própria largada.</summary>
        public static MeshBuilder GateMesh(TrackLayout track, int index)
        {
            MeshBuilder m = new MeshBuilder { Uv = Vector2.one * -1f };
            bool start = index == track.Checkpoints.Length - 1;
            Gate(m, track, start ? 0f : track.Checkpoints[index], start ? "RALLY CAR" : (index + 1).ToString(), start ? Red : Blue);
            return m.Smoothed(30f);
        }

        /// <summary>Balizas a cada 24 m e setas do lado de fora das curvas fechadas, entre duas distâncias. Todas caem quando um carro bate.</summary>
        public static MeshBuilder Roadside(TrackLayout track, float from, float to, System.Collections.Generic.List<Breakable> weak = null)
        {
            MeshBuilder m = new MeshBuilder { Uv = Vector2.one * -1f };
            for (float d = Mathf.Ceil((from - 12f) / 24f) * 24f + 12f; d < to; d += 24f)
            {
                RoadPath.Sample s = track.At(d);
                if (track.CityDistance(s.Position.x, s.Position.z) < 12f) continue; // a cidade tem postes
                for (int side = -1; side <= 1; side += 2)
                {
                    if (weak != null) m.Id = weak.Count + 1;
                    Vector3 b = PostAt(track, d, side, m);
                    if (weak == null) continue;
                    Breakable k = new Breakable { From = Breakable.Source.Post, How = Breakable.Way.Fling, Mass = 4f, Along = d, Side = side, Position = b };
                    k.Boxes.Add(new Props.Solid { Center = b + Vector3.up * 0.7f, Size = new Vector3(0.12f, 1.4f, 0.12f) });
                    Props.Enroll(weak, k);
                }
            }
            float next = from;
            for (float d = Mathf.Ceil(from / 6f) * 6f; d < to; d += 6f)
            {
                RoadPath.Sample s = track.At(d);
                if (d < next || Mathf.Abs(s.Curvature) < 1f / 62f || track.CityDistance(s.Position.x, s.Position.z) < 12f) continue;
                next = d + 14f;
                if (weak != null) m.Id = weak.Count + 1;
                Vector3 b = ChevronAt(track, d, m), look = Looks(s);
                if (weak == null) continue;
                Breakable k = new Breakable { From = Breakable.Source.Chevron, How = Breakable.Way.Fling, Mass = 18f, Along = d, Side = s.Curvature > 0f ? 1 : 0, Position = b, Yaw = Mathf.Atan2(look.x, look.z) };
                k.Boxes.Add(new Props.Solid { Center = b + Vector3.up * 0.8f, Size = new Vector3(1.4f, 1.5f, 0.15f), Yaw = Mathf.Atan2(look.x, look.z) });
                Props.Enroll(weak, k);
            }
            m.Id = 0;
            return m.Smoothed(30f);
        }

        public static Vector3 PostAt(TrackLayout track, float d, int side, MeshBuilder m)
        {
            RoadPath.Sample s = track.At(d);
            Vector3 b = s.Position + s.Right * track.Out(side * 8.3f) + Vector3.up * Mathf.Min(0.4f, track.Map.Berm * 0.55f);
            m.Cylinder(b, b + Vector3.up * 1.25f, 0.035f, 0.03f, 4, Orange, Orange);
            m.Cylinder(b + Vector3.up * 1.25f, b + Vector3.up * 1.5f, 0.037f, 0.037f, 4, White, White);
            return b;
        }

        /// <summary>Para onde a seta olha: quem chega na curva.</summary>
        static Vector3 Looks(RoadPath.Sample s) { return (s.Forward * -0.8f + s.Right * (Mathf.Sign(s.Curvature) * 0.6f)).normalized; }

        public static Vector3 ChevronAt(TrackLayout track, float d, MeshBuilder m)
        {
            RoadPath.Sample s = track.At(d);
            Vector3 b = s.Position + s.Right * track.Out(-Mathf.Sign(s.Curvature) * 9.6f) + Vector3.up * 0.4f;
            Chevron(m, b, Looks(s), Mathf.Sign(s.Curvature));
            return b;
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

        /// <summary>Bandeira de pena: mastro que se curva no alto e tecido para o lado de fora, com setas.</summary>
        static void Feather(MeshBuilder m, Vector3 b, Vector3 away, Vector3 fwd, float tall, Color low, Color high, bool number = false)
        {
            const int cuts = 14;
            Vector3[] pole = new Vector3[cuts + 1], edge = new Vector3[cuts + 1];
            float wide = tall * 0.21f;
            for (int k = 0; k <= cuts; k++)
            {
                float t = k / (float)cuts, bend = Mathf.Pow(Mathf.Clamp01((t - 0.62f) / 0.38f), 2f);
                // Ondinha do vento parada no tecido.
                Vector3 ripple = fwd * (0.05f * Mathf.Sin(t * 13f));
                pole[k] = b + Vector3.up * (tall * (t - 0.10f * bend)) + away * (wide * 0.95f * bend);
                edge[k] = b + Vector3.up * (tall * (0.09f + 0.81f * t)) + away * (wide * (0.92f + 0.12f * Mathf.Sin(t * 3f)) * Mathf.Min(1f, 0.55f + t * 3f)) + ripple;
            }
            m.Uv = Vector2.one * -1f;
            m.Tube(pole, 0.035f, 6, Black, false);
            m.Cylinder(b - Vector3.up * 0.3f, b + Vector3.up * 0.12f, 0.30f, 0.22f, 10, Black, Black);
            for (int k = 1; k < cuts; k++)
            {
                float t = k / (float)cuts;
                Color tone = Color.Lerp(low, high, t);
                m.Uv = Props.Glow(0.85f);
                m.Facing(pole[k], edge[k], edge[k + 1], pole[k + 1], fwd * -1f, tone);
                m.Facing(pole[k] + fwd * 0.02f, edge[k] + fwd * 0.02f, edge[k + 1] + fwd * 0.02f, pole[k + 1] + fwd * 0.02f, fwd, tone);
                // Borda clara, que se vê de longe.
                m.Uv = Props.Glow(2.2f);
                Vector3 rim = away * 0.055f;
                m.Facing(edge[k] - fwd * 0.015f, edge[k] + rim - fwd * 0.015f, edge[k + 1] + rim - fwd * 0.015f, edge[k + 1] - fwd * 0.015f, fwd * -1f, White);
                m.Facing(edge[k] + fwd * 0.035f, edge[k] + rim + fwd * 0.035f, edge[k + 1] + rim + fwd * 0.035f, edge[k + 1] + fwd * 0.035f, fwd, White);
                if (k % 3 != 1 || k > cuts - 3 || number && k == 7) continue;
                // Seta em V apontando para dentro da pista.
                for (int way = -1; way <= 1; way += 2)
                {
                    Vector3 c = Vector3.Lerp(pole[k], edge[k], 0.5f) + fwd * (way * 0.04f + 0.01f) + Vector3.up * 0.1f, tip = away * (-wide * 0.30f), rise = Vector3.up * (wide * 0.30f), fat = away * (wide * 0.22f);
                    m.Facing(c + tip, c + tip + fat, c + rise - tip * 0.3f + fat, c + rise - tip * 0.3f, fwd * way, White);
                    m.Facing(c + tip, c + tip + fat, c - rise - tip * 0.3f + fat, c - rise - tip * 0.3f, fwd * way, White);
                }
            }
            m.Uv = Vector2.one * -1f;
        }

        /// <summary>
        /// Checkpoint: bandeiras altas dos dois lados, com luz própria, e uma faixa acesa no asfalto. Nada disso tem colisão:
        /// dá para passar por cima. A largada ganha bandeiras maiores e um tecido com o nome lá no alto.
        /// </summary>
        static void Gate(MeshBuilder m, TrackLayout track, float distance, string text, Color color)
        {
            RoadPath.Sample s = track.At(distance);
            Vector3 right = s.Right, up = Vector3.up, fwd = s.Forward;
            bool start = distance == 0f;
            Color hot = start ? new Color(1f, 0.30f, 0.05f, 1f) : new Color(0.95f, 0.06f, 0.42f, 1f), cool = start ? new Color(1f, 0.72f, 0.08f, 1f) : new Color(0.10f, 0.62f, 1f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = track.Out(side * (start ? 7.6f : 7.0f));
                Vector3 b = s.Position + right * edge + up * (track.RoadProfile(7.4f) - 0.05f), away = right * side;
                Feather(m, b, away, fwd, start ? 7.2f : 5.4f, hot, cool, !start);
                Feather(m, b + away * 1.35f + fwd * 1.6f, away, fwd, start ? 5.6f : 4.1f, cool, hot);
                if (start) Feather(m, b + away * 2.6f + fwd * 3.2f, away, fwd, 4.4f, hot, cool);
                // Número na bandeira da frente, dos dois lados do tecido.
                if (!start)
                    for (int way = -1; way <= 1; way += 2)
                    {
                        m.Uv = Props.Glow(1.5f);
                        StrokeText.Write(m, text, b + away * 0.52f + up * 2.6f + fwd * (way * 0.07f), right * -way, up, 0.075f, White);
                    }
            }
            m.Uv = Props.Glow(1.4f);
            // Faixa de luz de um lado ao outro da pista, com setas apontando para a frente.
            for (int k = -10; k < 10; k++)
            {
                float a = track.Out(k * 0.6f), c = track.Out((k + 1) * 0.6f), y0 = track.RoadProfile(k * 0.6f) + 0.014f, y1 = track.RoadProfile((k + 1) * 0.6f) + 0.014f;
                if (start) continue;
                Color tone = Color.Lerp(hot, cool, (k + 10) / 19f);
                m.Quad(s.Position + right * a + up * y0 - fwd * 0.09f, s.Position + right * a + up * y0 + fwd * 0.09f, s.Position + right * c + up * y1 + fwd * 0.09f, s.Position + right * c + up * y1 - fwd * 0.09f, tone);
            }
            if (!start) { m.Uv = Vector2.one * -1f; return; }
            // Tecido esticado entre dois mastros, fora do caminho.
            float half = track.Out(8.4f);
            for (int side = -1; side <= 1; side += 2) { m.Uv = Vector2.one * -1f; m.Cylinder(s.Position + right * (side * half) - up * 0.4f, s.Position + right * (side * half) + up * 7.3f, 0.09f, 0.06f, 8, Steel, Steel); }
            const int cuts = 18;
            for (int k = 0; k < cuts; k++)
            {
                float u0 = k * 2f / cuts - 1f, u1 = (k + 1) * 2f / cuts - 1f, sag0 = 0.35f * (1f - u0 * u0), sag1 = 0.35f * (1f - u1 * u1);
                Vector3 p0 = s.Position + right * (u0 * half) + up * (7.1f - sag0), p1 = s.Position + right * (u1 * half) + up * (7.1f - sag1), low = up * -1.5f;
                Color tone = Color.Lerp(new Color(0.55f, 0.02f, 0.03f, 1f), color, 0.5f + 0.5f * Mathf.Sin(k * 0.9f));
                m.Uv = Props.Glow(0.55f);
                m.Facing(p0, p1, p1 + low, p0 + low, fwd * -1f, tone);
                m.Facing(p0 + fwd * 0.04f, p1 + fwd * 0.04f, p1 + low + fwd * 0.04f, p0 + low + fwd * 0.04f, fwd, tone);
                m.Uv = Props.Glow(1.8f);
                foreach (float e in new[] { 0f, -1.5f }) m.Box((p0 + p1) * 0.5f + up * e + fwd * 0.02f, new Vector3((p1 - p0).magnitude * 1.01f, 0.07f, 0.07f), (p1 - p0).normalized, up, fwd, cool);
            }
            m.Uv = Props.Glow(1.6f);
            StrokeText.Write(m, text, s.Position + up * 6.02f - fwd * 0.04f, right, up, 0.1f, White);
            StrokeText.Write(m, text, s.Position + up * 6.02f + fwd * 0.08f, right * -1f, up, 0.1f, White);
            m.Uv = Vector2.one * -1f;
            // Linha quadriculada no chão da largada.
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
