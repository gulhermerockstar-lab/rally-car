using UnityEngine;

namespace RallyCar
{
    /// <summary>Peças de kit, blindagem de apocalipse e espinhos das rodas: seguem as medidas do carro, seja ele qual for.</summary>
    public partial class CarMeshes
    {
        static readonly Color Rust = new Color(0.25f, 0.115f, 0.05f, 1f), Iron = new Color(0.17f, 0.17f, 0.18f, 1f), Scrap = new Color(0.30f, 0.27f, 0.20f, 1f);

        // ------------------------------------------------------------ kits
        void Mods(MeshBuilder m)
        {
            int sides = fine ? 12 : 6;
            if (spec.Blower && !spec.Open)
            {
                // Compressor com a boca de admissão por cima do capô.
                float z = Mathf.Min(f0 + 0.48f, FrontAxle + 0.15f), y = LidPoint(KeyAt(z), 0f).y;
                Set(m, 0f, Metal);
                m.Box(P(0f, y + 0.05f, z), P(0.34f, 0.14f, 0.44f), Steel);
                for (int i = 0; i < 7 && fine; i++) m.Box(P(0f, y + 0.128f, z - 0.18f + i * 0.06f), P(0.32f, 0.018f, 0.018f), Steel);
                m.Cylinder(P(-0.17f, y + 0.04f, z + 0.24f), P(0.17f, y + 0.04f, z + 0.24f), 0.055f, 0.055f, sides, Dark, Steel);
                m.Hexahedron(P(-0.13f, y + 0.13f, z - 0.15f), P(0.13f, y + 0.13f, z - 0.15f), P(0.13f, y + 0.13f, z + 0.13f), P(-0.13f, y + 0.13f, z + 0.13f), P(-0.19f, y + 0.26f, z - 0.15f), P(0.19f, y + 0.26f, z - 0.15f), P(0.19f, y + 0.24f, z + 0.19f), P(-0.19f, y + 0.24f, z + 0.19f), Steel);
                Set(m, 0f, Paint);
                for (int i = -1; i <= 1; i++) m.Cylinder(P(i * 0.115f, y + 0.19f, z + 0.165f), P(i * 0.115f, y + 0.20f, z + 0.187f), 0.046f, 0.046f, sides, Black, new Color(0.62f, 0.03f, 0.02f, 1f));
            }
            if (spec.Splitter && !spec.Open)
            {
                // Lâmina embaixo do para-choque, com dois tirantes.
                float[] n = Keys[Keys.Length - 1];
                Set(m, 0f, Rubber);
                Bar(m, P(0f, n[1] - 0.022f, Nose + 0.015f), P(n[3] * 2.16f, 0.018f, 0.26f), Black);
                for (int side = -1; side <= 1; side += 2)
                {
                    m.Box(P(side * n[3] * 1.07f, n[1] + 0.035f, Nose - 0.03f), P(0.014f, 0.12f, 0.20f), Black);
                    if (fine) m.Tube(new[] { P(side * n[3] * 0.5f, n[1] - 0.015f, Nose + 0.12f), P(side * n[3] * 0.5f, n[1] + 0.15f, Nose + 0.01f) }, 0.006f, 5, Steel, false);
                }
            }
            if (spec.Fin && !spec.Open && !spec.Bed)
            {
                // Barbatana do teto até a tampa.
                float y0 = RoofY + 0.03f, y1 = KeyAt(Tail + 0.16f)[2] + 0.03f, z0 = r1 + 0.28f, z1 = Tail + 0.14f;
                Set(m, 1f, Paint);
                const float t = 0.011f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 x = P(side * t, 0f, 0f), o = P(side, 0f, 0f);
                    m.Facing(P(0f, y0 - 0.02f, z0) + x, P(0f, y0 + 0.10f, r1 - 0.10f) + x, P(0f, y0 - 0.25f, r1 - 0.06f) + x, P(0f, y0 - 0.02f, z0) + x, o, White);
                    m.Facing(P(0f, y0 + 0.10f, r1 - 0.10f) + x, P(0f, Mathf.Max(y0 + 0.08f, y1 + 0.2f), z1) + x, P(0f, y1 - 0.06f, z1) + x, P(0f, y1 - 0.12f, r1 - 0.06f) + x, o, White);
                }
            }
            if (spec.Louvers && !spec.Open && !spec.Bed)
            {
                // Persiana no vidro de trás.
                Set(m, 0f, Rubber);
                int n = fine ? 7 : 4;
                for (int i = 0; i < n; i++)
                {
                    float t = Mathf.Lerp(0.93f, 0.22f, i / (n - 1f)), front, rear, width;
                    CabinSize(t, out front, out rear, out width);
                    float y = Mathf.Lerp(BeltY - 0.03f, RoofY, t);
                    m.Box(P(0f, y + 0.02f, rear - 0.035f), P(width * 1.55f, 0.014f, 0.13f), Black);
                }
            }
            for (int side = -1; side <= 1; side += 2)
            {
                if (spec.SidePipes && !spec.Open)
                {
                    float a = FrontAxle - ArchRadius - 0.06f, b = RearAxle + ArchRadius + 0.10f, y = KeyAt(0f)[1] + 0.03f, x = side * (KeyAt(0f)[3] + 0.035f);
                    Set(m, 0f, Metal);
                    m.Tube(new[] { P(x - side * 0.10f, y + 0.06f, a), P(x, y + 0.02f, a - 0.10f), P(x, y, (a + b) * 0.5f), P(x, y, b + 0.06f), P(x + side * 0.05f, y, b) }, 0.045f, sides, Steel, false);
                    m.Tube(new[] { P(x, y, a - 0.25f), P(x, y, b + 0.25f) }, 0.056f, sides, Iron, false);
                }
            }
            if (spec.Snorkel && !spec.Open)
            {
                float x = w0 + 0.05f, z = f0 - 0.02f;
                Set(m, 0f, Rubber);
                m.Tube(new[] { P(w0 - 0.10f, BeltY - 0.10f, f0 + 0.34f), P(x, BeltY + 0.02f, f0 + 0.22f), P(x - 0.02f, BeltY + 0.10f, z), P(w1 + 0.05f, RoofY - 0.02f, f1 + 0.04f), P(w1 + 0.05f, RoofY + 0.12f, f1 + 0.02f) }, 0.036f, sides, Black, false);
                m.Box(P(w1 + 0.05f, RoofY + 0.17f, f1 + 0.03f), P(0.10f, 0.13f, 0.12f), Black);
            }
            if (spec.Rack)
            {
                // Bagageiro com a tralha amarrada.
                float a = f1 - 0.10f, b = r1 + 0.06f, y = RoofY + (spec.Open ? 0.10f : 0.115f), w = w1 * 0.90f, len = a - b;
                Set(m, 0f, Metal);
                m.Tube(new[] { P(-w, y, b), P(-w, y, a), P(w, y, a), P(w, y, b) }, 0.014f, 6, Dark, true);
                int bars = fine ? 5 : 3;
                for (int i = 0; i < bars; i++) { float z = Mathf.Lerp(b + 0.03f, a - 0.03f, i / (bars - 1f)); m.Box(P(0f, y - 0.02f, z), P(w * 2f, 0.014f, 0.03f), Dark); }
                Set(m, 0f, Rubber);
                m.Box(P(-w * 0.42f, y + 0.09f, b + len * 0.34f), P(w * 0.95f, 0.19f, len * 0.46f), new Color(0.20f, 0.22f, 0.11f, 1f));
                m.Box(P(w * 0.46f, y + 0.07f, b + len * 0.40f), P(w * 0.72f, 0.15f, len * 0.36f), new Color(0.32f, 0.17f, 0.07f, 1f));
                m.Box(P(w * 0.30f, y + 0.08f, b + len * 0.80f), P(w * 0.5f, 0.17f, 0.15f), new Color(0.45f, 0.04f, 0.03f, 1f));
            }
            if (spec.Armor > 0) Armour(m, sides);
        }

