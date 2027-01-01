using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Interior dos carros: painel com mostradores, console, bancos, forros, colunas, teto, retrovisor, volante e piloto.
    /// Sai das mesmas medidas da carroceria e muda com o tipo do carro. Aparece pelos vidros e na câmera de dentro.
    /// Os forros olham para dentro e têm janelas recortadas pelo shader (material Lining), iguais às da lataria.
    /// </summary>
    public partial class CarMeshes
    {
        /// <summary>Materiais que só o interior usa: forro com janelas recortadas, mostradores, espelho, tela e costura de couro.</summary>
        public const float Lining = 9f, Gauges = 10f, Mirror = 11f, Screen = 12f, Leather = 13f;

        public enum Cabins { Race, Street, Sport, Luxury, Utility, Classic }

        /// <summary>Que tipo de interior o carro tem.</summary>
        public static Cabins CabinOf(CarSpec s)
        {
            if (s.Round || s.Round4 > 0f && !s.Boxy) return Cabins.Classic;
            if (s.Open || !s.Street) return Cabins.Race;
            if (s.Key == "madame" || s.Key == "quadradao" || s.Key == "patraofino" || s.Key == "touroalto") return Cabins.Luxury;
            if (s.Boxy) return Cabins.Utility;
            return s.Low || s.Grip >= 1.08f ? Cabins.Sport : Cabins.Street;
        }

        /// <summary>Olho do piloto: um palmo acima da linha do vidro mesmo nos carros baixos, sem encostar no teto.</summary>
        public static Vector3 Eye(CarSpec s)
        {
            Vector3 e = s.DriverEye;
            float belt = s.Cabin[6] + s.Lift, roof = s.Cabin[7] + s.Lift;
            e.y = Mathf.Min(Mathf.Max(e.y, belt + 0.145f), roof - 0.135f);
            // Teto baixo: o rosto vai para perto do para-brisa, senão metade da tela seria teto.
            if (!s.Open) e.z = s.Cabin[3] - Mathf.Clamp((roof - 0.05f - e.y) * 2.5f, 0.22f, 0.44f);
            e.x = -Mathf.Min(0.36f, s.Cabin[2] - 0.35f);
            return e;
        }

        /// <summary>Centro do volante.</summary>
        public static Vector3 WheelPivot(CarSpec s) { return Eye(s) + new Vector3(0f, -0.225f, 0.56f); }

        /// <summary>Cores de dentro: painel, estofado, detalhe e forro.</summary>
        struct Tones { public Color Dash, Seat, Seam, Roof; }

        static Color G(float r, float g, float b) { return new Color(r, g, b, 1f); }

        Tones Colors()
        {
            Color dark = G(0.25f, 0.25f, 0.265f), pale = G(0.62f, 0.61f, 0.58f), black = G(0.25f, 0.25f, 0.26f);
            Tones t = new Tones { Dash = dark, Seat = G(0.31f, 0.31f, 0.325f), Seam = G(0.72f, 0.10f, 0.08f), Roof = pale };
            switch (spec.Key)
            {
                case "madame": t.Seat = G(0.70f, 0.56f, 0.42f); t.Seam = G(0.85f, 0.75f, 0.60f); break;
                case "quadradao": t.Seat = G(0.50f, 0.19f, 0.15f); t.Seam = G(0.80f, 0.55f, 0.45f); t.Roof = black; break;
                case "patraofino": t.Seat = G(0.52f, 0.33f, 0.20f); t.Seam = G(0.80f, 0.66f, 0.48f); break;
                case "touroalto": t.Seat = G(0.20f, 0.20f, 0.21f); t.Seam = G(0.88f, 0.66f, 0.10f); t.Roof = black; break;
                case "classico": t.Seat = G(0.52f, 0.34f, 0.22f); t.Seam = G(0.78f, 0.68f, 0.52f); break;
                case "vovozinho": t.Seat = G(0.48f, 0.13f, 0.11f); t.Seam = G(0.86f, 0.84f, 0.78f); break;
                case "familia": case "sedanovo": t.Seat = G(0.42f, 0.42f, 0.43f); t.Seam = G(0.60f, 0.60f, 0.62f); break;
                case "carregatudo": case "bichao": t.Seat = G(0.38f, 0.32f, 0.26f); t.Seam = G(0.66f, 0.56f, 0.44f); break;
            }
            if (style == Cabins.Race || style == Cabins.Sport) t.Roof = black;
            return t;
        }

        Cabins style;
        Tones trim;
        Vector3 eye, pivot;
        float floorY, halfIn, rearZ;

        /// <summary>Seções arredondadas (superelipse) ligadas uma na outra: bancos, encostos, punhos. "u" e "v" são os meios lados.</summary>
        static void Loft(MeshBuilder m, Vector3[] centers, Vector2[] sizes, Vector3 right, Vector3 up, float square, int n, Color color)
        {
            int last = centers.Length - 1;
            for (int k = 0; k <= last; k++)
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Around(centers[k], sizes[k], right, up, square, i, n), b = Around(centers[k], sizes[k], right, up, square, i + 1, n);
                    Vector3 mid = (a + b) * 0.5f;
                    if (k < last) m.Facing(a, b, Around(centers[k + 1], sizes[k + 1], right, up, square, i + 1, n), Around(centers[k + 1], sizes[k + 1], right, up, square, i, n), mid - centers[k], color);
                    if (k == 0 || k == last) m.Facing(centers[k], a, b, centers[k], k == 0 ? centers[0] - centers[1] : centers[last] - centers[last - 1], color);
                }
        }

        static Vector3 Around(Vector3 center, Vector2 size, Vector3 right, Vector3 up, float square, int i, int n)
        {
            float a = 2f * Mathf.PI * (i + 0.5f) / n, c = Mathf.Cos(a), s = Mathf.Sin(a), k = 1f / square;
            return center + right * (Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), k) * size.x) + up * (Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), k) * size.y);
        }

        /// <summary>Caixa de quinas macias, deitada ao longo de Z.</summary>
        static void Soft(MeshBuilder m, Vector3 center, Vector3 size, Color color, int n = 12)
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.45f;
            Loft(m, new[] { center - P(0f, 0f, h.z), center - P(0f, 0f, h.z - r), center + P(0f, 0f, h.z - r), center + P(0f, 0f, h.z) },
                 new[] { new Vector2(h.x - r, h.y - r), new Vector2(h.x, h.y), new Vector2(h.x, h.y), new Vector2(h.x - r, h.y - r) }, Vector3.right, Vector3.up, 3.2f, n, color);
        }

        /// <summary>Painel, bancos, forros, colunas, teto e acessórios.</summary>
        public MeshBuilder Interior()
        {
            MeshBuilder m = new MeshBuilder();
            style = CabinOf(spec);
            trim = Colors();
            eye = Eye(spec);
            pivot = WheelPivot(spec);
            floorY = Mathf.Max(0.265f + spec.Lift, KeyAt(0f)[1] + 0.05f);
            halfIn = spec.Open ? w0 * 0.80f : w0 - (spec.Model != null ? 0.075f : 0.035f);
            bool two = spec.Low || spec.RearEngine || spec.Open;
            rearZ = spec.Bed ? r0 + 0.07f : two ? Mathf.Max(eye.z - 0.62f, r0 + 0.1f) : Mathf.Max(Mathf.Min(eye.z - 1.28f, r1 + 0.05f), RearAxle - 0.30f);
            Dashboard(m);
            Cluster(m);
            Console(m);
            if (!spec.Open)
            {
                Doors(m);
                Lined(m);
                Behind(m, two);
                Overhead(m);
                Seat(m, eye.x, false);
                Seat(m, -eye.x, true);
                if (style == Cabins.Race) RollCage(m);
                else if (!two && eye.z - 0.62f > rearZ) Bench(m);
            }
            // O teto do modelo pronto é mais curvo que as medidas dele: tudo que fica lá em cima desce um pouco.
            for (int i = 0; spec.Model != null && i < m.Vertices.Count; i++) { Vector3 v = m.Vertices[i]; v.y -= 0.055f * Noise.SmoothStep(BeltY + 0.22f, RoofY - 0.03f, v.y); m.Vertices[i] = v; }
            return m.Smoothed(38f);
        }

        // ------------------------------------------------------------ painel
        /// <summary>Altura do alto do painel: cobre a chapa que existe embaixo do para-brisa.</summary>
        float DashTop(float x, float z)
        {
            float top = Mathf.Min(BeltY + 0.004f, eye.y - 0.19f);
            if (spec.Open) return pivot.y - 0.055f;
            float lid = LidPoint(KeyAt(z), Mathf.Clamp(x / (KeyAt(z)[3] * 0.86f), -1f, 1f)).y + 0.012f;
            return Mathf.Lerp(top, Mathf.Max(top, lid), Noise.SmoothStep(f0 - 0.42f, f0 - 0.29f, z));
        }

        /// <summary>Até onde dá para ir para a frente (ou para trás) nesta largura sem furar a lataria: os cantos da cabine são redondos.</summary>
        float Reach(float x, float z, bool ahead)
        {
            if (spec.Open) return z;
            float front, rear, width, e = spec.Boxy ? 0.24f : spec.Round ? 0.46f : 0.36f;
            // A chapa embaixo do vidro sobe acima da cintura em alguns carros, e lá a cabine já é mais estreita.
            float high = LidPoint(KeyAt(z), Mathf.Clamp(x / (KeyAt(z)[3] * 0.86f), -1f, 1f)).y + 0.02f;
            CabinSize(Mathf.Clamp((high - BeltY + 0.03f) / (RoofY - BeltY + 0.03f), 0.04f, 0.6f), out front, out rear, out width);
            float round = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Clamp01((Mathf.Abs(x) + 0.02f) / width), 2f / e)), e * 0.5f), mid = (front + rear) * 0.5f, half = (front - rear) * 0.5f;
            return ahead ? Mathf.Min(z, mid + half * round - 0.028f) : Mathf.Max(z, mid - half * round + 0.028f);
        }

        /// <summary>Um centímetro embaixo da chapa do capô ou da tampa.</summary>
        Vector3 Tuck(float x, float z) { return P(x * 0.97f, LidPoint(KeyAt(z), Mathf.Clamp(x / (KeyAt(z)[3] * 0.86f), -1f, 1f)).y - 0.012f, z); }

        float DashZ { get { return pivot.z + 0.15f; } }

        void Dashboard(MeshBuilder m)
        {
            float back = DashZ, front = Mathf.Max(f0 - 0.012f, back + 0.16f), w = halfIn;
            int cols = 20;
            bool soft = style == Cabins.Luxury || style == Cabins.Classic;
            // Perfil do para-brisa até os pés: cada linha é (z, y abaixo do alto do painel).
            float[] pz = { front, Mathf.Lerp(front, back, 0.33f), Mathf.Lerp(front, back, 0.66f), back + 0.035f, back + 0.008f, back, back + 0.006f, back + 0.014f, back + 0.014f, back + 0.022f, back + 0.060f, back + 0.16f, back + 0.20f };
            float[] py = { 0f, 0f, 0f, 0f, -0.010f, -0.030f, -0.062f, -0.068f, -0.118f, -0.126f, -0.235f, -0.30f, -0.48f };
            for (int k = 0; k < pz.Length - 1; k++)
            {
                bool band = k == 7;
                for (int c = 0; c < cols; c++)
                {
                    float x0 = Mathf.Lerp(-w, w, c / (float)cols), x1 = Mathf.Lerp(-w, w, (c + 1f) / cols);
                    Color tone = trim.Dash;
                    Set(m, 0f, Leather);
                    // Faixa de acabamento: tinta do carro, madeira, alumínio ou fibra.
                    if (band)
                    {
                        if (style == Cabins.Race) { Set(m, 0f, Metal); tone = G(0.10f, 0.10f, 0.105f); }
                        else if (style == Cabins.Classic) { if (spec.Key == "vovozinho") Set(m, 1f, Paint); else Set(m, 0f, Metal); tone = spec.Key == "vovozinho" ? White : G(0.34f, 0.19f, 0.09f); }
                        else if (style == Cabins.Luxury) { Set(m, 0f, Metal); tone = G(0.36f, 0.22f, 0.13f); }
                        else { Set(m, 0f, Metal); tone = G(0.46f, 0.47f, 0.49f); }
                    }
                    else if (soft && k > 7 && k < 11) tone = trim.Seat * 0.85f;
                    else if (k < 4) tone = trim.Dash * 0.72f; // alto do painel mais escuro: não reflete no vidro
                    tone.a = k > 9 ? 0.35f : k > 7 ? 0.6f : 0.9f;
                    Vector3 a = P(x0, DashTop(x0, pz[k]) + py[k], Wrap(x0, pz[k], back)), b = P(x1, DashTop(x1, pz[k]) + py[k], Wrap(x1, pz[k], back));
                    Vector3 d = P(x1, DashTop(x1, pz[k + 1]) + py[k + 1], Wrap(x1, pz[k + 1], back)), e = P(x0, DashTop(x0, pz[k + 1]) + py[k + 1], Wrap(x0, pz[k + 1], back));
                    m.Facing(a, b, d, e, k < 4 ? Vector3.up : Vector3.back, tone);
                }
            }
            if (spec.Open) { Set(m, 0f, Rubber); m.Facing(P(-w, DashTop(0f, front), front), P(w, DashTop(0f, front), front), P(w, BeltY - 0.20f, front), P(-w, BeltY - 0.20f, front), Vector3.forward, Dark); }
            else
                // Aba que some embaixo do capô: não fica fresta entre o painel e a lataria.
                for (int c = 0; c < cols; c++)
                {
                    float x0 = Mathf.Lerp(-w, w, c / (float)cols), x1 = Mathf.Lerp(-w, w, (c + 1f) / cols), a0 = Wrap(x0, front, back), a1 = Wrap(x1, front, back);
                    Set(m, 0f, Leather);
                    m.Facing(P(x0, DashTop(x0, a0), a0), P(x1, DashTop(x1, a1), a1), Tuck(x1, a1 + 0.10f), Tuck(x0, a0 + 0.10f), Vector3.up, trim.Dash * 0.72f);
                }
            // Parede de fogo atrás do painel e piso.
            Set(m, 0f, Cloth);
            Color rug = G(0.11f, 0.11f, 0.115f); rug.a = 0.35f;
            float wall = back + 0.24f, rear = spec.Open ? eye.z - 0.35f : rearZ;
            m.Facing(P(-w, floorY, wall), P(w, floorY, wall), P(w, BeltY - 0.10f, wall), P(-w, BeltY - 0.10f, wall), Vector3.back, rug);
            m.Facing(P(-w, floorY, rear), P(w, floorY, rear), P(w, floorY, wall), P(-w, floorY, wall), Vector3.up, rug);
            // Pedais.
            Set(m, 0f, Metal);
            for (int i = 0; i < 3; i++) m.Box(P(eye.x - 0.10f + 0.10f * i, floorY + 0.14f, wall - 0.09f), P(i == 1 ? 0.07f : 0.05f, i == 2 ? 0.15f : 0.07f, 0.012f), Vector3.right, P(0f, 0.86f, 0.5f), P(0f, -0.5f, 0.86f), Steel);
            // Saídas de ar com aletas.
            float vy = DashTop(0f, back) - 0.040f;
            bool round = style == Cabins.Classic || style == Cabins.Sport;
            foreach (float x in new[] { -w + 0.085f, w - 0.085f, 0.105f, -0.045f })
            {
                Vector3 c = P(x, vy, Wrap(x, back, back) + 0.004f);
                if (round)
                {
                    Set(m, 0f, Metal);
                    m.Cylinder(c + P(0f, 0f, 0.02f), c - P(0f, 0f, 0.010f), 0.040f, 0.037f, 18, Steel, Black);
                    Set(m, 0f, Rubber);
                    m.Cylinder(c, c - P(0f, 0f, 0.014f), 0.012f, 0.010f, 10, Dark, Dark);
                    m.Box(c - P(0f, 0f, 0.011f), P(0.064f, 0.005f, 0.004f), Dark);
                    continue;
                }
                Set(m, 0f, Rubber);
                m.Box(c, P(0.128f, 0.052f, 0.020f), Black);
                Set(m, 0f, Metal);
                for (int i = 0; i < 4; i++) m.Box(c + P(0f, (i - 1.5f) * 0.0115f, -0.012f), P(0.116f, 0.0035f, 0.012f), G(0.20f, 0.20f, 0.21f));
            }
            // Porta-luvas.
            Set(m, 0f, Rubber);
            float gx = -eye.x, gy = DashTop(gx, back) - 0.178f;
            m.Box(P(gx, gy + 0.052f, back + 0.040f), P(0.36f, 0.003f, 0.006f), Black);
            Set(m, 0f, Metal);
            m.Box(P(gx, gy + 0.030f, back + 0.045f), P(0.07f, 0.012f, 0.010f), Steel);
        }

        /// <summary>O painel abraça um pouco o piloto e o passageiro nas pontas.</summary>
        float Wrap(float x, float z, float back)
        {
            float u = Mathf.Abs(x) / halfIn;
            z = Reach(x, z, true);
            return z - 0.055f * u * u * u * Mathf.Clamp01(1f - (z - back) * 4f) * (spec.Open ? 0f : 1f);
        }

        /// <summary>Quadro de instrumentos com capuz; ponteiros e números são desenhados pelo shader.</summary>
        void Cluster(MeshBuilder m)
        {
            bool digital = style == Cabins.Race || style == Cabins.Luxury;
            float half = digital ? 0.135f : 0.155f, tall = digital ? 0.100f : 0.118f;
            Vector3 c = P(eye.x, Mathf.Max(DashTop(eye.x, DashZ) - 0.005f, eye.y - 0.205f) + (spec.Low ? 0.018f : 0.028f), DashZ - 0.020f);
            Vector3 back = (eye - c).normalized; // virado para o rosto
            Vector3 up = Vector3.Cross(back, Vector3.right).normalized;
            if (up.y < 0f) up = -up;
            float look = digital ? 1f : style == Cabins.Classic ? 0f : 0.5f;
            Set(m, 0f, Gauges);
            int first = m.Colors.Count;
            m.Facing(c - P(half, 0f, 0f) - up * (tall * 0.5f), c - P(half, 0f, 0f) + up * (tall * 0.5f), c + P(half, 0f, 0f) + up * (tall * 0.5f), c + P(half, 0f, 0f) - up * (tall * 0.5f), back, White);
            for (int i = first; i < m.Colors.Count; i++)
            {
                Vector3 v = m.Vertices[i] - c;
                m.Colors[i] = new Color(v.x > 0f ? 1f : 0f, Vector3.Dot(v, up) > 0f ? 1f : 0f, look, 1f);
            }
            // Caixa e capuz em arco, que fazem sombra no vidro dos mostradores.
            Color shade = trim.Dash * 0.72f; shade.a = 0.8f;
            Set(m, 0f, Leather);
            int n = 14;
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                Vector3 p0 = Hood(c, up, a0, half, tall, 0f), p1 = Hood(c, up, a1, half, tall, 0f), q0 = Hood(c, up, a0, half, tall, 0.014f), q1 = Hood(c, up, a1, half, tall, 0.014f);
                Vector3 lip = back * 0.050f + up * 0.004f, deep = P(0f, -0.006f, 0.10f), way = (p0 + p1) * 0.5f - c;
                m.Facing(p0 + lip, p1 + lip, p1 - back * 0.01f, p0 - back * 0.01f, -way, shade);
                m.Facing(q0 + lip, q1 + lip, q1 + deep, q0 + deep, way, shade);
                m.Facing(p0 + lip, p1 + lip, q1 + lip, q0 + lip, back, shade);
            }
            Vector3 low = c - up * (tall * 0.5f);
            m.Facing(low - P(half + 0.02f, 0f, 0f) + back * 0.004f, low + P(half + 0.02f, 0f, 0f) + back * 0.004f, low + P(half + 0.02f, -0.06f, 0.02f) + back * 0.004f, low + P(-half - 0.02f, -0.06f, 0.02f) + back * 0.004f, back, shade);
            // Coluna de direção com as alavancas.
            Set(m, 0f, Rubber);
            Color plastic = G(0.11f, 0.11f, 0.115f);
            Vector3 axis = (c - up * 0.10f - pivot).normalized, hub = pivot + P(0f, 0f, 0.03f);
            m.Cylinder(hub, pivot + P(0f, -0.055f, 0.20f), 0.036f, 0.046f, 14, plastic, plastic);
            for (int side = -1; side <= 1; side += 2) m.Cylinder(pivot + P(side * 0.03f, 0.004f, 0.055f), pivot + P(side * 0.15f, 0.025f, 0.035f), 0.007f, 0.009f, 8, plastic, plastic);
        }

        static Vector3 Hood(Vector3 c, Vector3 up, float a, float half, float tall, float grow)
        {
            float s = Mathf.Max(0f, Mathf.Sin(a)), k = Mathf.Cos(a);
            return c + P(-Mathf.Sign(k) * Mathf.Pow(Mathf.Abs(k), 0.55f) * (half + 0.010f + grow), 0f, 0f) + up * (-tall * 0.5f + Mathf.Pow(s, 0.55f) * (tall + 0.008f + grow));
        }

        // ------------------------------------------------------------ console
        void Console(MeshBuilder m)
        {
            float top = DashTop(0f, DashZ), back = DashZ;
            if (spec.Open)
            {
                Switches(m, P(0.16f, top - 0.100f, back - 0.022f));
                return;
            }
            bool tall = spec.Boxy, race = style == Cabins.Race;
            float high = race ? floorY + 0.16f : Mathf.Lerp(floorY + 0.24f, pivot.y - 0.24f, tall ? 0.7f : 0.45f), rear = eye.z - 0.10f;
            Color skin = trim.Dash;
            skin.a = 0.5f;
            Set(m, 0f, Leather);
            float half = race ? 0.085f : tall ? 0.135f : 0.11f;
            // Túnel que desce do painel, com tampa arredondada.
            Loft(m, new[] { P(0f, floorY + (high - floorY) * 0.5f, rear - 0.12f), P(0f, floorY + (high - floorY) * 0.5f, rear), P(0f, floorY + (high - floorY) * 0.5f, back - 0.02f), P(0f, (floorY + top) * 0.5f - 0.10f, back + 0.10f) },
                 new[] { new Vector2(half * 0.9f, (high - floorY) * 0.5f), new Vector2(half, (high - floorY) * 0.5f), new Vector2(half, (high - floorY) * 0.5f), new Vector2(half * 1.15f, (top - floorY) * 0.5f - 0.08f) }, Vector3.right, Vector3.up, 5f, 16, skin);
            if (race)
            {
                Switches(m, P(0.06f, top - 0.100f, back - 0.022f));
                // Alavanca sequencial alta e freio de mão hidráulico.
                Set(m, 0f, Metal);
                m.Cylinder(P(-0.05f, high - 0.02f, pivot.z - 0.12f), P(-0.075f, pivot.y - 0.02f, pivot.z - 0.15f), 0.012f, 0.010f, 10, Steel, Steel);
                m.Cylinder(P(0.05f, high - 0.02f, pivot.z - 0.20f), P(0.045f, pivot.y - 0.06f, pivot.z - 0.30f), 0.012f, 0.012f, 10, G(0.66f, 0.08f, 0.05f), Steel);
                Set(m, 0f, Rubber);
                m.Ellipsoid(P(-0.076f, pivot.y + 0.005f, pivot.z - 0.152f), P(0.024f, 0.032f, 0.024f), 12, 8, 1.2f, Dark);
                m.Cylinder(P(0.046f, pivot.y - 0.13f, pivot.z - 0.276f), P(0.045f, pivot.y - 0.055f, pivot.z - 0.303f), 0.018f, 0.018f, 10, Dark, Dark);
                // Extintor no piso do passageiro.
                Set(m, 0f, Paint);
                m.Cylinder(P(0.24f, floorY + 0.07f, back + 0.06f), P(0.52f, floorY + 0.07f, back + 0.06f), 0.058f, 0.058f, 16, G(0.75f, 0.06f, 0.04f), G(0.75f, 0.06f, 0.04f));
                return;
            }
            // Tela no centro, solta nos modernos; rádio de botões no clássico.
            if (style == Cabins.Classic)
            {
                Set(m, 0f, Metal);
                m.Box(P(0.02f, top - 0.150f, back + 0.02f), P(0.17f, 0.052f, 0.02f), Steel);
                Set(m, 0f, Screen);
                Panel(m, P(0.02f, top - 0.150f, back + 0.008f), 0.050f, 0.016f, 0.2f);
                Set(m, 0f, Metal);
                for (int i = -1; i <= 1; i += 2) m.Cylinder(P(0.02f + i * 0.068f, top - 0.150f, back + 0.012f), P(0.02f + i * 0.068f, top - 0.150f, back - 0.006f), 0.013f, 0.011f, 14, Steel, Steel);
                Set(m, 0f, Rubber);
            }
            else
            {
                float sw = style == Cabins.Luxury ? 0.155f : 0.122f, sh = style == Cabins.Luxury ? 0.050f : 0.062f, sy = top + (spec.Low ? -0.115f : 0.018f);
                Set(m, 0f, Rubber);
                Soft(m, P(0.03f, sy, back - 0.012f), P(sw * 2f + 0.016f, sh * 2f + 0.016f, 0.018f), Black, 16);
                Set(m, 0f, Screen);
                Panel(m, P(0.03f, sy, back - 0.0225f), sw, sh, 0.8f);
                // Botões giratórios do ar.
                Set(m, 0f, Metal);
                for (int i = -1; i <= 1; i++) m.Cylinder(P(0.03f + i * 0.072f, top - 0.172f, back + 0.06f), P(0.03f + i * 0.072f, top - 0.172f, back + 0.014f), 0.021f, 0.019f, 18, Steel, Dark);
            }
            // Câmbio: bola no clássico e no esportivo, alavanca curta nos outros.
            Vector3 at = P(0f, high, pivot.z - 0.10f);
            Set(m, 0f, Metal);
            m.Cylinder(at, at + P(0f, 0.006f, 0f), 0.052f, 0.048f, 20, Steel, Dark);
            m.Cylinder(at, at + P(0f, 0.10f, -0.015f), 0.009f, 0.008f, 8, Steel, Steel);
            Set(m, 0f, Leather);
            if (style == Cabins.Classic || style == Cabins.Sport) m.Ellipsoid(at + P(0f, 0.118f, -0.018f), P(0.026f, 0.026f, 0.026f), 14, 10, 1f, style == Cabins.Classic ? G(0.34f, 0.19f, 0.09f) : Dark);
            else m.Ellipsoid(at + P(0f, 0.112f, -0.014f), P(0.026f, 0.036f, 0.034f), 12, 8, 1.6f, Dark);
            // Porta-copos e descanso de braço.
            Set(m, 0f, Metal);
            for (int i = 0; i < 2; i++) m.Cylinder(P(0.035f, high - 0.01f, pivot.z - 0.20f - i * 0.095f), P(0.035f, high + 0.004f, pivot.z - 0.20f - i * 0.095f), 0.040f, 0.040f, 18, Steel, Black);
            Set(m, 0f, Leather);
            Color rest = trim.Seat; rest.a = 0.7f;
            Soft(m, P(0f, high + 0.030f, rear + 0.02f), P(half * 1.7f, 0.065f, 0.26f), rest);
        }

        /// <summary>Retângulo virado para trás, com a posição dentro dele na cor; "kind" escolhe o que o shader desenha.</summary>
        static void Panel(MeshBuilder m, Vector3 c, float half, float tall, float kind)
        {
            int first = m.Colors.Count;
            m.Facing(c + P(-half, -tall, 0f), c + P(-half, tall, 0f), c + P(half, tall, 0f), c + P(half, -tall, 0f), Vector3.back, White);
            for (int i = first; i < m.Colors.Count; i++) { Vector3 v = m.Vertices[i] - c; m.Colors[i] = new Color(v.x > 0f ? 1f : 0f, v.y > 0f ? 1f : 0f, kind, 1f); }
        }

        /// <summary>Painel de corrida: chaves, botões coloridos e fusíveis.</summary>
        void Switches(MeshBuilder m, Vector3 c)
        {
            Set(m, 0f, Metal);
            m.Box(c, P(0.26f, 0.105f, 0.022f), G(0.13f, 0.13f, 0.14f));
            Color[] lamps = { G(0.85f, 0.08f, 0.05f), G(0.95f, 0.62f, 0.05f), G(0.10f, 0.65f, 0.20f), G(0.10f, 0.35f, 0.85f) };
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = c + P(-0.105f + i * 0.042f, 0.024f, -0.011f);
                Set(m, 0f, Metal);
                m.Cylinder(p, p - P(0f, 0f, 0.006f), 0.0095f, 0.0085f, 10, Steel, Dark);
                m.Cylinder(p, p + P(0f, i % 3 == 1 ? -0.012f : 0.012f, -0.024f), 0.0035f, 0.005f, 8, Steel, Steel);
                if (i > 3) continue;
                p = c + P(-0.090f + i * 0.060f, -0.026f, -0.011f);
                Set(m, 0f, Paint);
                m.Cylinder(p, p - P(0f, 0f, 0.010f), 0.015f, 0.013f, 14, Dark, lamps[i]);
            }
        }

        // ------------------------------------------------------------ portas, forros e teto
        void Doors(MeshBuilder m)
        {
            float from = f0 - 0.02f, to = rearZ;
            int n = 14;
            bool race = style == Cabins.Race;
            // Da soleira do vidro até o piso: altura abaixo da cintura e quanto entra na cabine.
            float drop = BeltY - floorY;
            float[] py = { 0.035f, 0f, -0.035f, -drop * 0.34f, -drop * 0.36f, -drop * 0.50f, -drop * 0.54f, -drop * 0.90f, -drop };
            float[] inset = race ? new[] { 0.012f, 0.020f, 0.026f, 0.026f, 0.026f, 0.026f, 0.026f, 0.026f, 0.026f } : new[] { 0.012f, 0.022f, 0.036f, 0.040f, 0.082f, 0.082f, 0.040f, 0.046f, 0.046f };
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < py.Length - 1; k++)
                    {
                        float z0 = Mathf.Lerp(to, from, i / (float)n), z1 = Mathf.Lerp(to, from, (i + 1f) / n);
                        bool pad = k >= 2 && k <= 4;
                        Color tone = race ? G(0.13f, 0.13f, 0.14f) : pad ? trim.Seat : trim.Dash;
                        if (race && k >= 2 && k < 7) { Set(m, 0f, Metal); tone = G(0.16f, 0.16f, 0.17f); } else Set(m, 0f, k < 2 ? Rubber : Leather);
                        tone.a = k > 5 ? 0.35f : k > 3 ? 0.6f : 0.85f;
                        m.Facing(Card(side, z0, py[k], inset[k]), Card(side, z1, py[k], inset[k]), Card(side, z1, py[k + 1], inset[k + 1]), Card(side, z0, py[k + 1], inset[k + 1]), P(-side, k == 3 ? 0.4f : 0.1f, 0f), tone);
                    }
            // Maçaneta, puxador e alto-falante em cada porta.
            for (int side = -1; side <= 1; side += 2)
            {
                float z = pivot.z - 0.06f;
                Vector3 p = Card(side, z, -drop * 0.20f, 0.045f);
                Set(m, 0f, Metal);
                Color chrome = race ? G(0.70f, 0.08f, 0.05f) : Steel;
                m.Box(p, P(0.016f, 0.020f, 0.095f), chrome);
                if (race) continue;
                p = Card(side, pivot.z + 0.08f, -drop * 0.74f, 0.042f);
                Set(m, 0f, Rubber);
                m.Cylinder(p, p - P(side * 0.010f, 0f, 0f), 0.078f, 0.070f, 20, Dark, Black);
                // Botões dos vidros no descanso de braço.
                for (int i = 0; i < 3 && side < 0; i++) m.Box(Card(side, z - 0.02f - i * 0.035f, -drop * 0.355f, 0.062f), P(0.022f, 0.012f, 0.022f), Black);
            }
        }

        /// <summary>Ponto do forro da porta: "down" conta da cintura e "inset" é quanto entra a partir da cabine.</summary>
        Vector3 Card(int side, float z, float down, float inset)
        {
            float front, rear, width;
            float t = Mathf.Max(0f, (down + 0.03f) / (RoofY - BeltY + 0.03f));
            CabinSize(t, out front, out rear, out width);
            // Nos cantos da frente e de trás a cabine arredonda.
            float mid = (front + rear) * 0.5f, half = (front - rear) * 0.5f, u = Mathf.Clamp01(Mathf.Abs(z - mid) / half), e = spec.Boxy ? 0.24f : spec.Round ? 0.46f : 0.36f;
            float round = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(u, 2f / e)), e * 0.5f);
            if (spec.Model != null) inset += 0.045f;
            return P(side * (Mathf.Max(width * round, 0.55f * width) - inset), BeltY + down, z);
        }

        /// <summary>Colunas e teto: a casca da cabine virada para dentro, com as janelas abertas pelo shader.</summary>
        void Lined(MeshBuilder m)
        {
            int n = 72, rows = 9, rings = 4;
            Color tone = trim.Roof; tone.a = 0.9f;
            Set(m, 0f, Lining);
            for (int l = 0; l < rows; l++)
                for (int i = 0; i < n; i++)
                    m.Quad(Within(i, n, l / (float)rows), Within(i + 1, n, l / (float)rows), Within(i + 1, n, (l + 1f) / rows), Within(i, n, (l + 1f) / rows), tone);
            Set(m, 0f, Cloth);
            for (int r = 0; r < rings; r++)
                for (int i = 0; i < n; i++)
                {
                    Vector3 e0 = Within(i, n, 1f), e1 = Within(i + 1, n, 1f), c = P(0f, RoofY - 0.012f, (f1 + r1) * 0.5f);
                    float a = r / (float)rings, b = (r + 1f) / rings;
                    m.Facing(Ceil(e0, c, a), Ceil(e1, c, a), Ceil(e1, c, b), Ceil(e0, c, b), Vector3.down, tone);
                }
        }

        Vector3 Within(int i, int n, float t)
        {
            Vector3 p = CabinPoint(i, n, t);
            float front, rear, width, mid;
            CabinSize(t, out front, out rear, out width);
            mid = (front + rear) * 0.5f;
            return P(p.x * (1f - 0.016f / width), p.y - 0.010f * t, mid + (p.z - mid) * (1f - 0.022f / (front - mid)));
        }

        static Vector3 Ceil(Vector3 edge, Vector3 center, float t) { Vector3 p = edge + (center - edge) * t; p.y = edge.y + (1f - (1f - t) * (1f - t)) * 0.022f; return p; }

        /// <summary>Retrovisor, para-sóis, luz de teto e alças.</summary>
        void Overhead(MeshBuilder m)
        {
            float front, rear, width;
            CabinSize(0.80f, out front, out rear, out width);
            Vector3 c = P(0.0f, Mathf.Lerp(BeltY, RoofY, 0.80f), front - 0.085f);
            bool race = style == Cabins.Race;
            float half = race ? 0.155f : 0.118f, tall = 0.030f;
            // O espelho divide o ângulo entre o olho do piloto e a traseira.
            Vector3 way = ((eye - c).normalized + P(0f, -0.03f, -1f).normalized).normalized, right = Vector3.Cross(Vector3.up, -way).normalized, up = Vector3.Cross(-way, right).normalized;
            Set(m, 0f, Rubber);
            Loft(m, new[] { c - way * 0.026f, c - way * 0.012f, c, c + way * 0.004f }, new[] { new Vector2(half * 0.8f, tall * 0.6f), new Vector2(half + 0.004f, tall + 0.004f), new Vector2(half + 0.006f, tall + 0.006f), new Vector2(half + 0.003f, tall + 0.003f) }, right, up, 3.4f, 20, Black);
            m.Cylinder(c - way * 0.02f, P(0f, RoofY - 0.02f, front - 0.05f - (RoofY - c.y) * 0.5f), 0.007f, 0.011f, 8, Black, Black);
            Set(m, 0f, Mirror);
            Vector3 g = c + way * 0.0055f;
            for (int i = 0; i < 20; i++) m.Facing(g, Around(g, new Vector2(half, tall), right, up, 3.4f, i, 20), Around(g, new Vector2(half, tall), right, up, 3.4f, i + 1, 20), g, way, White);
            if (race) return;
            Color visor = trim.Roof * 0.93f; visor.a = 0.9f;
            Set(m, 0f, Cloth);
            float vx = Mathf.Min(0.33f, w1 * 0.58f);
            for (int side = -1; side <= 1; side += 2) m.Box(P(side * vx, RoofY - 0.030f, f1 - 0.045f), P(Mathf.Min(0.34f, w1 * 0.62f), 0.014f, 0.13f), visor);
            Set(m, 0f, Rubber);
            m.Box(P(0f, RoofY - 0.006f, f1 - 0.13f), P(0.13f, 0.022f, 0.07f), trim.Dash);
            if (!spec.Boxy) return;
            // Alças dos carros altos, no canto do teto.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (w1 - 0.055f);
                m.Tube(new[] { P(x, RoofY - 0.035f, eye.z + 0.22f), P(x - side * 0.02f, RoofY - 0.072f, eye.z + 0.19f), P(x - side * 0.02f, RoofY - 0.072f, eye.z + 0.07f), P(x, RoofY - 0.035f, eye.z + 0.04f) }, 0.009f, 8, Dark, false);
            }
        }

        // ------------------------------------------------------------ bancos
        void Seat(MeshBuilder m, float x, bool passenger)
        {
            bool race = style == Cabins.Race, shell = race || style == Cabins.Sport;
            float wide = style == Cabins.Luxury || spec.Boxy ? 0.25f : style == Cabins.Classic ? 0.215f : 0.235f;
            wide = Mathf.Min(wide, halfIn - Mathf.Abs(x) - 0.01f);
            float sit = Mathf.Max(floorY + 0.15f, eye.y - 0.66f), z0 = eye.z - 0.13f;
            // Encosto inclinado; para na altura do pescoço, e o apoio de cabeça vem por cima.
            Vector3 lean = P(0f, 0.970f, -0.243f), face = P(0f, 0.243f, 0.970f), b0 = P(x, sit + 0.02f, z0);
            float tall = eye.y - 0.17f - sit;
            Color skin = trim.Seat, seam = trim.Seam;
            skin.a = 0.75f;
            Set(m, 0f, race ? Cloth : Leather);
            if (race) skin = passenger ? G(0.17f, 0.17f, 0.18f) : G(0.17f, 0.17f, 0.18f);
            // Assento, com a borda da frente caída.
            Loft(m, new[] { P(x, sit - 0.03f, z0 - 0.02f), P(x, sit - 0.02f, z0 + 0.06f), P(x, sit, z0 + 0.34f), P(x, sit - 0.005f, z0 + 0.45f), P(x, sit - 0.03f, z0 + 0.49f) },
                 new[] { new Vector2(wide * 0.82f, 0.055f), new Vector2(wide * 0.86f, 0.075f), new Vector2(wide * 0.90f, 0.080f), new Vector2(wide * 0.86f, 0.072f), new Vector2(wide * 0.74f, 0.045f) }, Vector3.right, Vector3.up, 2.8f, 16, skin);
            // Encosto.
            float top = shell ? tall + 0.22f : tall;
            Vector3[] spine = { b0, b0 + lean * (tall * 0.25f), b0 + lean * (tall * 0.62f), b0 + lean * (tall * 0.90f), b0 + lean * (shell ? tall * 1.02f : tall * 0.98f), b0 + lean * (shell ? top * 0.96f : tall), b0 + lean * (shell ? top : tall + 0.01f) };
            Vector2[] breadth = shell
                ? new[] { new Vector2(wide * 0.80f, 0.060f), new Vector2(wide * 0.86f, 0.062f), new Vector2(wide * 0.96f, 0.058f), new Vector2(wide * 0.86f, 0.052f), new Vector2(wide * 0.58f, 0.048f), new Vector2(wide * 0.52f, 0.044f), new Vector2(wide * 0.38f, 0.030f) }
                : new[] { new Vector2(wide * 0.84f, 0.070f), new Vector2(wide * 0.90f, 0.072f), new Vector2(wide * 0.94f, 0.066f), new Vector2(wide * 0.84f, 0.056f), new Vector2(wide * 0.70f, 0.046f), new Vector2(wide * 0.60f, 0.036f), new Vector2(wide * 0.50f, 0.024f) };
            Loft(m, spine, breadth, Vector3.right, face, 2.8f, 16, skin);
            // Abas laterais do assento e do encosto.
            Color wing = race ? skin : Color.Lerp(skin, trim.Dash, 0.55f);
            wing.a = 0.7f;
            float fat = shell ? 1.25f : spec.Boxy ? 0.75f : 0.95f;
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = x + side * wide * 0.86f;
                Loft(m, new[] { P(sx, sit + 0.015f, z0 + 0.03f), P(sx, sit + 0.030f, z0 + 0.14f), P(sx, sit + 0.030f, z0 + 0.36f), P(sx, sit + 0.005f, z0 + 0.46f) },
                     new[] { new Vector2(0.024f, 0.060f), new Vector2(0.036f * fat, 0.078f), new Vector2(0.036f * fat, 0.074f), new Vector2(0.020f, 0.045f) }, Vector3.right, Vector3.up, 2.2f, 10, wing);
                Vector3 o = P(side * wide * 0.84f, 0f, 0f) + face * (0.045f * fat);
                Loft(m, new[] { b0 + lean * (tall * 0.14f) + o, b0 + lean * (tall * 0.34f) + o, b0 + lean * (tall * 0.66f) + o, b0 + lean * (tall * 0.84f) + o * 0.97f },
                     new[] { new Vector2(0.026f, 0.036f), new Vector2(0.038f * fat, 0.056f * fat), new Vector2(0.038f * fat, 0.054f * fat), new Vector2(0.022f, 0.030f) }, Vector3.right, face, 2.2f, 10, wing);
                // Costura aparente na cor do carro ou do estofado.
                Set(m, shell ? 1f : 0f, Cloth);
                Vector3 s0 = P(side * wide * 0.50f, 0f, 0f) + face * 0.066f;
                m.Tube(new[] { b0 + lean * (tall * 0.16f) + s0, b0 + lean * (tall * 0.58f) + s0 * 1.02f, b0 + lean * (tall * 0.86f) + s0 * 0.90f }, shell ? 0.009f : 0.0045f, 6, shell ? White : seam, false);
                Set(m, 0f, race ? Cloth : Leather);
                if (!race) continue;
                // Orelhas do banco concha e cinto de quatro pontos.
                Loft(m, new[] { b0 + lean * (tall + 0.06f) + P(side * wide * 0.56f, 0f, 0f) + face * 0.05f, b0 + lean * (tall + 0.13f) + P(side * wide * 0.60f, 0f, 0f) + face * 0.07f, b0 + lean * (tall + 0.19f) + P(side * wide * 0.52f, 0f, 0f) + face * 0.05f },
                     new[] { new Vector2(0.018f, 0.045f), new Vector2(0.020f, 0.072f), new Vector2(0.016f, 0.045f) }, Vector3.right, face, 2.2f, 10, skin);
                Set(m, 0f, Cloth);
                Strap(m, b0 + lean * (tall * 0.95f) + P(side * 0.075f, 0f, 0f) + face * 0.056f, b0 + lean * (tall * 0.16f) + P(side * 0.035f, 0f, 0f) + face * 0.082f, face, G(0.70f, 0.07f, 0.05f));
            }
            if (race)
            {
                Set(m, 0f, Metal);
                Vector3 buckle = b0 + lean * (tall * 0.15f) + face * 0.088f;
                m.Cylinder(buckle - face * 0.01f, buckle + face * 0.012f, 0.030f, 0.027f, 14, Steel, Steel);
                return;
            }
            if (!shell && style != Cabins.Classic)
            {
                // Apoio de cabeça com hastes cromadas.
                Vector3 h = b0 + lean * (tall + 0.10f) + face * 0.012f;
                Soft(m, h, P(wide * 1.02f, 0.135f, 0.085f), skin, 14);
                Set(m, 0f, Metal);
                for (int side = -1; side <= 1; side += 2) m.Cylinder(b0 + lean * (tall * 0.98f) + P(side * 0.055f, 0f, 0f), h + P(side * 0.055f, -0.03f, 0f), 0.006f, 0.006f, 6, Steel, Steel);
            }
            // Cinto de segurança descansando na coluna.
            Set(m, 0f, Cloth);
            float bx = Mathf.Sign(x) * (halfIn - 0.045f);
            Strap(m, P(bx * 0.93f, Mathf.Lerp(BeltY, RoofY, 0.62f), eye.z - 0.18f), P(bx, floorY + 0.12f, eye.z - 0.20f), P(-Mathf.Sign(x), 0f, 0.2f), G(0.10f, 0.10f, 0.105f));
        }

        /// <summary>Fita de cinto entre dois pontos.</summary>
        static void Strap(MeshBuilder m, Vector3 a, Vector3 b, Vector3 face, Color color)
        {
            Vector3 along = (b - a).normalized, side = Vector3.Cross(along, face).normalized * 0.024f, f = Vector3.Cross(side, along).normalized;
            if (Vector3.Dot(f, face) < 0f) f = -f;
            m.Facing(a - side, a + side, b + side, b - side, f, color);
            m.Facing(a - side - f * 0.003f, a + side - f * 0.003f, b + side - f * 0.003f, b - side - f * 0.003f, -f, color);
        }

        /// <summary>Banco de trás inteiriço com três lugares.</summary>
        void Bench(MeshBuilder m)
        {
            float w = halfIn - 0.09f, sit = Mathf.Max(floorY + 0.17f, eye.y - 0.66f), z = rearZ + 0.14f, tall = Mathf.Max(0.30f, BeltY - 0.04f - sit);
            Color skin = trim.Seat; skin.a = 0.6f;
            Set(m, 0f, Leather);
            Vector3 lean = P(0f, 0.956f, -0.292f), face = P(0f, 0.292f, 0.956f);
            for (int i = -1; i <= 1; i++)
            {
                float hw = i == 0 ? w * 0.22f : w * 0.37f, x = i * (w * 0.61f);
                Loft(m, new[] { P(x, sit - 0.03f, z - 0.03f), P(x, sit - 0.01f, z + 0.06f), P(x, sit, z + 0.36f), P(x, sit - 0.03f, z + 0.46f) },
                     new[] { new Vector2(hw, 0.06f), new Vector2(hw, 0.085f), new Vector2(hw, 0.085f), new Vector2(hw * 0.94f, 0.05f) }, Vector3.right, Vector3.up, 3.4f, 14, skin);
                Vector3 b = P(x, sit + 0.02f, z);
                Loft(m, new[] { b, b + lean * (tall * 0.3f), b + lean * (tall * 0.85f), b + lean * tall }, new[] { new Vector2(hw, 0.065f), new Vector2(hw, 0.075f), new Vector2(hw * 0.97f, 0.06f), new Vector2(hw * 0.90f, 0.035f) }, Vector3.right, face, 3.4f, 14, skin);
                if (i != 0) Soft(m, b + lean * (tall + 0.065f), P(0.22f, 0.11f, 0.075f), skin);
            }
        }

        /// <summary>O que fecha a cabine atrás dos bancos: bagagito, parede da picape ou o capô do motor central.</summary>
        void Behind(MeshBuilder m, bool two)
        {
            Color rug = trim.Dash * 0.8f; rug.a = 0.55f;
            float front, rear, width, y = BeltY - 0.03f;
            CabinSize(0f, out front, out rear, out width);
            Set(m, 0f, Cloth);
            m.Facing(P(-halfIn, floorY, rearZ), P(halfIn, floorY, rearZ), P(halfIn, y, rearZ), P(-halfIn, y, rearZ), Vector3.forward, rug);
            if (spec.Bed) return;
            // Bagagito: acompanha a chapa que existe embaixo do vidro de trás.
            int n = 6, cols = 8;
            for (int c = 0; c < cols; c++)
            {
                Vector3 a = Shelf(-1f + 2f * c / cols, rear + 0.02f, rear), b = Shelf(-1f + 2f * (c + 1) / cols, rear + 0.02f, rear);
                m.Facing(a, b, Tuck(b.x, b.z - 0.10f), Tuck(a.x, a.z - 0.10f), Vector3.up, rug);
            }
            for (int i = 0; i < n; i++)
                for (int c = 0; c < cols; c++)
                {
                    float z0 = Mathf.Lerp(rear + 0.02f, rearZ, i / (float)n), z1 = Mathf.Lerp(rear + 0.02f, rearZ, (i + 1f) / n);
                    float u0 = -1f + 2f * c / cols, u1 = -1f + 2f * (c + 1) / cols;
                    m.Facing(Shelf(u0, z0, rear), Shelf(u0, z1, rear), Shelf(u1, z1, rear), Shelf(u1, z0, rear), Vector3.up, rug);
                }
        }

        Vector3 Shelf(float u, float z, float rear)
        {
            float x = Mathf.Abs(Card(1, Mathf.Max(z, rear + 0.05f), 0f, 0.02f).x) * u;
            z = Reach(x, z, false);
            float lid = LidPoint(KeyAt(z), Mathf.Clamp(x / (KeyAt(z)[3] * 0.86f), -1f, 1f)).y + 0.012f;
            return P(x, Mathf.Lerp(Mathf.Max(lid, BeltY - 0.03f), BeltY - 0.03f, Noise.SmoothStep(rear + 0.28f, rear + 0.40f, z)), z);
        }

        /// <summary>Gaiola de proteção tubular, soldada rente às colunas.</summary>
        void RollCage(MeshBuilder m)
        {
            Color pipe = G(0.70f, 0.71f, 0.73f);
            const float r = 0.019f;
            float hoop = eye.z - 0.34f;
            Set(m, 0f, Paint);
            for (int side = -1; side <= 1; side += 2)
            {
                // Da base do para-brisa, colado na coluna, até o teto e de volta ao piso atrás do banco.
                List<Vector3> path = new List<Vector3> { P(side * (halfIn - 0.03f), floorY, f0 - 0.30f), P(side * (halfIn - 0.05f), BeltY - 0.02f, f0 - 0.20f) };
                for (int i = 1; i <= 4; i++)
                {
                    float t = i / 4f * 0.93f, front, rear, width;
                    CabinSize(t, out front, out rear, out width);
                    path.Add(P(side * (width - 0.055f - 0.05f * (1f - t)), Mathf.Lerp(BeltY - 0.03f, RoofY, t) - 0.022f * t, front - 0.13f + 0.03f * t));
                }
                path.Add(P(side * (w1 - 0.050f), RoofY - 0.045f, Mathf.Min(f1 - 0.12f, hoop + 0.2f)));
                path.Add(P(side * (w1 - 0.050f), RoofY - 0.045f, hoop));
                path.Add(Card(side, hoop, 0f, 0.06f));
                path.Add(Card(side, hoop, floorY - BeltY, 0.06f));
                m.Tube(path, r, 10, pipe, false);
                // Barras da porta e escora traseira.
                m.Tube(new[] { Card(side, hoop, -0.24f, 0.05f), Card(side, f0 - 0.26f, floorY - BeltY + 0.12f, 0.06f) }, r * 0.9f, 8, pipe, false);
                m.Tube(new[] { P(side * (w1 - 0.060f), RoofY - 0.055f, hoop), P(side * (halfIn - 0.16f), BeltY + 0.01f, Mathf.Max(hoop - 0.75f, r0 + 0.22f)) }, r * 0.9f, 8, pipe, false);
            }
            float x = w1 - 0.050f, y = RoofY - 0.045f, zf = Mathf.Min(f1 - 0.12f, hoop + 0.2f);
            foreach (Vector3[] bar in new[] { new[] { P(-x, y, hoop), P(x, y, hoop) }, new[] { P(-w1 + 0.06f, RoofY - 0.045f, f1 - 0.03f), P(w1 - 0.06f, RoofY - 0.045f, f1 - 0.03f) }, new[] { Card(-1, hoop, -0.20f, 0.06f), Card(1, hoop, -0.20f, 0.06f) }, new[] { P(-x, y, hoop), Card(1, hoop, -0.20f, 0.06f) } })
                m.Tube(bar, r, 10, pipe, false);
        }

        // ------------------------------------------------------------ volante e piloto
        /// <summary>Quantos desenhos de volante existem, e qual é o deste carro.</summary>
        public const int Wheels = 3;
        public static int WheelOf(CarSpec s) { Cabins c = CabinOf(s); return c == Cabins.Race ? 0 : c == Cabins.Classic ? 2 : 1; }

        /// <summary>Anel fechado no plano XY, sem emendas entre os gomos.</summary>
        static void Hoop(MeshBuilder m, List<Vector3> path, float radius, int sides, Color color)
        {
            int n = path.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector3 a = path[i], b = path[j];
                Vector3 oa = Vector3.Cross((b - path[(i + n - 1) % n]).normalized, Vector3.forward).normalized, ob = Vector3.Cross((path[(j + 1) % n] - a).normalized, Vector3.forward).normalized;
                for (int k = 0; k < sides; k++)
                {
                    float t0 = 2f * Mathf.PI * k / sides, t1 = 2f * Mathf.PI * (k + 1) / sides, c0 = Mathf.Cos(t0) * radius, c1 = Mathf.Cos(t1) * radius, s0 = Mathf.Sin(t0) * radius, s1 = Mathf.Sin(t1) * radius;
                    m.Facing(a + oa * c0 + P(0f, 0f, s0), b + ob * c0 + P(0f, 0f, s0), b + ob * c1 + P(0f, 0f, s1), a + oa * c1 + P(0f, 0f, s1), oa * (c0 + c1) + P(0f, 0f, s0 + s1), color);
                }
            }
        }

        public static MeshBuilder SteeringWheel() { return SteeringWheel(0); }

        /// <summary>Volante com a origem no centro; o eixo é +Z e gira em torno dele. 0 = corrida, 1 = rua, 2 = clássico.</summary>
        public static MeshBuilder SteeringWheel(int kind)
        {
            MeshBuilder m = new MeshBuilder();
            float r = kind == 0 ? 0.168f : kind == 1 ? 0.178f : 0.186f, thick = kind == 2 ? 0.0115f : 0.0165f;
            Color grip = kind == 2 ? G(0.36f, 0.20f, 0.10f) : G(0.15f, 0.15f, 0.16f);
            List<Vector3> ring = new List<Vector3>();
            int n = 44;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n;
                ring.Add(P(Mathf.Sin(a) * r, Mathf.Max(Mathf.Cos(a) * r, kind == 0 ? -r * 0.80f : kind == 1 ? -r * 0.93f : -r), 0f));
            }
            Set(m, 0f, kind == 2 ? Metal : kind == 0 ? Cloth : Leather);
            Hoop(m, ring, thick, 12, grip);
            if (kind == 2)
            {
                // Três raios de alumínio furados e miolo cromado.
                Set(m, 0f, Metal);
                foreach (float a in new[] { 1.571f, -1.571f, 3.1416f })
                {
                    Vector3 d = P(Mathf.Sin(a), Mathf.Cos(a), 0f), t = P(d.y, -d.x, 0f);
                    for (int s = -1; s <= 1; s += 2) m.Box(d * (r * 0.55f) + t * (s * 0.0105f) + P(0f, 0f, 0.008f), P(0.007f, r * 0.9f, 0.004f), t, d, Vector3.forward, Steel);
                    for (int i = 0; i < 4; i++) m.Box(d * (r * (0.34f + 0.17f * i)) + P(0f, 0f, 0.008f), P(0.016f, 0.008f, 0.004f), t, d, Vector3.forward, Steel);
                }
                m.Cylinder(P(0f, 0f, 0.04f), P(0f, 0f, -0.016f), 0.040f, 0.034f, 24, Steel, Dark);
                return m.Smoothed(40f);
            }
            Color alloy = kind == 0 ? G(0.18f, 0.18f, 0.19f) : Steel;
            // Raios: dois deitados e um (ou dois) para baixo.
            foreach (float a in kind == 0 ? new[] { 1.50f, -1.50f, 2.55f, -2.55f } : new[] { 1.60f, -1.60f, 3.1416f })
            {
                Vector3 d = P(Mathf.Sin(a), Mathf.Cos(a), 0f), t = P(d.y, -d.x, 0f);
                Set(m, 0f, Metal);
                float far = kind == 0 && Mathf.Abs(a) > 2f ? r * 0.86f : r * 0.96f;
                m.Box(d * (far * 0.5f + 0.02f) + P(0f, 0f, 0.008f), P(0.034f, far - 0.04f, 0.007f), t, d, Vector3.forward, alloy);
                if (Mathf.Abs(a) > 2f) continue;
                // Botões ao alcance do polegar.
                Set(m, 0f, Rubber);
                m.Box(d * (r * 0.62f) + P(0f, 0f, 0.000f), P(0.030f, 0.042f, 0.010f), t, d, Vector3.forward, Black);
                Set(m, 0f, Paint);
                if (kind == 0) m.Cylinder(d * (r * 0.66f) - P(0f, 0f, 0.004f), d * (r * 0.66f) - P(0f, 0f, 0.010f), 0.008f, 0.007f, 10, Dark, a > 0f ? G(0.85f, 0.08f, 0.05f) : G(0.10f, 0.55f, 0.20f));
                // Borboletas do câmbio atrás do aro.
                Set(m, 0f, Metal);
                m.Box(d * (r * 0.74f) + P(0f, 0.035f, 0.030f), P(0.060f, 0.034f, 0.004f), t, d, Vector3.forward, G(0.30f, 0.30f, 0.32f));
            }
            Set(m, 0f, kind == 0 ? Rubber : Leather);
            if (kind == 0) m.Cylinder(P(0f, 0f, 0.05f), P(0f, 0f, -0.020f), 0.046f, 0.040f, 20, Dark, Dark);
            else
            {
                // Almofada da buzina com um filete cromado.
                Loft(m, new[] { P(0f, -0.004f, 0.05f), P(0f, -0.004f, 0.01f), P(0f, -0.004f, -0.016f), P(0f, -0.004f, -0.026f) }, new[] { new Vector2(0.050f, 0.044f), new Vector2(0.066f, 0.056f), new Vector2(0.062f, 0.052f), new Vector2(0.040f, 0.032f) }, Vector3.right, Vector3.up, 2.6f, 22, G(0.17f, 0.17f, 0.18f));
                Set(m, 0f, Metal);
                m.Cylinder(P(0f, 0f, -0.024f), P(0f, 0f, -0.0285f), 0.015f, 0.014f, 16, Steel, Steel);
            }
            if (kind == 0)
            {
                // Marca no topo: mostra quanto o volante girou.
                Set(m, 0f, Paint);
                m.Box(P(0f, r, 0f), P(0.032f, thick * 2.15f, thick * 2.15f), G(0.85f, 0.07f, 0.04f));
            }
            return m.Smoothed(40f);
        }

        /// <summary>Piloto de capacete, com as mãos no volante. Aparece só de fora. Origem no olho do piloto; o macacão usa a tinta do carro.</summary>
        public static MeshBuilder Driver()
        {
            MeshBuilder m = new MeshBuilder();
            Color suit = G(0.55f, 0.55f, 0.56f), dark = G(0.07f, 0.07f, 0.075f);
            // Capacete, viseira e queixeira.
            Set(m, 1f, Paint);
            m.Ellipsoid(P(0f, 0.010f, -0.045f), P(0.122f, 0.135f, 0.145f), 20, 14, 1.12f, White);
            Set(m, 0f, Glass);
            m.Ellipsoid(P(0f, 0.014f, -0.022f), P(0.113f, 0.056f, 0.136f), 24, 10, 1.45f, Black);
            Set(m, 0f, Cloth);
            m.Cylinder(P(0f, -0.20f, -0.075f), P(0f, -0.08f, -0.055f), 0.062f, 0.066f, 12, dark, dark);
            // Tronco inclinado no encosto.
            Set(m, 1f, Cloth);
            Loft(m, new[] { P(0f, -0.60f, -0.02f), P(0f, -0.48f, -0.02f), P(0f, -0.32f, -0.055f), P(0f, -0.215f, -0.080f), P(0f, -0.165f, -0.090f) },
                 new[] { new Vector2(0.155f, 0.105f), new Vector2(0.155f, 0.115f), new Vector2(0.185f, 0.120f), new Vector2(0.170f, 0.090f), new Vector2(0.085f, 0.060f) }, Vector3.right, Vector3.forward, 2.4f, 16, suit);
            for (int side = -1; side <= 1; side += 2)
            {
                // Ombro, cotovelo e luva no aro.
                Vector3 a = P(side * 0.175f, -0.235f, -0.070f), b = P(side * 0.245f, -0.395f, 0.170f), c = P(side * 0.168f, -0.215f, 0.500f);
                m.Ellipsoid(a, P(0.066f, 0.066f, 0.066f), 10, 8, 1f, suit);
                m.Cylinder(a, b, 0.056f, 0.046f, 10, suit, suit);
                m.Ellipsoid(b, P(0.048f, 0.048f, 0.048f), 10, 8, 1f, suit);
                m.Cylinder(b, c, 0.045f, 0.032f, 10, suit, suit);
                Set(m, 0f, Cloth);
                m.Ellipsoid(c + P(0f, 0.008f, 0.030f), P(0.036f, 0.044f, 0.044f), 10, 8, 1.3f, dark);
                Set(m, 1f, Cloth);
                // Coxas até embaixo do painel.
                m.Cylinder(P(side * 0.085f, -0.56f, 0.02f), P(side * 0.130f, -0.50f, 0.40f), 0.082f, 0.064f, 10, suit, suit);
            }
            return m.Smoothed(50f);
        }
    }
}
