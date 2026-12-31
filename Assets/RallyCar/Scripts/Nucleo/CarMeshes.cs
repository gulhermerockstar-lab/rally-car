using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Modelo do carro de rally feito só com código. Origem no chão, entre as rodas; +Z é a frente.
    /// UV.x = quanto a cor da equipe tinge a peça; UV.y = material (ver constantes abaixo, lidas pelo shader RallyCar/Carro).
    /// </summary>
    public static class CarMeshes
    {
        public const float WheelRadius = 0.33f, HalfTrack = 0.79f, FrontAxle = 1.28f, RearAxle = -1.27f;
        public const float Paint = 0f, Glass = 1f, Rubber = 2f, Metal = 3f, HeadLight = 4f, BrakeLight = 5f, Cloth = 6f;

        static readonly Color White = new Color(0.86f, 0.86f, 0.85f, 1f), Black = new Color(0.02f, 0.02f, 0.023f, 1f), Dark = new Color(0.05f, 0.05f, 0.055f, 1f),
                              Steel = new Color(0.55f, 0.56f, 0.58f, 1f), Lamp = new Color(1f, 0.97f, 0.9f, 1f), RedLamp = new Color(0.75f, 0.02f, 0.02f, 1f),
                              GlassTint = new Color(0.03f, 0.04f, 0.05f, 1f), Gold = new Color(0.55f, 0.40f, 0.14f, 1f), Well = new Color(0.012f, 0.012f, 0.014f, 0.4f);

        const float ArchRadius = 0.415f, ArchY = 0.335f;

        // z, assoalho, topo (capô ou linha da cintura), meia largura
        static readonly float[][] Keys =
        {
            new[] { -2.08f, 0.46f, 0.93f, 0.755f }, new[] { -2.00f, 0.36f, 0.965f, 0.815f }, new[] { -1.80f, 0.29f, 0.985f, 0.85f }, new[] { -1.27f, 0.235f, 0.985f, 0.885f },
            new[] { -0.70f, 0.215f, 0.965f, 0.878f }, new[] { 0.20f, 0.215f, 0.945f, 0.875f }, new[] { 0.85f, 0.215f, 0.93f, 0.88f }, new[] { 1.28f, 0.225f, 0.875f, 0.885f },
            new[] { 1.66f, 0.24f, 0.80f, 0.862f }, new[] { 1.90f, 0.26f, 0.725f, 0.81f }, new[] { 2.05f, 0.29f, 0.645f, 0.735f }, new[] { 2.12f, 0.36f, 0.56f, 0.665f }
        };
        // Perfil lateral: altura relativa e largura relativa. O vinco em 0.66 é a linha de caráter da porta.
        static readonly float[] SideH = { 0f, 0.06f, 0.20f, 0.42f, 0.64f, 0.67f, 0.84f, 0.95f, 1f };
        static readonly float[] SideW = { 0.93f, 0.968f, 0.99f, 1f, 1f, 0.982f, 0.95f, 0.915f, 0.86f };

        static void Set(MeshBuilder m, float tint, float material) { m.Uv = new Vector2(tint, material); }
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }

        /// <summary>Lataria, vidros, faróis e acessórios em uma malha só (uma chamada de desenho por carro).</summary>
        public static MeshBuilder Body(string number)
        {
            MeshBuilder m = new MeshBuilder();
            Shell(m);
            Cabin(m);
            Lights(m);
            Extras(m, number);
            return m.Smoothed(33f);
        }

        static float[] KeyAt(float z)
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
        static float WidthAt(float z, float y)
        {
            float[] k = KeyAt(z);
            return k[3] * SideWidth(Mathf.Clamp01((y - k[1]) / (k[2] - k[1])));
        }

        static float ArchTop(float z)
        {
            float d = Mathf.Min(Mathf.Abs(z - FrontAxle), Mathf.Abs(z - RearAxle));
            return d >= ArchRadius ? -1f : ArchY + Mathf.Sqrt(ArchRadius * ArchRadius - d * d);
        }

        static void Shell(MeshBuilder m)
        {
            // Estações ao longo do carro, mais densas nos arcos das rodas.
            List<float> zs = new List<float>();
            for (int i = 0; i <= 44; i++) zs.Add(Mathf.Lerp(-2.08f, 2.12f, i / 44f));
            foreach (float axle in new[] { FrontAxle, RearAxle })
            {
                zs.RemoveAll(z => Mathf.Abs(z - axle) < ArchRadius + 0.03f);
                for (int i = 0; i <= 14; i++) zs.Add(axle - ArchRadius * 0.9999f * Mathf.Cos(Mathf.PI * i / 14f));
                zs.Add(axle - ArchRadius - 0.001f); zs.Add(axle + ArchRadius + 0.001f);
            }
            zs.Sort();

            const int n = 17; // pontos de cada lado, de baixo até o topo
            for (int i = 0; i < zs.Count - 1; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3[] a = Rib(zs[i], side, n), b = Rib(zs[i + 1], side, n);
                    for (int k = 0; k < n - 1; k++)
                    {
                        float y = (a[k].y + b[k + 1].y) * 0.5f, z = (zs[i] + zs[i + 1]) * 0.5f;
                        bool skirt = y < 0.345f && ArchTop(z) < 0f;
                        Set(m, skirt ? 0f : 1f, skirt ? Rubber : Paint);
                        Color c = skirt ? Dark : White;
                        if (side > 0) m.Quad(a[k], a[k + 1], b[k + 1], b[k], c);
                        else m.Quad(a[k], b[k], b[k + 1], a[k + 1], c);
                    }
                    // Assoalho e caixa de roda.
                    float inner = 0.50f * side;
                    bool arch = ArchTop((zs[i] + zs[i + 1]) * 0.5f) > 0f;
                    Set(m, 0f, Rubber);
                    Vector3 ai = P(arch ? inner : 0f, a[0].y, zs[i]), bi = P(arch ? inner : 0f, b[0].y, zs[i + 1]);
                    if (side > 0) m.Quad(ai, a[0], b[0], bi, Well); else m.Quad(ai, bi, b[0], a[0], Well);
                    if (!arch) continue;
                    Vector3 af = P(inner, 0.25f, zs[i]), bf = P(inner, 0.25f, zs[i + 1]);
                    if (side > 0) { m.Quad(af, ai, bi, bf, Well); m.Quad(P(0f, 0.25f, zs[i]), af, bf, P(0f, 0.25f, zs[i + 1]), Well); }
                    else { m.Quad(af, bf, bi, ai, Well); m.Quad(P(0f, 0.25f, zs[i]), P(0f, 0.25f, zs[i + 1]), bf, af, Well); }
                }
                // Capô e tampa: fecham o topo com leve abaulado.
                Lid(m, zs[i], zs[i + 1]);
            }
            Cap(m, zs[0], n, false);
            Cap(m, zs[zs.Count - 1], n, true);

            foreach (float axle in new[] { FrontAxle, RearAxle })
                for (int side = -1; side <= 1; side += 2) Flare(m, axle, side);
        }

        static Vector3[] Rib(float z, int side, int n)
        {
            float[] k = KeyAt(z);
            float from = Mathf.Max(k[1], ArchTop(z));
            Vector3[] r = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float y = from + (k[2] - from) * (1f - (1f - t) * (1f - 0.25f * t));
                r[i] = P(side * k[3] * SideWidth(Mathf.Clamp01((y - k[1]) / (k[2] - k[1]))), y, z);
            }
            return r;
        }

        static void Lid(MeshBuilder m, float z0, float z1)
        {
            const int n = 10;
            float[] a = KeyAt(z0), b = KeyAt(z1);
            for (int i = 0; i < n; i++)
            {
                float u0 = -1f + 2f * i / n, u1 = -1f + 2f * (i + 1) / n;
                Color c = White;
                // Vão da cabine: aberto, para a câmera interna enxergar o painel.
                if (z0 > -1.86f && z1 < 0.84f && i > 0 && i < n - 1) continue;
                Set(m, 1f, Paint);
                m.Quad(LidPoint(a, u0), LidPoint(b, u0), LidPoint(b, u1), LidPoint(a, u1), c);
            }
        }

        static Vector3 LidPoint(float[] k, float u)
        {
            float w = k[3] * SideW[SideW.Length - 1];
            // Dois vincos no capô e um abaulado geral.
            float bulge = 0.045f * (1f - u * u) + 0.012f * Noise.SmoothStep(0.62f, 0.5f, Mathf.Abs(u)) * Noise.SmoothStep(0.8f, 1.1f, k[0]);
            return P(u * w, k[2] + bulge * Noise.SmoothStep(2.14f, 1.9f, Mathf.Abs(k[0])), k[0]);
        }

        static void Cap(MeshBuilder m, float z, int n, bool front)
        {
            Vector3[] r = Rib(z, 1, n);
            Set(m, 1f, Paint);
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = r[i], b = r[i + 1], c = P(-b.x, b.y, z), d = P(-a.x, a.y, z);
                if (front) m.Quad(a, b, c, d, White); else m.Quad(d, c, b, a, White);
            }
        }

        static void Flare(MeshBuilder m, float axle, int side)
        {
            const int n = 18;
            Set(m, 1f, Paint);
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
                        if (side > 0) m.Quad(last[k], ring[k], ring[k + 1], last[k + 1], White);
                        else m.Quad(last[k], last[k + 1], ring[k + 1], ring[k], White);
                    }
                last = ring;
            }
        }

        // ------------------------------------------------------------ cabine
        const float BeltY = 0.945f, RoofY = 1.425f;

        /// <summary>Frente, traseira e meia largura da cabine a uma altura t.</summary>
        static void CabinSize(float t, out float front, out float rear, out float width)
        {
            front = Mathf.Lerp(1.02f, 0.22f, t * (0.72f + 0.28f * t));
            rear = Mathf.Lerp(-2.03f, -1.62f, Mathf.Pow(t, 1.5f));
            width = Mathf.Lerp(0.765f, 0.575f, Mathf.Pow(t, 1.25f));
        }

        static Vector3 CabinPoint(int i, int n, float t)
        {
            // t: 0 na cintura, 1 no teto. Retângulo arredondado que encolhe ao subir.
            float zf, zr, w;
            CabinSize(t, out zf, out zr, out w);
            float a = 2f * Mathf.PI * i / n;
            float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            // Superelipse: laterais retas, cantos redondos.
            const float e = 0.36f;
            float sx = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), e), sz = Mathf.Sign(cz) * Mathf.Pow(Mathf.Abs(cz), e);
            float mid = (zf + zr) * 0.5f, half = (zf - zr) * 0.5f;
            float y = Mathf.Lerp(BeltY - 0.03f, RoofY, t);
            return P(sx * w, y, mid + sz * half);
        }

        static void Cabin(MeshBuilder m)
        {
            const int n = 72;
            float[] levels = { 0f, 0.07f, 0.13f, 0.3f, 0.5f, 0.7f, 0.86f, 0.93f, 1f };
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
                    bool window = Mathf.Abs(mid.x) > w * 0.90f && mid.z < front - 0.24f && mid.z > rear + 0.40f && Mathf.Abs(mid.z + 0.38f) > 0.055f;
                    bool glass = band && (screen || tail || window);
                    if (glass) Set(m, 0f, Glass); else if (band) Set(m, 0f, Rubber); else Set(m, 1f, Paint);
                    m.Quad(a, b, c, d, glass ? GlassTint : band ? Black : White);
                }
            }
            // Teto levemente abaulado.
            const int rings = 5;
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

        static Vector3 Roof(int i, int n, float t)
        {
            Vector3 e = CabinPoint(i, n, 1f), c = P(0f, RoofY, -0.7f);
            Vector3 p = e + (c - e) * t;
            p.y = RoofY + 0.05f * (1f - (1f - t) * (1f - t));
            return p;
        }

        // ------------------------------------------------------------ faróis e lanternas
        static void Lights(MeshBuilder m)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // Farol: quatro cantos colados na curva da frente.
                Patch(m, side, 1.72f, 2.045f, 0.565f, 0.675f, 0.010f, HeadLight, Lamp, 0f);
                Patch(m, side, 1.68f, 2.06f, 0.545f, 0.562f, 0.012f, Rubber, Black, 0f);
                // Lanterna traseira: bloco na quina, contornando para a lateral.
                Set(m, 0f, Rubber);
                m.Box(P(side * 0.615f, 0.775f, -2.075f), P(0.29f, 0.17f, 0.05f), Black);
                Set(m, 0f, BrakeLight);
                m.Box(P(side * 0.655f, 0.80f, -2.092f), P(0.18f, 0.085f, 0.035f), RedLamp);
                m.Box(P(side * 0.60f, 0.725f, -2.092f), P(0.23f, 0.028f, 0.035f), RedLamp);
            }
            Set(m, 0f, Rubber);
            // Grade, tomada de ar e protetor de cárter.
            m.Box(P(0f, 0.50f, 2.112f), P(0.92f, 0.13f, 0.03f), Black);
            m.Box(P(0f, 0.385f, 2.10f), P(1.16f, 0.09f, 0.06f), Dark);
            Set(m, 0f, Metal);
            m.Box(P(0f, 0.255f, 1.93f), P(1.02f, 0.03f, 0.34f), Steel);
            // Painel dos faróis auxiliares.
            for (int i = 0; i < 4; i++)
            {
                float x = -0.42f + i * 0.28f, z = 2.09f - 0.05f * Mathf.Abs(i - 1.5f);
                Set(m, 0f, Rubber);
                m.Cylinder(P(x, 0.765f, z - 0.02f), P(x, 0.765f, z + 0.09f), 0.055f, 0.112f, 18, Dark, Dark);
                m.Cylinder(P(x, 0.66f, z - 0.02f), P(x, 0.765f, z - 0.01f), 0.014f, 0.014f, 6, Dark, Dark);
                Set(m, 0f, HeadLight);
                m.Cylinder(P(x, 0.765f, z + 0.088f), P(x, 0.765f, z + 0.100f), 0.102f, 0.085f, 18, Lamp, Lamp);
            }
            // Placa e vinco da tampa traseira.
            Set(m, 0f, Rubber);
            m.Box(P(0f, 0.775f, -2.078f), P(0.92f, 0.12f, 0.02f), Black);
            Set(m, 0f, Paint);
            m.Box(P(0f, 0.775f, -2.092f), P(0.36f, 0.095f, 0.012f), White);
            // Terceira luz de freio.
            Set(m, 0f, BrakeLight);
            m.Box(P(0f, 1.395f, -1.665f), P(0.36f, 0.025f, 0.03f), RedLamp);
        }

        /// <summary>Remendo colado na lateral da lataria entre dois z e dois y, com pequeno relevo.</summary>
        static void Patch(MeshBuilder m, int side, float z0, float z1, float y0, float y1, float lift, float material, Color color, float tint)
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

        static Vector3 On(float z, float y, int side, float lift) { return P(side * (WidthAt(z, y) + lift), y, z + lift * Mathf.Sign(z) * (Mathf.Abs(z) > 1.9f ? 1f : 0f)); }

        // ------------------------------------------------------------ adesivos e acessórios
        static void Extras(MeshBuilder m, string number)
        {
            Color graphite = new Color(0.06f, 0.065f, 0.075f, 1f);
            for (int side = -1; side <= 1; side += 2)
            {
                // Faixa diagonal na traseira e filete na soleira.
                for (int k = 0; k < 3; k++)
                {
                    Set(m, 0f, Paint);
                    float z = -0.78f - k * 0.17f;
                    Vector3 a = On(z + 0.12f, 0.36f, side, 0.004f), b = On(z - 0.02f, 0.63f, side, 0.004f), c = On(z - 0.12f, 0.63f, side, 0.004f), d = On(z + 0.02f, 0.36f, side, 0.004f);
                    Vector3 b2 = On(z - 0.16f, 0.90f, side, 0.005f), c2 = On(z - 0.26f, 0.90f, side, 0.005f);
                    if (z - 0.26f < RearAxle + ArchRadius + 0.1f && k == 2) continue;
                    if (side > 0) { m.Quad(d, c, b, a, White); m.Quad(c, c2, b2, b, White); } else { m.Quad(a, b, c, d, White); m.Quad(b, b2, c2, c, White); }
                }
                Patch(m, side, -0.80f, 0.80f, 0.352f, 0.385f, 0.004f, Paint, White, 0f);
                // Placa com o número na porta.
                Patch(m, side, -0.32f, 0.34f, 0.44f, 0.80f, 0.005f, Paint, White, 0f);
                Set(m, 0f, Rubber);
                float px = side * (WidthAt(0f, 0.62f) + 0.010f);
                PixelText.Write(m, number, P(px, 0.62f, 0.01f), P(0f, 0f, side), Vector3.up, 0.042f, graphite);
                // Maçaneta, para-barro, retrovisor.
                m.Box(P(side * (WidthAt(-0.42f, 0.84f) + 0.008f), 0.84f, -0.42f), P(0.02f, 0.025f, 0.14f), Black);
                Set(m, 1f, Paint);
                m.Box(P(side * 0.80f, 0.23f, FrontAxle - 0.47f), P(0.25f, 0.27f, 0.015f), White);
                m.Box(P(side * 0.80f, 0.23f, RearAxle - 0.47f), P(0.25f, 0.27f, 0.015f), White);
                m.Hexahedron(P(side * 0.93f - 0.09f, 0.985f, 0.60f), P(side * 0.93f + 0.09f, 0.985f, 0.60f), P(side * 0.93f + 0.07f, 0.995f, 0.72f), P(side * 0.93f - 0.07f, 0.995f, 0.72f),
                             P(side * 0.93f - 0.085f, 1.10f, 0.60f), P(side * 0.93f + 0.085f, 1.10f, 0.60f), P(side * 0.93f + 0.06f, 1.075f, 0.71f), P(side * 0.93f - 0.06f, 1.075f, 0.71f), White);
                Set(m, 0f, Rubber);
                m.Box(P(side * 0.82f, 0.985f, 0.66f), P(0.10f, 0.025f, 0.05f), Black);
                // Saída de ar no capô.
                m.Box(P(side * 0.30f, KeyAt(1.22f)[2] + 0.050f, 1.22f), P(0.22f, 0.010f, 0.20f), P(1f, 0f, 0f), P(0f, 0.985f, 0.17f), P(0f, -0.17f, 0.985f), Black);
            }

            // Tomada de ar do teto.
            Set(m, 0f, Rubber);
            m.Hexahedron(P(-0.17f, 1.465f, -0.45f), P(0.17f, 1.465f, -0.45f), P(0.19f, 1.455f, -0.05f), P(-0.19f, 1.455f, -0.05f),
                         P(-0.12f, 1.478f, -0.45f), P(0.12f, 1.478f, -0.45f), P(0.17f, 1.555f, -0.09f), P(-0.17f, 1.555f, -0.09f), Black);
            // Aerofólio grande de duas lâminas.
            for (int side = -1; side <= 1; side += 2)
            {
                Set(m, 0f, Rubber);
                m.Hexahedron(P(side * 0.44f - 0.018f, 1.36f, -1.80f), P(side * 0.44f + 0.018f, 1.36f, -1.80f), P(side * 0.44f + 0.018f, 1.44f, -1.56f), P(side * 0.44f - 0.018f, 1.44f, -1.56f),
                             P(side * 0.44f - 0.018f, 1.58f, -1.95f), P(side * 0.44f + 0.018f, 1.58f, -1.95f), P(side * 0.44f + 0.018f, 1.58f, -1.74f), P(side * 0.44f - 0.018f, 1.58f, -1.74f), Black);
                m.Box(P(side * 0.735f, 1.555f, -1.86f), P(0.018f, 0.20f, 0.36f), Black);
            }
            Set(m, 1f, Paint);
            Blade(m, 1.590f, -1.86f, 0.30f, 0.73f);
            Set(m, 0f, Rubber);
            Blade(m, 1.495f, -1.80f, 0.18f, 0.73f);
            // Difusor, escapamento, engate, antena.
            m.Box(P(0f, 0.37f, -2.06f), P(1.20f, 0.13f, 0.09f), Dark);
            for (int i = -2; i <= 2; i++) m.Box(P(i * 0.2f, 0.33f, -2.09f), P(0.015f, 0.14f, 0.12f), Black);
            Set(m, 0f, Metal);
            m.Cylinder(P(0.42f, 0.36f, -1.95f), P(0.42f, 0.36f, -2.17f), 0.062f, 0.068f, 16, Steel, Black);
            m.Tube(new[] { P(-0.25f, 0.40f, 2.11f), P(-0.25f, 0.36f, 2.17f), P(-0.19f, 0.36f, 2.17f), P(-0.19f, 0.40f, 2.11f) }, 0.009f, 6, new Color(0.6f, 0.03f, 0.02f, 1f), false);
            Set(m, 0f, Rubber);
            m.Cylinder(P(0.28f, 1.46f, -0.95f), P(0.31f, 1.88f, -1.18f), 0.006f, 0.003f, 5, Black, Black);
            // Número no teto.
            PixelText.Write(m, number, P(0f, RoofY + 0.056f, -0.85f), P(-1f, 0f, 0f), P(0f, 0f, -1f), 0.045f, White);
        }

        static void Blade(MeshBuilder m, float y, float z, float chord, float half)
        {
            // Perfil de asa invertida: extradorso côncavo, bordo de fuga alto.
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float a = i / (float)n, b = (i + 1f) / n;
                Vector3 p = Wing(a, y, z, chord), q = Wing(b, y, z, chord);
                float ta = 0.022f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(Mathf.Max(a, 0.001f))) + 0.003f, tb = 0.022f * Mathf.Sin(Mathf.PI * Mathf.Sqrt(b)) + 0.003f;
                Vector3 x = P(half, 0f, 0f);
                m.Quad(q - x, p - x, p + x, q + x, White);
                Vector3 pd = p - Vector3.up * ta, qd = q - Vector3.up * tb;
                m.Quad(qd + x, pd + x, pd - x, qd - x, White);
            }
        }
        static Vector3 Wing(float t, float y, float z, float chord) { return P(0f, y + 0.09f * t * t * (chord / 0.34f), z + chord * (0.5f - t)); }

        // ------------------------------------------------------------ roda
        /// <summary>Roda com pneu de neve, aro e disco de freio. Eixo em X, centro no cubo; o lado de fora é "side".</summary>
        public static MeshBuilder Wheel(int side)
        {
            MeshBuilder m = new MeshBuilder();
            const int n = 40;
            // Perfil do pneu: (x, raio).
            float[][] tyre =
            {
                new[] { -0.095f, 0.225f }, new[] { -0.112f, 0.25f }, new[] { -0.115f, 0.285f }, new[] { -0.104f, 0.315f }, new[] { -0.085f, 0.328f }, new[] { 0f, 0.331f },
                new[] { 0.085f, 0.328f }, new[] { 0.104f, 0.315f }, new[] { 0.115f, 0.285f }, new[] { 0.112f, 0.25f }, new[] { 0.095f, 0.225f }
            };
            Set(m, 0f, Rubber);
            Lathe(m, tyre, n, side, Black);
            // Blocos da banda de rodagem.
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) * 2f * Mathf.PI / n;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                float x = i % 2 == 0 ? 0.055f : -0.055f;
                m.Box(P(x, 0f, 0f) + d * 0.331f, P(0.085f, 0.03f, 0.014f), P(1f, 0f, 0f), t, d, Black);
            }
            // Aro.
            Set(m, 0f, Metal);
            // Perfil de fora para dentro: as faces do aro olham para o eixo.
            float[][] rim = { new[] { 0.095f, 0.232f }, new[] { 0.104f, 0.228f }, new[] { 0.098f, 0.218f }, new[] { 0.05f, 0.200f }, new[] { -0.06f, 0.205f }, new[] { -0.095f, 0.225f } };
            Lathe(m, rim, n, side, Gold);
            const int spokes = 6;
            for (int i = 0; i < spokes; i++)
            {
                float a = i * 2f * Mathf.PI / spokes;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                Vector3 hub = P(side * 0.055f, 0f, 0f), edge = P(side * 0.088f, 0f, 0f);
                Vector3 b0 = hub + d * 0.04f, b1 = edge + d * 0.212f, back = P(side * -0.022f, 0f, 0f);
                Vector3 w0 = t * 0.034f, w1 = t * 0.021f;
                Hex(m, b0 - w0, b0 + w0, b1 + w1, b1 - w1, back, side, Gold);
            }
            m.Cylinder(P(side * 0.03f, 0f, 0f), P(side * 0.066f, 0f, 0f), 0.055f, 0.045f, 14, Gold, Dark);
            // Disco e fundo.
            m.Cylinder(P(side * -0.01f, 0f, 0f), P(side * 0.005f, 0f, 0f), 0.155f, 0.155f, 24, Steel, Steel);
            Set(m, 0f, Rubber);
            m.Cylinder(P(side * -0.09f, 0f, 0f), P(side * -0.07f, 0f, 0f), 0.215f, 0.215f, 24, Well, Well);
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
        public static readonly Vector3 DriverEye = new Vector3(-0.36f, 1.17f, -0.22f);
        public static readonly Vector3 SteeringPivot = new Vector3(-0.36f, 0.97f, 0.36f);

        /// <summary>Painel, colunas, gaiola e bancos. As faces olham para dentro: só aparecem na câmera interna.</summary>
        public static MeshBuilder Interior()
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
