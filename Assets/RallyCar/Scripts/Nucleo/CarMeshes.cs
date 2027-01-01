using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Modelos dos carros feitos só com código, a partir das medidas de CarSpec e das escolhas de CarLook.
    /// Origem no chão, entre as rodas; +Z é a frente. UV.x: 0 = cor própria, 1 = pintura, 2 = cor das rodas;
    /// UV.y = material (ver constantes abaixo, lidas pelo shader RallyCar/Carro). Em faróis, lanternas e grade a cor do
    /// vértice guarda a posição dentro da peça; vidros e vãos das portas são desenhados pelo shader, ponto a ponto.
    /// </summary>
    public partial class CarMeshes
    {
        public const float Paint = 0f, Glass = 1f, Rubber = 2f, Metal = 3f, HeadLight = 4f, BrakeLight = 5f, Cloth = 6f, Grille = 7f, Canopy = 8f;

        static readonly Color White = new Color(0.86f, 0.86f, 0.85f, 1f), Black = new Color(0.02f, 0.02f, 0.023f, 1f), Dark = new Color(0.05f, 0.05f, 0.055f, 1f),
                              Steel = new Color(0.55f, 0.56f, 0.58f, 1f), 
                              GlassTint = new Color(0.03f, 0.04f, 0.05f, 1f), Rim = new Color(1f, 1f, 1f, 1f), Well = new Color(0.012f, 0.012f, 0.014f, 0.4f);

        readonly CarSpec spec;
        /// <summary>De quem são a frente e a traseira: no criador elas podem vir de outros carros.</summary>
        readonly CarSpec nosed, tailed;
        readonly CarLook look;
        readonly bool fine;
        readonly float ArchRadius, ArchY, FrontAxle, RearAxle, Nose, Tail;
        readonly float[][] Keys;
        // Base da cabine (frente, trás, meia largura), teto (frente, trás, meia largura), cintura e teto.
        readonly float f0, r0, w0, f1, r1, w1, BeltY, RoofY;

        /// <param name="fine">Falso = versão leve, para carros longe da câmera.</param>
        public CarMeshes(CarSpec spec, CarLook look, bool fine)
        {
            this.spec = spec;
            nosed = spec.NoseOf ?? spec;
            tailed = spec.TailOf ?? spec;
            this.look = look;
            this.fine = fine;
            ArchRadius = spec.Open ? 0f : spec.Arch;
            ArchY = spec.WheelRadius + 0.005f;
            FrontAxle = spec.FrontAxle;
            RearAxle = spec.RearAxle;
            Keys = new float[spec.Keys.Length][];
            for (int i = 0; i < Keys.Length; i++) Keys[i] = new[] { spec.Keys[i][0], spec.Keys[i][1] + spec.Lift, spec.Keys[i][2] + spec.Lift, spec.Keys[i][3] };
            Tail = Keys[0][0];
            Nose = Keys[Keys.Length - 1][0];
            float[] c = spec.Cabin;
            f0 = c[0]; r0 = c[1]; w0 = c[2]; f1 = c[3]; r1 = c[4]; w1 = c[5];
            BeltY = c[6] + spec.Lift;
            RoofY = c[7] + spec.Lift;
        }

        // Perfil lateral: altura relativa e largura relativa. O vinco em 0.66 é a linha de caráter da porta.
        static readonly float[] SideH = { 0f, 0.05f, 0.14f, 0.28f, 0.44f, 0.58f, 0.66f, 0.70f, 0.82f, 0.93f, 0.98f, 1f };
        static readonly float[] SideW = { 0.930f, 0.966f, 0.990f, 0.986f, 0.982f, 0.992f, 1f, 0.996f, 0.970f, 0.930f, 0.895f, 0.86f };
        // Nos carros modernos a porta é côncava embaixo do vinco: a luz corre por ela.
        static readonly float[] SideModern = { 0.930f, 0.970f, 0.992f, 0.982f, 0.971f, 0.980f, 1f, 0.999f, 0.978f, 0.938f, 0.897f, 0.86f };

        static void Set(MeshBuilder m, float tint, float material) { m.Uv = new Vector2(tint, material); }
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        /// <summary>Lataria, vidros, faróis e acessórios em uma malha só (uma chamada de desenho por carro).</summary>
        public MeshBuilder Body()
        {
            MeshBuilder m = spec.Model != null ? ModelFile.Part(spec.Model, fine, 0) : null;
            if (m != null)
            {
                // Modelo pronto: só entram por cima as peças escolhidas na garagem e no criador.
                MeshBuilder extra = new MeshBuilder();
                Wing(extra);
                if (spec.RoofLamps) RoofLamps(extra);
                Mods(extra);
                m.Append(extra.Smoothed(33f), Vector3.zero, 0f, Vector3.one, 1f);
                return m;
            }
            m = new MeshBuilder();
            Shell(m);
            if (spec.Open) Frame(m); else Cabin(m);
            if (spec.Bed) Bed(m);
            Lights(m);
            Extras(m, look.Number.ToString());
            Wing(m);
            Mods(m);
            Bend(m);
            return m.Smoothed(33f);
        }

        /// <summary>Frente e traseira arredondadas vistas de cima: os cantos recuam e tudo que está neles vai junto.</summary>
        void Bend(MeshBuilder m)
        {
            if (spec.Open) return;
            float front = FrontAxle + ArchRadius + 0.05f, rear = RearAxle - ArchRadius - 0.05f;
            float f = (nosed.Boxy ? 0.20f : 0.36f) * (Nose - front), b = (tailed.Boxy ? 0.15f : 0.24f) * (rear - Tail);
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vector3 v = m.Vertices[i];
                float u = Mathf.Pow(Mathf.Abs(v.x) / 0.86f, 2.4f);
                v.z += b * u * (1f - Noise.SmoothStep(Tail + 0.02f, rear, v.z)) - f * u * Noise.SmoothStep(front, Nose - 0.02f, v.z);
                m.Vertices[i] = v;
            }
            for (int i = 0; i + 2 < m.Vertices.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(m.Vertices[i + 1] - m.Vertices[i], m.Vertices[i + 2] - m.Vertices[i]);
                if (n.sqrMagnitude > 1e-14f) m.Normals[i] = m.Normals[i + 1] = m.Normals[i + 2] = n / n.magnitude;
            }
        }

        float[] KeyAt(float z)
        {
            int i = 0;
            while (i < Keys.Length - 2 && Keys[i + 1][0] < z) i++;
            float[] a = Keys[Mathf.Max(i - 1, 0)], b = Keys[i], c = Keys[i + 1], d = Keys[Mathf.Min(i + 2, Keys.Length - 1)];
            float t = Mathf.Clamp01((z - b[0]) / (c[0] - b[0]));
            float[] r = { z, 0f, 0f, 0f };
            for (int k = 1; k < 4; k++)
            {
                // Hermite com tangentes por diferença: curva suave sem ondular.
                float span = c[0] - b[0];
                float m0 = (c[k] - a[k]) / Mathf.Max(c[0] - a[0], 0.01f) * span, m1 = (d[k] - b[k]) / Mathf.Max(d[0] - b[0], 0.01f) * span;
                float t2 = t * t, t3 = t2 * t;
                r[k] = (2f * t3 - 3f * t2 + 1f) * b[k] + (t3 - 2f * t2 + t) * m0 + (3f * t2 - 2f * t3) * c[k] + (t3 - t2) * m1;
            }
            return r;
        }

        float SideWidth(float h)
        {
            float[] w = spec.Round || spec.Open ? SideW : SideModern;
            for (int i = 1; i < SideH.Length; i++)
                if (h <= SideH[i]) return Mathf.Lerp(w[i - 1], w[i], (h - SideH[i - 1]) / (SideH[i] - SideH[i - 1]));
            return w[w.Length - 1];
        }

        /// <summary>Ancas: o ombro do carro engorda em cima das rodas, mais atrás.</summary>
        float Haunch(float z, float h)
        {
            if (spec.Open) return 0f;
            float a = (z - RearAxle - 0.04f) / 0.46f, b = (z - FrontAxle + 0.02f) / 0.42f;
            return (0.034f * Mathf.Exp(-a * a) + 0.018f * Mathf.Exp(-b * b)) * (spec.Boxy ? 0.5f : 1f) * Noise.SmoothStep(0.30f, 0.72f, h);
        }

        /// <summary>Meia largura da lataria em (z, y): usada para colar adesivos na porta.</summary>
        float WidthAt(float z, float y)
        {
            float[] k = KeyAt(z);
            float h = Mathf.Clamp01((y - k[1]) / (k[2] - k[1]));
            return k[3] * SideWidth(h) + Haunch(z, h);
        }

        float ArchTop(float z)
        {
            float d = Mathf.Min(Mathf.Abs(z - FrontAxle), Mathf.Abs(z - RearAxle));
            return d >= ArchRadius ? -1f : ArchY + Mathf.Sqrt(ArchRadius * ArchRadius - d * d);
        }

        void Shell(MeshBuilder m)
        {
            // Estações ao longo do carro, mais densas nos arcos das rodas.
            List<float> zs = new List<float>();
            int steps = fine ? 60 : 18, around = fine ? 18 : 7, n = fine ? 24 : 9; // n = pontos de cada lado, de baixo até o topo
            for (int i = 0; i <= steps; i++) zs.Add(Mathf.Lerp(Tail, Nose, i / (float)steps));
            foreach (float axle in spec.Open ? new float[0] : new[] { FrontAxle, RearAxle })
            {
                zs.RemoveAll(z => Mathf.Abs(z - axle) < ArchRadius + 0.03f);
                for (int i = 0; i <= around; i++) zs.Add(axle - ArchRadius * 0.9999f * Mathf.Cos(Mathf.PI * i / around));
                zs.Add(axle - ArchRadius - 0.001f); zs.Add(axle + ArchRadius + 0.001f);
            }
            zs.Sort();

            for (int i = 0; i < zs.Count - 1; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3[] a = Rib(zs[i], side, n), b = Rib(zs[i + 1], side, n);
                    for (int k = 0; k < n - 1; k++)
                    {
                        float y = (a[k].y + b[k + 1].y) * 0.5f, z = (zs[i] + zs[i + 1]) * 0.5f;
                        // Nos fechados a saia preta é desenhada pelo shader, com borda reta.
                        bool skirt = spec.Open && y < 0.345f + spec.Lift * 1.4f;
                        Set(m, skirt ? 0f : 1f, skirt ? Rubber : Paint);
                        Color c = skirt ? Dark : White;
                        if (side > 0) m.Quad(a[k], a[k + 1], b[k + 1], b[k], c);
                        else m.Quad(a[k], b[k], b[k + 1], a[k + 1], c);
                    }
                    // Assoalho e caixa de roda.
                    float inner = (spec.HalfTrack - spec.TyreWidth - 0.06f) * side;
                    bool arch = ArchTop((zs[i] + zs[i + 1]) * 0.5f) > 0f;
                    Set(m, 0f, Rubber);
                    Vector3 ai = P(arch ? inner : 0f, a[0].y, zs[i]), bi = P(arch ? inner : 0f, b[0].y, zs[i + 1]);
                    if (side > 0) m.Quad(ai, a[0], b[0], bi, Well); else m.Quad(ai, bi, b[0], a[0], Well);
                    if (!arch) continue;
                    float floor = 0.25f + spec.Lift;
                    Vector3 af = P(inner, floor, zs[i]), bf = P(inner, floor, zs[i + 1]);
                    if (side > 0) { m.Quad(af, ai, bi, bf, Well); m.Quad(P(0f, floor, zs[i]), af, bf, P(0f, floor, zs[i + 1]), Well); }
                    else { m.Quad(af, bf, bi, ai, Well); m.Quad(P(0f, floor, zs[i]), P(0f, floor, zs[i + 1]), bf, af, Well); }
                }
                // Capô e tampa: fecham o topo com leve abaulado.
                Lid(m, zs[i], zs[i + 1]);
            }
            Cap(m, zs[0], n, false);
            Cap(m, zs[zs.Count - 1], n, true);

            if (spec.Open) return;
            foreach (float axle in new[] { FrontAxle, RearAxle })
                for (int side = -1; side <= 1; side += 2) Flare(m, axle, side);
        }

        Vector3[] Rib(float z, int side, int n)
        {
            float[] k = KeyAt(z);
            float from = Mathf.Max(k[1], Mathf.Min(ArchTop(z), k[2] - 0.06f));
            Vector3[] r = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float y = from + (k[2] - from) * (1f - (1f - t) * (1f - 0.25f * t));
                float h = Mathf.Clamp01((y - k[1]) / (k[2] - k[1]));
                r[i] = P(side * (k[3] * SideWidth(h) + Haunch(z, h)), y, z);
            }
            return r;
        }

        void Lid(MeshBuilder m, float z0, float z1)
        {
            int n = fine ? 14 : 6;
            float[] a = KeyAt(z0), b = KeyAt(z1);
            for (int i = 0; i < n; i++)
            {
                float u0 = -1f + 2f * i / n, u1 = -1f + 2f * (i + 1) / n;
                Color c = White;
                // Vão da cabine: aberto, para a câmera interna enxergar o painel.
                if (z0 > r0 + 0.17f && z1 < f0 - 0.18f && i > 0 && i < n - 1) continue;
                // Caçamba aberta.
                if (spec.Bed && z0 > Tail + 0.08f && z1 < r0 + 0.02f && i > 0 && i < n - 1) continue;
                Set(m, 1f, Paint);
                m.Quad(LidPoint(a, u0), LidPoint(b, u0), LidPoint(b, u1), LidPoint(a, u1), c);
            }
        }

        Vector3 LidPoint(float[] k, float u)
        {
            float w = k[3] * SideW[SideW.Length - 1] + Haunch(k[0], 1f);
            // Dois vincos no capô e um abaulado geral.
            float bulge = 0.045f * (1f - u * u) + 0.012f * Noise.SmoothStep(0.62f, 0.5f, Mathf.Abs(u)) * Noise.SmoothStep(0.8f, 1.1f, k[0]);
            return P(u * w, k[2] + bulge * (spec.Bed && k[0] < 0f ? 0f : 1f) * Noise.SmoothStep(0.02f, 0.24f, Mathf.Min(Nose + 0.02f - k[0], k[0] - Tail + 0.02f)), k[0]);
        }

        void Cap(MeshBuilder m, float z, int n, bool front)
        {
            Vector3[] r = Rib(z, 1, n);
            int columns = fine ? 14 : 6;
            Set(m, 1f, Paint);
            for (int i = 0; i < n - 1; i++)
                for (int c = 0; c < columns; c++)
                {
                    float u0 = -1f + 2f * c / columns, u1 = -1f + 2f * (c + 1) / columns;
                    Vector3 a = End(r[i].x * u0, r[i].y, front), b = End(r[i + 1].x * u0, r[i + 1].y, front), d = End(r[i + 1].x * u1, r[i + 1].y, front), e = End(r[i].x * u1, r[i].y, front);
                    m.Facing(a, b, d, e, front ? Vector3.forward : Vector3.back, White);
                }
        }

        /// <summary>Ponto na face da frente ou de trás, que é levemente estufada.</summary>
        Vector3 End(float x, float y, bool front)
        {
            float[] k = front ? Keys[Keys.Length - 1] : Keys[0];
            float v = Mathf.Clamp01((y - k[1]) / (k[2] - k[1])), u = Mathf.Clamp(x / k[3], -1f, 1f);
            float dome = 0.045f * 4f * v * (1f - v) * (1f - u * u);
            return P(x, y, front ? k[0] + dome : k[0] - dome);
        }

        /// <summary>Peça colada na frente ou na traseira, com cantos chanfrados. A cor guarda a posição dentro dela quando "coords".</summary>
        void Face(MeshBuilder m, bool front, float y0, float y1, float w0, float w1, float lift, float material, Color color, bool coords, float center = 0f, int cols = 0)
        {
            int nx = cols > 0 ? cols : fine ? 12 : 4;
            float[] rows = { 0f, 0.12f, 0.35f, 0.65f, 0.88f, 1f }, trim = { 0.10f, 0f, 0f, 0f, 0f, 0.10f };
            float out1 = front ? lift : -lift, tall = y1 - y0;
            Set(m, 0f, material);
            for (int r = 0; r < rows.Length - 1; r++)
                for (int c = 0; c < nx; c++)
                {
                    float a = c / (float)nx, b = (c + 1f) / nx, h0 = Mathf.Lerp(w0, w1, rows[r]) - trim[r] * tall * 2f, h1 = Mathf.Lerp(w0, w1, rows[r + 1]) - trim[r + 1] * tall * 2f;
                    float ya = Mathf.Lerp(y0, y1, rows[r]), yb = Mathf.Lerp(y0, y1, rows[r + 1]);
                    Vector3 o = P(0f, 0f, out1);
                    Vector3 p0 = End(center + (2f * a - 1f) * h0, ya, front) + o, p1 = End(center + (2f * a - 1f) * h1, yb, front) + o, p2 = End(center + (2f * b - 1f) * h1, yb, front) + o, p3 = End(center + (2f * b - 1f) * h0, ya, front) + o;
                    if (!coords) { m.Facing(p0, p1, p2, p3, front ? Vector3.forward : Vector3.back, color); continue; }
                    Local(m, p0, p1, p2, p3, a, b, rows[r], rows[r + 1], front ? Vector3.forward : Vector3.back);
                }
        }

        /// <summary>Quadrilátero cuja cor guarda a posição (u, v) dentro da peça.</summary>
        static void Local(MeshBuilder m, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u0, float u1, float v0, float v1, Vector3 outward)
        {
            int first = m.Colors.Count;
            m.Facing(p0, p1, p2, p3, outward, White);
            for (int i = first; i < m.Colors.Count; i++)
            {
                Vector3 p = m.Vertices[i];
                bool right = p == p2 || p == p3, high = p == p1 || p == p2;
                m.Colors[i] = new Color(right ? u1 : u0, high ? v1 : v0, 0f, 1f);
            }
        }

        /// <summary>Barra larga que acompanha a curva da frente ou da traseira.</summary>
        void Bar(MeshBuilder m, Vector3 center, Vector3 size, Color color)
        {
            int n = fine ? 10 : 4;
            for (int i = 0; i < n; i++) m.Box(center + P(size.x * ((i + 0.5f) / n - 0.5f), 0f, 0f), P(size.x / n, size.y, size.z), color);
        }

        /// <summary>Para-lama musculoso: sai da caixa de roda, incha e volta a se fundir com a lateral.</summary>
        void Flare(MeshBuilder m, float axle, int side)
        {
            int n = fine ? 26 : 9;
            // Utilitários têm para-lama preto, de plástico.
            bool plastic = spec.Boxy && !spec.Painted;
            Color tone = plastic ? Dark : White;
            Set(m, plastic ? 0f : 1f, plastic ? Rubber : Paint);
            float fat = (spec.Boxy ? 1f : spec.Round ? 0.55f : 1.15f) + spec.Wide;
            float[] reach = spec.Boxy ? new[] { 0f, 0f, 0.035f, 0.085f } : fine ? new[] { 0f, 0f, 0.012f, 0.045f, 0.09f, 0.135f, 0.18f } : new[] { 0f, 0f, 0.05f, 0.18f };
            float[] lift = spec.Boxy ? new[] { -0.06f, 0.040f, 0.038f, -0.004f } : fine ? new[] { -0.06f, 0.036f, 0.044f, 0.041f, 0.027f, 0.012f, -0.014f } : new[] { -0.06f, 0.040f, 0.038f, -0.012f };
            Vector3[] last = null;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * (-0.03f + 1.06f * i / n), cz = Mathf.Cos(a), sy = Mathf.Sin(a);
                Vector3[] ring = new Vector3[reach.Length];
                for (int k = 0; k < reach.Length; k++)
                {
                    float r = ArchRadius - 0.004f + reach[k], z = axle + cz * r, y = ArchY + sy * r, top = KeyAt(z)[2] - 0.012f;
                    // Perto do capô não há altura para o arco inteiro: a borda para na quina.
                    if (y > top) y = top;
                    float push = lift[k] * (k == 0 ? 1f : fat);
                    // Não invade o farol.
                    if (axle > 0f && k > 1 && !spec.Round) push = Mathf.Lerp(push, -0.016f, Noise.SmoothStep(-0.10f, -0.02f, z - Nose + (spec.Boxy ? 0.24f : 0.42f)) * Noise.SmoothStep(0.52f, 0.62f, (y - KeyAt(z)[1]) / (top - KeyAt(z)[1])));
                    ring[k] = P(side * (WidthAt(z, y) + push), y, z);
                }
                if (last != null)
                    for (int k = 0; k < reach.Length - 1; k++)
                    {
                        if (side > 0) m.Quad(last[k], ring[k], ring[k + 1], last[k + 1], tone);
                        else m.Quad(last[k], last[k + 1], ring[k + 1], ring[k], tone);
                    }
                last = ring;
            }
        }

        /// <summary>Remendo que acompanha a curva do capô. u vai de -1 a 1 na largura dele.</summary>
        void OnLid(MeshBuilder m, float z0, float z1, float u0, float u1, float skew, float lift0, float lift1, Color color)
        {
            int n = fine ? 6 : 2;
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(u0, u1, i / (float)n), b = Mathf.Lerp(u0, u1, (i + 1f) / n);
                Vector3 l0 = Vector3.up * lift0, l1 = Vector3.up * lift1;
                m.Facing(LidPoint(KeyAt(z0), a) + l0, LidPoint(KeyAt(z1), a + skew) + l1, LidPoint(KeyAt(z1), b + skew) + l1, LidPoint(KeyAt(z0), b) + l0, Vector3.up, color);
            }
        }

        // ------------------------------------------------------------ cabine
        /// <summary>Frente, traseira e meia largura da cabine a uma altura t.</summary>
        void CabinSize(float t, out float front, out float rear, out float width)
        {
            front = Mathf.Lerp(f0, f1, t * (0.72f + 0.28f * t));
            rear = Mathf.Lerp(r0, r1, Mathf.Pow(t, 1.5f));
            width = Mathf.Lerp(w0, w1, Mathf.Pow(t, 1.25f));
        }

        Vector3 CabinPoint(int i, int n, float t)
        {
            // t: 0 na cintura, 1 no teto. Retângulo arredondado que encolhe ao subir.
            float zf, zr, w;
            CabinSize(t, out zf, out zr, out w);
            float a = 2f * Mathf.PI * i / n;
            float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            // Superelipse: laterais retas, cantos redondos.
            float e = spec.Boxy ? 0.24f : spec.Round ? 0.46f : 0.36f;
            float sx = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), e), sz = Mathf.Sign(cz) * Mathf.Pow(Mathf.Abs(cz), e);
            float mid = (zf + zr) * 0.5f, half = (zf - zr) * 0.5f;
            float y = Mathf.Lerp(BeltY - 0.03f, RoofY, t);
            return P(sx * w, y, mid + sz * half);
        }

        void Cabin(MeshBuilder m)
        {
            int n = fine ? 96 : 40, rows = fine ? 14 : 5;
            Set(m, 1f, Canopy);
            for (int l = 0; l < rows; l++)
                for (int i = 0; i < n; i++)
                    m.Quad(CabinPoint(i, n, l / (float)rows), CabinPoint(i, n, (l + 1f) / rows), CabinPoint(i + 1, n, (l + 1f) / rows), CabinPoint(i + 1, n, l / (float)rows), White);
            // Teto levemente abaulado.
            int rings = fine ? 7 : 3;
            Set(m, spec.BlackRoof ? 0f : 1f, spec.BlackRoof ? Glass : Paint);
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Roof(i, n, r / (float)rings), b = Roof(i, n, (r + 1f) / rings), c = Roof(i + 1, n, (r + 1f) / rings), d = Roof(i + 1, n, r / (float)rings);
                    m.Quad(a, b, c, d, spec.BlackRoof ? GlassTint : White);
                }
            }
        }

        Vector3 Roof(int i, int n, float t)
        {
            Vector3 e = CabinPoint(i, n, 1f), c = P(0f, RoofY, (f1 + r1) * 0.5f);
            Vector3 p = e + (c - e) * t;
            p.y = RoofY + 0.05f * (1f - (1f - t) * (1f - t));
            return p;
        }

        // ------------------------------------------------------------ faróis e lanternas
        /// <summary>Ponto do farol: anda pela lateral até a frente e dobra para a face dianteira.</summary>
        Vector3 LampPoint(float u, float v, int side, float from, float tall)
        {
            const float corner = 0.70f;
            float lift = 0.011f, z = Mathf.Lerp(from, Nose, Mathf.Min(1f, u / corner)), high = Height(z, 0.955f);
            float y = high - tall * (0.26f + 0.74f * Noise.SmoothStep(0f, 0.8f, u)) * (1f - v);
            if (u <= corner) return P(side * (WidthAt(z, y) + lift), y, z);
            float x = WidthAt(Nose, y) - (u - corner) / (1f - corner) * (nosed.Boxy ? 0.20f : 0.15f);
            // A ponta de dentro sobe, seguindo a grade.
            y += (u - corner) / (1f - corner) * (1f - v) * tall * 0.30f;
            Vector3 p = End(x, y, true);
            return P(side * p.x, p.y, p.z + lift);
        }

        /// <summary>Lanterna: da tampa traseira até a lateral.</summary>
        Vector3 TailPoint(float u, float v, int side, float low, float high)
        {
            const float corner = 0.72f;
            float y = Mathf.Lerp(low + (1f - Mathf.Min(1f, u / 0.45f)) * (high - low) * 0.35f, high, v), lift = 0.007f;
            if (u <= corner)
            {
                float outer = WidthAt(Tail, y), x = Mathf.Lerp(Keys[0][3] * (tailed.Boxy ? 0.70f : 0.42f), outer, u / corner);
                Vector3 p = End(x, y, false);
                return P(side * (p.x + lift * u), p.y, p.z - lift);
            }
            float z = Tail + (u - corner) / (1f - corner) * 0.20f;
            return P(side * (WidthAt(z, y) + lift), y, z - lift * (1f - (u - corner) / (1f - corner)));
        }

        float Height(float z, float h) { float[] k = KeyAt(z); return Mathf.Lerp(k[1], k[2], h); }

        void Strip(MeshBuilder m, System.Func<float, float, Vector3> point, int side, float material)
        {
            int nu = fine ? 20 : 7, nv = fine ? 4 : 2;
            Set(m, 0f, material);
            for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                {
                    float u0 = i / (float)nu, u1 = (i + 1f) / nu, v0 = k / (float)nv, v1 = (k + 1f) / nv;
                    Vector3 p = point(u0, v0);
                    Local(m, p, point(u0, v1), point(u1, v1), point(u1, v0), u0, u1, v0, v1, P(p.x, 0f, p.z * 0.5f));
                }
        }

        /// <summary>Lente redonda: refletor, lâmpada e vidro são desenhados pelo shader.</summary>
        void Lens(MeshBuilder m, Vector3 center, float radius)
        {
            int n = fine ? 28 : 12;
            Set(m, 1f, HeadLight);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                Vector3 d0 = P(Mathf.Cos(a), Mathf.Sin(a), 0f), d1 = P(Mathf.Cos(b), Mathf.Sin(b), 0f);
                int first = m.Colors.Count;
                // Vidro abaulado: centro à frente da borda.
                m.Facing(center + P(0f, 0f, radius * 0.22f), center + d0 * radius, center + d1 * radius, center + P(0f, 0f, radius * 0.22f), Vector3.forward, White);
                for (int k = first; k < m.Colors.Count; k++)
                {
                    Vector3 p = (m.Vertices[k] - center) / radius;
                    m.Colors[k] = new Color(p.x * 0.5f + 0.5f, p.y * 0.5f + 0.5f, 0f, 1f);
                }
            }
        }

        void RoofLamps(MeshBuilder m)
        {
            float y = RoofY + (spec.Open ? 0.09f : 0.14f), z = f1 - 0.10f;
            Set(m, 0f, Metal);
            m.Tube(new[] { P(-w1 * 0.92f, y - 0.10f, z), P(w1 * 0.92f, y - 0.10f, z) }, 0.018f, 6, Dark, false);
            for (int i = 0; i < 4; i++) Spot(m, (i - 1.5f) * 0.27f, y, z, 0.85f);
        }

        void Lights(MeshBuilder m)
        {
            float[] nose = Keys[Keys.Length - 1], back = Keys[0];
            float brow = KeyAt(Nose - 0.075f)[2] + 0.027f, mid = Mathf.Lerp(nose[1], nose[2], 0.62f), wide = nose[3];
            float high = Mathf.Lerp(back[1], back[2], 0.70f);
            int sides = fine ? 28 : 10;
            for (int side = -1; side <= 1; side += 2)
            {
                if (nosed.Round4 > 0f)
                {
                    // Farol redondo embutido: aro preto, lente e anel.
                    float rr = nosed.Round4;
                    Vector3 c = End(side * (WidthAt(Nose, brow - 0.1f) - rr - 0.035f), Height(Nose, 0.955f) - rr - 0.008f, true);
                    Set(m, 0f, Rubber);
                    m.Cylinder(c - P(0f, 0f, 0.05f), c + P(0f, 0f, 0.016f), rr * 1.16f, rr * 1.10f, sides, Dark, Dark);
                    Lens(m, c + P(0f, 0f, 0.018f), rr);
                }
                else if (nosed.Round || spec.Open)
                {
                    // Farol redondo, de carro antigo, com aro cromado.
                    float x = side * (spec.Open ? 0.30f : wide * 0.76f), y = brow - (spec.Open ? -0.10f : 0.115f), z = Nose - (spec.Open ? 0.18f : 0.085f);
                    Set(m, 0f, Metal);
                    m.Cylinder(P(x, y, z - 0.10f), P(x, y, z + 0.055f), 0.075f, 0.106f, sides, Steel, Steel);
                    m.Cylinder(P(x, y, z + 0.055f), P(x, y, z + 0.066f), 0.106f, 0.098f, sides, Steel, Steel);
                    Lens(m, P(x, y, z + 0.068f), 0.092f);
                }
                else
                {
                    int s = side;
                    float tall = nosed.LampTall, from = Nose - (nosed.Boxy ? 0.24f : 0.42f);
                    Strip(m, (u, v) => LampPoint(u, v, s, from, tall), side, HeadLight);
                }
                if (tailed.RoundTail > 0)
                {
                    // Lanternas redondas: uma ou duas de cada lado.
                    for (int i = 0; i < tailed.RoundTail; i++)
                    {
                        float rr = tailed.RoundTail > 1 ? 0.066f - 0.012f * i : 0.074f;
                        Vector3 c = End(side * (back[3] * 0.80f - i * 0.165f), high, false);
                        Set(m, 0f, Rubber);
                        m.Cylinder(c + P(0f, 0f, 0.03f), c - P(0f, 0f, 0.016f), rr * 1.16f, rr * 1.12f, sides, Black, Black);
                        Set(m, 0f, BrakeLight);
                        m.Cylinder(c - P(0f, 0f, 0.012f), c - P(0f, 0f, 0.024f), rr, rr * 0.86f, sides, new Color(0.5f, 0.5f, 0f, 1f), new Color(0.5f, 0.5f, 0f, 1f));
                    }
                }
                else if (tailed.Round)
                {
                    Set(m, 0f, Metal);
                    Vector3 c = End(side * back[3] * 0.72f, high, false);
                    m.Cylinder(c, c - P(0f, 0f, 0.022f), 0.062f, 0.055f, sides, Steel, Steel);
                    Set(m, 0f, BrakeLight);
                    m.Cylinder(c - P(0f, 0f, 0.020f), c - P(0f, 0f, 0.040f), 0.050f, 0.030f, sides, new Color(0.5f, 0.5f, 0f, 1f), new Color(0.5f, 0.5f, 0f, 1f));
                }
                else
                {
                    int s = side;
                    float half = tailed.Boxy ? 0.15f : 0.068f;
                    Strip(m, (u, v) => TailPoint(u, v, s, high - half, high + half), side, BrakeLight);
                }
            }
            // Grade de cima, entrada de ar grande e nichos do para-choque.
            float tallNose = nose[2] - nose[1], lampLow = Height(Nose, 0.955f) - nosed.LampTall;
            if (nosed.Face != null) Mouth(m, nosed.Face);
            else if (!spec.Open)
            {
                float gy1 = Height(Nose, 0.90f), gy0 = nosed.Boxy ? Height(Nose, 0.46f) : Mathf.Max(lampLow + 0.045f, Height(Nose, 0.68f));
                float inner = nosed.Round ? wide * 0.55f : WidthAt(Nose, gy1) - (nosed.Boxy ? 0.24f : 0.19f);
                Face(m, true, gy0, gy1, inner * 0.92f, inner, 0.004f, Grille, Black, true);
                // Emblema.
                Set(m, 0f, Metal);
                Vector3 e = End(0f, (gy0 + gy1) * 0.5f, true);
                m.Cylinder(e, e + P(0f, 0f, 0.012f), 0.028f, 0.024f, sides, Steel, Steel);
                float low1 = gy0 - 0.045f, low0 = nose[1] + tallNose * 0.06f;
                if (!nosed.Round && low1 - low0 > 0.05f) Face(m, true, low0, low1, wide * 0.72f, wide * 0.58f, 0.004f, Grille, Black, true);
                if (fine && !nosed.Boxy && !nosed.Round && low1 - low0 > 0.08f)
                    for (int side = -1; side <= 1; side += 2) Face(m, true, low0 + 0.02f, low1 - 0.005f, 0.045f, 0.055f, 0.005f, Rubber, Black, false, side * wide * 0.84f);
            }
            else { Set(m, 0f, Rubber); m.Box(P(0f, mid, Nose - 0.008f), P(wide * 1.38f, 0.13f, 0.03f), Black); }
            Set(m, 0f, Rubber);
            if (!spec.Open && !nosed.Round) Bar(m, P(0f, nose[1] - 0.004f, Nose - 0.02f), P(wide * 1.90f, 0.022f, 0.15f), Dark);
            if (nosed.Round) { Set(m, 0f, Metal); Bar(m, P(0f, nose[1] + 0.06f, Nose + 0.035f), P(wide * 1.95f, 0.055f, 0.03f), Steel); }
            if (tailed.Round) { Set(m, 0f, Metal); Bar(m, P(0f, back[1] + 0.07f, Tail - 0.04f), P(back[3] * 1.95f, 0.055f, 0.03f), Steel); }
            Set(m, 0f, Metal);
            m.Box(P(0f, Keys[Keys.Length - 3][1] - 0.005f, Nose - 0.30f), P(wide * 1.35f, 0.03f, 0.34f), Steel);
            // Faróis auxiliares.
            float ly = KeyAt(Nose - 0.22f)[2] + 0.04f;
            for (int i = 0; i < spec.Lamps && !spec.Open; i++)
            {
                float x = (i - (spec.Lamps - 1) * 0.5f) * 0.24f;
                Spot(m, x, ly - 0.012f, Nose - 0.06f - 0.05f * Mathf.Abs(x) / 0.24f, 0.78f);
            }
            if (spec.RoofLamps) RoofLamps(m);
            // Barra de proteção dos utilitários.
            if (nosed.Boxy && !nosed.Clean)
            {
                Set(m, 0f, Metal);
                for (int side = -1; side <= 1; side += 2)
                    m.Tube(new[] { P(side * 0.34f, mid - 0.24f, Nose - 0.02f), P(side * 0.34f, mid - 0.10f, Nose + 0.09f), P(side * 0.32f, brow + 0.03f, Nose + 0.08f), P(0f, brow + 0.05f, Nose + 0.09f) }, 0.026f, 8, Dark, false);
            }
            // Placa, friso escuro entre as lanternas e defletor de baixo.
            float plate = spec.Open || tailed.Boxy || tailed.Round ? high : high - 0.005f;
            if (!spec.Open && !tailed.Round && !tailed.Boxy) Face(m, false, high - 0.050f, high + 0.050f, back[3] * 0.40f, back[3] * 0.40f, 0.004f, Rubber, Black, false);
            if (!spec.Open && !tailed.Round)
            {
                // Para-choque de trás: base preta, emenda e refletores.
                float bottom = Height(Tail, 0.02f), seam = Height(Tail, tailed.Boxy ? 0.40f : 0.47f);
                Face(m, false, bottom, Height(Tail, 0.27f), back[3] * 0.80f, back[3] * 0.66f, 0.005f, Rubber, Dark, false);
                Face(m, false, seam, seam + 0.005f, back[3] * 0.86f, back[3] * 0.86f, 0.0025f, Rubber, Black, false);
                for (int side = -1; side <= 1; side += 2)
                {
                    Face(m, false, Height(Tail, 0.30f), Height(Tail, 0.30f) + 0.026f, 0.085f, 0.085f, 0.006f, BrakeLight, new Color(0.5f, 0.17f, 0f, 1f), false, side * back[3] * 0.70f);
                    Set(m, 0f, Rubber);
                }
            }
            // Filete aceso ligando as duas lanternas.
            if (!spec.Open && !tailed.Round && !tailed.Boxy) Face(m, false, high + 0.052f, high + 0.066f, back[3] * 0.44f, back[3] * 0.44f, 0.008f, BrakeLight, new Color(0.5f, 0.17f, 0f, 1f), false);
            Vector3 at = End(0f, plate, false);
            Set(m, 0f, Paint);
            m.Box(at - P(0f, 0f, 0.012f), P(0.40f, 0.105f, 0.012f), White);
            Set(m, 0f, Rubber);
            if (fine) StrokeText.Write(m, spec.Clean ? Nicknames.Plate(spec.Name) : "RALLY" + look.Number, at - P(0f, 0f, 0.0195f), P(1f, 0f, 0f), Vector3.up, 0.0058f, Black);
            if (spec.Open) return;
            // Terceira luz de freio.
            Set(m, 0f, BrakeLight);
            m.Box(P(0f, RoofY - 0.022f, r1 - 0.035f), P(0.30f, 0.018f, 0.03f), new Color(0.5f, 0.5f, 0f, 1f));
        }

        /// <summary>Grade e para-choque dos carros de rua, conforme a ficha.</summary>
        void Mouth(MeshBuilder m, Front f)
        {
            float wide = Keys[Keys.Length - 1][3], y0 = Height(Nose, f.Low), y1 = Height(Nose, f.High), full = WidthAt(Nose, y1) - (nosed.Round4 > 0f ? nosed.Round4 * 2f + 0.09f : nosed.Boxy ? 0.225f : 0.175f);
            float a = full * f.WideLow, b = full * f.WideHigh;
            Color edge = f.Frame == 2 ? new Color(0.72f, 0.03f, 0.03f, 1f) : f.Frame == 3 ? Black : Steel;
            if (y1 - y0 > 0.02f && f.Style == Front.Fill.Twin)
            {
                // Dois rins altos, com lâminas deitadas.
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = side * 0.150f;
                    Face(m, true, y0 - 0.014f, y1 + 0.010f, 0.112f, 0.118f, 0.004f, Metal, Steel, false, x, fine ? 5 : 2);
                    Face(m, true, y0, y1, 0.101f, 0.107f, 0.009f, Rubber, Black, false, x, fine ? 5 : 2);
                    for (int i = 1; i < 7 && fine; i++) { float y = Mathf.Lerp(y0, y1, i / 7f); Face(m, true, y - 0.006f, y + 0.006f, 0.097f, 0.097f, 0.015f, Metal, Dark, false, x, 3); }
                }
            }
            else if (y1 - y0 > 0.02f && f.Style == Front.Fill.Slots)
            {
                // Sete rasgos na própria lataria.
                for (int i = 0; i < 7; i++)
                {
                    float x = (i - 3) * b * 2f / 7f;
                    Face(m, true, y0 - 0.006f, y1 + 0.006f, b * 0.106f, b * 0.106f, 0.004f, Rubber, Dark, false, x, 2);
                    Face(m, true, y0, y1, b * 0.088f, b * 0.088f, 0.007f, Rubber, Black, false, x, 2);
                }
            }
            else if (y1 - y0 > 0.02f)
            {
                if (f.Frame > 0) Face(m, true, y0 - 0.016f, y1 + 0.014f, a + 0.020f, b + 0.020f, 0.005f, f.Frame == 1 ? Metal : Rubber, edge, false);
                bool mesh = f.Style == Front.Fill.Mesh || f.Style == Front.Fill.Block;
                Face(m, true, y0, y1, a, b, 0.010f, mesh ? Grille : Rubber, Black, mesh);
                int bars = f.Style == Front.Fill.Bars ? 15 : 0, slats = f.Style == Front.Fill.Slats ? (nosed.Round4 > 0f ? 5 : 3) : 0;
                for (int i = 0; i < bars && fine; i++)
                {
                    float u = (i + 0.5f) / bars * 2f - 1f;
                    Face(m, true, y0 + 0.012f, y1 - 0.010f, 0.0075f, 0.0075f, 0.018f, Metal, Steel, false, u * Mathf.Min(a, b) * 0.97f, 1);
                }
                for (int i = 0; i < slats; i++)
                {
                    float t = (i + 0.5f) / slats, y = Mathf.Lerp(y0, y1, t), w = Mathf.Lerp(a, b, t) * 0.975f;
                    Face(m, true, y - 0.011f, y + 0.011f, w, w, 0.018f, nosed.Round4 > 0f ? Rubber : Metal, nosed.Round4 > 0f ? Dark : Steel, false);
                }
                if (f.Style == Front.Fill.Block)
                {
                    // Barra grossa no meio, com o nome em relevo.
                    float y = Mathf.Lerp(y0, y1, 0.66f);
                    Face(m, true, y - 0.055f, y + 0.055f, Mathf.Lerp(a, b, 0.6f), Mathf.Lerp(a, b, 0.7f), 0.020f, Rubber, Dark, false);
                    Set(m, 0f, Metal);
                    if (fine) StrokeText.Write(m, Nicknames.Plate(spec.Name), (x, h) => End(-x, y + h, true) + P(0f, 0f, 0.0245f), 0.0075f, Steel, 2.2f, 4);
                }
                else if (!nosed.Low && f.Style != Front.Fill.Bars)
                {
                    // Emblema liso, sem marca.
                    Set(m, 0f, Metal);
                    Vector3 e = End(0f, Mathf.Lerp(y0, y1, 0.62f), true) + P(0f, 0f, 0.012f);
                    m.Cylinder(e, e + P(0f, 0f, 0.014f), 0.034f, 0.029f, fine ? 24 : 8, Steel, Steel);
                }
            }
            float l0 = Height(Nose, f.MouthLow), l1 = Height(Nose, f.MouthHigh);
            if (l1 - l0 > 0.03f) Face(m, true, l0, l1, wide * f.MouthWideLow, wide * f.MouthWideHigh, 0.004f, Grille, Black, true);
            if (f.Corners && fine)
                for (int side = -1; side <= 1; side += 2)
                {
                    float c0 = Height(Nose, 0.12f), c1 = Height(Nose, nosed.Boxy ? 0.40f : 0.46f);
                    Face(m, true, c0, c1, 0.070f, 0.046f, 0.006f, Rubber, Black, false, side * wide * 0.83f, 4);
                    // Farolete de neblina.
                    Set(m, 0f, Metal);
                    Vector3 c = End(side * wide * 0.83f, Mathf.Lerp(c0, c1, 0.5f), true);
                    m.Cylinder(c, c + P(0f, 0f, 0.014f), 0.030f, 0.026f, 16, Steel, White);
                }
            Set(m, 0f, Rubber);
            Bar(m, P(0f, Keys[Keys.Length - 1][1] - 0.004f, Nose - 0.03f), P(wide * 1.86f, 0.026f, 0.17f), Dark);
            if (f.RedLip) { Set(m, 0f, Paint); Bar(m, P(0f, Keys[Keys.Length - 1][1] - 0.010f, Nose + 0.050f), P(wide * 1.80f, 0.010f, 0.012f), new Color(0.72f, 0.03f, 0.03f, 1f)); Set(m, 0f, Rubber); }
            if (nosed.Bumper)
            {
                // Para-choque preto saliente, na frente e atrás.
                float tall = nosed.Boxy ? 0.15f : 0.085f, fy = Height(Nose, nosed.Boxy ? 0.20f : 0.36f), ry = Height(Tail, nosed.Boxy ? 0.16f : 0.30f);
                Bar(m, P(0f, fy, Nose + 0.045f), P(wide * 2.02f, tall, 0.13f), Dark);
                if (tailed.Bumper) Bar(m, P(0f, ry, Tail - 0.045f), P(Keys[0][3] * 2.02f, tall, 0.13f), Dark);
            }
            // Placa preta com o nome sorteado.
            Vector3 at = End(0f, Height(Nose, f.Plate), true) + P(0f, 0f, nosed.Bumper ? 0.122f : 0.030f);
            Set(m, 0f, Rubber);
            m.Box(at, P(0.38f, 0.092f, 0.014f), Black);
            Set(m, 0f, Paint);
            string word = Nicknames.Plate(spec.Name);
            if (fine) StrokeText.Write(m, word, at + P(0f, 0f, 0.0085f), P(-1f, 0f, 0f), Vector3.up, Mathf.Min(0.0054f, 0.345f / (word.Length * 8.6f)), White);
        }

        /// <summary>Detalhes dos carros de rua: barras no teto, frisos, limpadores, antena barbatana e saias dos utilitários.</summary>
        void Trim(MeshBuilder m)
        {
            int sides = fine ? 8 : 4;
            for (int side = -1; side <= 1; side += 2)
            {
                if (spec.Rails)
                {
                    Set(m, 0f, Metal);
                    float x = side * w1 * 0.90f;
                    m.Tube(new[] { P(x, RoofY + 0.005f, f1 - 0.06f), P(x, RoofY + 0.062f, f1 - 0.20f), P(x, RoofY + 0.066f, (f1 + r1) * 0.5f), P(x, RoofY + 0.058f, r1 + 0.16f), P(x, RoofY + 0.002f, r1 + 0.04f) }, 0.015f, sides, Steel, false);
                }
                if (spec.Boxy)
                {
                    // Soleira larga embaixo das portas.
                    Set(m, 0f, Rubber);
                    float s0 = RearAxle + ArchRadius + 0.04f, s1 = FrontAxle - ArchRadius - 0.04f, y = KeyAt(0f)[1] + 0.03f, w = KeyAt(0f)[3];
                    m.Box(P(side * (w - 0.02f), y, (s0 + s1) * 0.5f), P(spec.Bed || spec.Bumper ? 0.15f : 0.09f, 0.07f, s1 - s0), Dark);
                }
                if (fine && !spec.Low)
                {
                    // Limpadores deitados no pé do para-brisa.
                    Set(m, 0f, Rubber);
                    Vector3 p = P(side < 0 ? -0.46f : 0.10f, BeltY + 0.045f, f0 - 0.035f), q = p + P(0.52f, 0.035f, -0.055f);
                    m.Tube(new[] { p, q }, 0.007f, 5, Black, false);
                }
            }
            if (fine && !spec.Open && !spec.Bed && spec.Round4 <= 0f)
            {
                // Antena em barbatana.
                float z = Mathf.Lerp(f1, r1, 0.88f), y = RoofY + 0.030f;
                Set(m, 1f, Paint);
                m.Hexahedron(P(-0.022f, y, z - 0.10f), P(0.022f, y, z - 0.10f), P(0.014f, y, z + 0.09f), P(-0.014f, y, z + 0.09f), P(-0.006f, y + 0.060f, z - 0.095f), P(0.006f, y + 0.060f, z - 0.095f), P(0.006f, y + 0.050f, z - 0.050f), P(-0.006f, y + 0.050f, z - 0.050f), White);
            }
        }

        void Spot(MeshBuilder m, float x, float y, float z, float size)
        {
            int sides = fine ? 24 : 8;
            Set(m, 0f, Rubber);
            m.Cylinder(P(x, y, z - 0.02f), P(x, y, z + 0.09f), 0.055f * size, 0.112f * size, sides, Dark, Dark);
            m.Cylinder(P(x, y - 0.105f, z - 0.02f), P(x, y, z - 0.01f), 0.014f, 0.014f, 6, Dark, Dark);
            Lens(m, P(x, y, z + 0.0915f), 0.100f * size);
        }

        /// <summary>Caçamba da picape: piso, paredes internas e estepe deitado.</summary>
        void Bed(MeshBuilder m)
        {
            float front = r0 + 0.02f, rear = Tail + 0.09f, w = 0.72f, top = KeyAt(rear)[2] + 0.004f, low = top - 0.42f;
            Set(m, 0f, Rubber);
            Vector3 a = P(-w, low, rear), b = P(-w, low, front), c = P(w, low, front), d = P(w, low, rear), up = Vector3.up * (top - low);
            m.Quad(a, b, c, d, Dark);
            m.Quad(a, a + up, b + up, b, Dark);
            m.Quad(c, c + up, d + up, d, Dark);
            m.Quad(d, d + up, a + up, a, Dark);
            m.Quad(b, b + up, c + up, c, Dark);
            // Moldura entre a parede interna e a lateral.
            m.Box(P(0f, top, rear), P(w * 2f + 0.1f, 0.025f, 0.05f), Black);
            Tyre(m, P(0f, low + 0.13f, (front + rear) * 0.5f), Vector3.up);
            Set(m, 0f, Metal);
            // Santo-antônio atrás da cabine.
            m.Tube(new[] { P(-0.70f, top, front - 0.12f), P(-0.60f, RoofY + 0.01f, front - 0.10f), P(0.60f, RoofY + 0.01f, front - 0.10f), P(0.70f, top, front - 0.12f) }, 0.03f, 8, Dark, false);
        }

        /// <summary>Estepe: rosca simples em volta de "axis".</summary>
        void Tyre(MeshBuilder m, Vector3 center, Vector3 axis)
        {
            float r = spec.WheelRadius;
            int sides = fine ? 24 : 12;
            Set(m, 0f, Rubber);
            m.Cylinder(center - axis * 0.11f, center + axis * 0.11f, r, r, sides, Black, Black);
            Set(m, 2f, Metal);
            m.Cylinder(center + axis * 0.108f, center + axis * 0.122f, r * 0.62f, r * 0.55f, sides, Rim, Rim);
        }

        /// <summary>Buggy: gaiola de tubos, bancos e motor à mostra.</summary>
        void Frame(MeshBuilder m)
        {
            float belt = BeltY, roof = RoofY;
            Set(m, 1f, Paint);
            float pipe = 0.028f;
            int sides = fine ? 8 : 5;
            for (int side = -1; side <= 1; side += 2)
            {
                float a = side * w0, b = side * w1;
                m.Tube(new[] { P(side * 0.44f, belt - 0.10f, f0 + 0.55f), P(a * 0.92f, belt + 0.06f, f0), P(b, roof, f1), P(b, roof, r1), P(a * 0.9f, belt + 0.05f, r0), P(side * 0.40f, belt - 0.02f, Tail + 0.04f) }, pipe, sides, White, false);
                m.Tube(new[] { P(b, roof, r1 + 0.05f), P(a, belt - 0.02f, r1 + 0.02f), P(a, belt - 0.35f, r1 + 0.05f) }, pipe, sides, White, false);
                m.Tube(new[] { P(a * 1.0f, belt - 0.32f, r1), P(a * 1.12f, belt - 0.34f, f1), P(a * 0.95f, belt - 0.30f, f0) }, pipe * 1.2f, sides, White, false);
                // Braços da suspensão até o cubo.
                Set(m, 0f, Metal);
                foreach (float axle in new[] { FrontAxle, RearAxle })
                {
                    Vector3 hub = P(side * (spec.HalfTrack - 0.10f), spec.WheelRadius, axle);
                    float inner = side * KeyAt(axle)[3] * 0.8f;
                    m.Tube(new[] { hub, P(inner, spec.WheelRadius + 0.06f, axle + 0.20f) }, 0.020f, 6, Steel, false);
                    m.Tube(new[] { hub, P(inner, spec.WheelRadius + 0.06f, axle - 0.20f) }, 0.020f, 6, Steel, false);
                    m.Cylinder(hub - P(side * 0.06f, 0f, 0f), P(inner, belt + 0.02f, axle), 0.038f, 0.038f, 8, new Color(0.85f, 0.55f, 0.05f, 1f), Steel);
                }
                Set(m, 0f, Cloth);
                Color seat = side < 0 ? new Color(0.30f, 0.02f, 0.02f, 0.9f) : Dark;
                m.Box(P(side * 0.30f, belt - 0.20f, f1 - 0.45f), P(0.42f, 0.14f, 0.46f), seat);
                m.Box(P(side * 0.30f, belt + 0.16f, f1 - 0.76f), P(0.42f, 0.72f, 0.12f), seat);
                Set(m, 1f, Paint);
            }
            foreach (Vector2 q in new[] { new Vector2(f1, roof), new Vector2(r1, roof) }) m.Tube(new[] { P(-w1, q.y, q.x), P(w1, q.y, q.x) }, pipe, sides, White, false);
            // Teto de chapa.
            m.Box(P(0f, roof + 0.03f, (f1 + r1) * 0.5f), P(w1 * 1.9f, 0.018f, (f1 - r1) * 0.96f), White);
            // Motor traseiro com escapamentos para cima.
            Set(m, 0f, Metal);
            m.Box(P(0f, belt + 0.10f, r0 - 0.12f), P(0.50f, 0.30f, 0.42f), Steel);
            m.Cylinder(P(-0.32f, belt + 0.18f, r0 - 0.12f), P(0.32f, belt + 0.18f, r0 - 0.12f), 0.12f, 0.12f, 12, Dark, Steel);
            for (int side = -1; side <= 1; side += 2)
                m.Tube(new[] { P(side * 0.14f, belt + 0.05f, r0 - 0.20f), P(side * 0.18f, belt - 0.02f, r0 - 0.42f), P(side * 0.20f, belt + 0.14f, r0 - 0.40f) }, 0.036f, 8, Steel, false);
        }

        /// <summary>Ponto colado na lateral da lataria.</summary>
        Vector3 On(float z, float y, int side, float lift) { return P(side * (WidthAt(z, y) + lift), y, z + lift * Mathf.Sign(z) * (Mathf.Abs(z) > 1.9f ? 1f : 0f)); }

        // ------------------------------------------------------------ adesivos e acessórios
        void Extras(MeshBuilder m, string number)
        {
            Color graphite = new Color(0.06f, 0.065f, 0.075f, 1f);
            float door = f1 - 0.21f;
            float[] k = KeyAt(door);
            float middle = Mathf.Lerp(k[1], k[2], 0.43f), half = Mathf.Min(0.18f, (k[2] - k[1]) * 0.215f);
            for (int side = -1; side <= 1; side += 2)
            {
                if (fine && !spec.Clean)
                {
                    // Placa com o número na porta.
                    int s = side;
                    Set(m, 0f, Paint);
                    const int rim = 40, rings = 9;
                    for (int r = 0; r < rings; r++)
                        for (int i = 0; i < rim; i++)
                        {
                            float a = i * 2f * Mathf.PI / rim, b = (i + 1) * 2f * Mathf.PI / rim, q0 = half * 1.12f * r / rings, q1 = half * 1.12f * (r + 1) / rings;
                            m.Facing(On(door + Mathf.Cos(a) * q0, middle + Mathf.Sin(a) * q0, s, 0.004f), On(door + Mathf.Cos(a) * q1, middle + Mathf.Sin(a) * q1, s, 0.004f),
                                     On(door + Mathf.Cos(b) * q1, middle + Mathf.Sin(b) * q1, s, 0.004f), On(door + Mathf.Cos(b) * q0, middle + Mathf.Sin(b) * q0, s, 0.004f), P(s, 0f, 0f), White);
                        }
                    Set(m, 0f, Rubber);
                    StrokeText.Write(m, number, (x, y) => On(door + s * x, middle + y, s, 0.008f), 0.024f * half / 0.18f, graphite, 2.1f, 6);
                }
                if (spec.Open) continue;
                // Maçanetas, para-barro, retrovisor.
                Set(m, spec.Round ? 0f : 1f, spec.Round ? Metal : Paint);
                Vector4 doors = spec.Doors;
                float handle = Mathf.Lerp(k[1], k[2], 0.80f);
                for (int d = 0; d < (spec.FourDoors ? 2 : 1); d++)
                {
                    float hz = (d == 0 ? doors.y : doors.z) + 0.14f;
                    m.Ellipsoid(P(side * (WidthAt(hz, handle) + 0.004f), handle, hz), P(0.018f, 0.013f, 0.078f), fine ? 14 : 6, fine ? 8 : 4, 1.4f, spec.Round ? Steel : White);
                }
                Set(m, 0f, Rubber);
                float flap = spec.HalfTrack + 0.01f, fy = spec.WheelRadius * 0.70f + spec.Lift * 0.6f;
                if (!spec.Street) m.Box(P(side * flap, fy, FrontAxle - ArchRadius - 0.055f), P(0.22f, 0.24f, 0.012f), Black);
                if (!spec.Street) m.Box(P(side * flap, fy, RearAxle - ArchRadius - 0.055f), P(0.22f, 0.24f, 0.012f), Black);
                if (spec.Street && fine && (!spec.Clean || spec.Low))
                {
                    // Entrada de ar atrás da porta: boca funda em gota, com lâmina pintada no meio.
                    float from = RearAxle + ArchRadius + 0.07f, to = spec.Low ? doors.y - 0.04f : from + 0.16f, y0 = Mathf.Lerp(k[1], k[2], spec.Low ? 0.42f : 0.56f), tall = spec.Low ? 0.17f : 0.07f;
                    if (spec.Low) to = Mathf.Min(to, from + 0.42f);
                    int s = side;
                    for (int i = 0; i < 12; i++)
                        for (int q = 0; q < 6; q++)
                        {
                            float a = i / 12f, b = (i + 1f) / 12f, ta = tall * Mathf.Sin(Mathf.PI * (0.12f + 0.55f * (1f - a))), tb = tall * Mathf.Sin(Mathf.PI * (0.12f + 0.55f * (1f - b))), u = q / 6f - 0.5f, v = (q + 1f) / 6f - 0.5f;
                            Set(m, 0f, Rubber);
                            m.Facing(On(Mathf.Lerp(from, to, a), y0 + u * ta + 0.05f * a, s, 0.004f), On(Mathf.Lerp(from, to, b), y0 + u * tb + 0.05f * b, s, 0.004f), On(Mathf.Lerp(from, to, b), y0 + v * tb + 0.05f * b, s, 0.004f), On(Mathf.Lerp(from, to, a), y0 + v * ta + 0.05f * a, s, 0.004f), P(s, 0f, 0f), Black);
                            if (q != 2) continue;
                            Set(m, 1f, Paint);
                            m.Facing(On(Mathf.Lerp(from, to, a), y0 + 0.05f * a - 0.010f, s, 0.010f), On(Mathf.Lerp(from, to, b), y0 + 0.05f * b - 0.010f, s, 0.010f), On(Mathf.Lerp(from, to, b), y0 + 0.05f * b + 0.012f, s, 0.016f), On(Mathf.Lerp(from, to, a), y0 + 0.05f * a + 0.012f, s, 0.016f), P(s, 0f, 0f), White);
                        }
                    Set(m, 0f, Rubber);
                }
                // Retrovisor: braço achatado, capa preta embaixo e pintada em cima, espelho recuado.
                float mx = side * (w0 + 0.118f), my = BeltY + 0.045f, mz = f0 - 0.42f;
                int around = fine ? 20 : 8;
                bool chrome = spec.Round;
                Set(m, 0f, Rubber);
                m.Hexahedron(P(side * (w0 - 0.04f) - 0.012f, my - 0.055f, mz + 0.01f), P(side * (w0 - 0.04f) + 0.012f, my - 0.055f, mz + 0.01f), P(side * (w0 - 0.04f) + 0.012f, my - 0.055f, mz + 0.12f), P(side * (w0 - 0.04f) - 0.012f, my - 0.055f, mz + 0.12f),
                             P(mx - 0.03f, my - 0.018f, mz + 0.01f), P(mx + 0.03f, my - 0.018f, mz + 0.01f), P(mx + 0.03f, my - 0.018f, mz + 0.06f), P(mx - 0.03f, my - 0.018f, mz + 0.06f), Black);
                m.Ellipsoid(P(mx, my + 0.002f, mz + 0.030f), P(0.092f, 0.036f, 0.056f), around, around / 2, 1.7f, Black);
                Set(m, chrome ? 0f : 1f, chrome ? Metal : Paint);
                m.Ellipsoid(P(mx, my + 0.014f, mz + 0.034f), P(0.095f, 0.040f, 0.060f), around, around / 2, 1.8f, chrome ? Steel : White);
                Set(m, 0f, Glass);
                m.Ellipsoid(P(mx, my + 0.008f, mz - 0.018f), P(0.078f, 0.032f, 0.014f), around, around / 2, 2.2f, GlassTint);
                if (!spec.Boxy && !spec.Round)
                {
                    // Lâmina da saia lateral, seguindo a lataria.
                    Set(m, 0f, Rubber);
                    float s0 = RearAxle + ArchRadius + 0.05f, s1 = FrontAxle - ArchRadius - 0.05f;
                    int parts = fine ? 8 : 3;
                    for (int i = 0; i < parts; i++)
                    {
                        float za = Mathf.Lerp(s0, s1, i / (float)parts), zb = Mathf.Lerp(s0, s1, (i + 1f) / parts), ya = KeyAt(za)[1] + 0.012f, yb = KeyAt(zb)[1] + 0.012f, wa = KeyAt(za)[3] + 0.026f, wb = KeyAt(zb)[3] + 0.026f, inside = side * 0.70f;
                        m.Facing(P(inside, ya, za), P(side * wa, ya, za), P(side * wb, yb, zb), P(inside, yb, zb), Vector3.up, Dark);
                        m.Facing(P(side * wa, ya, za), P(side * wa, ya - 0.022f, za), P(side * wb, yb - 0.022f, zb), P(side * wb, yb, zb), P(side, 0f, 0f), Black);
                        m.Facing(P(inside, ya - 0.022f, za), P(side * wa, ya - 0.022f, za), P(side * wb, yb - 0.022f, zb), P(inside, yb - 0.022f, zb), Vector3.down, Black);
                    }
                    // Duas aletas no canto do para-choque.
                    for (int i = 0; i < 2 && fine; i++)
                    {
                        float cy = Height(Nose - 0.18f, 0.30f + 0.20f * i), back1 = Nose - 0.36f, tip = Nose - 0.10f;
                        Vector3 p0 = P(side * (WidthAt(tip, cy) - 0.02f), cy - 0.030f, tip), p1 = P(side * (WidthAt(tip, cy) + 0.012f), cy - 0.030f, tip), p2 = P(side * (WidthAt(back1, cy) + 0.050f), cy + 0.025f, back1), p3 = P(side * (WidthAt(back1, cy) - 0.02f), cy + 0.025f, back1), thick = Vector3.up * 0.007f;
                        m.Facing(p0 + thick, p1 + thick, p2 + thick, p3 + thick, Vector3.up, Dark);
                        m.Facing(p0 - thick, p1 - thick, p2 - thick, p3 - thick, Vector3.down, Black);
                        m.Facing(p1 - thick, p1 + thick, p2 + thick, p2 - thick, P(side, 0f, 0f), Black);
                        m.Facing(p3 - thick, p2 - thick, p2 + thick, p3 + thick, Vector3.back, Black);
                    }
                }
                // Saída de ar no capô: rasgo preto com lâminas pintadas, em diagonal.
                float vz = Mathf.Min(f0 + 0.34f, Nose - 0.55f);
                if (!spec.Round && (!spec.Clean || spec.Vents))
                {
                    Set(m, 0f, Rubber);
                    OnLid(m, vz - 0.15f, vz + 0.15f, side * 0.26f, side * 0.60f, side * -0.05f, 0.010f, 0.010f, Black);
                    Set(m, 1f, Paint);
                    for (int i = 0; i < 4 && fine; i++) { float q = vz - 0.13f + i * 0.072f; OnLid(m, q, q + 0.052f, side * (0.268f - 0.012f * i), side * (0.592f - 0.012f * i), side * -0.008f, 0.011f, 0.027f, White); }
                }
            }
            Set(m, 0f, Rubber);
            if (!spec.Open && !spec.Round && !spec.RoofLamps && !spec.Street)
            {
                // Tomada de ar do teto: baixa, na cor do carro, com a boca escura.
                float sy = RoofY + 0.034f, sz = f1 - 0.24f;
                Vector3 e = P(-0.155f, sy + 0.066f, sz - 0.03f), f = P(0.155f, sy + 0.066f, sz - 0.03f);
                Set(m, 1f, Paint);
                m.Hexahedron(P(-0.13f, sy, sz - 0.42f), P(0.13f, sy, sz - 0.42f), P(0.185f, sy - 0.01f, sz), P(-0.185f, sy - 0.01f, sz), P(-0.09f, sy + 0.018f, sz - 0.42f), P(0.09f, sy + 0.018f, sz - 0.42f), f, e, White);
                Set(m, 0f, Rubber);
                m.Facing(P(-0.165f, sy + 0.012f, sz + 0.003f), P(0.165f, sy + 0.012f, sz + 0.003f), f + P(-0.012f, -0.012f, 0.012f), e + P(0.012f, -0.012f, 0.012f), Vector3.forward, Black);
            }
            if (spec.Scoop || spec.Key == "seda" || spec.Key == "compacto")
            {
                // Tomada de ar do motor, no meio do capô.
                float z = f0 + 0.42f, y = LidPoint(KeyAt(z), 0f).y, y1 = LidPoint(KeyAt(z - 0.40f), 0f).y;
                Set(m, 1f, Paint);
                m.Hexahedron(P(-0.15f, y1 - 0.02f, z - 0.40f), P(0.15f, y1 - 0.02f, z - 0.40f), P(0.20f, y - 0.02f, z), P(-0.20f, y - 0.02f, z), P(-0.12f, y1 + 0.012f, z - 0.40f), P(0.12f, y1 + 0.012f, z - 0.40f), P(0.165f, y + 0.062f, z - 0.05f), P(-0.165f, y + 0.062f, z - 0.05f), White);
                Set(m, 0f, Rubber);
                m.Facing(P(-0.180f, y + 0.008f, z + 0.002f), P(0.180f, y + 0.008f, z + 0.002f), P(0.155f, y + 0.050f, z - 0.036f), P(-0.155f, y + 0.050f, z - 0.036f), P(0f, 0.3f, 1f), Black);
            }
            if (spec.Clean) Trim(m);
            if (fine && !spec.Open && !spec.Clean)
            {
                // Gancho de reboque e travas do capô.
                Set(m, 0f, Metal);
                Vector3 hook = End(-Keys[Keys.Length - 1][3] * 0.44f, Height(Nose, 0.16f), true);
                m.Tube(new[] { hook + P(-0.026f, 0f, -0.02f), hook + P(-0.026f, 0f, 0.045f), hook + P(0.026f, 0f, 0.045f), hook + P(0.026f, 0f, -0.02f) }, 0.0075f, 8, new Color(0.75f, 0.03f, 0.02f, 1f), false);
                float pin = Nose - 0.30f;
                for (int side = -1; side <= 1 && !spec.Street; side += 2)
                {
                    Vector3 q = LidPoint(KeyAt(pin), side * 0.62f);
                    m.Cylinder(q - Vector3.up * 0.004f, q + Vector3.up * 0.006f, 0.020f, 0.017f, 16, Steel, Steel);
                }
            }
            if (spec.Spare) Tyre(m, spec.Open ? P(0f, RoofY + 0.13f, r1 + 0.36f) : P(0f, Mathf.Lerp(Keys[0][1], Keys[0][2], 0.75f) + 0.12f, Tail - 0.13f), spec.Open ? Vector3.up : Vector3.back);
            // Difusor, escapamento e antena.
            float ty = Keys[0][1] - 0.045f, wide = Keys[0][3];
            Pipes(m);
            if (!spec.Open)
            {
                Set(m, 0f, Rubber);
                if (!spec.Round)
                {
                    Bar(m, P(0f, ty, Tail + 0.03f), P(wide * 1.62f, 0.10f, 0.09f), Dark);
                    for (int i = -2; i <= 2; i++) m.Box(P(i * 0.17f, ty - 0.035f, Tail + 0.03f), P(0.012f, 0.11f, 0.17f), Black);
                }
                Set(m, 0f, Rubber);
                float az = Mathf.Lerp(f1, r1, 0.62f);
                if (!spec.Street) m.Cylinder(P(w1 * 0.49f, RoofY + 0.035f, az), P(w1 * 0.54f, RoofY + 0.45f, az - 0.23f), 0.006f, 0.003f, 5, Black, Black);
                // Número no teto.
                if (fine && !spec.Street) StrokeText.Write(m, number, P(0f, RoofY + 0.056f, (f1 + r1) * 0.5f - 0.15f), P(-1f, 0f, 0f), P(0f, 0f, -1f), 0.030f, White);
            }
        }

        /// <summary>Ponteiras ocas do escapamento; as esportivas são mais grossas e saem em dupla.</summary>
        void Pipes(MeshBuilder m)
        {
            Vector3 exit;
            int sides = fine ? 24 : 9;
            float r = 0.040f * spec.PipeSize;
            foreach (Vector3 tip in spec.Pipes(out exit))
                for (int k = 0; k < (spec.PipeSize > 1.3f && !spec.Open ? 2 : 1); k++)
                {
                    // A segunda ponteira fica para dentro.
                    Vector3 p = tip - P(k * r * 2.35f * Mathf.Sign(tip.x), 0f, 0f), back = p - exit * 0.24f, deep = p - exit * 0.12f;
                    Set(m, 0f, Metal);
                    m.Tube(new[] { back, p }, r, sides, Steel, false);
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * 2f * Mathf.PI / sides, b = (i + 1) * 2f * Mathf.PI / sides;
                        Vector3 u = Vector3.Cross(exit, Vector3.right).normalized, v = Vector3.Cross(exit, u);
                        Vector3 d0 = u * Mathf.Cos(a) + v * Mathf.Sin(a), d1 = u * Mathf.Cos(b) + v * Mathf.Sin(b), lip = p + exit * 0.004f;
                        // Borda polida e boca escura por dentro.
                        m.Facing(lip + d0 * r * 0.86f, lip + d0 * r * 1.04f, lip + d1 * r * 1.04f, lip + d1 * r * 0.86f, exit, Steel);
                        m.Facing(lip + d0 * r * 0.86f, deep + d0 * r * 0.80f, deep + d1 * r * 0.80f, lip + d1 * r * 0.86f, (d0 + d1) * -1f, Dark);
                        m.Facing(p + exit * 0.0025f, p + exit * 0.0025f + d0 * r * 0.88f, p + exit * 0.0025f + d1 * r * 0.88f, p + exit * 0.0025f, exit, Well);
                    }
                }
        }

        // ------------------------------------------------------------ aerofólio
        void Wing(MeshBuilder m)
        {
            if (look.Wing == 0) return;
            // Em carros de traseira reta e picapes a asa fica no teto; nos outros, na tampa do porta-malas.
            bool roof = spec.Bed || spec.Open || r1 - Tail < 0.6f;
            float z = roof ? r1 - 0.18f : Tail + 0.24f, y = roof ? RoofY - 0.02f : KeyAt(z)[2] + 0.02f;
            if (look.Wing == 3)
            {
                // Lábio curto, continuação do teto.
                Set(m, 1f, Paint);
                Blade(m, (spec.Open ? RoofY + 0.04f : RoofY + 0.015f), r1 - 0.10f, 0.30f, w1 * 0.98f);
                return;
            }
            float rise = look.Wing == 1 ? 0.18f : look.Wing == 2 ? 0.30f : 0.40f, half = look.Wing == 1 ? 0.73f : look.Wing == 2 ? 0.76f : 0.90f, chord = look.Wing == 4 ? 0.40f : 0.30f, post = look.Wing == 4 ? 0.52f : 0.44f;
            half = Mathf.Min(half, KeyAt(Mathf.Clamp(z, Tail + 0.2f, Nose))[3] + 0.02f + (spec.Open ? 0.25f : 0f));
            Set(m, 0f, Rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * Mathf.Min(post, half - 0.12f), t = 0.018f;
                m.Hexahedron(P(x - t, y - 0.05f, z - 0.02f), P(x + t, y - 0.05f, z - 0.02f), P(x + t, y - 0.03f, z + 0.24f), P(x - t, y - 0.03f, z + 0.24f),
                             P(x - t, y + rise, z - 0.17f), P(x + t, y + rise, z - 0.17f), P(x + t, y + rise, z + 0.05f), P(x - t, y + rise, z + 0.05f), Black);
                m.Box(P(side * (half + 0.005f), y + rise - 0.02f, z - 0.06f), P(0.018f, look.Wing == 4 ? 0.26f : 0.20f, chord + 0.06f), Black);
            }
            Set(m, 1f, Paint);
            Blade(m, y + rise + 0.01f, z - 0.06f, chord, half);
            Set(m, 0f, Rubber);
            if (look.Wing != 2) Blade(m, y + rise - 0.085f, z, chord * 0.6f, half);
        }

        static void Blade(MeshBuilder m, float y, float z, float chord, float half)
        {
            // Perfil de asa invertida: extradorso côncavo, bordo de fuga alto.
            const int n = 10;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n, b = (i + 1f) / n;
                Vector3 p = Foil(a, y, z, chord), q = Foil(b, y, z, chord);
                float ta = 0.022f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(Mathf.Max(a, 0.001f))) + 0.003f, tb = 0.022f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(b)) + 0.003f;
                Vector3 x = P(half, 0f, 0f);
                m.Quad(q - x, p - x, p + x, q + x, White);
                Vector3 pd = p - Vector3.up * ta, qd = q - Vector3.up * tb;
                m.Quad(qd + x, pd + x, pd - x, qd - x, White);
            }
        }
        static Vector3 Foil(float t, float y, float z, float chord) { return P(0f, y + 0.09f * t * t * (chord / 0.34f), z + chord * (0.5f - t)); }

        // ------------------------------------------------------------ roda
        /// <summary>Roda com pneu de rally, aro e disco de freio. Eixo em X, centro no cubo; o lado de fora é "side".</summary>
        public MeshBuilder Wheel(int side)
        {
            // A roda de fábrica do modelo pronto; as outras da lista são as do jogo.
            MeshBuilder m = spec.Model != null && look.Wheel == spec.Look[4] ? ModelFile.Part(spec.Model, fine, side < 0 ? 1 : 2) : null;
            if (m != null) return m;
            m = new MeshBuilder();
            int n = fine ? 48 : 18;
            // Perfil do pneu: (x, raio).
            float[][] tyre = fine ? new[]
            {
                new[] { -0.095f, 0.225f }, new[] { -0.112f, 0.25f }, new[] { -0.115f, 0.285f }, new[] { -0.104f, 0.315f }, new[] { -0.085f, 0.328f }, new[] { 0f, 0.331f },
                new[] { 0.085f, 0.328f }, new[] { 0.099f, 0.320f }, new[] { 0.108f, 0.306f }, new[] { 0.1135f, 0.290f }, new[] { 0.1165f, 0.286f }, new[] { 0.1165f, 0.281f }, new[] { 0.114f, 0.277f },
                new[] { 0.1145f, 0.262f }, new[] { 0.111f, 0.246f }, new[] { 0.107f, 0.243f }, new[] { 0.104f, 0.234f }, new[] { 0.095f, 0.225f }
            } : new[] { new[] { -0.095f, 0.225f }, new[] { -0.115f, 0.285f }, new[] { -0.085f, 0.330f }, new[] { 0.085f, 0.330f }, new[] { 0.115f, 0.285f }, new[] { 0.095f, 0.225f } };
            // Perfil baixo nos carros de rua: aro maior e lateral do pneu mais fina.
            float low = spec.Boxy || spec.Open ? 1f : 0.74f, grow = (0.331f - 0.106f * low) / 0.225f;
            foreach (float[] q in tyre) q[1] = 0.331f - (0.331f - q[1]) * low;
            Set(m, 0f, Rubber);
            Lathe(m, tyre, n, side, Black);
            // Blocos da banda de rodagem.
            for (int i = 0; i < n && fine; i++)
            {
                float a = (i + 0.5f) * 2f * Mathf.PI / n;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                float x = i % 2 == 0 ? 0.055f : -0.055f;
                m.Box(P(x, 0f, 0f) + d * 0.331f, P(0.085f, 0.03f, 0.014f), P(1f, 0f, 0f), t, d, Black);
            }
            int hoop = m.Vertices.Count;
            // Borda polida e, depois dela, o aro na cor escolhida.
            Set(m, 0f, Metal);
            Lathe(m, new[] { new[] { 0.095f, 0.2335f }, new[] { 0.1055f, 0.2295f }, new[] { 0.1040f, 0.2225f }, new[] { 0.098f, 0.2195f } }, n, side, new Color(0.80f, 0.81f, 0.83f, 1f));
            // Perfil de fora para dentro: as faces olham para o eixo.
            Set(m, 2f, Metal);
            float[][] rim = { new[] { 0.098f, 0.2195f }, new[] { 0.090f, 0.212f }, new[] { 0.05f, 0.200f }, new[] { -0.06f, 0.205f }, new[] { -0.095f, 0.225f } };
            Lathe(m, rim, n, side, Rim);
            int style = look.Wheel;
            if (style >= 3)
            {
                // Calota fechada ou roda de aço: prato cheio com furos escuros.
                m.Cylinder(P(side * 0.02f, 0f, 0f), P(side * (style == 3 ? 0.078f : 0.045f), 0f, 0f), 0.212f, style == 3 ? 0.195f : 0.205f, n, Rim, Rim);
                Set(m, 0f, Rubber);
                int holes = style == 3 ? 5 : 8;
                for (int i = 0; i < holes; i++)
                {
                    float a = i * 2f * Mathf.PI / holes;
                    Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                    if (style == 3) m.Box(P(side * 0.079f, 0f, 0f) + d * 0.125f, P(0.004f, 0.012f, 0.10f), P(1f, 0f, 0f), t, d, Black);
                    else m.Cylinder(P(side * 0.040f, 0f, 0f) + d * 0.145f, P(side * 0.049f, 0f, 0f) + d * 0.145f, 0.026f, 0.026f, 8, Black, Black);
                }
            }
            else
            {
                int spokes = style == 0 ? 6 : style == 1 ? 5 : 10;
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * 2f * Mathf.PI / spokes;
                    if (style == 1) { Spoke(m, a - 0.13f, 0.017f, 0.012f, side, 0.10f); Spoke(m, a + 0.13f, 0.017f, 0.012f, side, -0.10f); }
                    else Spoke(m, a, style == 0 ? 0.030f : 0.014f, style == 0 ? 0.019f : 0.009f, side, 0f);
                }
                // Parafusos em volta do cubo.
                Set(m, 0f, Metal);
                for (int i = 0; i < 5 && fine; i++)
                {
                    float a = (i + 0.5f) * 2f * Mathf.PI / 5f;
                    Vector3 c = P(side * 0.050f, Mathf.Sin(a) * 0.040f, Mathf.Cos(a) * 0.040f);
                    m.Cylinder(c, c + P(side * 0.012f, 0f, 0f), 0.0085f, 0.0075f, 6, Dark, Steel);
                }
            }
            Set(m, 2f, Metal);
            m.Cylinder(P(side * 0.0f, 0f, 0f), P(side * (style >= 3 ? 0.066f : 0.050f), 0f, 0f), 0.062f, 0.058f, fine ? 28 : 10, Rim, Rim);
            m.Cylinder(P(side * 0.04f, 0f, 0f), P(side * (style == 3 ? 0.088f : 0.068f), 0f, 0f), 0.028f, 0.022f, fine ? 20 : 8, Rim, Dark);
            // Disco e fundo.
            Set(m, 0f, Metal);
            m.Cylinder(P(side * -0.022f, 0f, 0f), P(side * -0.002f, 0f, 0f), 0.165f, 0.165f, fine ? 40 : 12, Steel, Steel);
            Set(m, 0f, Rubber);
            // Furos de ventilação do disco.
            for (int i = 0; i < 24 && fine; i++)
            {
                float a = i * 2f * Mathf.PI / 24f, r = i % 2 == 0 ? 0.142f : 0.118f;
                Vector3 c = P(side * -0.001f, Mathf.Sin(a) * r, Mathf.Cos(a) * r), u = P(0f, 0.0052f, 0f), v = P(0f, 0f, 0.0052f);
                m.Facing(c - u, c - v, c + u, c + v, P(side, 0f, 0f), Black);
            }
            Set(m, 0f, Rubber);
            m.Cylinder(P(side * -0.09f, 0f, 0f), P(side * -0.07f, 0f, 0f), 0.215f, 0.215f, fine ? 24 : 12, Well, Well);
            for (int i = hoop; i < m.Vertices.Count; i++) { Vector3 v = m.Vertices[i]; m.Vertices[i] = P(v.x, v.y * grow, v.z * grow); }
            // O desenho base tem raio 0,331 e largura 0,23: estica para as medidas do carro.
            float radial = spec.WheelRadius / 0.331f, wide = spec.TyreWidth / 0.23f;
            for (int i = 0; i < m.Vertices.Count; i++) { Vector3 v = m.Vertices[i]; m.Vertices[i] = P(v.x * wide, v.y * radial, v.z * radial); }
            Thorns(m, side);
            return m.Smoothed(40f);
        }

        /// <summary>Raio côncavo com chanfro: afina do cubo ao aro e recua no meio. "lean" abre o par em V.</summary>
        void Spoke(MeshBuilder m, float angle, float inner, float outer, int side, float lean)
        {
            int steps = fine ? 6 : 2;
            Vector3[] last = null;
            Vector3 middle = P(0f, 0f, 0f);
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, r = Mathf.Lerp(0.045f, 0.216f, t), a = angle + lean * (1f - t);
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), q = P(0f, Mathf.Cos(a), -Mathf.Sin(a)), o = P(side, 0f, 0f);
                float w = Mathf.Lerp(inner, outer, Mathf.Sqrt(t)) * (1f + 0.35f * Mathf.Pow(Mathf.Abs(2f * t - 1f), 3f)), face = Mathf.Lerp(0.052f, 0.090f, t * t);
                Vector3 c = d * r;
                Vector3[] ring = { c + q * (w * 1.25f) + o * (face - 0.040f), c + q * (w * 1.1f) + o * (face - 0.008f), c + q * (w * 0.75f) + o * face, c - q * (w * 0.75f) + o * face, c - q * (w * 1.1f) + o * (face - 0.008f), c - q * (w * 1.25f) + o * (face - 0.040f) };
                Vector3 heart = c + o * (face - 0.03f);
                if (last != null)
                    for (int k = 0; k < 5; k++) m.Facing(last[k], ring[k], ring[k + 1], last[k + 1], last[k] + ring[k + 1] - middle - heart, Rim);
                last = ring;
                middle = heart;
            }
        }

        /// <summary>Gira um perfil (x, raio) em torno do eixo X. Perfil de dentro para fora gera faces externas; na ordem inversa, internas.</summary>
        static void Lathe(MeshBuilder m, float[][] profile, int n, int side, Color color)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * 2f * Mathf.PI / n, a1 = (i + 1) * 2f * Mathf.PI / n;
                Vector3 d0 = P(0f, Mathf.Sin(a0), Mathf.Cos(a0)), d1 = P(0f, Mathf.Sin(a1), Mathf.Cos(a1));
                for (int k = 0; k < profile.Length - 1; k++)
                {
                    float x0 = profile[k][0] * side, r0 = profile[k][1], x1 = profile[k + 1][0] * side, r1 = profile[k + 1][1];
                    Vector3 a = P(x0, 0f, 0f) + d0 * r0, b = P(x1, 0f, 0f) + d0 * r1, c = P(x1, 0f, 0f) + d1 * r1, d = P(x0, 0f, 0f) + d1 * r0;
                    if (side > 0) m.Quad(a, b, c, d, color); else m.Quad(a, d, c, b, color);
                }
            }
        }

        // ------------------------------------------------------------ interior
        /// <summary>Painel, colunas, gaiola e bancos. As faces olham para dentro: só aparecem na câmera interna.</summary>
        public MeshBuilder Interior()
        {
            MeshBuilder m = new MeshBuilder();
            Color cloth = new Color(0.035f, 0.035f, 0.04f, 0.8f), dash = new Color(0.045f, 0.047f, 0.05f, 0.9f);
            Set(m, 0f, Cloth);
            // Painel com aba curva.
            m.Hexahedron(P(-0.72f, 0.62f, 0.40f), P(0.72f, 0.62f, 0.40f), P(0.72f, 0.62f, 0.95f), P(-0.72f, 0.62f, 0.95f),
                         P(-0.72f, 0.925f, 0.48f), P(0.72f, 0.925f, 0.48f), P(0.72f, 0.955f, 0.98f), P(-0.72f, 0.955f, 0.98f), dash);
            m.Hexahedron(P(-0.58f, 0.92f, 0.46f), P(-0.14f, 0.92f, 0.46f), P(-0.14f, 0.92f, 0.72f), P(-0.58f, 0.92f, 0.72f),
                         P(-0.55f, 1.035f, 0.47f), P(-0.17f, 1.035f, 0.47f), P(-0.17f, 0.99f, 0.72f), P(-0.55f, 0.99f, 0.72f), dash);
            m.Box(P(0f, 0.55f, 0.20f), P(0.24f, 0.35f, 0.60f), dash);
            // Alavanca do câmbio sequencial e do freio de mão hidráulico.
            Set(m, 0f, Metal);
            m.Cylinder(P(-0.05f, 0.70f, 0.22f), P(-0.08f, 0.99f, 0.18f), 0.012f, 0.010f, 8, Steel, Steel);
            m.Cylinder(P(0.05f, 0.70f, 0.15f), P(0.05f, 0.94f, 0.04f), 0.013f, 0.013f, 8, new Color(0.6f, 0.05f, 0.03f, 1f), Steel);
            Set(m, 0f, Rubber);
            m.Cylinder(P(-0.08f, 0.97f, 0.18f), P(-0.085f, 1.04f, 0.17f), 0.026f, 0.022f, 10, Black, Black);
            // Forro do teto, colunas e portas (faces para dentro).
            Set(m, 0f, Cloth);
            m.Quad(P(-0.56f, 1.405f, 0.20f), P(-0.56f, 1.405f, -1.35f), P(0.56f, 1.405f, -1.35f), P(0.56f, 1.405f, 0.20f), cloth);
            m.Quad(P(0.56f, 1.405f, 0.20f), P(0.56f, 1.405f, -1.35f), P(-0.56f, 1.405f, -1.35f), P(-0.56f, 1.405f, 0.20f), cloth);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 a = P(side * 0.735f, 0.30f, 0.95f), b = P(side * 0.735f, 0.30f, -1.3f), c = P(side * 0.735f, 0.955f, -1.3f), d = P(side * 0.735f, 0.955f, 0.95f);
                if (side < 0) m.Quad(a, d, c, b, cloth); else m.Quad(a, b, c, d, cloth);
                // Gaiola de proteção tubular.
                Set(m, 0f, Paint);
                Color cage = new Color(0.62f, 0.63f, 0.65f, 1f);
                m.Tube(new[] { P(side * 0.70f, 0.60f, 0.86f), P(side * 0.695f, 0.96f, 0.86f), P(side * 0.60f, 1.25f, 0.42f), P(side * 0.535f, 1.375f, 0.17f), P(side * 0.535f, 1.375f, -0.42f), P(side * 0.66f, 0.95f, -0.46f), P(side * 0.68f, 0.35f, -0.46f) }, 0.021f, 8, cage, false);
                Set(m, 0f, Cloth);
            }
            Set(m, 0f, Paint);
            m.Tube(new[] { P(-0.535f, 1.375f, 0.17f), P(0.535f, 1.375f, 0.17f) }, 0.021f, 8, new Color(0.62f, 0.63f, 0.65f, 1f), false);
            // Bancos concha.
            for (int side = -1; side <= 1; side += 2)
            {
                Set(m, 0f, Cloth);
                Color seat = side < 0 ? new Color(0.30f, 0.02f, 0.02f, 0.9f) : cloth;
                m.Box(P(side * 0.36f, 0.45f, -0.25f), P(0.46f, 0.18f, 0.50f), seat);
                m.Box(P(side * 0.36f, 0.86f, -0.58f), P(0.46f, 0.80f, 0.12f), seat);
            }
            // Desenhado para o compacto; desloca para o olho do piloto de cada carro e ajusta à largura da cabine.
            Vector3 shift = spec.DriverEye - P(-0.36f, 1.17f, -0.22f);
            float wide = w1 / 0.575f;
            for (int i = 0; i < m.Vertices.Count; i++) { Vector3 v = m.Vertices[i]; m.Vertices[i] = P(v.x * wide, v.y + shift.y, v.z + shift.z); }
            return m.Smoothed(35f);
        }

        /// <summary>Volante com a origem no centro; o eixo é +Z e gira em torno dele.</summary>
        public static MeshBuilder SteeringWheel()
        {
            MeshBuilder m = new MeshBuilder();
            Set(m, 0f, Cloth);
            List<Vector3> ring = new List<Vector3>();
            for (int i = 0; i < 28; i++) { float a = i * 2f * Mathf.PI / 28f; ring.Add(P(Mathf.Sin(a) * 0.165f, Mathf.Max(Mathf.Cos(a) * 0.165f, -0.14f), 0f)); }
            m.Tube(ring, 0.017f, 8, new Color(0.05f, 0.05f, 0.055f, 1f), true);
            Set(m, 0f, Metal);
            foreach (float a in new[] { 1.65f, -1.65f, 3.14159f })
            {
                Vector3 d = P(Mathf.Sin(a), Mathf.Cos(a), 0f), t = P(d.y, -d.x, 0f);
                m.Box(d * 0.085f + P(0f, 0f, 0.008f), P(0.035f, 0.14f, 0.006f), t, d, P(0f, 0f, 1f), Steel);
            }
            Set(m, 0f, Rubber);
            m.Cylinder(P(0f, 0f, 0.05f), P(0f, 0f, -0.022f), 0.045f, 0.040f, 16, Dark, Dark);
            // Marca vermelha no topo: mostra quanto o volante girou.
            Set(m, 0f, Paint);
            m.Box(P(0f, 0.165f, 0f), P(0.035f, 0.037f, 0.037f), new Color(0.8f, 0.05f, 0.03f, 1f));
            return m.Smoothed(40f);
        }
    }
}
