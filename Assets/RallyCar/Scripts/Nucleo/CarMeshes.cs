using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Modelos dos carros feitos só com código, a partir das medidas de CarSpec e das escolhas de CarLook.
    /// Origem no chão, entre as rodas; +Z é a frente. UV.x: 0 = cor própria, 1 = pintura, 2 = cor das rodas;
    /// UV.y = material (ver constantes abaixo, lidas pelo shader RallyCar/Carro).
    /// </summary>
    public class CarMeshes
    {
        public const float Paint = 0f, Glass = 1f, Rubber = 2f, Metal = 3f, HeadLight = 4f, BrakeLight = 5f, Cloth = 6f;

        static readonly Color White = new Color(0.86f, 0.86f, 0.85f, 1f), Black = new Color(0.02f, 0.02f, 0.023f, 1f), Dark = new Color(0.05f, 0.05f, 0.055f, 1f),
                              Steel = new Color(0.55f, 0.56f, 0.58f, 1f), Lamp = new Color(1f, 0.97f, 0.9f, 1f), RedLamp = new Color(0.75f, 0.02f, 0.02f, 1f),
                              GlassTint = new Color(0.03f, 0.04f, 0.05f, 1f), Rim = new Color(1f, 1f, 1f, 1f), Well = new Color(0.012f, 0.012f, 0.014f, 0.4f);

        readonly CarSpec spec;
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
        static readonly float[] SideH = { 0f, 0.06f, 0.20f, 0.42f, 0.64f, 0.67f, 0.84f, 0.95f, 1f };
        static readonly float[] SideW = { 0.93f, 0.968f, 0.99f, 1f, 1f, 0.982f, 0.95f, 0.915f, 0.86f };

        static void Set(MeshBuilder m, float tint, float material) { m.Uv = new Vector2(tint, material); }
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        /// <summary>Lataria, vidros, faróis e acessórios em uma malha só (uma chamada de desenho por carro).</summary>
        public MeshBuilder Body()
        {
            MeshBuilder m = new MeshBuilder();
            Shell(m);
            if (spec.Open) Frame(m); else Cabin(m);
            if (spec.Bed) Bed(m);
            Lights(m);
            Extras(m, look.Number.ToString());
            Wing(m);
            return m.Smoothed(33f);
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

        static float SideWidth(float h)
        {
            for (int i = 1; i < SideH.Length; i++)
                if (h <= SideH[i]) return Mathf.Lerp(SideW[i - 1], SideW[i], (h - SideH[i - 1]) / (SideH[i] - SideH[i - 1]));
            return SideW[SideW.Length - 1];
        }

        /// <summary>Meia largura da lataria em (z, y): usada para colar adesivos na porta.</summary>
        float WidthAt(float z, float y)
        {
            float[] k = KeyAt(z);
            return k[3] * SideWidth(Mathf.Clamp01((y - k[1]) / (k[2] - k[1])));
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
            int steps = fine ? 44 : 16, around = fine ? 14 : 6, n = fine ? 17 : 7; // n = pontos de cada lado, de baixo até o topo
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
                        bool skirt = y < 0.345f + spec.Lift * 1.4f + (spec.Boxy ? 0.05f : 0f) && ArchTop(z) < 0f;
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
                r[i] = P(side * k[3] * SideWidth(Mathf.Clamp01((y - k[1]) / (k[2] - k[1]))), y, z);
            }
            return r;
        }

        void Lid(MeshBuilder m, float z0, float z1)
        {
            int n = fine ? 10 : 6;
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
            float w = k[3] * SideW[SideW.Length - 1];
            // Dois vincos no capô e um abaulado geral.
            float bulge = 0.045f * (1f - u * u) + 0.012f * Noise.SmoothStep(0.62f, 0.5f, Mathf.Abs(u)) * Noise.SmoothStep(0.8f, 1.1f, k[0]);
            return P(u * w, k[2] + bulge * (spec.Bed && k[0] < 0f ? 0f : 1f) * Noise.SmoothStep(0.02f, 0.24f, Mathf.Min(Nose + 0.02f - k[0], k[0] - Tail + 0.02f)), k[0]);
        }

        void Cap(MeshBuilder m, float z, int n, bool front)
        {
            Vector3[] r = Rib(z, 1, n);
            Set(m, 1f, Paint);
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = r[i], b = r[i + 1], c = P(-b.x, b.y, z), d = P(-a.x, a.y, z);
                if (front) m.Quad(a, b, c, d, White); else m.Quad(d, c, b, a, White);
            }
        }

        void Flare(MeshBuilder m, float axle, int side)
        {
            int n = fine ? 18 : 8;
            // Utilitários têm para-lama preto, de plástico.
            Color tone = spec.Boxy ? Dark : White;
            Set(m, spec.Boxy ? 0f : 1f, spec.Boxy ? Rubber : Paint);
            Vector3[] last = null;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.PI * (-0.03f + 1.06f * i / n);
                float cz = Mathf.Cos(a), sy = Mathf.Sin(a);
                Vector3[] ring = new Vector3[4];
                float[] radius = { ArchRadius - 0.004f, ArchRadius - 0.004f, ArchRadius + 0.035f, ArchRadius + 0.085f };
                float[] lift = { -0.06f, 0.04f, 0.038f, -0.004f };
                for (int k = 0; k < 4; k++)
                {
                    float z = axle + cz * radius[k], y = ArchY + sy * radius[k];
                    ring[k] = P(side * (WidthAt(z, y) + lift[k]), y, z);
                }
                if (last != null)
                    for (int k = 0; k < 3; k++)
                    {
                        if (side > 0) m.Quad(last[k], ring[k], ring[k + 1], last[k + 1], tone);
                        else m.Quad(last[k], last[k + 1], ring[k + 1], ring[k], tone);
                    }
                last = ring;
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
            int n = fine ? 72 : 36;
            float[] levels = fine ? new[] { 0f, 0.07f, 0.13f, 0.3f, 0.5f, 0.7f, 0.86f, 0.93f, 1f } : new[] { 0f, 0.13f, 0.5f, 0.86f, 1f };
            float reach = Mathf.Min(0.40f, 0.13f * (f0 - r0)), pillar = Mathf.Lerp(f1, r1, 0.33f);
            for (int l = 0; l < levels.Length - 1; l++)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = CabinPoint(i, n, levels[l]), b = CabinPoint(i, n, levels[l + 1]), c = CabinPoint(i + 1, n, levels[l + 1]), d = CabinPoint(i + 1, n, levels[l]);
                    Vector3 mid = (a + c) * 0.5f;
                    float slope = (levels[l] + levels[l + 1]) * 0.5f;
                    bool band = levels[l] >= 0.13f && levels[l] < 0.86f;
                    float front, rear, w;
                    CabinSize(slope, out front, out rear, out w);
                    bool screen = mid.z > front - 0.30f && Mathf.Abs(mid.x) < w * 0.93f, tail = mid.z < rear + 0.24f && Mathf.Abs(mid.x) < w * 0.86f;
                    bool window = Mathf.Abs(mid.x) > w * 0.90f && mid.z < front - 0.24f && mid.z > rear + reach && Mathf.Abs(mid.z - pillar) > 0.055f;
                    bool glass = band && (screen || tail || window);
                    if (glass) Set(m, 0f, Glass); else if (band) Set(m, 0f, Rubber); else Set(m, 1f, Paint);
                    m.Quad(a, b, c, d, glass ? GlassTint : band ? Black : White);
                }
            }
            // Teto levemente abaulado.
            int rings = fine ? 5 : 2;
            Set(m, 1f, Paint);
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = Roof(i, n, r / (float)rings), b = Roof(i, n, (r + 1f) / rings), c = Roof(i + 1, n, (r + 1f) / rings), d = Roof(i + 1, n, r / (float)rings);
                    m.Quad(a, b, c, d, White);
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
        void Lights(MeshBuilder m)
        {
            float brow = KeyAt(Nose - 0.075f)[2] + 0.027f, mid = Mathf.Lerp(Keys[Keys.Length - 1][1], Keys[Keys.Length - 1][2], 0.62f), wide = Keys[Keys.Length - 1][3];
            float[] back = Keys[0];
            float high = Mathf.Lerp(back[1], back[2], 0.67f);
            for (int side = -1; side <= 1; side += 2)
            {
                if (spec.Round || spec.Open)
                {
                    // Farol redondo, de carro antigo.
                    float x = side * (spec.Open ? 0.30f : wide * 0.80f), y = brow - (spec.Open ? -0.10f : 0.075f), z = Nose - (spec.Open ? 0.18f : 0.07f);
                    Set(m, 0f, Metal);
                    m.Cylinder(P(x, y, z - 0.10f), P(x, y, z + 0.06f), 0.070f, 0.098f, fine ? 20 : 10, Steel, Steel);
                    Set(m, 0f, HeadLight);
                    m.Cylinder(P(x, y, z + 0.058f), P(x, y, z + 0.075f), 0.088f, 0.070f, fine ? 20 : 10, Lamp, Lamp);
                }
                else
                {
                    // Farol colado na curva da frente.
                    float tall = spec.Boxy ? 0.15f : 0.11f, from = Nose - (spec.Boxy ? 0.26f : 0.40f);
                    Patch(m, side, from, Nose - 0.075f, brow - tall, brow, 0.010f, HeadLight, Lamp, 0f);
                    Patch(m, side, from - 0.04f, Nose - 0.06f, brow - tall - 0.02f, brow - tall - 0.003f, 0.012f, Rubber, Black, 0f);
                }
                // Lanterna traseira: bloco na quina, contornando para a lateral.
                float lx = side * back[3] * 0.815f;
                Set(m, 0f, Rubber);
                m.Box(P(lx, high, Tail + 0.005f), P(back[3] * 0.38f, 0.17f, 0.05f), Black);
                Set(m, 0f, BrakeLight);
                m.Box(P(lx + side * 0.04f, high + 0.025f, Tail - 0.012f), P(back[3] * 0.24f, 0.085f, 0.035f), RedLamp);
                m.Box(P(lx - side * 0.015f, high - 0.05f, Tail - 0.012f), P(back[3] * 0.30f, 0.028f, 0.035f), RedLamp);
            }
            Set(m, 0f, Rubber);
            // Grade, tomada de ar e protetor de cárter.
            m.Box(P(0f, mid, Nose - 0.008f), P(wide * 1.38f, spec.Boxy ? 0.20f : 0.13f, 0.03f), Black);
            if (!spec.Open) m.Box(P(0f, mid - (spec.Boxy ? 0.17f : 0.115f), Nose - 0.02f), P(wide * 1.74f, 0.09f, 0.06f), Dark);
            Set(m, 0f, Metal);
            m.Box(P(0f, Keys[Keys.Length - 3][1] - 0.005f, Nose - 0.19f), P(wide * 1.53f, 0.03f, 0.34f), Steel);
            // Faróis auxiliares.
            float ly = KeyAt(Nose - 0.22f)[2] + 0.04f;
            for (int i = 0; i < spec.Lamps && !spec.Open; i++)
            {
                float x = (i - (spec.Lamps - 1) * 0.5f) * 0.28f;
                Spot(m, x, ly, Nose - 0.03f - 0.05f * Mathf.Abs(x) / 0.28f, 1f);
            }
            if (spec.RoofLamps)
            {
                float y = RoofY + (spec.Open ? 0.09f : 0.14f), z = f1 - 0.10f;
                Set(m, 0f, Metal);
                m.Tube(new[] { P(-w1 * 0.92f, y - 0.10f, z), P(w1 * 0.92f, y - 0.10f, z) }, 0.018f, 6, Dark, false);
                for (int i = 0; i < 4; i++) Spot(m, (i - 1.5f) * 0.27f, y, z, 0.85f);
            }
            // Barra de proteção dos utilitários.
            if (spec.Boxy)
            {
                Set(m, 0f, Metal);
                for (int side = -1; side <= 1; side += 2)
                    m.Tube(new[] { P(side * 0.34f, mid - 0.24f, Nose - 0.02f), P(side * 0.34f, mid - 0.10f, Nose + 0.09f), P(side * 0.32f, brow + 0.03f, Nose + 0.08f), P(0f, brow + 0.05f, Nose + 0.09f) }, 0.026f, 8, Dark, false);
            }
            // Placa e vinco da tampa traseira.
            Set(m, 0f, Rubber);
            m.Box(P(0f, high, Tail + 0.002f), P(back[3] * 1.22f, 0.12f, 0.02f), Black);
            Set(m, 0f, Paint);
            m.Box(P(0f, high, Tail - 0.012f), P(0.36f, 0.095f, 0.012f), White);
            if (spec.Open) return;
            // Terceira luz de freio.
            Set(m, 0f, BrakeLight);
            m.Box(P(0f, RoofY - 0.03f, r1 - 0.045f), P(0.36f, 0.025f, 0.03f), RedLamp);
        }

        void Spot(MeshBuilder m, float x, float y, float z, float size)
        {
            int sides = fine ? 18 : 8;
            Set(m, 0f, Rubber);
            m.Cylinder(P(x, y, z - 0.02f), P(x, y, z + 0.09f), 0.055f * size, 0.112f * size, sides, Dark, Dark);
            m.Cylinder(P(x, y - 0.105f, z - 0.02f), P(x, y, z - 0.01f), 0.014f, 0.014f, 6, Dark, Dark);
            Set(m, 0f, HeadLight);
            m.Cylinder(P(x, y, z + 0.088f), P(x, y, z + 0.100f), 0.102f * size, 0.085f * size, sides, Lamp, Lamp);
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
                m.Tube(new[] { P(side * 0.14f, belt + 0.05f, r0 - 0.20f), P(side * 0.18f, belt - 0.02f, r0 - 0.42f), P(side * 0.20f, belt + 0.32f, r0 - 0.50f) }, 0.036f, 8, Steel, false);
        }

        /// <summary>Remendo colado na lateral da lataria entre dois z e dois y, com pequeno relevo.</summary>
        void Patch(MeshBuilder m, int side, float z0, float z1, float y0, float y1, float lift, float material, Color color, float tint)
        {
            const int n = 7;
            Set(m, tint, material);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(z0, z1, i / (float)n), b = Mathf.Lerp(z0, z1, (i + 1f) / n);
                for (int k = 0; k < 3; k++)
                {
                    float c = Mathf.Lerp(y0, y1, k / 3f), d = Mathf.Lerp(y0, y1, (k + 1f) / 3f);
                    Vector3 p0 = On(a, c, side, lift), p1 = On(a, d, side, lift), p2 = On(b, d, side, lift), p3 = On(b, c, side, lift);
                    if (side > 0) m.Quad(p0, p1, p2, p3, color); else m.Quad(p0, p3, p2, p1, color);
                }
            }
        }

        Vector3 On(float z, float y, int side, float lift) { return P(side * (WidthAt(z, y) + lift), y, z + lift * Mathf.Sign(z) * (Mathf.Abs(z) > 1.9f ? 1f : 0f)); }

        // ------------------------------------------------------------ adesivos e acessórios
        void Extras(MeshBuilder m, string number)
        {
            Color graphite = new Color(0.06f, 0.065f, 0.075f, 1f);
            float door = f1 - 0.21f;
            float[] k = KeyAt(door);
            float middle = Mathf.Lerp(k[1], k[2], 0.555f), half = Mathf.Min(0.18f, (k[2] - k[1]) * 0.25f);
            for (int side = -1; side <= 1; side += 2)
            {
                if (fine)
                {
                    // Placa com o número na porta.
                    Patch(m, side, door - 0.33f, door + 0.33f, middle - half, middle + half, 0.005f, Paint, White, 0f);
                    Set(m, 0f, Rubber);
                    PixelText.Write(m, number, P(side * (WidthAt(door, middle) + 0.012f), middle, door), P(0f, 0f, side), Vector3.up, 0.042f * half / 0.18f, graphite);
                }
                if (spec.Open) continue;
                // Maçaneta, para-barro, retrovisor.
                Set(m, 0f, Rubber);
                m.Box(P(side * (WidthAt(door - 0.43f, k[2] - 0.105f) + 0.008f), k[2] - 0.105f, door - 0.43f), P(0.02f, 0.025f, 0.14f), Black);
                Set(m, spec.Boxy ? 0f : 1f, spec.Boxy ? Rubber : Paint);
                float flap = spec.HalfTrack + 0.01f, fy = spec.WheelRadius * 0.70f + spec.Lift * 0.6f;
                m.Box(P(side * flap, fy, FrontAxle - ArchRadius - 0.055f), P(0.25f, 0.27f, 0.015f), spec.Boxy ? Black : White);
                m.Box(P(side * flap, fy, RearAxle - ArchRadius - 0.055f), P(0.25f, 0.27f, 0.015f), spec.Boxy ? Black : White);
                float mx = side * (w0 + 0.165f), my = BeltY + 0.04f, mz = f0 - 0.42f;
                Set(m, 1f, Paint);
                m.Hexahedron(P(mx - 0.09f, my, mz), P(mx + 0.09f, my, mz), P(mx + 0.07f, my + 0.01f, mz + 0.12f), P(mx - 0.07f, my + 0.01f, mz + 0.12f),
                             P(mx - 0.085f, my + 0.115f, mz), P(mx + 0.085f, my + 0.115f, mz), P(mx + 0.06f, my + 0.09f, mz + 0.11f), P(mx - 0.06f, my + 0.09f, mz + 0.11f), White);
                Set(m, 0f, Rubber);
                m.Box(P(side * (w0 + 0.055f), my, mz + 0.06f), P(0.12f, 0.025f, 0.05f), Black);
                // Saída de ar no capô.
                float vz = Mathf.Min(f0 + 0.20f, Nose - 0.55f), slope = (KeyAt(vz + 0.1f)[2] - KeyAt(vz - 0.1f)[2]) / 0.2f;
                Vector3 along = P(0f, slope, 1f).normalized, lift = P(0f, along.z, -along.y);
                if (!spec.Round) m.Box(P(side * 0.30f, LidPoint(KeyAt(vz), 0.38f).y + 0.004f, vz), P(0.22f, 0.010f, 0.20f), P(1f, 0f, 0f), lift, along, Black);
            }
            Set(m, 0f, Rubber);
            if (!spec.Open && !spec.Round && !spec.RoofLamps)
            {
                // Tomada de ar do teto.
                float sy = RoofY + 0.030f, sz = f1 - 0.27f;
                m.Hexahedron(P(-0.17f, sy + 0.01f, sz - 0.40f), P(0.17f, sy + 0.01f, sz - 0.40f), P(0.19f, sy, sz), P(-0.19f, sy, sz),
                             P(-0.12f, sy + 0.023f, sz - 0.40f), P(0.12f, sy + 0.023f, sz - 0.40f), P(0.17f, sy + 0.10f, sz - 0.04f), P(-0.17f, sy + 0.10f, sz - 0.04f), Black);
            }
            if (spec.Spare) Tyre(m, spec.Open ? P(0f, RoofY + 0.13f, r1 + 0.36f) : P(0f, Mathf.Lerp(Keys[0][1], Keys[0][2], 0.75f) + 0.12f, Tail - 0.13f), spec.Open ? Vector3.up : Vector3.back);
            // Difusor, escapamento, engate, antena.
            float ty = Keys[0][1] - 0.09f, wide = Keys[0][3];
            if (!spec.Open)
            {
                m.Box(P(0f, ty, Tail + 0.02f), P(wide * 1.59f, 0.13f, 0.09f), Dark);
                for (int i = -2; i <= 2; i++) m.Box(P(i * 0.2f, ty - 0.04f, Tail - 0.01f), P(0.015f, 0.14f, 0.12f), Black);
                Set(m, 0f, Metal);
                int sides = fine ? 16 : 8;
                m.Cylinder(P(wide * 0.56f, ty - 0.01f, Tail + 0.13f), P(wide * 0.56f, ty - 0.01f, Tail - 0.09f), 0.062f, 0.068f, sides, Steel, Black);
                if (spec.Cylinders >= 6) m.Cylinder(P(-wide * 0.56f, ty - 0.01f, Tail + 0.13f), P(-wide * 0.56f, ty - 0.01f, Tail - 0.09f), 0.062f, 0.068f, sides, Steel, Black);
                Set(m, 0f, Rubber);
                float az = Mathf.Lerp(f1, r1, 0.62f);
                m.Cylinder(P(w1 * 0.49f, RoofY + 0.035f, az), P(w1 * 0.54f, RoofY + 0.45f, az - 0.23f), 0.006f, 0.003f, 5, Black, Black);
                // Número no teto.
                if (fine) PixelText.Write(m, number, P(0f, RoofY + 0.056f, (f1 + r1) * 0.5f - 0.15f), P(-1f, 0f, 0f), P(0f, 0f, -1f), 0.045f, White);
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
            const int n = 6;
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
            MeshBuilder m = new MeshBuilder();
            int n = fine ? 40 : 16;
            // Perfil do pneu: (x, raio).
            float[][] tyre = fine ? new[]
            {
                new[] { -0.095f, 0.225f }, new[] { -0.112f, 0.25f }, new[] { -0.115f, 0.285f }, new[] { -0.104f, 0.315f }, new[] { -0.085f, 0.328f }, new[] { 0f, 0.331f },
                new[] { 0.085f, 0.328f }, new[] { 0.104f, 0.315f }, new[] { 0.115f, 0.285f }, new[] { 0.112f, 0.25f }, new[] { 0.095f, 0.225f }
            } : new[] { new[] { -0.095f, 0.225f }, new[] { -0.115f, 0.285f }, new[] { -0.085f, 0.330f }, new[] { 0.085f, 0.330f }, new[] { 0.115f, 0.285f }, new[] { 0.095f, 0.225f } };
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
            // Aro. Perfil de fora para dentro: as faces olham para o eixo.
            Set(m, 2f, Metal);
            float[][] rim = { new[] { 0.095f, 0.232f }, new[] { 0.104f, 0.228f }, new[] { 0.098f, 0.218f }, new[] { 0.05f, 0.200f }, new[] { -0.06f, 0.205f }, new[] { -0.095f, 0.225f } };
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
                int spokes = style == 0 ? 6 : style == 1 ? 5 : 12;
                float thick = style == 0 ? 1f : style == 1 ? 1.55f : 0.42f;
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * 2f * Mathf.PI / spokes;
                    Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                    Vector3 b0 = P(side * 0.055f, 0f, 0f) + d * 0.04f, b1 = P(side * 0.088f, 0f, 0f) + d * 0.212f, back = P(side * -0.022f, 0f, 0f);
                    Vector3 near = t * (0.034f * Mathf.Min(thick, 1f)), far = t * (0.021f * thick * (style == 1 ? 1.5f : 1f));
                    Hex(m, b0 - near, b0 + near, b1 + far, b1 - far, back, side, Rim);
                }
            }
            Set(m, 2f, Metal);
            m.Cylinder(P(side * 0.03f, 0f, 0f), P(side * (style == 3 ? 0.086f : 0.066f), 0f, 0f), 0.055f, 0.045f, fine ? 14 : 8, Rim, Dark);
            // Disco e fundo.
            Set(m, 0f, Metal);
            m.Cylinder(P(side * -0.01f, 0f, 0f), P(side * 0.005f, 0f, 0f), 0.155f, 0.155f, fine ? 24 : 12, Steel, Steel);
            Set(m, 0f, Rubber);
            m.Cylinder(P(side * -0.09f, 0f, 0f), P(side * -0.07f, 0f, 0f), 0.215f, 0.215f, fine ? 24 : 12, Well, Well);
            // O desenho base tem raio 0,331 e largura 0,23: estica para as medidas do carro.
            float radial = spec.WheelRadius / 0.331f, wide = spec.TyreWidth / 0.23f;
            for (int i = 0; i < m.Vertices.Count; i++) { Vector3 v = m.Vertices[i]; m.Vertices[i] = P(v.x * wide, v.y * radial, v.z * radial); }
            return m.Smoothed(40f);
        }

        static void Hex(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 back, int side, Color color)
        {
            if (side > 0) { m.Quad(a, d, c, b, color); m.Quad(a, a + back, d + back, d, color); m.Quad(c, c + back, b + back, b, color); }
            else { m.Quad(a, b, c, d, color); m.Quad(a, d, d + back, a + back, color); m.Quad(c, b, b + back, c + back, color); }
            // As duas orientações cobrem os flancos vistos de ambos os lados.
            if (side > 0) { m.Quad(d, d + back, a + back, a, color); m.Quad(b, b + back, c + back, c, color); }
            else { m.Quad(a, a + back, d + back, d, color); m.Quad(c, c + back, b + back, b, color); }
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
