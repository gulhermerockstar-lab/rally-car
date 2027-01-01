using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Formas redondas de verdade (vértices divididos entre as faces, com a normal já calculada) e o que se faz com elas: gente, pneus e carros parados.</summary>
    public static partial class Props
    {
        /// <summary>Superfície polida: 0 é fosca, 1 reflete o céu como vidro. O material da cidade lê isso em UV.y abaixo de -1.</summary>
        static Vector2 Gloss(float k) { return new Vector2(-1f, -1f - k); }
        /// <summary>Telhado de telhas: o desenho das telhas é calculado no material (UV.y = -3).</summary>
        static readonly Vector2 Tiled = new Vector2(-1f, -3f);

        // ------------------------------------------------------------ formas
        /// <summary>Triângulo virado para o lado das normais dos seus vértices.</summary>
        static void Link(MeshBuilder m, int i, int j, int k)
        {
            Vector3 n = Vector3.Cross(m.Vertices[j] - m.Vertices[i], m.Vertices[k] - m.Vertices[i]);
            if (n.sqrMagnitude < 1e-14f) return;
            bool flip = Vector3.Dot(n, m.Normals[i] + m.Normals[j] + m.Normals[k]) < 0f;
            m.Triangles.Add(i); m.Triangles.Add(flip ? k : j); m.Triangles.Add(flip ? j : k);
        }

        /// <summary>Retângulo de quatro vértices virado para "n".</summary>
        static void Pane(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color k)
        {
            n = n.normalized;
            int v = m.Vertex(a, n, m.Uv, k);
            m.Vertex(b, n, m.Uv, k); m.Vertex(c, n, m.Uv, k); m.Vertex(d, n, m.Uv, k);
            Link(m, v, v + 1, v + 2); Link(m, v, v + 2, v + 3);
        }

        /// <summary>Caixa encostada em alguma coisa: sem a face de trás (-o) e, se pedido, sem a de baixo.</summary>
        static void Slab(MeshBuilder m, Vector3 p, Vector3 size, Vector3 u, Vector3 v, Vector3 o, Color c, bool bottom = true)
        {
            Vector3 x = u * (size.x * 0.5f), y = v * (size.y * 0.5f), z = o * (size.z * 0.5f);
            Pane(m, p - x - y + z, p - x + y + z, p + x + y + z, p + x - y + z, o, c);
            Pane(m, p - x - y - z, p - x + y - z, p - x + y + z, p - x - y + z, u * -1f, c);
            Pane(m, p + x - y - z, p + x + y - z, p + x + y + z, p + x - y + z, u, c);
            Pane(m, p - x + y - z, p + x + y - z, p + x + y + z, p - x + y + z, v, c);
            if (bottom) Pane(m, p - x - y - z, p + x - y - z, p + x - y + z, p - x - y + z, v * -1f, c);
        }

        /// <summary>Corpo de seção oval que passa pelos pontos "c". "x" e "z" são os eixos da seção; r = raios em cada um.</summary>
        static void Sweep(MeshBuilder m, Vector3[] c, Vector2[] r, Vector3 x, Vector3 z, int sides, Color paint, bool low = false, bool high = true)
        {
            int n = c.Length, start = m.Vertices.Count;
            for (int i = 0; i < n; i++)
            {
                int a = Mathf.Max(i - 1, 0), b = Mathf.Min(i + 1, n - 1);
                Vector3 t = c[b] - c[a];
                float grow = (r[b].x + r[b].y - r[a].x - r[a].y) * 0.5f;
                for (int s = 0; s < sides; s++)
                {
                    float w = (s + 0.5f) * 2f * Mathf.PI / sides, cos = Mathf.Cos(w), sin = Mathf.Sin(w);
                    Vector3 o = (x * (cos * Mathf.Max(r[i].y, 0.001f)) + z * (sin * Mathf.Max(r[i].x, 0.001f))).normalized;
                    m.Vertex(c[i] + x * (cos * r[i].x) + z * (sin * r[i].y), (o * t.magnitude - t.normalized * grow).normalized, m.Uv, paint);
                }
                if (i == 0) continue;
                for (int s = 0; s < sides; s++)
                {
                    int p = start + (i - 1) * sides + s, q = start + (i - 1) * sides + (s + 1) % sides;
                    Link(m, p, q, q + sides); Link(m, p, q + sides, p + sides);
                }
            }
            for (int e = 0; e < 2; e++)
            {
                if (e == 0 ? !low : !high) continue;
                // Tampa: o meio fica um pouco para fora, e a normal da borda é a mesma do corpo.
                int ring = start + (e == 0 ? 0 : (n - 1) * sides);
                Vector3 out1 = (e == 0 ? c[0] - c[1] : c[n - 1] - c[n - 2]).normalized;
                int mid = m.Vertex(c[e == 0 ? 0 : n - 1] + out1 * (Mathf.Min(r[e == 0 ? 0 : n - 1].x, r[e == 0 ? 0 : n - 1].y) * 0.25f), out1, m.Uv, paint);
                for (int s = 0; s < sides; s++)
                {
                    int p = ring + s, q = ring + (s + 1) % sides;
                    Vector3 f = Vector3.Cross(m.Vertices[q] - m.Vertices[p], m.Vertices[mid] - m.Vertices[p]);
                    bool flip = Vector3.Dot(f, out1) < 0f;
                    m.Triangles.Add(flip ? q : p); m.Triangles.Add(flip ? p : q); m.Triangles.Add(mid);
                }
            }
        }

        /// <summary>Haste redonda e lisa de raio variável, em pé ou inclinada.</summary>
        static void Rod(MeshBuilder m, Vector3 a, Vector3 b, float r0, float r1, int sides, Color paint, bool cap = false)
        {
            Vector3 t = (b - a).normalized, x = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Sweep(m, new[] { a, b }, new[] { new Vector2(r0, r0), new Vector2(r1, r1) }, x, Vector3.Cross(t, x), sides, paint, false, cap);
        }

        /// <summary>Peça torneada em pé: pares de altura e raio, com o pé em "foot".</summary>
        static void Lathe(MeshBuilder m, Vector3 foot, int sides, Color paint, params float[] p)
        {
            Vector3[] c = new Vector3[p.Length / 2];
            Vector2[] r = new Vector2[c.Length];
            for (int i = 0; i < c.Length; i++) { c[i] = foot + V(0f, p[i * 2], 0f); r[i] = new Vector2(p[i * 2 + 1], p[i * 2 + 1]); }
            Sweep(m, c, r, Vector3.right, Vector3.forward, sides, paint);
        }

        /// <summary>Pneu deitado, com ombro arredondado, parede lateral e o buraco do meio.</summary>
        static void Tyre(MeshBuilder m, Vector3 p, float radius, float tall, Color tread, int sides = 12)
        {
            Lathe(m, p, sides, tread, 0.02f * tall, radius * 0.90f, 0.20f * tall, radius, 0.80f * tall, radius, 0.98f * tall, radius * 0.90f);
            // Cova escura em cima, por dentro da parede lateral.
            Color side = C(0.075f, 0.075f, 0.08f), hole = C(0.012f, 0.012f, 0.014f);
            int a = m.Vertices.Count;
            for (int s = 0; s < sides; s++)
            {
                float w = (s + 0.5f) * 2f * Mathf.PI / sides;
                Vector3 d = V(Mathf.Cos(w), 0f, Mathf.Sin(w));
                m.Vertex(p + d * (radius * 0.90f) + V(0f, tall * 1.0f, 0f), Vector3.up, m.Uv, side);
                m.Vertex(p + d * (radius * 0.56f) + V(0f, tall * 1.02f, 0f), Vector3.up, m.Uv, side);
                m.Vertex(p + d * (radius * 0.56f) + V(0f, tall * 1.02f, 0f), (d * -1f + Vector3.up * 0.3f).normalized, m.Uv, hole);
                m.Vertex(p + d * (radius * 0.50f) + V(0f, tall * 1.005f, 0f), Vector3.up, m.Uv, hole);
            }
            int mid = m.Vertex(p + V(0f, tall * 1.003f, 0f), Vector3.up, m.Uv, hole);
            for (int s = 0; s < sides; s++)
            {
                int i = a + s * 4, j = a + (s + 1) % sides * 4;
                Link(m, i, j, j + 1); Link(m, i, j + 1, i + 1);
                Link(m, i + 2, j + 2, j + 3); Link(m, i + 2, j + 3, i + 3);
                Link(m, i + 3, j + 3, mid);
            }
        }

        /// <summary>O que precisa de curvas lisas entra depois que as faces retas já foram suavizadas.</summary>
        static MeshBuilder Rounded(MeshBuilder m, Kind kind, int look)
        {
            m.Uv = Plain;
            m.Id = 0;
            switch (kind)
            {
                case Kind.Crowd:
                    for (int k = 0; k < 11; k++) Person(m, V(-3.6f + k * 0.72f + 0.3f * H(k, look), -0.05f, 0.75f - 1.3f * H(k, look + 20)), (H(k, look + 40) - 0.5f) * 0.9f, k + look * 50, false);
                    break;
                case Kind.Stand: StandPeople(m, look); break;
                case Kind.Tent:
                    for (int k = 0; k < 3; k++) Tyre(m, V(-1.25f, 0.02f + k * 0.24f, 1.0f), 0.32f, 0.23f, Black);
                    for (int k = 0; k < 2; k++) Tyre(m, V(-0.5f, 0.02f + k * 0.24f, 1.12f), 0.32f, 0.23f, Black);
                    break;
                case Kind.Tyres:
                    for (int k = 0; k < 5; k++)
                        for (int y = 0; y < 3; y++) Tyre(m, V((k - 2) * 0.66f, y * 0.325f, k % 2 == 0 ? 0f : 0.02f), 0.325f, 0.32f, (k + y) % 2 == 0 ? Black : k % 2 == 0 ? Red : White, 10);
                    break;
                case Kind.ParkedCar: ParkedWheels(m); break;
                case Kind.Hydrant:
                    Lathe(m, Vector3.zero, 10, C(0.46f, 0.06f, 0.04f), -0.05f, 0.19f, 0.05f, 0.19f, 0.07f, 0.125f, 0.52f, 0.112f, 0.54f, 0.155f, 0.59f, 0.155f, 0.61f, 0.125f, 0.68f, 0.095f, 0.72f, 0.04f, 0.77f, 0.035f);
                    break;
                case Kind.Bin:
                    if (look == 0) break;
                    Lathe(m, Vector3.zero, 12, C(0.07f, 0.07f, 0.08f), 0.02f, 0.21f, 0.88f, 0.225f);
                    Lathe(m, Vector3.zero, 12, Zinc, 0.86f, 0.262f, 0.91f, 0.268f, 0.94f, 0.25f);
                    break;
                case Kind.Planter:
                    for (int k = 0; k < 6; k++)
                    {
                        float x = (H(k, 510 + look) - 0.5f) * (look == 0 ? 1.1f : 0.7f), z = (H(k, 512 + look) - 0.5f) * 0.66f, r = 0.17f + 0.10f * H(k, 514);
                        Lathe(m, V(x, 0.58f, z), 7, Color.Lerp(C(0.10f, 0.19f, 0.05f), C(0.21f, 0.31f, 0.09f), H(k, 515)), 0f, r * 0.5f, r * 0.7f, r * 1.1f, r * 1.5f, r * 0.8f, r * 2f, r * 0.2f);
                    }
                    break;
                case Kind.Phone: Hood(m, look); break;
                case Kind.Cone:
                    Lathe(m, Vector3.zero, 10, C(0.86f, 0.24f, 0.03f), 0.03f, 0.155f, 0.30f, 0.108f);
                    Lathe(m, Vector3.zero, 10, White, 0.30f, 0.110f, 0.44f, 0.082f);
                    Lathe(m, Vector3.zero, 10, C(0.86f, 0.24f, 0.03f), 0.44f, 0.080f, 0.70f, 0.032f);
                    break;
            }
            return m;
        }

        /// <summary>A concha do orelhão: meio ovo aberto para quem telefona (+Z), visto por fora e por dentro.</summary>
        static void Hood(MeshBuilder m, int look)
        {
            Color outer = look == 0 ? C(0.74f, 0.36f, 0.05f) : C(0.12f, 0.28f, 0.50f), inner = C(0.66f, 0.66f, 0.62f);
            const int rows = 6, sides = 12;
            for (int face = 0; face < 2; face++)
            {
                int start = m.Vertices.Count;
                for (int r = 0; r <= rows; r++)
                    for (int s = 0; s <= sides; s++)
                    {
                        // O meridiano vai do queixo ao alto; a volta cobre as costas e para na boca.
                        float a = Mathf.Lerp(-0.62f, 1.5f, r / (float)rows), b = Mathf.PI + Mathf.Lerp(-2.25f, 2.25f, s / (float)sides);
                        Vector3 n = V(Mathf.Cos(a) * Mathf.Sin(b), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Cos(b));
                        m.Vertex(V(n.x * 0.46f, 1.62f + n.y * (n.y > 0f ? 0.46f : 0.62f), n.z * 0.42f) - n * (face * 0.025f), face == 0 ? n : n * -1f, m.Uv, face == 0 ? outer : inner);
                    }
                for (int r = 0; r < rows; r++)
                    for (int s = 0; s < sides; s++) { int i = start + r * (sides + 1) + s; Link(m, i, i + 1, i + sides + 2); Link(m, i, i + sides + 2, i + sides + 1); }
            }
        }

        // ------------------------------------------------------------ gente
        static readonly Color[] Shirts = { C(0.55f, 0.10f, 0.09f), C(0.13f, 0.20f, 0.36f), C(0.70f, 0.69f, 0.66f), C(0.16f, 0.17f, 0.19f), C(0.72f, 0.56f, 0.16f), C(0.17f, 0.34f, 0.24f), C(0.38f, 0.47f, 0.56f), C(0.52f, 0.33f, 0.22f), C(0.78f, 0.74f, 0.66f), C(0.34f, 0.14f, 0.22f), C(0.62f, 0.36f, 0.14f), C(0.26f, 0.42f, 0.46f) },
                                Trousers = { C(0.11f, 0.15f, 0.24f), C(0.20f, 0.25f, 0.34f), C(0.13f, 0.12f, 0.12f), C(0.42f, 0.36f, 0.27f), C(0.25f, 0.24f, 0.24f) },
                                Hairs = { C(0.05f, 0.04f, 0.035f), C(0.10f, 0.065f, 0.045f), C(0.20f, 0.13f, 0.08f), C(0.36f, 0.26f, 0.14f), C(0.40f, 0.39f, 0.38f) };

        static void Limb(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, float r0, float r1, float r2, Vector3 x, int sides, Color paint)
        {
            Vector3 t = (c - a).normalized;
            if (Mathf.Abs(Vector3.Dot(t, x)) > 0.9f) x = Vector3.up;
            Vector3 z = Vector3.Cross(x, t).normalized;
            x = Vector3.Cross(t, z).normalized;
            Sweep(m, new[] { a, b, c }, new[] { new Vector2(r0, r0), new Vector2(r1, r1), new Vector2(r2, r2) }, x, z, sides, paint);
        }

        /// <summary>Uma pessoa de uns 230 vértices: corpo torneado, braços e pernas que dobram, cabelo ou boné, e cada uma com a sua pose e a sua roupa.</summary>
        static void Person(MeshBuilder m, Vector3 p, float yaw, int seed, bool seated)
        {
            float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw), tall = 0.90f + 0.15f * H(seed, 1), wide = 0.90f + 0.26f * H(seed, 21);
            Vector3 x = V(c, 0f, -s), z = V(s, 0f, c);
            bool woman = H(seed, 22) < 0.48f;
            if (woman) { tall *= 0.95f; wide *= 0.92f; }
            Color shirt = Shirts[(int)(H(seed, 2) * 11.99f)], pants = Trousers[(int)(H(seed, 3) * 4.99f)], hair = Hairs[(int)(Mathf.Pow(H(seed, 5), 1.5f) * 4.99f)], shoe = H(seed, 23) < 0.4f ? White : Dark,
                  skin = Color.Lerp(C(0.78f, 0.56f, 0.43f), C(0.27f, 0.16f, 0.10f), H(seed, 4));
            float drop = seated ? 0.43f : 0f;
            System.Func<float, float, float, Vector3> at = (px, py, pz) => p + x * (px * wide) + Vector3.up * (py * tall) + z * pz;

            // Pernas.
            bool shorts = H(seed, 24) < 0.28f, skirt = woman && !seated && H(seed, 25) < 0.3f;
            for (int k = -1; k <= 1; k += 2)
            {
                float step = (H(seed, 26 + k) - 0.5f) * 0.16f;
                Vector3 hip = at(k * 0.085f, 0.90f - drop, 0f), knee = seated ? at(k * 0.12f, 0.50f, 0.42f) : at(k * 0.10f, 0.48f, 0.03f + step * 0.5f), foot = seated ? at(k * 0.12f, 0.07f, 0.36f + step) : at(k * 0.115f, 0.07f, step);
                if (shorts || skirt)
                {
                    Vector3 cut = Vector3.Lerp(hip, knee, 0.85f);
                    if (!skirt) Limb(m, hip, Vector3.Lerp(hip, knee, 0.5f), cut, 0.092f, 0.085f, 0.080f, x, 5, pants);
                    Limb(m, cut, knee, foot, 0.058f, 0.052f, 0.036f, x, 5, skin);
                }
                else Limb(m, hip, knee, foot, 0.092f, 0.066f, 0.050f, x, 5, pants);
                Sweep(m, new[] { foot - V(0f, 0.01f, 0f) - z * 0.07f, foot - V(0f, 0.03f, 0f) + z * 0.15f }, new[] { new Vector2(0.05f, 0.055f), new Vector2(0.045f, 0.032f) }, x, Vector3.up, 4, shoe);
            }
            if (skirt) Sweep(m, new[] { at(0f, 0.98f, 0f), at(0f, 0.80f, 0f), at(0f, 0.52f, 0f) }, new[] { new Vector2(0.14f, 0.10f), new Vector2(0.18f, 0.14f), new Vector2(0.23f, 0.19f) }, x, z, 9, pants, false, false);

            // Tronco, pescoço e cabeça.
            float chest = woman ? 0.168f : 0.190f, belly = woman ? 0.128f : 0.150f + 0.03f * H(seed, 28), lean = seated ? 0.05f : 0.015f;
            Sweep(m, new[] { at(0f, 0.84f - drop, 0f), at(0f, 1.06f - drop, 0.01f), at(0f, 1.27f - drop, lean), at(0f, 1.39f - drop, lean), at(0f, 1.455f - drop, lean) },
                  new[] { new Vector2(0.163f * wide, 0.116f), new Vector2(belly * wide, 0.105f * wide), new Vector2(chest * wide, 0.120f * wide), new Vector2(chest * 0.92f * wide, 0.095f), new Vector2(0.075f, 0.062f) }, x, z, 7, shirt);
            Vector3 head = p + Vector3.up * ((1.44f - drop) * tall) + z * (lean + 0.01f) + x * ((H(seed, 29) - 0.5f) * 0.03f);
            Rod(m, head - Vector3.up * 0.05f, head + Vector3.up * 0.07f, 0.052f, 0.048f, 5, skin);
            Sweep(m, new[] { head + V(0f, 0.035f, 0f) + z * 0.022f, head + V(0f, 0.085f, 0f) + z * 0.016f, head + V(0f, 0.150f, 0f) + z * 0.008f, head + V(0f, 0.225f, 0f) },
                  new[] { new Vector2(0.036f, 0.046f), new Vector2(0.066f, 0.082f), new Vector2(0.076f, 0.096f), new Vector2(0.062f, 0.078f) }, x, z, 7, skin);
            // Nariz: é ele que diz para onde a pessoa olha.
            Vector3 nose = head + V(0f, 0.125f, 0f) + z * 0.098f;
            int n0 = m.Vertex(nose + Vector3.up * 0.032f, (z + Vector3.up * 0.3f).normalized, m.Uv, skin);
            m.Vertex(nose - x * 0.014f - Vector3.up * 0.012f, (z - x).normalized, m.Uv, skin); m.Vertex(nose + x * 0.014f - Vector3.up * 0.012f, (z + x).normalized, m.Uv, skin); m.Vertex(nose + z * 0.022f - Vector3.up * 0.008f, z, m.Uv, skin);
            Link(m, n0, n0 + 1, n0 + 3); Link(m, n0, n0 + 2, n0 + 3);

            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 eye = head + V(0f, 0.150f, 0f) + x * (k * 0.032f) + z * 0.1035f;
                int e = m.Vertex(eye - x * 0.013f, z, m.Uv, Black);
                m.Vertex(eye + Vector3.up * 0.011f, z, m.Uv, Black); m.Vertex(eye + x * 0.013f, z, m.Uv, Black); m.Vertex(eye - Vector3.up * 0.009f, z, m.Uv, Black);
                Link(m, e, e + 1, e + 2); Link(m, e, e + 2, e + 3);
            }
            bool cap = H(seed, 30) < 0.3f;
            Color top = cap ? Shirts[(int)(H(seed, 31) * 11.99f)] : hair;
            float back = woman && H(seed, 32) < 0.75f ? -0.10f : 0.06f;
            if (!cap || back < 0f)
                Sweep(m, new[] { head + V(0f, back, 0f) - z * 0.050f, head + V(0f, 0.11f, 0f) - z * 0.042f, head + V(0f, 0.19f, 0f) - z * 0.020f }, new[] { new Vector2(back < 0f ? 0.070f : 0.052f, 0.050f), new Vector2(0.083f, 0.072f), new Vector2(0.082f, 0.092f) }, x, z, 7, hair, false, false);
            Sweep(m, new[] { head + V(0f, 0.175f, 0f) - z * 0.010f, head + V(0f, 0.225f, 0f) - z * 0.008f, head + V(0f, 0.268f, 0f) - z * 0.008f }, new[] { new Vector2(0.084f, 0.102f), new Vector2(0.074f, 0.090f), new Vector2(0.040f, 0.050f) }, x, z, 7, top);
            if (cap)
            {
                Vector3 brim = head + V(0f, 0.185f, 0f) + z * 0.085f;
                Pane(m, brim - x * 0.065f, brim - x * 0.050f + z * 0.085f - V(0f, 0.012f, 0f), brim + x * 0.050f + z * 0.085f - V(0f, 0.012f, 0f), brim + x * 0.065f, Vector3.up, top);
                brim -= V(0f, 0.006f, 0f);
                Pane(m, brim - x * 0.065f, brim - x * 0.050f + z * 0.085f - V(0f, 0.012f, 0f), brim + x * 0.050f + z * 0.085f - V(0f, 0.012f, 0f), brim + x * 0.065f, Vector3.down, C(top.r * 0.5f, top.g * 0.5f, top.b * 0.5f));
            }

            // Braços: ombro, cotovelo e mão, conforme a pose.
            int pose = (int)(H(seed, 33) * 6.99f);
            bool sleeve = H(seed, 34) < 0.35f;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 a = at(k * (chest + 0.005f), 1.365f - drop, lean), b, h;
                if (pose == 0 || pose == 1 && k == 1) { b = a + x * (k * 0.10f) + Vector3.up * 0.25f + z * 0.05f; h = b - x * (k * 0.03f) + Vector3.up * 0.25f + z * 0.04f; } // comemora
                else if (pose == 2) { b = a + x * (k * 0.05f) - Vector3.up * 0.22f + z * 0.13f; h = a - x * (k * 0.13f) - Vector3.up * 0.08f + z * 0.33f; } // bate palmas
                else if (pose == 3) { b = a + x * (k * 0.15f) - Vector3.up * 0.23f - z * 0.05f; h = a - x * (k * 0.02f) - Vector3.up * 0.40f + z * 0.06f; } // mão na cintura
                else if (pose == 4) { b = a + x * (k * 0.06f) - Vector3.up * 0.24f + z * 0.10f; h = a - x * (k * 0.17f) + Vector3.up * 0.03f + z * 0.34f; } // filma com o telefone
                else if (pose == 5) { b = a + x * (k * 0.05f) - Vector3.up * 0.26f + z * 0.04f; h = a - x * (k * 0.24f) - Vector3.up * 0.20f + z * 0.19f; } // braços cruzados
                else { b = a + x * (k * 0.045f) - Vector3.up * 0.27f - z * 0.02f; h = b + x * (k * 0.005f) - Vector3.up * 0.25f + z * 0.07f; }
                Vector3 reach = (h - b).normalized, tip = h + reach * 0.075f;
                if (sleeve) { Limb(m, a, b, h, 0.056f, 0.047f, 0.037f, x, 5, shirt); Rod(m, h - reach * 0.01f, tip, 0.036f, 0.026f, 4, skin, true); }
                else
                {
                    Vector3 cut = Vector3.Lerp(a, b, 0.62f);
                    Rod(m, a, cut, 0.060f, 0.058f, 5, shirt);
                    Limb(m, cut, b, tip, 0.043f, 0.040f, 0.029f, x, 5, skin);
                }
                if (pose == 1 && k == 1 && H(seed, 9) < 0.45f)
                {
                    // Bandeirinha.
                    Vector3 f = h + reach * 0.05f;
                    Rod(m, f, f + Vector3.up * 0.62f, 0.008f, 0.008f, 3, White);
                    f += Vector3.up * 0.60f;
                    Vector3 w = x * 0.42f + z * 0.06f, d = Vector3.up * -0.27f;
                    Color cloth = Shirts[(int)(H(seed, 35) * 11.99f)];
                    Pane(m, f, f + w, f + w + d, f + d, z, cloth); Pane(m, f - z * 0.004f, f + w - z * 0.004f, f + w + d - z * 0.004f, f + d - z * 0.004f, z * -1f, cloth);
                }
            }
            if (pose == 4)
            {
                Vector3 f = at(0f, 1.42f - drop, lean + 0.39f);
                m.Box(f, V(0.15f, 0.075f, 0.012f), x, Vector3.up, z, Black);
            }
        }

        // ------------------------------------------------------------ carros parados
        static readonly Color[] Lot = { C(0.56f, 0.57f, 0.58f), C(0.80f, 0.80f, 0.78f), C(0.07f, 0.07f, 0.08f), C(0.42f, 0.05f, 0.05f), C(0.08f, 0.14f, 0.27f), C(0.29f, 0.30f, 0.31f) };

        static void ParkedCar(MeshBuilder m, int look)
        {
            Color c = Lot[look % Lot.Length], glass = C(0.03f, 0.036f, 0.042f), plastic = C(0.045f, 0.045f, 0.05f);
            bool sedan = look == 1 || look == 2 || look == 4, tall = look == 5;
            float lift = tall ? 0.10f : 0f;
            // Carroceria: seções de trás para a frente (z, altura do capô, meia largura, altura de baixo).
            float deck = sedan ? 0.97f : 0.95f;
            float[] z = { -2.10f, -2.05f, -1.80f, -0.80f, 0.45f, 1.05f, 1.70f, 2.02f, 2.12f },
                    y = { 0.72f, 0.89f, deck, 0.95f, 0.94f, 0.93f, 0.84f, 0.72f, 0.56f }, w = { 0.66f, 0.77f, 0.845f, 0.87f, 0.87f, 0.865f, 0.83f, 0.73f, 0.58f }, low = { 0.34f, 0.28f, 0.23f, 0.22f, 0.22f, 0.22f, 0.22f, 0.27f, 0.34f };
            m.Uv = Gloss(0.75f);
            const int across = 9;
            System.Func<int, int, Vector3> at = (i, j) =>
            {
                float side = j < 4 ? -1f : j > 4 ? 1f : 0f, top = y[i] + lift, mid = Mathf.Lerp(low[i], top, 0.60f);
                int k = j < 4 ? j : 8 - j; // 0 = soleira, 4 = meio do capô
                float px = k == 0 ? 0.95f : k == 1 ? 1f : k == 2 ? 0.965f : k == 3 ? 0.78f : 0f, py = k == 0 ? low[i] : k == 1 ? mid : k == 2 ? top - 0.05f : k == 3 ? top : top + 0.02f;
                return V(side * px * w[i], py, z[i]);
            };
            for (int i = 0; i + 1 < z.Length; i++)
                for (int j = 0; j + 1 < across; j++)
                {
                    Vector3 a = at(i, j), b = at(i + 1, j), d = at(i, j + 1), e = at(i + 1, j + 1), mid = (a + b + d + e) * 0.25f;
                    m.Facing(a, b, e, d, mid - V(0f, 0.45f, (z[0] + z[z.Length - 1]) * 0.5f + mid.z * 0.8f), c);
                }
            for (int e = 0; e < 2; e++)
            {
                int i = e == 0 ? 0 : z.Length - 1;
                for (int j = 0; j < 4; j++) m.Facing(at(i, j), at(i, j + 1), at(i, 7 - j), at(i, 8 - j), V(0f, 0f, e == 0 ? -1f : 1f), c);
            }
            // Cabine: colunas e vidros dividem a mesma lateral, sem nada por cima de nada.
            float r0 = sedan ? -1.42f : -1.96f, r1 = sedan ? -0.86f : -1.58f, f0 = 1.02f, f1 = 0.28f, belt = 0.93f + lift, roof = 1.40f + lift * 1.6f, wb = 0.80f, wt = 0.60f;
            float[] cut = { 0f, sedan ? 0.14f : 0.10f, sedan ? 0.47f : 0.38f, sedan ? 0.50f : 0.41f, sedan ? 0.87f : 0.90f, 0.94f };
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 6; k++)
                {
                    float u = cut[k], v = k < 5 ? cut[k + 1] : 1f;
                    bool window = k == 1 || k == 3;
                    m.Uv = Gloss(window ? 1f : 0.75f);
                    m.Facing(V(s * wb, belt - 0.02f, Mathf.Lerp(r0, f0, u)), V(s * wt, roof - 0.05f, Mathf.Lerp(r1, f1, u)), V(s * wt, roof - 0.05f, Mathf.Lerp(r1, f1, v)), V(s * wb, belt - 0.02f, Mathf.Lerp(r0, f0, v)), V(s, 0.4f, 0f), window ? glass : k == 2 ? plastic : c);
                }
            m.Uv = Gloss(1f);
            m.Facing(V(-wb, belt - 0.02f, f0), V(-wt, roof - 0.05f, f1), V(wt, roof - 0.05f, f1), V(wb, belt - 0.02f, f0), V(0f, 1f, 1f), glass);
            m.Facing(V(-wb, belt - 0.02f, r0), V(-wt, roof - 0.05f, r1), V(wt, roof - 0.05f, r1), V(wb, belt - 0.02f, r0), V(0f, 1f, -1f), glass);
            m.Uv = Gloss(0.75f);
            // Teto com bordas caídas.
            float[] rz = { r1 - 0.03f, r1 + 0.16f, (r1 + f1) * 0.5f, f1 - 0.16f, f1 + 0.03f }, ry = { -0.05f, 0.005f, 0.03f, 0.005f, -0.05f };
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 4; j++)
                {
                    float x0 = j == 0 ? -1f : j == 1 ? -0.8f : j == 2 ? 0f : 0.8f, x1 = j == 0 ? -0.8f : j == 1 ? 0f : j == 2 ? 0.8f : 1f;
                    System.Func<float, int, Vector3> q = (px, n) => V(px * (wt + 0.01f), roof + (Mathf.Abs(px) > 0.9f ? -0.05f : ry[n]), rz[n]);
                    m.Facing(q(x0, i), q(x0, i + 1), q(x1, i + 1), q(x1, i), Vector3.up, c);
                }
            m.Uv = Plain;
            for (int s = -1; s <= 1; s += 2)
            {
                // Vãos das portas, maçanetas, caixas de roda, faróis, lanternas e retrovisores.
                foreach (float g in new[] { 0.72f, -0.22f, -1.08f }) m.Facing(V(s * 0.8725f, 0.34f, g), V(s * 0.8725f, 0.78f + lift, g), V(s * 0.8725f, 0.78f + lift, g + 0.012f), V(s * 0.8725f, 0.34f, g + 0.012f), V(s, 0f, 0f), plastic);
                foreach (float g in new[] { -0.02f, -0.94f }) m.Facing(V(s * 0.8745f, 0.745f + lift, g - 0.065f), V(s * 0.8745f, 0.775f + lift, g - 0.065f), V(s * 0.8745f, 0.775f + lift, g + 0.065f), V(s * 0.8745f, 0.745f + lift, g + 0.065f), V(s, 0f, 0f), plastic);
                m.Facing(V(s * 0.872f, 0.215f, -0.95f), V(s * 0.872f, 0.31f, -0.95f), V(s * 0.872f, 0.31f, 0.95f), V(s * 0.872f, 0.215f, 0.95f), V(s, 0f, 0f), plastic);
                for (int k = -1; k <= 1; k += 2)
                    for (int q = 0; q < 6; q++)
                    {
                        float a = q * Mathf.PI / 6f, b = (q + 1) * Mathf.PI / 6f, r = 0.385f;
                        m.Facing(V(s * 0.874f, 0.31f, k * 1.30f), V(s * 0.874f, 0.31f + Mathf.Sin(a) * r, k * 1.30f + Mathf.Cos(a) * r), V(s * 0.874f, 0.31f + Mathf.Sin(b) * r, k * 1.30f + Mathf.Cos(b) * r), V(s * 0.874f, 0.31f, k * 1.30f), V(s, 0f, 0f), Black);
                    }
                m.Uv = Gloss(1f);
                m.Facing(V(s * 0.40f, 0.60f + lift, 2.105f), V(s * 0.38f, 0.70f + lift, 2.07f), V(s * 0.74f, 0.75f + lift, 1.95f), V(s * 0.73f, 0.62f + lift, 2.02f), V(s * 0.3f, 0.2f, 1f), C(0.70f, 0.72f, 0.74f));
                m.Uv = NightGlow(0.5f);
                m.Box(V(s * 0.66f, 0.78f + lift, -2.055f), V(0.22f, 0.15f, 0.06f), C(0.52f, 0.03f, 0.03f));
                m.Uv = Plain;
                m.Box(V(s * 0.93f, 0.99f + lift, 0.70f), V(0.19f, 0.12f, 0.09f), plastic);
                // Para-choque, grade e placa.
                m.Box(V(0f, 0.40f, s * 2.08f), V(1.24f, 0.15f, 0.10f), plastic);
                m.Facing(V(-0.2f, s > 0 ? 0.36f : 0.52f, s * 2.135f), V(-0.2f, s > 0 ? 0.48f : 0.64f, s * 2.135f), V(0.2f, s > 0 ? 0.48f : 0.64f, s * 2.135f), V(0.2f, s > 0 ? 0.36f : 0.52f, s * 2.135f), V(0f, 0f, s), Paint0);
            }
        }

        static void ParkedWheels(MeshBuilder m)
        {
            Color rim = C(0.50f, 0.51f, 0.53f);
            for (int s = -1; s <= 1; s += 2)
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 a = V(s * 0.66f, 0.31f, k * 1.30f), o = V(s, 0f, 0f);
                    Sweep(m, new[] { a, a + o * 0.20f, a + o * 0.232f, a + o * 0.222f }, new[] { new Vector2(0.315f, 0.315f), new Vector2(0.315f, 0.315f), new Vector2(0.28f, 0.28f), new Vector2(0.19f, 0.19f) }, Vector3.up, Vector3.forward, 11, Black, false, false);
                    Sweep(m, new[] { a + o * 0.10f, a + o * 0.240f }, new[] { new Vector2(0.20f, 0.20f), new Vector2(0.19f, 0.19f) }, Vector3.up, Vector3.forward, 9, rim);
                    // Frestas escuras entre os raios.
                    for (int q = 0; q < 5; q++)
                    {
                        float w = q * Mathf.PI * 0.4f;
                        Vector3 d = V(0f, Mathf.Cos(w), Mathf.Sin(w)), t = V(0f, -d.z, d.y), c = a + o * 0.280f, e = a + o * 0.256f;
                        int v = m.Vertex(c + d * 0.06f, o, m.Uv, Black);
                        m.Vertex(e + d * 0.165f - t * 0.055f, o, m.Uv, Black); m.Vertex(e + d * 0.165f + t * 0.055f, o, m.Uv, Black);
                        Link(m, v, v + 1, v + 2);
                    }
                }
        }
    }
}