        // ------------------------------------------------------------ blindagem
        void Armour(MeshBuilder m, int sides)
        {
            float[] n = Keys[Keys.Length - 1];
            float wide = n[3], top = KeyAt(Nose - 0.1f)[2], low = n[1];
            Cage(m);
            if (spec.Armor < 3)
            {
                // Quebra-mato.
                Set(m, 0f, Metal);
                float z = Nose + 0.13f, y0 = low + 0.02f, y1 = top + 0.10f;
                for (int side = -1; side <= 1; side += 2)
                    m.Tube(new[] { P(side * wide * 0.52f, y0, Nose - 0.05f), P(side * wide * 0.52f, y0 + 0.04f, z), P(side * wide * 0.48f, y1, z - 0.02f), P(0f, y1 + 0.02f, z) }, 0.032f, sides, Iron, false);
                m.Tube(new[] { P(-wide * 1.0f, Mathf.Lerp(y0, y1, 0.42f), Nose - 0.02f), P(-wide * 0.72f, Mathf.Lerp(y0, y1, 0.42f), z), P(wide * 0.72f, Mathf.Lerp(y0, y1, 0.42f), z), P(wide * 1.0f, Mathf.Lerp(y0, y1, 0.42f), Nose - 0.02f) }, 0.030f, sides, Iron, false);
            }
            if (spec.Armor < 2) return;
            // Chapas soldadas nas laterais, no capô e no teto, cada uma de um ferro-velho.
            Color[] tone = { Rust, Iron, Scrap };
            float a = RearAxle + ArchRadius + 0.10f, b = FrontAxle - ArchRadius - 0.10f;
            for (int side = -1; side <= 1; side += 2 )
            {
                if (spec.Open) { m.Box(P(side * (w0 + 0.02f), BeltY + 0.02f, (f0 + r1) * 0.5f), P(0.025f, 0.46f, f0 - r1), side > 0 ? Rust : Iron); continue; }
                int s = side > 0 ? 0 : 1;
                Plate(m, side, a, Mathf.Lerp(a, b, 0.40f), 0.10f, 0.80f, 0.040f, tone[s]);
                Plate(m, side, Mathf.Lerp(a, b, 0.36f), Mathf.Lerp(a, b, 0.74f), 0.16f, 0.92f, 0.056f, tone[s + 1]);
                Plate(m, side, Mathf.Lerp(a, b, 0.71f), b, 0.08f, 0.74f, 0.042f, tone[(s + 2) % 3]);
            }
            if (!spec.Open)
            {
                float z0 = f0 + 0.14f, z1 = Nose - 0.26f;
                Set(m, 0f, Rubber);
                if (!spec.Blower && !spec.Scoop) OnLid(m, z0, z1, -0.66f, 0.10f, 0f, 0.022f, 0.022f, Rust);
                OnLid(m, z0 + 0.06f, z1 - 0.08f, spec.Blower || spec.Scoop ? 0.34f : 0.04f, 0.72f, 0f, 0.034f, 0.034f, Iron);
                if (!spec.Rack) m.Box(P(0f, RoofY + 0.055f, (f1 + r1) * 0.5f), P(w1 * 1.5f, 0.02f, (f1 - r1) * 0.72f), Scrap);
            }
            if (spec.Armor < 3) return;

            // Limpa-trilhos em V, com dentes.
            float tip = Nose + 0.58f, back = Nose + 0.10f, half = Mathf.Max(wide, spec.HalfTrack) + 0.14f, y2 = 0.17f + spec.Lift * 0.5f, y3 = Mathf.Min(top + 0.02f, y2 + 0.62f);
            Set(m, 0f, Rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 c0 = P(0f, y2, tip), c1 = P(0f, y3, tip - 0.20f), e0 = P(side * half, y2, back + 0.10f), e1 = P(side * half, y3, back - 0.04f), t = P(0f, 0f, -0.035f);
                int parts = fine ? 4 : 2;
                for (int i = 0; i < parts; i++)
                {
                    float u = i / (float)parts, v = (i + 1f) / parts;
                    Vector3 p0 = Vector3.Lerp(c0, e0, u), p1 = Vector3.Lerp(c1, e1, u), q0 = Vector3.Lerp(c0, e0, v), q1 = Vector3.Lerp(c1, e1, v), o = P(side * 0.6f, 0.25f, 1f);
                    m.Facing(p0, p1, q1, q0, o, i % 2 == 0 ? Rust : Iron);
                    m.Facing(p0 + t, p1 + t, q1 + t, q0 + t, o * -1f, Dark);
                    m.Facing(p1, p1 + t, q1 + t, q1, Vector3.up, Iron);
                }
                m.Facing(e0, e1, e1 + t, e0 + t, P(side, 0f, 0f), Iron);
                // Braços que prendem no chassi.
                m.Box(P(side * wide * 0.45f, y2 + 0.16f, (Nose + back) * 0.5f + 0.08f), P(0.07f, 0.09f, 0.44f), Iron);
                Set(m, 0f, Metal);
                int teeth = fine ? 5 : 3;
                for (int i = 0; i < teeth; i++)
                {
                    Vector3 p = Vector3.Lerp(c1, e1, (i + 0.5f) / teeth);
                    m.Cylinder(p - P(0f, 0.03f, 0.01f), p + P(side * 0.02f, 0.17f, 0.07f), 0.026f, 0.002f, fine ? 8 : 4, Steel, Steel);
                }
                // Gaiola por fora e espinhos no teto.
                if (!spec.Open)
                    m.Tube(new[] { P(side * (w0 + 0.03f), BeltY - 0.02f, f0 + 0.30f), P(side * (w0 + 0.04f), BeltY + 0.05f, f0 + 0.02f), P(side * (w1 + 0.07f), RoofY + 0.05f, f1), P(side * (w1 + 0.07f), RoofY + 0.05f, r1), P(side * (w0 + 0.03f), BeltY + 0.02f, r0) }, 0.028f, sides, Iron, false);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = P(side * (w1 + 0.06f), RoofY + 0.06f, Mathf.Lerp(f1 - 0.1f, r1 + 0.1f, i / 3f));
                    m.Cylinder(p, p + P(side * 0.10f, 0.12f, 0f), 0.020f, 0.002f, fine ? 8 : 4, Steel, Steel);
                }
                Set(m, 0f, Rubber);
            }
            if (!spec.Open && !spec.Spare && !spec.Bed)
            {
                // Galões de combustível atrás.
                float y = Mathf.Lerp(Keys[0][1], Keys[0][2], 0.42f);
                for (int i = -1; i <= 1; i += 2) m.Box(P(i * 0.17f, y + 0.10f, Tail - 0.10f), P(0.28f, 0.36f, 0.14f), i < 0 ? new Color(0.30f, 0.05f, 0.03f, 1f) : new Color(0.16f, 0.18f, 0.09f, 1f));
            }
        }

        /// <summary>Grades de ferro em todos os vidros.</summary>
        void Cage(MeshBuilder m)
        {
            Set(m, 0f, Metal);
            int thin = fine ? 6 : 4;
            if (!spec.Open)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    int bars = fine ? 9 : 5;
                    for (int i = 0; i < bars; i++)
                    {
                        float u = (i + 0.5f) / bars;
                        m.Tube(new[] { Window(side, u, 0.08f), Window(side, u, 0.5f), Window(side, u, 0.94f) }, 0.009f, thin, Iron, false);
                    }
                    m.Tube(new[] { Window(side, 0.02f, 0.5f), Window(side, 0.5f, 0.5f), Window(side, 0.98f, 0.5f) }, 0.011f, thin, Iron, false);
                }
                for (int end = 0; end < (spec.Louvers ? 1 : 2); end++)
                    for (int i = 0; i < 5; i++)
                    {
                        float u = (i - 2f) / 2f * 0.70f;
                        Vector3[] p = new Vector3[3];
                        for (int k = 0; k < 3; k++)
                        {
                            float t = 0.10f + 0.42f * k, front, rear, width;
                            CabinSize(t, out front, out rear, out width);
                            p[k] = P(u * width, Mathf.Lerp(BeltY - 0.03f, RoofY, t) + 0.01f, end == 0 ? front + 0.03f - 0.05f * u * u : rear - 0.03f + 0.05f * u * u);
                        }
                        m.Tube(p, 0.010f, thin, Iron, false);
                    }
                return;
            }
            for (int i = 0; i < 6; i++)
            {
                float u = (i - 2.5f) / 2.5f * 0.92f;
                m.Tube(new[] { P(u * w0, BeltY + 0.06f, f0), P(u * w1, RoofY, f1) }, 0.010f, thin, Iron, false);
            }
        }

        /// <summary>Ponto na janela lateral: u de trás para a frente, t da cintura ao teto.</summary>
        Vector3 Window(int side, float u, float t)
        {
            float front, rear, width;
            CabinSize(t, out front, out rear, out width);
            return P(side * (width + 0.016f), Mathf.Lerp(BeltY - 0.03f, RoofY, t), Mathf.Lerp(rear + 0.16f, front - 0.16f, u));
        }

        /// <summary>Chapa que acompanha a lateral, com borda e rebites.</summary>
        void Plate(MeshBuilder m, int side, float z0, float z1, float h0, float h1, float lift, Color color)
        {
            if (z1 - z0 < 0.08f) return;
            int nz = fine ? 4 : 1, ny = fine ? 4 : 2;
            System.Func<float, float, float, Vector3> at = (u, v, l) =>
            {
                float z = Mathf.Lerp(z0, z1, u), y = Height(z, Mathf.Lerp(h0, h1, v));
                return P(side * (WidthAt(z, y) + l), y, z);
            };
            Set(m, 0f, Rubber);
            Vector3 o = P(side, 0f, 0f);
            for (int i = 0; i < nz; i++)
                for (int k = 0; k < ny; k++)
                    m.Facing(at(i / (float)nz, k / (float)ny, lift), at(i / (float)nz, (k + 1f) / ny, lift), at((i + 1f) / nz, (k + 1f) / ny, lift), at((i + 1f) / nz, k / (float)ny, lift), o, color);
            for (int i = 0; i < nz; i++)
            {
                float u = i / (float)nz, w = (i + 1f) / nz;
                m.Facing(at(u, 1f, lift), at(u, 1f, -0.01f), at(w, 1f, -0.01f), at(w, 1f, lift), Vector3.up, color);
                m.Facing(at(u, 0f, lift), at(u, 0f, -0.01f), at(w, 0f, -0.01f), at(w, 0f, lift), Vector3.down, color);
            }
            for (int k = 0; k < ny; k++)
            {
                float v = k / (float)ny, w = (k + 1f) / ny;
                m.Facing(at(0f, v, lift), at(0f, w, lift), at(0f, w, -0.01f), at(0f, v, -0.01f), Vector3.back, color);
                m.Facing(at(1f, v, lift), at(1f, w, lift), at(1f, w, -0.01f), at(1f, v, -0.01f), Vector3.forward, color);
            }
            if (!fine) return;
            Set(m, 0f, Metal);
            for (int i = 0; i < 3; i++)
                for (int k = 0; k < 2; k++)
                {
                    Vector3 p = at(0.08f + 0.42f * i, 0.07f + 0.86f * k, lift);
                    m.Cylinder(p, p + o * 0.008f, 0.014f, 0.010f, 6, Steel, Steel);
                }
        }

        // ------------------------------------------------------------ espinhos da roda
        /// <summary>Lanças no cubo, apontadas para fora: furam o pneu de quem encosta.</summary>
        void Thorns(MeshBuilder m, int side)
        {
            if (spec.Spikes == 0) return;
            float edge = spec.TyreWidth * 0.5f, reach = CarBuild.Reach(spec.Spikes), k = spec.WheelRadius / 0.331f;
            int sides = fine ? 10 : 5, count = spec.Spikes == 1 ? 5 : 6;
            Set(m, 0f, Metal);
            m.Cylinder(P(side * 0.03f, 0f, 0f), P(side * (edge + 0.02f), 0f, 0f), 0.085f * k, 0.060f * k, sides, Iron, Iron);
            m.Cylinder(P(side * edge, 0f, 0f), P(side * (edge + reach), 0f, 0f), 0.048f * k, 0.002f, sides, Steel, Steel);
            for (int i = 0; i < count; i++)
            {
                float a = i * 2f * Mathf.PI / count;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), from = d * (0.135f * k) + P(side * (edge - 0.06f), 0f, 0f);
                m.Cylinder(from, from + P(side * (reach * 0.72f + 0.06f), 0f, 0f) + d * (0.02f * k), 0.022f * k, 0.002f, sides, Steel, Steel);
                if (spec.Spikes < 2) continue;
                // Lâmina girando entre as lanças, como nos carros de combate antigos.
                Vector3 q = P(0f, Mathf.Cos(a), -Mathf.Sin(a)), c = P(side * (edge + 0.05f), 0f, 0f), blade = c + d * (spec.WheelRadius * 0.86f) + q * 0.05f + P(side * 0.06f, 0f, 0f);
                m.Facing(c + d * 0.05f, c + d * 0.16f + q * 0.07f, blade, c + d * 0.16f - q * 0.03f, P(side, 0f, 0f), Steel);
                m.Facing(c + d * 0.05f, c + d * 0.16f + q * 0.07f, blade, c + d * 0.16f - q * 0.03f, P(-side, 0f, 0f), Iron);
            }
        }
    }
}
