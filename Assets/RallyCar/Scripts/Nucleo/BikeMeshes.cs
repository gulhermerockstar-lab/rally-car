using System;
using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Motos desenhadas por conta: quadro, motor, escapamento, garfo, rodas e piloto. Usa os mesmos materiais do carro
    /// (CarMeshes.Paint, Metal...), então pintura, adesivos, faróis e luz de freio funcionam igual.
    /// Tudo fica no espaço da moto: +Z é a frente, a origem está no chão, no meio dos eixos.
    /// </summary>
    public class BikeMeshes
    {
        const int Painted = 0, Plastic = 1, Chrome = 2, Steel = 3, Gold = 4, Cast = 5, Cloth = 6, Suit = 7, Mesh = 8, White = 9, Carbon = 10, Titan = 11, Red = 12, Rubber = 13, Glass = 14, Alu = 15, RimPaint = 16, Leather = 17, Amber = 18, Smoke = 19;

        static readonly Color Pure = new Color(0.86f, 0.86f, 0.85f, 1f);

        readonly CarSpec spec;
        readonly CarLook look;
        readonly BikeShape shape;
        readonly bool fine, sport, dirt;
        readonly float front, rear, rf, rr;
        readonly Vector3 up, ahead, axle;

        /// <summary>Ponto por onde passa o eixo da direção, e a direção dele.</summary>
        public Vector3 Head { get; private set; }
        public Vector3 SteerAxis { get { return up; } }

        public BikeMeshes(CarSpec spec, CarLook look, bool fine)
        {
            this.spec = spec;
            this.look = look;
            this.fine = fine;
            shape = spec.Shape;
            sport = shape.Style == BikeShape.Kind.Sport || shape.Style == BikeShape.Kind.Grand;
            dirt = shape.Style == BikeShape.Kind.Rally || shape.Style == BikeShape.Kind.Trail;
            front = spec.FrontAxle; rear = spec.RearAxle;
            rf = shape.FrontRadius; rr = shape.RearRadius;
            float a = shape.Rake * Mathf.Deg2Rad;
            up = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
            ahead = P(0f, Mathf.Sin(a), Mathf.Cos(a));
            axle = P(0f, rf, front);
            Head = Fork(shape.HeadY) - ahead * 0.035f;
        }

        // ------------------------------------------------------------ ferramentas
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }
        /// <summary>Ponto do eixo do garfo na altura pedida.</summary>
        Vector3 Fork(float y) { return axle + up * ((y - rf) / up.y); }
        int N(int full, int light) { return fine ? full : light; }

        /// <summary>Escolhe o material e devolve a cor do vértice.</summary>
        static Color Use(MeshBuilder m, int skin)
        {
            switch (skin)
            {
                case Painted: m.Uv = new Vector2(1f, CarMeshes.Paint); return Pure;
                case White: m.Uv = new Vector2(0f, CarMeshes.Paint); return Pure;
                case Red: m.Uv = new Vector2(0f, CarMeshes.Paint); return new Color(0.62f, 0.03f, 0.02f, 1f);
                case Amber: m.Uv = new Vector2(0f, CarMeshes.Paint); return new Color(0.95f, 0.42f, 0.03f, 1f);
                case Carbon: m.Uv = new Vector2(0f, CarMeshes.Paint); return new Color(0.030f, 0.032f, 0.036f, 1f);
                case Smoke: m.Uv = new Vector2(0f, CarMeshes.Paint); return new Color(0.055f, 0.066f, 0.078f, 1f);
                case Chrome: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.82f, 0.83f, 0.85f, 1f);
                case Steel: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.48f, 0.49f, 0.51f, 1f);
                case Alu: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.64f, 0.65f, 0.66f, 1f);
                case Gold: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.84f, 0.58f, 0.16f, 1f);
                case Titan: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.56f, 0.50f, 0.47f, 1f);
                case Cast: m.Uv = new Vector2(0f, CarMeshes.Metal); return new Color(0.16f, 0.165f, 0.175f, 1f);
                case RimPaint: m.Uv = new Vector2(2f, CarMeshes.Metal); return Color.white;
                case Cloth: m.Uv = new Vector2(0f, CarMeshes.Cloth); return new Color(0.035f, 0.036f, 0.040f, 1f);
                case Leather: m.Uv = new Vector2(0f, CarMeshes.Cloth); return new Color(0.055f, 0.053f, 0.052f, 1f);
                case Suit: m.Uv = new Vector2(1f, CarMeshes.Cloth); return Pure;
                case Mesh: m.Uv = new Vector2(0f, CarMeshes.Grille); return new Color(0.5f, 0.5f, 0f, 1f);
                case Glass: m.Uv = new Vector2(0f, CarMeshes.Glass); return new Color(0.03f, 0.04f, 0.05f, 1f);
                case Rubber: m.Uv = new Vector2(0f, CarMeshes.Rubber); return new Color(0.020f, 0.020f, 0.022f, 1f);
                default: m.Uv = new Vector2(0f, CarMeshes.Rubber); return new Color(0.040f, 0.041f, 0.045f, 1f);
            }
        }

        static float Curve(float a, float b, float c, float d, float t) { return 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t); }

        /// <summary>Passa uma curva suave pelas linhas da tabela.</summary>
        static float[][] Refine(float[][] s, int steps)
        {
            List<float[]> list = new List<float[]>();
            for (int i = 0; i < s.Length - 1; i++)
                for (int k = 0; k < steps; k++)
                {
                    float[] a = s[Mathf.Max(i - 1, 0)], b = s[i], c = s[i + 1], d = s[Mathf.Min(i + 2, s.Length - 1)], r = new float[b.Length];
                    for (int j = 0; j < r.Length; j++) r[j] = Curve(a[j], b[j], c[j], d[j], k / (float)steps);
                    list.Add(r);
                }
            list.Add(s[s.Length - 1]);
            return list.ToArray();
        }

        static float Bow(float v, float e) { return Mathf.Abs(v) < 1e-5f ? 0f : Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), e); }

        static float[] S(float z, float y, float half, float top, float bottom) { return new[] { z, y, half, top, bottom }; }

        /// <summary>Casca fechada ao longo de Z. Cada linha: z, altura do meio, meia largura, quanto sobe e quanto desce.</summary>
        void Loft(MeshBuilder m, float[][] table, float square, Func<Vector3, int> skin)
        {
            float[][] s = Refine(table, fine ? 5 : 2);
            int n = N(28, 10);
            float e = 2f / square;
            Vector3[] last = null;
            Vector3 heart = Vector3.zero;
            for (int i = 0; i < s.Length; i++)
            {
                Vector3[] ring = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float a = (k + 0.5f) * 2f * Mathf.PI / n, c = Bow(Mathf.Cos(a), e), d = Bow(Mathf.Sin(a), e);
                    ring[k] = P(Mathf.Max(s[i][2], 0.001f) * c, s[i][1] + (d > 0f ? s[i][3] : s[i][4]) * d, s[i][0]);
                }
                Vector3 middle = P(0f, s[i][1], s[i][0]);
                for (int k = 0; k < n; k++)
                {
                    int q = (k + 1) % n;
                    if (last != null)
                    {
                        Split(m, last[k], ring[k], ring[q], last[q], (middle + heart) * 0.5f, skin, fine ? 3 : 1);
                    }
                    if (i == 0 || i == s.Length - 1)
                    {
                        Vector3 way = P(0f, 0f, (i == 0 ? s[0][0] - s[1][0] : s[i][0] - s[i - 1][0]));
                        int w = skin(middle);
                        if (w >= 0) m.Facing(middle, ring[k], ring[q], middle, way, Use(m, w));
                    }
                }
                last = ring;
                heart = middle;
            }
        }

        /// <summary>Divide o quadro onde a cor muda, para o recorte entre duas peças sair liso.</summary>
        static void Split(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 heart, Func<Vector3, int> skin, int depth)
        {
            Vector3 at = (a + b + c + d) * 0.25f;
            int w = skin(at);
            if (depth > 0 && (skin(a) != w || skin(b) != w || skin(c) != w || skin(d) != w))
            {
                Vector3 ab = (a + b) * 0.5f, bc = (b + c) * 0.5f, cd = (c + d) * 0.5f, da = (d + a) * 0.5f;
                Split(m, a, ab, at, da, heart, skin, depth - 1);
                Split(m, ab, b, bc, at, heart, skin, depth - 1);
                Split(m, at, bc, c, cd, heart, skin, depth - 1);
                Split(m, da, at, cd, d, heart, skin, depth - 1);
                return;
            }
            if (w >= 0) m.Facing(a, b, c, d, at - heart, Use(m, w));
        }

        /// <summary>Peça orgânica ao longo de um caminho: em cada ponto, a grossura para os lados e para cima/baixo.</summary>
        void Limb(MeshBuilder m, Vector3[] path, float[] wide, float[] tall, int sides, int skin) { Limb(m, path, wide, tall, sides, p => skin); }

        void Limb(MeshBuilder m, Vector3[] path, float[] wide, float[] tall, int sides, Func<float, int> skin)
        {
            int steps = fine ? 5 : 1, rows = (path.Length - 1) * steps + 1;
            Vector3[] at = new Vector3[rows];
            float[] w = new float[rows], h = new float[rows];
            for (int r = 0; r < rows; r++)
            {
                int i = Mathf.Min(r / steps, path.Length - 2);
                float t = (r - i * steps) / (float)steps;
                int a = Mathf.Max(i - 1, 0), c = i + 1, d = Mathf.Min(i + 2, path.Length - 1);
                at[r] = P(Curve(path[a].x, path[i].x, path[c].x, path[d].x, t), Curve(path[a].y, path[i].y, path[c].y, path[d].y, t), Curve(path[a].z, path[i].z, path[c].z, path[d].z, t));
                w[r] = Mathf.Max(0.001f, Curve(wide[a], wide[i], wide[c], wide[d], t));
                h[r] = Mathf.Max(0.001f, Curve(tall[a], tall[i], tall[c], tall[d], t));
            }
            Vector3[] last = null;
            for (int r = 0; r < rows; r++)
            {
                Vector3 along = (at[Mathf.Min(r + 1, rows - 1)] - at[Mathf.Max(r - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(Mathf.Abs(along.x) > 0.9f ? Vector3.up : Vector3.right, along);
                side = Mathf.Abs(along.x) > 0.9f ? side.normalized : Vector3.Cross(along, side).normalized;
                Vector3 over = Vector3.Cross(along, side).normalized;
                Vector3[] ring = new Vector3[sides];
                for (int k = 0; k < sides; k++) { float a = k * 2f * Mathf.PI / sides; ring[k] = at[r] + side * (Mathf.Cos(a) * w[r]) + over * (Mathf.Sin(a) * h[r]); }
                Color color = Use(m, skin(r / (float)(rows - 1)));
                for (int k = 0; k < sides; k++)
                {
                    int q = (k + 1) % sides;
                    if (last != null) m.Facing(last[k], ring[k], ring[q], last[q], last[k] + ring[q] - at[r] - at[r - 1], color);
                    if (r == 0 || r == rows - 1) m.Facing(at[r], ring[k], ring[q], at[r], r == 0 ? along * -1f : along, color);
                }
                last = ring;
            }
        }

        /// <summary>Tubo de grossura única com curvas suaves.</summary>
        void Pipe(MeshBuilder m, float radius, int skin, params Vector3[] path)
        {
            float[] r = new float[path.Length];
            for (int i = 0; i < r.Length; i++) r[i] = radius;
            Limb(m, path, r, r, N(10, 5), skin);
        }

        void Rod(MeshBuilder m, Vector3 a, Vector3 b, float r0, float r1, int skin) { Color c = Use(m, skin); m.Cylinder(a, b, r0, r1, N(16, 6), c, c); }
        void Block(MeshBuilder m, Vector3 center, Vector3 size, int skin) { m.Box(center, size, Use(m, skin)); }
        void Ball(MeshBuilder m, Vector3 center, Vector3 radii, int skin) { m.Ellipsoid(center, radii, N(20, 8), N(12, 5), 1f, Use(m, skin)); }

        /// <summary>Chapa curva dos dois lados: u corre de 0 a 1 no comprimento e v de -1 a 1 na largura.</summary>
        void Sheet(MeshBuilder m, Func<float, float, Vector3> at, int nu, int nv, float thick, int skin)
        {
            Color c = Use(m, skin);
            for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                {
                    float u0 = i / (float)nu, u1 = (i + 1f) / nu, v0 = k * 2f / nv - 1f, v1 = (k + 1f) * 2f / nv - 1f;
                    Vector3 a = at(u0, v0), b = at(u1, v0), d = at(u0, v1), e = at(u1, v1), n = Vector3.Cross(e - a, d - b).normalized * (thick * 0.5f);
                    m.Facing(a + n, b + n, e + n, d + n, n, c);
                    m.Facing(a - n, b - n, e - n, d - n, n * -1f, c);
                }
            // Borda: fecha o vão entre as duas faces.
            for (int i = 0; i < nu; i++)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 a = at(i / (float)nu, s), b = at((i + 1f) / nu, s), inner = at((i + 0.5f) / nu, s * 0.5f), n = Vector3.Cross(b - a, inner - a).normalized * (thick * 0.5f);
                    m.Facing(a - n, b - n, b + n, a + n, a - inner, c);
                }
        }

        /// <summary>Lente redonda; a cor leva a posição dentro dela, que o shader usa para desenhar o refletor.</summary>
        void Lens(MeshBuilder m, Vector3 center, Vector3 right, Vector3 over, float rx, float ry, float kind, bool round)
        {
            m.Uv = new Vector2(round ? 1f : 0f, kind);
            int n = N(24, 10);
            Vector3 way = Vector3.Cross(right, over);
            if (round)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                    Corner(m, center, right, over, rx, ry, way, 0f, 0f, Mathf.Cos(a), Mathf.Sin(a), Mathf.Cos(b), Mathf.Sin(b));
                }
                return;
            }
            Corner(m, center, right, over, rx, ry, way, -1f, -1f, 1f, -1f, 1f, 1f);
            Corner(m, center, right, over, rx, ry, way, -1f, -1f, 1f, 1f, -1f, 1f);
        }

        static void Corner(MeshBuilder m, Vector3 c, Vector3 r, Vector3 o, float rx, float ry, Vector3 way, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            Vector3 a = c + r * (rx * x0) + o * (ry * y0), b = c + r * (rx * x1) + o * (ry * y1), d = c + r * (rx * x2) + o * (ry * y2);
            Color ca = new Color(x0 * 0.5f + 0.5f, y0 * 0.5f + 0.5f, 0f, 1f), cb = new Color(x1 * 0.5f + 0.5f, y1 * 0.5f + 0.5f, 0f, 1f), cd = new Color(x2 * 0.5f + 0.5f, y2 * 0.5f + 0.5f, 0f, 1f);
            Vector3 n = Vector3.Cross(b - a, d - a);
            bool flip = Vector3.Dot(n, way) < 0f;
            n = (flip ? n * -1f : n).normalized;
            int i = m.Vertex(a, n, m.Uv, ca), j = m.Vertex(flip ? d : b, n, m.Uv, flip ? cd : cb), k = m.Vertex(flip ? b : d, n, m.Uv, flip ? cb : cd);
            m.Triangles.Add(i); m.Triangles.Add(j); m.Triangles.Add(k);
        }

        /// <summary>Ponto sobre a frente da carenagem já desenhada a partir do triângulo "first", visto de frente.</summary>
        static Vector3 OnNose(MeshBuilder m, int first, int last, float x, float y, float lift)
        {
            float z = 0.60f;
            for (int i = first; i < last; i += 3)
            {
                Vector3 a = m.Vertices[m.Triangles[i]], b = m.Vertices[m.Triangles[i + 1]], c = m.Vertices[m.Triangles[i + 2]];
                if (x < a.x && x < b.x && x < c.x || x > a.x && x > b.x && x > c.x || y < a.y && y < b.y && y < c.y || y > a.y && y > b.y && y > c.y) continue;
                float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                if (Mathf.Abs(d) < 1e-9f) continue;
                float u = ((b.y - c.y) * (x - c.x) + (c.x - b.x) * (y - c.y)) / d, v = ((c.y - a.y) * (x - c.x) + (a.x - c.x) * (y - c.y)) / d;
                if (u < -0.001f || v < -0.001f || u + v > 1.001f) continue;
                z = Mathf.Max(z, a.z * u + b.z * v + c.z * (1f - u - v));
            }
            return P(x, y, z + lift);
        }

        /// <summary>Peça moldada sobre o nariz: "at" dá x e y para u e v de -1 a 1. A cor leva a posição dentro da peça, como nas lentes.</summary>
        void Moulded(MeshBuilder m, int first, int last, Func<float, float, Vector2> at, float lift, int nu, int nv, Vector2 uv, Color? flat)
        {
            Vector3[,] p = new Vector3[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
                for (int k = 0; k <= nv; k++)
                {
                    Vector2 q = at(i * 2f / nu - 1f, k * 2f / nv - 1f);
                    p[i, k] = OnNose(m, first, last, q.x, q.y, lift);
                }
            for (int i = 0; i < nu; i++)
                for (int k = 0; k < nv; k++)
                {
                    Patch(m, p, nu, nv, i, k, i + 1, k, i + 1, k + 1, uv, flat);
                    Patch(m, p, nu, nv, i, k, i + 1, k + 1, i, k + 1, uv, flat);
                }
        }

        /// <summary>Um triângulo da peça moldada, virado para a frente.</summary>
        static void Patch(MeshBuilder m, Vector3[,] p, int nu, int nv, int ai, int ak, int bi, int bk, int ci, int ck, Vector2 uv, Color? flat)
        {
            Vector3 n = Vector3.Cross(p[bi, bk] - p[ai, ak], p[ci, ck] - p[ai, ak]);
            if (n.z < 0f) { int i = bi, k = bk; bi = ci; bk = ck; ci = i; ck = k; n = n * -1f; }
            n = n.sqrMagnitude > 0f ? n.normalized : Vector3.forward;
            int x = m.Vertex(p[ai, ak], n, uv, flat ?? new Color(ai / (float)nu, ak / (float)nv, 0f, 1f)), y = m.Vertex(p[bi, bk], n, uv, flat ?? new Color(bi / (float)nu, bk / (float)nv, 0f, 1f)), z = m.Vertex(p[ci, ck], n, uv, flat ?? new Color(ci / (float)nu, ck / (float)nv, 0f, 1f));
            m.Triangles.Add(x); m.Triangles.Add(y); m.Triangles.Add(z);
        }

        /// <summary>Placa redonda com o número.</summary>
        void Board(MeshBuilder m, Vector3 center, Vector3 right, Vector3 over, float rx, float ry)
        {
            Vector3 way = Vector3.Cross(right, over) * -1f;
            Color c = Use(m, White);
            int n = N(28, 10);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                Vector3 p = center + right * (Bow(Mathf.Cos(a), 0.6f) * rx) + over * (Bow(Mathf.Sin(a), 0.6f) * ry), q = center + right * (Bow(Mathf.Cos(b), 0.6f) * rx) + over * (Bow(Mathf.Sin(b), 0.6f) * ry);
                m.Facing(center, p, q, center, way, c);
                m.Facing(p, q, q - way * 0.006f, p - way * 0.006f, p - center, c);
            }
            if (!fine) return;
            m.Uv = new Vector2(0f, CarMeshes.Rubber);
            StrokeText.Write(m, look.Number.ToString(), (x, y) => center + right * x + over * y + way * 0.003f, ry * 0.16f, new Color(0.03f, 0.03f, 0.035f, 1f), 2.1f, 5);
        }

        /// <summary>Gira um perfil (x, raio) em torno do eixo X.</summary>
        static void Lathe(MeshBuilder m, float[][] profile, Vector3 center, int n, bool inward, Color color)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i * 2f * Mathf.PI / n, a1 = (i + 1) * 2f * Mathf.PI / n;
                Vector3 d0 = P(0f, Mathf.Sin(a0), Mathf.Cos(a0)), d1 = P(0f, Mathf.Sin(a1), Mathf.Cos(a1));
                for (int k = 0; k < profile.Length - 1; k++)
                {
                    float[] p = profile[k], q = profile[k + 1];
                    Vector3 a = center + P(p[0], 0f, 0f) + d0 * p[1], b = center + P(q[0], 0f, 0f) + d0 * q[1], c = center + P(q[0], 0f, 0f) + d1 * q[1], d = center + P(p[0], 0f, 0f) + d1 * p[1];
                    // Normal do perfil: gira 90 graus a direção dele.
                    Vector3 o = P(-(q[1] - p[1]), 0f, 0f) + (d0 + d1) * 0.5f * (q[0] - p[0]);
                    m.Facing(a, b, c, d, inward ? o * -1f : o, color);
                }
            }
        }

        static float[] L(float x, float r) { return new[] { x, r }; }

        // ------------------------------------------------------------ rodas
        /// <summary>Roda inteira, centro no cubo e eixo em X.</summary>
        public MeshBuilder Wheel(bool isFront)
        {
            MeshBuilder m = new MeshBuilder();
            float r = isFront ? rf : rr, w = isFront ? shape.FrontTyre : shape.RearTyre;
            float rim = shape.Style == BikeShape.Kind.Rally ? isFront ? 0.272f : 0.232f : shape.Style == BikeShape.Kind.Trail ? isFront ? 0.245f : 0.222f : 0.219f;
            int n = N(56, 18), arc = N(14, 6);
            // Pneu redondo de um lado ao outro, para a moto deitar.
            float tall = (r - rim) * 0.62f;
            List<float[]> tyre = new List<float[]> { L(-w * 0.34f, rim - 0.004f) };
            for (int i = 0; i <= arc; i++) { float a = Mathf.Lerp(-1.75f, 1.75f, i / (float)arc); tyre.Add(L(w * 0.5f * Mathf.Sin(a), r - tall + tall * Mathf.Cos(a))); }
            tyre.Add(L(w * 0.34f, rim - 0.004f));
            Lathe(m, tyre.ToArray(), Vector3.zero, n, false, Use(m, Rubber));
            if (fine && dirt)
            {
                // Cravos.
                Color c = Use(m, Rubber);
                int rows = shape.Style == BikeShape.Kind.Rally ? 40 : 34;
                for (int i = 0; i < rows; i++)
                    for (int k = -2; k <= 2; k++)
                    {
                        if ((i + k + 2) % 2 == 0) continue;
                        float a = i * 2f * Mathf.PI / rows, b = k * 0.52f;
                        Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                        Vector3 outward = (P(Mathf.Sin(b), 0f, 0f) + d * Mathf.Cos(b)).normalized, across = Vector3.Cross(t, outward);
                        m.Box(P(w * 0.5f * Mathf.Sin(b), 0f, 0f) + d * (r - tall + tall * Mathf.Cos(b) + 0.002f), P(w * 0.20f, 0.030f, 0.016f), across, t, outward, c);
                    }
            }
            else if (fine)
            {
                // Sulcos: riscos foscos mais claros, em V.
                Color c = new Color(0.006f, 0.006f, 0.007f, 1f);
                Use(m, Rubber);
                for (int i = 0; i < 22 && shape.Style != BikeShape.Kind.Grand; i++)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float a = (i + (s > 0 ? 0.5f : 0f)) * 2f * Mathf.PI / 22f;
                        Vector3 last = Vector3.zero, side = P(0f, Mathf.Cos(a), -Mathf.Sin(a)) * 0.0035f;
                        for (int k = 0; k <= 4; k++)
                        {
                            float b = s * (0.18f + k * 0.2f), q = a + k * 0.035f;
                            Vector3 p = P(w * 0.5f * Mathf.Sin(b), 0f, 0f) + P(0f, Mathf.Sin(q), Mathf.Cos(q)) * (r - tall + tall * Mathf.Cos(b) + 0.0012f);
                            if (k > 0) m.Facing(last - side, last + side, p + side, p - side, p, c);
                            last = p;
                        }
                    }
            }
            // Aro: canal fundo no meio e bordas altas.
            float h = w * 0.36f;
            Color rc = Use(m, RimPaint);
            Lathe(m, new[] { L(-h, rim), L(-h, rim - 0.014f), L(-h * 0.75f, rim - 0.022f), L(-h * 0.3f, rim - 0.034f), L(h * 0.3f, rim - 0.034f), L(h * 0.75f, rim - 0.022f), L(h, rim - 0.014f), L(h, rim) }, Vector3.zero, n, true, rc);
            float hub = isFront ? 0.036f : 0.048f, deep = isFront ? 0.055f : 0.075f, reach = rim - 0.028f;
            int style = look.Wheel;
            if (style == 4)
            {
                // Raios de aço cruzados.
                int spokes = N(36, 12);
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * 2f * Mathf.PI / spokes, b = a + (i % 4 < 2 ? 0.42f : -0.42f), s = i % 2 == 0 ? 1f : -1f;
                    Rod(m, P(s * deep * 0.8f, Mathf.Sin(a) * hub, Mathf.Cos(a) * hub), P(s * 0.006f, Mathf.Sin(b) * reach, Mathf.Cos(b) * reach), fine ? 0.0024f : 0.004f, fine ? 0.0024f : 0.004f, Chrome);
                }
            }
            else if (style == 3)
                for (int s = -1; s <= 1; s += 2) Lathe(m, new[] { L(s * (deep * 0.62f), hub), L(s * 0.026f, rim * 0.6f), L(s * h * 0.55f, rim - 0.02f) }, Vector3.zero, n, s > 0 ? true : false, Use(m, RimPaint));
            else
            {
                int spokes = style == 0 ? 6 : style == 1 ? 5 : 10;
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * 2f * Mathf.PI / spokes;
                    for (int s = -1; s <= (style == 1 ? 1 : -1); s += 2)
                    {
                        float b = style == 1 ? a + s * 0.15f : a, c = style == 2 ? a + 0.18f : b, thick = style == 0 ? 0.017f : style == 1 ? 0.0085f : 0.007f;
                        Vector3 from = P(0f, Mathf.Sin(a), Mathf.Cos(a)) * (hub * 0.8f), to = P(0f, Mathf.Sin(c), Mathf.Cos(c)) * reach;
                        Limb(m, new[] { from, (from + to) * 0.5f, to }, new[] { deep * 0.62f, 0.020f, 0.024f }, new[] { thick * 1.5f, thick * 0.8f, thick * 1.15f }, N(8, 4), RimPaint);
                    }
                }
            }
            Rod(m, P(-deep, 0f, 0f), P(deep, 0f, 0f), hub, hub, RimPaint);
            Rod(m, P(-deep - 0.03f, 0f, 0f), P(deep + 0.03f, 0f, 0f), 0.014f, 0.014f, Steel);
            // Discos: dois na frente, um atrás; do outro lado fica a coroa da corrente.
            if (isFront) { if (!dirt || shape.Style == BikeShape.Kind.Trail) Disc(m, 0.062f, 0.160f); Disc(m, -0.062f, shape.Style == BikeShape.Kind.Rally ? 0.150f : 0.160f); }
            else
            {
                Disc(m, 0.078f, 0.110f);
                Sprocket(m, P(-0.082f, 0f, 0f), 0.108f, N(44, 12), Gold);
            }
            return m.Smoothed(40f);
        }

        void Disc(MeshBuilder m, float x, float r)
        {
            Color c = Use(m, Chrome);
            int n = N(48, 14);
            Lathe(m, new[] { L(x - 0.0025f, r - 0.034f), L(x - 0.0025f, r), L(x + 0.0025f, r), L(x + 0.0025f, r - 0.034f) }, Vector3.zero, n, false, c);
            Color k = Use(m, Cast);
            for (int i = 0; i < 8 && fine; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                m.Box(P(x * 0.96f, 0f, 0f) + d * (r - 0.055f), P(0.006f, 0.012f, 0.060f), P(1f, 0f, 0f), t, d, k);
            }
            Rod(m, P(x * 0.94f - 0.003f, 0f, 0f), P(x * 0.94f + 0.003f, 0f, 0f), r - 0.078f, r - 0.078f, Cast);
            if (!fine) return;
            Use(m, Rubber);
            Color hole = new Color(0.015f, 0.015f, 0.017f, 1f);
            for (int i = 0; i < 36; i++)
            {
                float a = i * 2f * Mathf.PI / 36f, q = r - 0.008f - 0.009f * (i % 3);
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 p = P(x + s * 0.0031f, Mathf.Sin(a) * q, Mathf.Cos(a) * q);
                    m.Facing(p - P(0f, 0.0032f, 0f), p - P(0f, 0f, 0.0032f), p + P(0f, 0.0032f, 0f), p + P(0f, 0f, 0.0032f), P(s, 0f, 0f), hole);
                }
            }
        }

        void Sprocket(MeshBuilder m, Vector3 center, float r, int teeth, int skin)
        {
            Color c = Use(m, skin);
            Lathe(m, new[] { L(-0.003f, r - 0.022f), L(-0.003f, r), L(0.003f, r), L(0.003f, r - 0.022f) }, center, teeth, false, c);
            for (int i = 0; i < teeth && fine; i++)
            {
                float a = i * 2f * Mathf.PI / teeth;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                m.Box(center + d * (r + 0.002f), P(0.005f, 0.006f, 0.009f), P(1f, 0f, 0f), t, d, c);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i * 2f * Mathf.PI / 5f;
                Vector3 d = P(0f, Mathf.Sin(a), Mathf.Cos(a)), t = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                m.Box(center + d * (r - 0.045f), P(0.005f, 0.018f, 0.060f), P(1f, 0f, 0f), t, d, c);
            }
        }

        // ------------------------------------------------------------ frente que vira com o guidão
        /// <summary>Garfo, guidão, comandos, painel e para-lama. Gira em torno de Head, no eixo SteerAxis.</summary>
        public MeshBuilder Front()
        {
            MeshBuilder m = new MeshBuilder();
            float gap = shape.FrontTyre * 0.5f + 0.052f, top = shape.HeadY + (sport ? 0.03f : 0.05f), split = Mathf.Lerp(rf, shape.HeadY, dirt ? 0.50f : 0.42f);
            Vector3 hand = shape.Hand;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 x = P(s * gap, 0f, 0f);
                // Garfo invertido: bainha dourada em cima, tubo cromado embaixo.
                Rod(m, x + Fork(rf - 0.02f), x + Fork(split + 0.03f), 0.0215f, 0.0215f, Chrome);
                Rod(m, x + Fork(split), x + Fork(top), 0.0275f, 0.0265f, sport || shape.Style == BikeShape.Kind.Rally ? Gold : Cast);
                Rod(m, x + Fork(split - 0.012f), x + Fork(split + 0.006f), 0.030f, 0.030f, Plastic);
                Rod(m, x + Fork(top), x + Fork(top + 0.012f), 0.022f, 0.018f, Red);
                // Pé do garfo, eixo e pinça de freio.
                Limb(m, new[] { x + Fork(rf + 0.10f) - ahead * 0.006f, x + Fork(rf + 0.02f) - ahead * 0.008f, x + axle - up * 0.03f }, new[] { 0.024f, 0.027f, 0.022f }, new[] { 0.026f, 0.036f, 0.026f }, N(12, 6), Cast);
                Rod(m, x + axle, x + axle + P(s * 0.026f, 0f, 0f), 0.017f, 0.015f, Steel);
                if (shape.Style == BikeShape.Kind.Rally && s > 0) continue;
                Vector3 caliper = axle + up * 0.118f - ahead * 0.060f + P(s * 0.068f, 0f, 0f);
                Use(m, Gold);
                m.Box(caliper, P(0.044f, 0.100f, 0.050f), Vector3.right, up, ahead, Use(m, sport ? Gold : Cast));
                m.Box(caliper + P(s * 0.024f, 0f, 0f), P(0.010f, 0.074f, 0.034f), Vector3.right, up, ahead, Use(m, Cast));
                if (fine) for (int k = -1; k <= 1; k += 2) Rod(m, caliper + up * (k * 0.022f) + P(s * 0.028f, 0f, 0f), caliper + up * (k * 0.022f) + P(s * 0.032f, 0f, 0f), 0.013f, 0.013f, Steel);
                if (fine) Pipe(m, 0.0035f, Rubber, caliper + up * 0.05f, x + Fork(split - 0.05f) - ahead * 0.045f, x + Fork(split + 0.15f) - ahead * 0.04f, x * 0.6f + Fork(top) + ahead * 0.02f);
            }
            // Mesas.
            m.Box(Fork(shape.HeadY + 0.005f) - ahead * 0.014f, P(gap * 2f + 0.07f, 0.026f, 0.072f), Vector3.right, up, ahead, Use(m, sport ? Alu : Cast));
            m.Box(Fork(shape.HeadY - 0.17f) - ahead * 0.014f, P(gap * 2f + 0.07f, 0.034f, 0.072f), Vector3.right, up, ahead, Use(m, Cast));
            Rod(m, Head - up * 0.19f, Head + up * 0.03f, 0.024f, 0.024f, Cast);

            // Guidão ou semiguidões.
            Vector3 clamp = Fork(top + 0.02f) - ahead * 0.02f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 h = P(s * hand.x, hand.y, hand.z), inner = sport ? P(s * gap, 0f, 0f) + Fork(shape.HeadY - 0.045f) : clamp + P(s * 0.06f, 0f, 0f);
                Vector3 run = sport ? (h - inner).normalized : P(s * 0.96f, 0.02f, -0.22f).normalized, end = h + run * 0.062f, start = h - run * 0.062f;
                if (sport)
                {
                    Rod(m, inner - up * 0.02f, inner + up * 0.02f, 0.038f, 0.038f, Cast);
                    Rod(m, inner, end, 0.0112f, 0.0112f, Steel);
                }
                else Limb(m, new[] { clamp, inner, Vector3.Lerp(inner, start, 0.55f) + Vector3.up * (0.015f), start, end }, new[] { 0.013f, 0.013f, 0.0115f, 0.0112f, 0.0112f }, new[] { 0.013f, 0.013f, 0.0115f, 0.0112f, 0.0112f }, N(10, 5), shape.Style == BikeShape.Kind.Trail ? Cast : Gold);
                // Manopla, peso da ponta, punho de comandos e manete.
                Rod(m, start, end, 0.0168f, 0.0168f, Rubber);
                if (fine) for (int k = 0; k < 6; k++) { Vector3 g = Vector3.Lerp(start, end, (k + 0.5f) / 6f); Rod(m, g - run * 0.002f, g + run * 0.002f, 0.0182f, 0.0182f, Rubber); }
                Rod(m, end, end + run * 0.022f, 0.0165f, 0.0135f, s > 0 ? Red : Cast);
                Rod(m, start - run * 0.045f, start, 0.021f, 0.020f, Plastic);
                Vector3 fwd = Vector3.Cross(run, Vector3.up).normalized * -s;
                Limb(m, new[] { start - run * 0.02f + fwd * 0.016f, start + fwd * 0.046f - Vector3.up * 0.006f, h + fwd * 0.058f - Vector3.up * 0.012f, end + run * 0.008f + fwd * 0.050f - Vector3.up * 0.014f }, new[] { 0.008f, 0.007f, 0.006f, 0.008f }, new[] { 0.009f, 0.007f, 0.006f, 0.008f }, N(8, 4), sport ? Cast : Steel);
                if (s > 0) { Rod(m, start - run * 0.05f + fwd * 0.03f + Vector3.up * 0.012f, start - run * 0.05f + fwd * 0.03f + Vector3.up * 0.052f, 0.016f, 0.018f, Plastic); Rod(m, start - run * 0.05f + fwd * 0.03f + Vector3.up * 0.052f, start - run * 0.05f + fwd * 0.03f + Vector3.up * 0.058f, 0.019f, 0.019f, Cast); }
                if (dirt)
                {
                    // Protetor de mão.
                    Vector3 o = h + fwd * 0.085f;
                    Sheet(m, (u, v) => o + run * ((u - 0.5f) * 0.20f) + Vector3.up * (v * 0.050f * (1f - 0.5f * Mathf.Abs(u - 0.4f)) + 0.008f) - fwd * (0.16f * (u - 0.5f) * (u - 0.5f) * 4f * 0.35f + v * v * 0.014f), N(10, 4), N(6, 2), 0.004f, Painted);
                    Pipe(m, 0.006f, Cast, end + run * 0.018f, end + run * 0.028f + fwd * 0.05f, o + run * 0.05f - fwd * 0.006f, start - run * 0.05f + fwd * 0.055f);
                }
                if (shape.Style == BikeShape.Kind.Trail || shape.Style == BikeShape.Kind.Motard || shape.Style == BikeShape.Kind.Sport)
                {
                    // Retrovisor; na esportiva ele fica na ponta do semiguidão.
                    Vector3 root = sport ? end + run * 0.02f : start - run * 0.04f, eye = sport ? root + P(s * 0.05f, 0.045f, 0.035f) : root + P(s * 0.10f, 0.17f, 0.02f);
                    Pipe(m, 0.0055f, Plastic, root, Vector3.Lerp(root, eye, 0.5f) + Vector3.up * 0.02f, eye);
                    Ball(m, eye, P(0.052f, 0.032f, 0.014f), Plastic);
                    Lensless(m, eye - Vector3.forward * 0.0145f, 0.043f, 0.024f);
                }
            }
            if (!sport && fine) Rod(m, clamp + P(-0.16f, 0.062f, -0.01f), clamp + P(0.16f, 0.062f, -0.01f), 0.022f, 0.022f, Painted);
            // Painel digital.
            Vector3 dash = sport ? Fork(shape.HeadY + 0.05f) + ahead * 0.085f : Fork(top + 0.07f) + ahead * 0.065f, face = (Vector3.up * 0.55f - Vector3.forward).normalized, tall = Vector3.Cross(Vector3.right, face) * -1f;
            if (tall.y < 0f) tall = tall * -1f;
            m.Box(dash, P(0.145f, 0.085f, 0.022f), Vector3.right, tall, face, Use(m, Plastic));
            m.Box(dash + face * 0.0115f, P(0.128f, 0.070f, 0.002f), Vector3.right, tall, face, Use(m, Glass));

            // Para-lama: rente à roda na estrada, alto e bicudo na terra.
            if (shape.Style == BikeShape.Kind.Rally || shape.Style == BikeShape.Kind.Motard)
            {
                float y = rf * 2f + (shape.Style == BikeShape.Kind.Rally ? 0.105f : 0.075f), z0 = front - 0.30f, z1 = front + (shape.Style == BikeShape.Kind.Rally ? 0.36f : 0.28f);
                Sheet(m, (u, v) =>
                {
                    float wide = Mathf.Lerp(0.070f, 0.060f, u) * (u > 0.75f ? 1f - (u - 0.75f) * 2.4f : 1f) + 0.018f * Mathf.Sin(u * 3.1f);
                    return P(v * wide, y + 0.055f * Mathf.Sin(u * 2.4f) - 0.085f * u * u - 0.026f * v * v, Mathf.Lerp(z0, z1, u));
                }, N(18, 6), N(8, 4), 0.006f, Painted);
            }
            else
            {
                Vector3 c = axle;
                float from = shape.Style == BikeShape.Kind.Trail ? 0.35f : 0.55f;
                Sheet(m, (u, v) =>
                {
                    float a = Mathf.Lerp(from, 2.75f, u), q = rf + 0.020f - 0.045f * v * v, wide = (shape.FrontTyre * 0.5f + 0.014f) * (0.72f + 0.28f * Mathf.Sin(u * Mathf.PI));
                    return c + P(v * wide, Mathf.Sin(a) * q, Mathf.Cos(a) * q);
                }, N(20, 7), N(10, 4), 0.005f, Painted);
                for (int s = -1; s <= 1; s += 2) m.Box(Fork(rf + 0.19f) + P(s * (shape.FrontTyre * 0.5f + 0.020f), 0f, 0f), P(0.010f, 0.12f, 0.050f), Vector3.right, up, ahead, Use(m, Plastic));
            }
            return m.Smoothed(36f);
        }

        /// <summary>Espelho: placa clara voltada para trás.</summary>
        void Lensless(MeshBuilder m, Vector3 c, float rx, float ry)
        {
            Color k = Use(m, Chrome);
            int n = N(18, 8);
            for (int i = 0; i < n; i++)
            {
                float a = i * 2f * Mathf.PI / n, b = (i + 1) * 2f * Mathf.PI / n;
                m.Facing(c, c + P(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry, 0f), c + P(Mathf.Cos(b) * rx, Mathf.Sin(b) * ry, 0f), c, Vector3.back, k);
            }
        }

        // ------------------------------------------------------------ corpo
        /// <summary>Tudo que não gira: quadro, motor, balança, tanque, banco, carenagem, escapamento e luzes.</summary>
        public MeshBuilder Body()
        {
            MeshBuilder m = new MeshBuilder();
            Swingarm(m);
            Engine(m);
            Frame(m);
            Exhaust(m);
            switch (shape.Style)
            {
                case BikeShape.Kind.Rally: Rally(m); break;
                case BikeShape.Kind.Motard: Motard(m); break;
                case BikeShape.Kind.Trail: Trail(m); break;
                default: Sport(m); break;
            }
            Extras(m);
            return m.Smoothed(36f);
        }

        Vector3 Pivot { get { return P(0f, 0.415f, -0.20f); } }

        void Swingarm(MeshBuilder m)
        {
            Vector3 hub = P(0f, rr, rear), pivot = Pivot;
            int skin = sport ? Alu : Cast;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 x = P(s * 0.112f, 0f, 0f), wide = P(s * (shape.RearTyre * 0.5f + 0.034f), 0f, 0f);
                float arch = sport ? 0.055f : 0.02f;
                Limb(m, new[] { pivot + x * 0.9f, Vector3.Lerp(pivot, hub, 0.35f) + wide + Vector3.up * arch, Vector3.Lerp(pivot, hub, 0.72f) + wide + Vector3.up * (arch * 0.7f), hub + wide + P(0f, 0f, -0.045f) }, new[] { 0.020f, 0.018f, 0.016f, 0.012f }, new[] { 0.046f, 0.050f, 0.040f, 0.026f }, N(12, 6), skin);
                Rod(m, hub + wide + P(s * 0.012f, 0f, 0f), hub + wide + P(s * 0.022f, 0f, 0f), 0.022f, 0.020f, Steel);
                // Pedaleira com apoio dentado.
                Vector3 peg = P(s * shape.Peg.x, shape.Peg.y, shape.Peg.z);
                Rod(m, peg - P(s * 0.07f, 0f, 0f), peg + P(s * 0.045f, 0.004f, 0f), 0.011f, 0.011f, dirt ? Steel : Cast);
                Sheet(m, (u, v) => P(s * Mathf.Lerp(0.135f, 0.125f, u), Mathf.Lerp(pivot.y + 0.01f, peg.y + 0.07f, u), Mathf.Lerp(pivot.z + 0.02f, peg.z - 0.03f, u) + v * 0.038f), N(4, 1), 2, 0.008f, Cast);
                Rod(m, peg + P(-s * 0.02f, -0.005f, 0.02f), peg + P(-s * 0.02f, s > 0 ? -0.035f : -0.015f, 0.155f), 0.007f, 0.006f, Steel);
                Rod(m, peg + P(-s * 0.02f, s > 0 ? -0.035f : -0.015f, 0.150f), peg + P(s * 0.018f, s > 0 ? -0.035f : -0.015f, 0.155f), 0.008f, 0.008f, Rubber);
            }
            Rod(m, pivot - P(0.135f, 0f, 0f), pivot + P(0.135f, 0f, 0f), 0.026f, 0.026f, Steel);
            // Travessa na frente da roda e amortecedor com mola.
            Limb(m, new[] { Vector3.Lerp(pivot, hub, 0.28f) - P(0.10f, 0f, 0f), Vector3.Lerp(pivot, hub, 0.26f) + Vector3.up * 0.02f, Vector3.Lerp(pivot, hub, 0.28f) + P(0.10f, 0f, 0f) }, new[] { 0.03f, 0.03f, 0.03f }, new[] { 0.03f, 0.03f, 0.03f }, N(10, 5), skin);
            Vector3 low = P(0f, 0.36f, -0.285f), high = P(0f, 0.70f, -0.235f);
            Rod(m, low, high, 0.016f, 0.018f, Chrome);
            if (fine)
            {
                List<Vector3> coil = new List<Vector3>();
                Vector3 axis = (high - low).normalized, side = Vector3.right, back = Vector3.Cross(axis, side);
                for (int i = 0; i <= 72; i++) { float a = i * 0.62f; coil.Add(Vector3.Lerp(low, high, 0.12f + 0.68f * i / 72f) + side * (Mathf.Cos(a) * 0.035f) + back * (Mathf.Sin(a) * 0.035f)); }
                m.Tube(coil, 0.0062f, 5, Use(m, Red), false);
            }
            else Rod(m, Vector3.Lerp(low, high, 0.12f), Vector3.Lerp(low, high, 0.8f), 0.038f, 0.038f, Red);
            Chain(m, hub, pivot + P(0f, 0.035f, 0.075f));
            // Disco traseiro: pinça e suporte.
            m.Box(hub + P(0.082f, 0.085f, 0.055f), P(0.040f, 0.052f, 0.070f), Use(m, sport ? Gold : Cast));
            // Para-barro rente à roda de trás.
            if (shape.Style != BikeShape.Kind.Rally)
                Sheet(m, (u, v) =>
                {
                    float a = Mathf.Lerp(0.15f, 1.75f, u), q = rr + 0.022f - 0.03f * v * v;
                    return hub + P(v * (shape.RearTyre * 0.5f + 0.008f), Mathf.Sin(a) * q, Mathf.Cos(a) * q);
                }, N(12, 5), N(8, 3), 0.005f, Carbon);
        }

        void Chain(MeshBuilder m, Vector3 hub, Vector3 sprocket)
        {
            float x = -0.082f, big = 0.108f, small = 0.036f;
            Sprocket(m, sprocket + P(x, 0f, 0f), small + 0.004f, N(15, 8), Steel);
            List<Vector3> loop = new List<Vector3>();
            int half = N(16, 6);
            for (int i = 0; i <= half; i++) { float a = Mathf.PI * 0.5f + Mathf.PI * i / half; loop.Add(hub + P(x, Mathf.Sin(a) * big, Mathf.Cos(a) * big)); }
            for (int i = 0; i <= half; i++) { float a = Mathf.PI * 1.5f + Mathf.PI * i / half; loop.Add(sprocket + P(x, Mathf.Sin(a) * small, Mathf.Cos(a) * small)); }
            // Elos de tamanho igual ao longo do laço.
            float total = 0f, link = fine ? 0.0158f : 0.06f;
            for (int i = 0; i < loop.Count; i++) total += (loop[(i + 1) % loop.Count] - loop[i]).magnitude;
            int count = Mathf.RoundToInt(total / link), at = 0;
            float passed = 0f, length = (loop[1] - loop[0]).magnitude;
            Color light = Use(m, Gold), dark = new Color(0.20f, 0.17f, 0.10f, 1f);
            for (int k = 0; k < count; k++)
            {
                float want = (k + 0.5f) * total / count;
                while (passed + length < want && at < loop.Count) { passed += length; at++; length = (loop[(at + 1) % loop.Count] - loop[at % loop.Count]).magnitude; }
                Vector3 a = loop[at % loop.Count], b = loop[(at + 1) % loop.Count], d = (b - a).normalized;
                m.Box(Vector3.Lerp(a, b, (want - passed) / length), P(k % 2 == 0 ? 0.013f : 0.009f, 0.0125f, total / count * 0.92f), Vector3.right, Vector3.Cross(d, Vector3.right), d, k % 2 == 0 ? light : dark);
            }
            // Protetor da corrente.
            Sheet(m, (u, v) => Vector3.Lerp(hub + P(x, big + 0.022f, 0.05f), sprocket + P(x, small + 0.030f, -0.10f), u) + P(v * 0.018f, -0.010f * v * v, 0f), N(6, 2), N(4, 2), 0.003f, Carbon);
        }

        // ------------------------------------------------------------ motor
        void Engine(MeshBuilder m)
        {
            BikeShape.Kind k = shape.Style;
            // Cárter.
            Loft(m, new[] { S(-0.20f, 0.45f, 0.09f, 0.06f, 0.07f), S(-0.14f, 0.43f, 0.125f, 0.10f, 0.10f), S(0.02f, 0.40f, 0.135f, 0.12f, 0.11f), S(0.16f, 0.40f, 0.125f, 0.10f, 0.10f), S(0.23f, 0.41f, 0.07f, 0.05f, 0.05f) }, 3.2f, p => Cast);
            // Tampas laterais: embreagem à direita, gerador à esquerda.
            for (int s = -1; s <= 1; s += 2)
            {
                float r = s > 0 ? 0.088f : 0.076f;
                Vector3 c = P(s * 0.128f, 0.415f, s > 0 ? -0.02f : 0.07f);
                Rod(m, c, c + P(s * 0.030f, 0f, 0f), r, r * 0.94f, s > 0 && sport ? Gold : Steel);
                Rod(m, c + P(s * 0.030f, 0f, 0f), c + P(s * 0.040f, 0f, 0f), r * 0.80f, r * 0.62f, Cast);
                for (int i = 0; i < 7 && fine; i++) { float a = i * 2f * Mathf.PI / 7f; Vector3 b = c + P(s * 0.028f, Mathf.Sin(a) * r * 0.9f, Mathf.Cos(a) * r * 0.9f); Rod(m, b, b + P(s * 0.007f, 0f, 0f), 0.006f, 0.006f, Chrome); }
                Rod(m, P(s * 0.12f, 0.40f, 0.15f), P(s * 0.146f, 0.40f, 0.15f), 0.045f, 0.040f, Cast);
            }
            if (k == BikeShape.Kind.Trail)
            {
                // Dois cilindros deitados, um para cada lado.
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int i = 0; i < N(7, 3); i++) Block(m, P(s * (0.150f + i * (fine ? 0.016f : 0.04f)), 0.43f, 0.13f), P(0.006f, 0.150f, 0.150f), Alu);
                    Rod(m, P(s * 0.12f, 0.43f, 0.13f), P(s * 0.25f, 0.43f, 0.13f), 0.058f, 0.058f, Cast);
                    Limb(m, new[] { P(s * 0.245f, 0.43f, 0.13f), P(s * 0.285f, 0.43f, 0.13f), P(s * 0.325f, 0.43f, 0.13f) }, new[] { 0.082f, 0.085f, 0.055f }, new[] { 0.078f, 0.080f, 0.050f }, N(14, 7), Steel);
                    if (fine) Pipe(m, 0.011f, Cast, P(s * 0.17f, 0.30f, 0.27f), P(s * 0.30f, 0.33f, 0.28f), P(s * 0.375f, 0.43f, 0.24f), P(s * 0.34f, 0.53f, 0.22f), P(s * 0.14f, 0.60f, 0.22f));
                }
            }
            else if (k == BikeShape.Kind.Rally || k == BikeShape.Kind.Motard)
            {
                // Cilindro em pé com aletas.
                float half = k == BikeShape.Kind.Rally ? 0.064f : 0.105f;
                Vector3 a = P(0f, 0.50f, 0.10f), way = P(0f, 0.97f, 0.24f), cross = Vector3.Cross(Vector3.right, way) * -1f;
                for (int i = 0; i < N(9, 3); i++) m.Box(a + way * (0.01f + i * (fine ? 0.0145f : 0.045f)), P(half * 2f + 0.03f, 0.0055f, 0.155f), Vector3.right, way, cross, Use(m, Alu));
                m.Box(a + way * 0.07f, P(half * 2f, 0.16f, 0.125f), Vector3.right, way, cross, Use(m, Cast));
                m.Box(a + way * 0.175f, P(half * 2f + 0.02f, 0.07f, 0.145f), Vector3.right, way, cross, Use(m, Steel));
                m.Box(a + way * 0.222f, P(half * 2f - 0.01f, 0.028f, 0.120f), Vector3.right, way, cross, Use(m, Red));
            }
            else
            {
                // Quatro cilindros em linha, inclinados para a frente.
                Vector3 a = P(0f, 0.50f, 0.13f), way = P(0f, 0.90f, 0.44f), cross = Vector3.Cross(Vector3.right, way) * -1f;
                m.Box(a + way * 0.06f, P(0.30f, 0.16f, 0.13f), Vector3.right, way, cross, Use(m, Cast));
                m.Box(a + way * 0.16f, P(0.32f, 0.07f, 0.15f), Vector3.right, way, cross, Use(m, Steel));
                m.Box(a + way * 0.205f, P(0.30f, 0.03f, 0.12f), Vector3.right, way, cross, Use(m, Red));
            }
            // Filtro, corpo de borboletas e bateria: nada de vazio embaixo do tanque.
            Block(m, P(0f, 0.68f, -0.04f), P(0.17f, 0.14f, 0.26f), Plastic);
            // Radiador, mangueiras e ventoinha.
            float ry = k == BikeShape.Kind.Rally ? 0.78f : sport ? 0.60f : 0.66f, rz = sport ? 0.315f : 0.325f;
            Vector3 lean = P(0f, 0.98f, -0.17f), thick = Vector3.Cross(Vector3.right, lean) * -1f;
            if (k == BikeShape.Kind.Rally)
                for (int s = -1; s <= 1; s += 2) { m.Box(P(s * 0.115f, ry, 0.27f), P(0.085f, 0.25f, 0.035f), Vector3.right, lean, thick, Use(m, Steel)); m.Box(P(s * 0.115f, ry, 0.27f) + P(0f, 0f, 0.019f), P(0.075f, 0.22f, 0.004f), Vector3.right, lean, thick, Use(m, Mesh)); }
            else
            {
                m.Box(P(0f, ry, rz), P(0.30f, 0.25f, 0.032f), Vector3.right, lean, thick, Use(m, Steel));
                m.Box(P(0f, ry, rz) + P(0f, 0f, 0.018f), P(0.27f, 0.22f, 0.004f), Vector3.right, lean, thick, Use(m, Mesh));
            }
            if (fine) for (int s = -1; s <= 1; s += 2) Pipe(m, 0.014f, Rubber, P(s * 0.12f, ry - 0.10f, rz - 0.02f), P(s * 0.15f, ry - 0.16f, 0.20f), P(s * 0.11f, 0.47f, 0.16f));
        }

        // ------------------------------------------------------------ quadro
        void Frame(MeshBuilder m)
        {
            Vector3 neck = Head - up * 0.08f;
            if (sport)
            {
                // Duas longarinas de alumínio.
                for (int s = -1; s <= 1; s += 2)
                    Limb(m, new[] { neck + P(s * 0.035f, 0f, 0f), P(s * 0.155f, neck.y - 0.06f, neck.z - 0.17f), P(s * 0.170f, 0.62f, -0.06f), P(s * 0.130f, 0.45f, -0.20f), P(s * 0.120f, 0.34f, -0.21f) }, new[] { 0.020f, 0.019f, 0.018f, 0.018f, 0.014f }, new[] { 0.055f, 0.062f, 0.058f, 0.060f, 0.030f }, N(12, 6), Alu);
            }
            else
            {
                int skin = shape.Style == BikeShape.Kind.Motard ? Red : Cast;
                float r = 0.0165f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Pipe(m, r, skin, neck + P(s * 0.02f, 0.02f, 0f), P(s * 0.085f, neck.y - 0.07f, neck.z - 0.16f), P(s * 0.125f, 0.70f, -0.12f), P(s * 0.125f, 0.45f, -0.20f));
                    Pipe(m, r, skin, neck + P(s * 0.02f, -0.07f, 0.02f), P(s * 0.10f, 0.52f, 0.27f), P(s * 0.11f, 0.30f, 0.20f), P(s * 0.11f, 0.285f, -0.08f), P(s * 0.12f, 0.40f, -0.20f));
                    if (fine) { Pipe(m, 0.011f, skin, P(s * 0.10f, neck.y - 0.12f, neck.z - 0.20f), P(s * 0.11f, 0.62f, 0.24f)); Pipe(m, 0.011f, skin, P(s * 0.11f, 0.64f, 0.245f), P(s * 0.125f, 0.70f, -0.10f)); }
                }
            }
            // Subquadro do banco.
            float seat = shape.Hip.y - 0.14f;
            for (int s = -1; s <= 1; s += 2)
            {
                Pipe(m, 0.011f, Cast, P(s * 0.115f, 0.70f, -0.12f), P(s * 0.10f, seat - 0.05f, -0.40f), P(s * 0.055f, seat - 0.005f, -0.72f));
                Pipe(m, 0.010f, Cast, P(s * 0.12f, 0.50f, -0.20f), P(s * 0.10f, seat - 0.08f, -0.50f));
            }
            Ball(m, neck, P(0.05f, 0.085f, 0.055f), sport ? Alu : Cast);
        }

        // ------------------------------------------------------------ escapamento
        void Exhaust(MeshBuilder m)
        {
            Vector3 tip = shape.Pipe, way = shape.PipeWay.normalized;
            float size = 0.9f + 0.25f * (spec.PipeSize - 1f) * 3f;
            BikeShape.Kind k = shape.Style;
            if (sport)
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = (i - 1.5f) * 0.072f;
                    Pipe(m, 0.0175f, Titan, P(x, 0.60f, 0.255f), P(x * 0.98f, 0.52f, 0.315f), P(x * 0.8f, 0.36f, 0.275f), P(x * 0.45f, 0.245f, 0.14f), P(x * 0.2f + 0.02f, 0.225f, -0.02f));
                }
                Limb(m, new[] { P(0.01f, 0.225f, 0f), P(0.03f, 0.225f, -0.10f), P(0.055f, 0.235f, -0.22f) }, new[] { 0.045f, 0.055f, 0.035f }, new[] { 0.035f, 0.040f, 0.035f }, N(12, 6), Titan);
            }
            else if (k == BikeShape.Kind.Trail)
                for (int s = -1; s <= 1; s += 2) Pipe(m, 0.021f, Titan, P(s * 0.265f, 0.37f, 0.18f), P(s * 0.25f, 0.27f, 0.20f), P(s * 0.13f, 0.215f, 0.10f), P(0.07f, 0.22f, -0.08f), P(0.13f, 0.30f, -0.28f));
            else
                for (int s = k == BikeShape.Kind.Motard ? -1 : 0; s <= (k == BikeShape.Kind.Motard ? 1 : 0); s += 2)
                    Pipe(m, 0.0215f, Titan, P(s * 0.05f, 0.665f, 0.22f), P(s * 0.05f + 0.02f, 0.60f, 0.285f), P(s * 0.03f + 0.08f, 0.46f, 0.26f), P(0.145f, 0.48f, 0.08f), P(0.152f, 0.60f, -0.14f), P(0.150f, 0.70f, -0.30f));
            // Silenciador: corpo escovado, boca de carbono e furo preto.
            float length = k == BikeShape.Kind.Grand ? 0.20f : sport ? 0.27f : 0.36f, r = (k == BikeShape.Kind.Grand ? 0.036f : 0.050f) * size;
            Vector3 root = tip - way * length;
            Vector3 join = sport ? P(0.06f, 0.235f, -0.21f) : k == BikeShape.Kind.Trail ? P(0.13f, 0.30f, -0.28f) : P(0.150f, 0.70f, -0.30f);
            if (k == BikeShape.Kind.Grand) Pipe(m, 0.026f, Titan, join, P(0.12f, 0.34f, -0.33f), P(0.155f, 0.60f, -0.44f), P(0.14f, 0.76f, -0.56f), root);
            else Pipe(m, 0.024f, Titan, join, (join + root) * 0.5f - Vector3.up * 0.01f + P(0.015f, 0f, 0f), root);
            Limb(m, new[] { root - way * 0.03f, root + way * 0.02f, root + way * 0.06f, tip - way * 0.06f, tip - way * 0.015f, tip }, new[] { 0.025f, r * 0.82f, r, r, r * 0.9f, r * 0.72f }, new[] { 0.025f, r * 0.92f, r * 1.15f, r * 1.15f, r * 1.02f, r * 0.80f }, N(20, 8), t => t > 0.80f ? Carbon : t < 0.28f ? Carbon : Titan);
            Color c = Use(m, Cast);
            m.Cylinder(tip - way * 0.01f, tip + way * 0.006f, r * 0.60f, r * 0.60f, N(18, 8), c, Use(m, Rubber));
            if (fine) { Use(m, Steel); m.Cylinder(root + way * length * 0.45f - way * 0.008f, root + way * length * 0.45f + way * 0.008f, r * 1.16f, r * 1.16f, 20, Use(m, Steel), Use(m, Steel)); }
            // Protetor de calor.
            if (!sport && fine) Limb(m, new[] { P(0.176f, 0.52f, 0.02f), P(0.178f, 0.62f, -0.16f), P(0.172f, 0.69f, -0.28f) }, new[] { 0.006f, 0.006f, 0.006f }, new[] { 0.026f, 0.030f, 0.024f }, 10, Carbon);
        }

        // ------------------------------------------------------------ carenagens
        void Seat(MeshBuilder m, float[][] table) { Loft(m, table, 3f, p => Leather); }

        void Tail(MeshBuilder m, Vector3 at, float half, float tall)
        {
            m.Box(at + P(0f, 0f, 0.012f), P(half * 2f + 0.012f, tall * 2f + 0.012f, 0.022f), Use(m, Plastic));
            Lens(m, at, Vector3.left, Vector3.up, half, tall, CarMeshes.BrakeLight, false);
        }

        /// <summary>Lanterna, placa em branco e piscas, nas motos de rua.</summary>
        void Plate(MeshBuilder m, Vector3 root)
        {
            Pipe(m, 0.010f, Plastic, root, root + P(0f, -0.07f, -0.05f), root + P(0f, -0.15f, -0.08f));
            m.Box(root + P(0f, -0.19f, -0.088f), P(0.17f, 0.11f, 0.004f), Vector3.right, P(0f, 0.97f, -0.24f), P(0f, 0.24f, 0.97f), Use(m, White));
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(m, root + P(0f, -0.11f, -0.055f), root + P(s * 0.11f, -0.10f, -0.06f), 0.005f, 0.005f, Plastic);
                Ball(m, root + P(s * 0.125f, -0.10f, -0.062f), P(0.024f, 0.011f, 0.016f), Amber);
            }
        }

        void Sport(MeshBuilder m)
        {
            bool grand = shape.Style == BikeShape.Kind.Grand;
            // Tanque com apoio para os joelhos.
            Loft(m, new[] { S(0.30f, 0.84f, 0.06f, 0.05f, 0.05f), S(0.24f, 0.86f, 0.140f, 0.105f, 0.10f), S(0.10f, 0.87f, 0.168f, 0.130f, 0.12f), S(-0.05f, 0.86f, 0.150f, 0.115f, 0.12f), S(-0.17f, 0.83f, 0.110f, 0.055f, 0.09f), S(-0.22f, 0.81f, 0.08f, 0.02f, 0.05f) }, 2.6f, p => p.y < 0.83f ? Carbon : Painted);
            Rod(m, P(0f, 0.990f, 0.12f), P(0f, 1.001f, 0.118f), 0.034f, 0.032f, Cast);
            // Banco e rabeta que sobe.
            Seat(m, new[] { S(-0.16f, 0.80f, 0.075f, 0.020f, 0.03f), S(-0.24f, 0.80f, 0.120f, 0.030f, 0.03f), S(-0.38f, 0.81f, 0.135f, 0.030f, 0.03f), S(-0.46f, 0.84f, 0.120f, 0.030f, 0.04f) });
            float tail = grand ? 0.96f : 0.95f;
            Loft(m, new[] { S(-0.30f, 0.76f, 0.115f, 0.03f, 0.05f), S(-0.44f, 0.80f, 0.145f, 0.055f, 0.06f), S(-0.52f, 0.85f, 0.140f, 0.095f, 0.07f), S(-0.64f, tail - 0.04f, 0.105f, 0.065f, 0.06f), S(-0.78f, tail, 0.070f, 0.035f, 0.035f), S(-0.86f, tail + 0.02f, 0.035f, 0.014f, 0.018f) }, 2.8f, p => p.y < 0.79f || p.z < -0.80f ? Carbon : Painted);
            Tail(m, P(0f, tail + 0.012f, -0.868f), 0.040f, 0.013f);
            for (int s = -1; s <= 1; s += 2) Board(m, P(s * 0.128f, 0.865f, -0.585f), P(s * 0.10f, 0.10f, -1f * s * s).normalized * s, P(-s * 0.18f, 0.98f, 0.08f).normalized, 0.062f, 0.052f);
            if (!grand) Plate(m, P(0f, 0.88f, -0.80f));
            // Carenagem que fecha o motor; a boca preta mostra o radiador.
            float low = grand ? 0.235f : 0.215f;
            int first = m.Triangles.Count;
            Loft(m, new[]
            {
                S(0.815f, 0.80f, 0.030f, 0.020f, 0.022f), S(0.775f, 0.805f, 0.110f, 0.062f, 0.060f), S(0.690f, 0.82f, 0.180f, 0.105f, 0.115f), S(0.560f, 0.80f, 0.222f, 0.125f, 0.165f),
                S(0.420f, 0.72f, 0.238f, 0.150f, 0.215f), S(0.280f, 0.60f, 0.232f, 0.215f, 0.285f), S(0.100f, 0.50f, 0.214f, 0.235f, 0.50f - low), S(-0.080f, 0.43f, 0.190f, 0.200f, 0.43f - low), S(-0.240f, 0.37f, 0.150f, 0.110f, 0.37f - low), S(-0.340f, 0.33f, 0.085f, 0.045f, 0.33f - low - 0.02f)
            }, 2.5f, p =>
            {
                // Vãos: atrás do garfo, janelas laterais e a parte de cima, onde passam guidão e tanque.
                if (p.z < 0.50f && p.y > 0.70f + 0.42f * Mathf.Max(0f, p.z - 0.18f)) return -1;
                if (p.z < 0.62f && Mathf.Abs(p.x) < 0.11f && p.y > 0.86f) return -1;
                if (p.z < 0.62f && p.z > 0.20f && Mathf.Abs(p.x) < 0.105f && p.y < 0.72f) return -1;
                float a = (p.z - 0.07f) / 0.17f, b = (p.y - 0.52f - 0.35f * (p.z - 0.07f)) / 0.085f;
                if (!grand && a * a + b * b < 1f) return -1;
                if (p.y < 0.335f + 0.05f * Mathf.Sin(p.z * 6f)) return Carbon;
                return Painted;
            });
            // Entrada de ar no nariz, faróis finos dos lados e número, moldados na curva da carenagem.
            int last = m.Triangles.Count, wide = N(10, 4), tall = N(6, 2);
            Color black = Use(m, Rubber);
            Moulded(m, first, last, (u, v) => new Vector2(u * (0.042f - 0.008f * v), 0.792f + v * 0.017f), 0.004f, wide, tall, m.Uv, black);
            for (int s = -1; s <= 1; s += 2)
            {
                int side = s;
                Func<float, float, float, Vector2> eye = (u, v, grow) =>
                {
                    float q = (u * (1f + grow * 0.10f) + 1f) * 0.5f;
                    return grand ? new Vector2(side * Mathf.Lerp(0.036f, 0.118f, q), Mathf.Lerp(0.826f, 0.850f, q) + v * (Mathf.Lerp(0.008f, 0.013f, q) + 0.004f * grow)) : new Vector2(side * Mathf.Lerp(0.038f, 0.150f, q), Mathf.Lerp(0.828f, 0.866f, q) + v * (Mathf.Lerp(0.016f, 0.024f, q) + 0.006f * grow));
                };
                black = Use(m, Rubber);
                Moulded(m, first, last, (u, v) => eye(u, v, 1f), 0.004f, wide, tall, m.Uv, black);
                // A lente sempre vai da esquerda para a direita de quem olha de frente.
                Moulded(m, first, last, (u, v) => eye(u, v, 0f), 0.009f, wide, tall, new Vector2(0f, CarMeshes.HeadLight), null);
            }
            Color paper = Use(m, White);
            Moulded(m, first, last, (u, v) => new Vector2(u * 0.046f * Mathf.Sqrt(1f - 0.5f * v * v), 0.890f + v * 0.026f * Mathf.Sqrt(1f - 0.5f * u * u)), 0.004f, N(12, 4), N(8, 3), m.Uv, paper);
            if (fine)
            {
                m.Uv = new Vector2(0f, CarMeshes.Rubber);
                StrokeText.Write(m, look.Number.ToString(), (x, y) => OnNose(m, first, last, -x, 0.890f + y * 0.62f, 0.008f), 0.0085f, new Color(0.03f, 0.03f, 0.035f, 1f), 2.1f, 5);
            }
            // Bolha.
            Sheet(m, (u, v) =>
            {
                float wide = Mathf.Lerp(0.150f, 0.118f, u);
                return P(Mathf.Sin(v * 1.35f) * wide, Mathf.Lerp(0.915f, 1.085f, u) - 0.055f * v * v * (1f - 0.4f * u), Mathf.Lerp(0.700f, 0.440f, u) - 0.135f * (1f - Mathf.Cos(v * 1.35f)));
            }, N(12, 4), N(18, 6), 0.004f, Smoke);
        }

        void Rally(MeshBuilder m)
        {
            // Tanque baixo que desce pelos lados do motor.
            Loft(m, new[] { S(0.34f, 0.92f, 0.06f, 0.05f, 0.06f), S(0.28f, 0.90f, 0.165f, 0.13f, 0.20f), S(0.12f, 0.88f, 0.190f, 0.155f, 0.25f), S(-0.04f, 0.88f, 0.155f, 0.125f, 0.19f), S(-0.16f, 0.86f, 0.100f, 0.075f, 0.10f) }, 2.6f, p => p.y < 0.72f ? Plastic : Painted);
            for (int s = -1; s <= 1; s += 2)
                // Aletas do radiador.
                Sheet(m, (u, v) => P(s * (0.196f + 0.030f * Mathf.Sin(u * 2.6f)), Mathf.Lerp(0.90f, 0.72f, u) + v * Mathf.Lerp(0.09f, 0.055f, u), Mathf.Lerp(0.05f, 0.42f, u) - 0.05f * v), N(10, 4), N(6, 2), 0.006f, Painted);
            Rod(m, P(0f, 1.030f, 0.13f), P(0f, 1.045f, 0.128f), 0.034f, 0.032f, Cast);
            Seat(m, new[] { S(0.02f, 1.00f, 0.060f, 0.02f, 0.04f), S(-0.10f, 0.965f, 0.090f, 0.03f, 0.06f), S(-0.30f, 0.94f, 0.125f, 0.03f, 0.07f), S(-0.52f, 0.95f, 0.120f, 0.03f, 0.05f), S(-0.68f, 0.97f, 0.080f, 0.02f, 0.03f) });
            // Laterais com número e para-lama traseiro comprido.
            for (int s = -1; s <= 1; s += 2)
            {
                Sheet(m, (u, v) => P(s * (0.135f + 0.018f * Mathf.Sin(u * 3f)), 0.80f + 0.06f * u + v * Mathf.Lerp(0.105f, 0.045f, u), Mathf.Lerp(-0.16f, -0.66f, u)), N(8, 3), N(6, 2), 0.005f, Painted);
                Board(m, P(s * 0.158f, 0.805f, -0.36f), P(0f, 0.08f, -s).normalized, P(0f, 1f, 0.08f * s).normalized, 0.088f, 0.070f);
            }
            Sheet(m, (u, v) => P(v * Mathf.Lerp(0.085f, 0.060f, u), 0.93f + 0.045f * Mathf.Sin(u * 2f) - 0.02f * v * v, Mathf.Lerp(-0.55f, -0.98f, u)), N(8, 3), N(6, 3), 0.005f, Painted);
            Tail(m, P(0f, 0.945f, -0.985f), 0.035f, 0.012f);
            for (int k = -1; k <= 1; k += 2)
            {
                // Suporte tubular que liga a torre à coluna da direção.
                Rod(m, Head + P(k * 0.03f, -0.02f, 0.02f), P(k * 0.085f, 1.13f, 0.52f), 0.009f, 0.009f, Alu);
                Rod(m, Head + P(k * 0.03f, -0.16f, 0.05f), P(k * 0.085f, 1.04f, 0.53f), 0.009f, 0.009f, Alu);
            }
            // Torre de navegação: máscara, farol duplo e bolha alta.
            Loft(m, new[] { S(0.640f, 1.08f, 0.085f, 0.085f, 0.085f), S(0.625f, 1.08f, 0.112f, 0.115f, 0.115f), S(0.55f, 1.09f, 0.122f, 0.125f, 0.110f), S(0.49f, 1.11f, 0.116f, 0.110f, 0.075f) }, 4.5f, p => Painted);
            for (int k = -1; k <= 1; k += 2)
            {
                Rod(m, P(0f, 1.08f + k * 0.048f, 0.630f), P(0f, 1.08f + k * 0.048f, 0.672f), 0.050f, 0.048f, Plastic);
                Lens(m, P(0f, 1.08f + k * 0.048f, 0.674f), Vector3.right, Vector3.up, 0.041f, 0.041f, CarMeshes.HeadLight, true);
            }
            Sheet(m, (u, v) => P(Mathf.Sin(v * 1.2f) * Mathf.Lerp(0.125f, 0.095f, u), Mathf.Lerp(1.16f, 1.42f, u), Mathf.Lerp(0.615f, 0.500f, u) - 0.085f * (1f - Mathf.Cos(v * 1.2f))), N(8, 3), N(14, 5), 0.004f, Smoke);
            // Rolo do roteiro e instrumentos.
            Block(m, P(0f, 1.25f, 0.47f), P(0.16f, 0.10f, 0.05f), Plastic);
            Block(m, P(0f, 1.25f, 0.444f), P(0.13f, 0.055f, 0.004f), White);
            Block(m, P(0f, 1.335f, 0.47f), P(0.075f, 0.055f, 0.03f), Plastic);
            Skid(m, 0.15f);
        }

        /// <summary>Protetor de cárter.</summary>
        void Skid(MeshBuilder m, float half)
        {
            Sheet(m, (u, v) =>
            {
                float a = Mathf.Lerp(0f, 1.15f, Mathf.Max(0f, u - 0.55f) / 0.45f);
                return P(v * half, 0.262f + 0.16f * (1f - Mathf.Cos(a)) + 0.045f * v * v, Mathf.Lerp(-0.20f, 0.17f, Mathf.Min(u / 0.55f, 1f)) + 0.16f * Mathf.Sin(a));
            }, N(12, 5), N(8, 3), 0.005f, Alu);
        }

        void Motard(MeshBuilder m)
        {
            Loft(m, new[] { S(0.30f, 0.86f, 0.06f, 0.06f, 0.05f), S(0.24f, 0.87f, 0.150f, 0.120f, 0.11f), S(0.10f, 0.87f, 0.172f, 0.135f, 0.13f), S(-0.04f, 0.86f, 0.140f, 0.105f, 0.12f), S(-0.15f, 0.84f, 0.095f, 0.060f, 0.08f) }, 2.5f, p => Painted);
            for (int s = -1; s <= 1; s += 2)
                Sheet(m, (u, v) => P(s * (0.180f + 0.034f * Mathf.Sin(u * 2.5f)), Mathf.Lerp(0.88f, 0.70f, u) + v * Mathf.Lerp(0.080f, 0.060f, u), Mathf.Lerp(0.02f, 0.40f, u) - 0.06f * v), N(10, 4), N(6, 2), 0.006f, u0 => Painted);
            Rod(m, P(0f, 1.000f, 0.12f), P(0f, 1.013f, 0.118f), 0.034f, 0.032f, Cast);
            Seat(m, new[] { S(0.00f, 0.965f, 0.060f, 0.02f, 0.04f), S(-0.12f, 0.925f, 0.100f, 0.03f, 0.06f), S(-0.32f, 0.905f, 0.140f, 0.03f, 0.06f), S(-0.54f, 0.925f, 0.125f, 0.03f, 0.05f), S(-0.70f, 0.955f, 0.070f, 0.02f, 0.03f) });
            Loft(m, new[] { S(-0.24f, 0.80f, 0.120f, 0.05f, 0.06f), S(-0.46f, 0.84f, 0.135f, 0.05f, 0.06f), S(-0.68f, 0.89f, 0.085f, 0.045f, 0.04f), S(-0.82f, 0.925f, 0.040f, 0.022f, 0.02f) }, 2.8f, p => p.y < 0.80f ? Plastic : Painted);
            Tail(m, P(0f, 0.925f, -0.826f), 0.036f, 0.014f);
            Plate(m, P(0f, 0.87f, -0.76f));
            for (int s = -1; s <= 1; s += 2) Board(m, P(s * 0.143f, 0.845f, -0.46f), P(s * 0.10f, 0.14f * s, -s).normalized, P(-s * 0.05f, 1f, 0.14f).normalized, 0.066f, 0.046f);
            // Máscara com farol em losango.
            Loft(m, new[] { S(0.60f, 0.97f, 0.040f, 0.06f, 0.06f), S(0.565f, 0.97f, 0.098f, 0.125f, 0.10f), S(0.49f, 0.985f, 0.112f, 0.140f, 0.10f), S(0.43f, 1.00f, 0.095f, 0.120f, 0.07f) }, 2.6f, p => Painted);
            Rod(m, P(0f, 0.955f, 0.575f), P(0f, 0.955f, 0.612f), 0.066f, 0.062f, Plastic);
            Lens(m, P(0f, 0.955f, 0.614f), Vector3.right, Vector3.up, 0.055f, 0.055f, CarMeshes.HeadLight, true);
            Sheet(m, (u, v) => P(Mathf.Sin(v * 1.1f) * Mathf.Lerp(0.098f, 0.070f, u), Mathf.Lerp(1.09f, 1.20f, u), Mathf.Lerp(0.545f, 0.480f, u) - 0.06f * (1f - Mathf.Cos(v * 1.1f))), N(6, 2), N(10, 4), 0.004f, Smoke);
            Skid(m, 0.13f);
        }

        void Sheet(MeshBuilder m, Func<float, float, Vector3> at, int nu, int nv, float thick, Func<float, int> skin) { Sheet(m, at, nu, nv, thick, skin(0f)); }

        void Trail(MeshBuilder m)
        {
            // Tanque grande com ombros largos.
            Loft(m, new[] { S(0.40f, 0.94f, 0.08f, 0.05f, 0.06f), S(0.32f, 0.93f, 0.195f, 0.120f, 0.15f), S(0.14f, 0.91f, 0.225f, 0.165f, 0.19f), S(-0.02f, 0.90f, 0.180f, 0.130f, 0.15f), S(-0.15f, 0.87f, 0.110f, 0.060f, 0.09f) }, 2.7f, p => p.y < 0.80f ? Plastic : Painted);
            Rod(m, P(0f, 1.070f, 0.16f), P(0f, 1.084f, 0.158f), 0.036f, 0.034f, Cast);
            Seat(m, new[] { S(-0.06f, 0.94f, 0.070f, 0.02f, 0.04f), S(-0.18f, 0.885f, 0.125f, 0.03f, 0.05f), S(-0.36f, 0.875f, 0.155f, 0.03f, 0.05f), S(-0.43f, 0.90f, 0.150f, 0.05f, 0.05f), S(-0.60f, 0.93f, 0.140f, 0.04f, 0.05f), S(-0.74f, 0.94f, 0.100f, 0.02f, 0.03f) });
            Loft(m, new[] { S(-0.22f, 0.77f, 0.130f, 0.05f, 0.06f), S(-0.46f, 0.81f, 0.145f, 0.05f, 0.06f), S(-0.72f, 0.86f, 0.110f, 0.045f, 0.05f), S(-0.84f, 0.875f, 0.060f, 0.025f, 0.03f) }, 3f, p => p.y < 0.80f ? Plastic : Painted);
            // Bagageiro com alças.
            for (int s = -1; s <= 1; s += 2) Pipe(m, 0.011f, Cast, P(s * 0.135f, 0.87f, -0.42f), P(s * 0.170f, 0.95f, -0.58f), P(s * 0.150f, 0.975f, -0.80f), P(s * 0.05f, 0.975f, -0.88f), P(0f, 0.975f, -0.885f));
            Block(m, P(0f, 0.978f, -0.78f), P(0.20f, 0.012f, 0.16f), Cast);
            Tail(m, P(0f, 0.880f, -0.850f), 0.055f, 0.016f);
            Plate(m, P(0f, 0.84f, -0.78f));
            // Bico, farol duplo de LED e bolha alta.
            Loft(m, new[] { S(0.98f, 0.845f, 0.030f, 0.015f, 0.012f), S(0.88f, 0.865f, 0.075f, 0.030f, 0.025f), S(0.70f, 0.900f, 0.110f, 0.045f, 0.045f), S(0.50f, 0.935f, 0.130f, 0.060f, 0.060f) }, 2.8f, p => p.y < 0.87f && p.z < 0.84f ? Plastic : Painted);
            Loft(m, new[] { S(0.665f, 1.02f, 0.070f, 0.045f, 0.045f), S(0.63f, 1.02f, 0.155f, 0.085f, 0.075f), S(0.52f, 1.02f, 0.195f, 0.115f, 0.10f), S(0.38f, 0.99f, 0.205f, 0.100f, 0.12f), S(0.28f, 0.94f, 0.190f, 0.060f, 0.10f) }, 2.8f, p =>
            {
                if (p.z < 0.52f && p.y > 1.03f && Mathf.Abs(p.x) < 0.12f) return -1;
                return p.y > 1.09f ? Plastic : Painted;
            });
            for (int s = -1; s <= 1; s += 2)
            {
                Rod(m, P(s * 0.064f, 1.025f, 0.640f), P(s * 0.064f, 1.025f, 0.668f), 0.056f, 0.053f, Plastic);
                Lens(m, P(s * 0.064f, 1.025f, 0.670f), Vector3.right, Vector3.up, 0.046f, 0.046f, CarMeshes.HeadLight, true);
                // Faróis de milha na barra de proteção.
                Rod(m, P(s * 0.25f, 0.70f, 0.315f), P(s * 0.25f, 0.70f, 0.365f), 0.034f, 0.038f, Plastic);
                Lens(m, P(s * 0.25f, 0.70f, 0.367f), Vector3.right, Vector3.up, 0.032f, 0.032f, CarMeshes.HeadLight, true);
                Pipe(m, 0.011f, Cast, P(s * 0.12f, 0.72f, 0.24f), P(s * 0.24f, 0.70f, 0.30f), P(s * 0.25f, 0.56f, 0.26f), P(s * 0.15f, 0.50f, 0.22f));
            }
            Sheet(m, (u, v) => P(Mathf.Sin(v * 1.15f) * Mathf.Lerp(0.175f, 0.145f, u), Mathf.Lerp(1.10f, 1.46f, u) - 0.02f * v * v, Mathf.Lerp(0.600f, 0.400f, u) - 0.115f * (1f - Mathf.Cos(v * 1.15f))), N(10, 4), N(16, 6), 0.004f, Smoke);
            Skid(m, 0.16f);
        }

        /// <summary>O que a oficina acrescenta: asas de pressão ou malas.</summary>
        void Extras(MeshBuilder m)
        {
            int wing = look.Wing;
            if (wing == 1 || wing == 2)
            {
                float reach = wing == 1 ? 0.085f : 0.135f, y = sport ? 0.80f : 0.86f, z = sport ? 0.60f : 0.34f, x0 = sport ? 0.205f : 0.185f;
                for (int s = -1; s <= 1; s += 2)
                    for (int k = 0; k < wing; k++)
                    {
                        float h = y - k * 0.085f;
                        Sheet(m, (u, v) => P(s * (x0 + reach * u), h - 0.030f * u * u - 0.018f * v + 0.006f * v * v, z - 0.02f * u - k * 0.02f - v * Mathf.Lerp(0.060f, 0.040f, u)), N(6, 2), N(6, 2), 0.007f, Carbon);
                        
                    }
            }
            if (wing >= 3)
                for (int s = -1; s <= 1; s += 2)
                {
                    // Malas de alumínio com cantos pretos e travas.
                    Vector3 c = P(s * 0.315f, 0.72f, rear + 0.10f);
                    Loft(m, new[] { S(c.z - 0.21f, c.y, 0.001f, 0.15f, 0.15f) , S(c.z - 0.21f, c.y, 0.001f, 0.15f, 0.15f) }, 8f, p => -1);
                    Block(m, c, P(0.19f, 0.31f, 0.42f), Alu);
                    Block(m, c + P(0f, 0.160f, 0f), P(0.20f, 0.030f, 0.43f), Cast);
                    for (int a = -1; a <= 1; a += 2) for (int b = -1; b <= 1; b += 2) Block(m, c + P(s * 0.088f, a * 0.135f, b * 0.195f), P(0.022f, 0.050f, 0.040f), Plastic);
                    for (int b = -1; b <= 1; b += 2 ) Block(m, c + P(s * 0.098f, 0.130f, b * 0.10f), P(0.010f, 0.050f, 0.026f), Steel);
                    Pipe(m, 0.010f, Cast, P(s * 0.12f, 0.80f, rear + 0.22f), P(s * 0.21f, 0.80f, rear + 0.20f), P(s * 0.21f, 0.62f, rear + 0.10f), P(s * 0.14f, 0.50f, rear + 0.30f));
                }
            if (wing == 4)
            {
                Vector3 c = P(0f, shape.Hip.y + 0.24f, rear - 0.06f);
                Block(m, c, P(0.40f, 0.26f, 0.32f), Alu);
                Block(m, c + P(0f, 0.135f, 0f), P(0.41f, 0.030f, 0.33f), Cast);
                Block(m, c - P(0f, 0.145f, 0f), P(0.24f, 0.030f, 0.28f), Cast);
                for (int a = -1; a <= 1; a += 2) Block(m, c + P(a * 0.19f, 0f, -0.15f), P(0.03f, 0.24f, 0.03f), Plastic);
            }
        }

        // ------------------------------------------------------------ cavalete e piloto
        /// <summary>Cavalete de oficina: segura a moto em pé na garagem, sem piloto.</summary>
        public MeshBuilder Stand()
        {
            MeshBuilder m = new MeshBuilder();
            float y = rr, z = rear;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (shape.RearTyre * 0.5f + 0.085f);
                Pipe(m, 0.014f, Red, P(x, y - 0.02f, z), P(x, y * 0.5f, z - 0.02f), P(x * 1.15f, 0.045f, z - 0.05f), P(x * 1.1f, 0.05f, z - 0.34f), P(0f, 0.055f, z - 0.46f));
                Rod(m, P(x * 1.15f - 0.02f, 0.035f, z - 0.05f), P(x * 1.15f + 0.02f, 0.035f, z - 0.05f), 0.035f, 0.035f, Rubber);
                Rod(m, P(x, y - 0.02f, z), P(x * 0.85f, y - 0.02f, z), 0.018f, 0.018f, Steel);
            }
            Pipe(m, 0.013f, Red, P(0f, 0.055f, z - 0.45f), P(0f, 0.20f, z - 0.62f), P(0f, 0.34f, z - 0.74f));
            Rod(m, P(0f, 0.30f, z - 0.705f), P(0f, 0.36f, z - 0.76f), 0.019f, 0.019f, Rubber);
            return m.Smoothed(40f);
        }

        /// <summary>Dobra de um membro: ponto onde as duas partes se encontram, empurrado para "way".</summary>
        static Vector3 Bend(Vector3 a, Vector3 b, float l0, float l1, Vector3 way)
        {
            Vector3 d = b - a;
            float n = Mathf.Min(d.magnitude, l0 + l1 - 0.002f);
            Vector3 u = d.normalized;
            float along = (l0 * l0 - l1 * l1 + n * n) / (2f * n), off = Mathf.Sqrt(Mathf.Max(0f, l0 * l0 - along * along));
            return a + u * along + Vector3.ProjectOnPlane(way, u).normalized * off;
        }

        /// <summary>Piloto de macacão. Com "arms", só os braços, para a câmera de dentro do capacete.</summary>
        public MeshBuilder Rider(bool arms)
        {
            MeshBuilder m = new MeshBuilder();
            Vector3 hip = shape.Hip, head = shape.Head, neck = head + P(0f, sport ? -0.105f : -0.130f, sport ? -0.105f : -0.040f), chest = Vector3.Lerp(hip, neck, 0.74f) + P(0f, sport ? 0.035f : 0.0f, sport ? -0.02f : -0.03f);
            Vector3 waist = Vector3.Lerp(hip, neck, 0.34f) + P(0f, sport ? 0.05f : 0.01f, sport ? -0.03f : -0.04f);
            int n = N(18, 8);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 shoulder = Vector3.Lerp(chest, neck, 0.42f) + P(s * 0.185f, -0.01f, 0.01f), hand = P(s * shape.Hand.x, shape.Hand.y, shape.Hand.z), wrist = hand + P(-s * 0.005f, 0.030f, -0.075f);
                Vector3 elbow = Bend(shoulder, wrist, 0.295f, 0.27f, P(s * 1f, sport ? -0.35f : 0.25f, -0.25f));
                // De dentro do capacete só os antebraços entram na tela, vindo de baixo e dos lados.
                if (arms)
                {
                    Vector3 back = Vector3.Lerp(wrist, elbow, 0.9f) + P(s * 0.04f, -0.05f, -0.02f), far = back + (back - wrist) * 0.9f + P(s * 0.10f, -0.10f, 0f);
                    Limb(m, new[] { far, back, Vector3.Lerp(back, wrist, 0.5f), wrist }, new[] { 0.055f, 0.052f, 0.048f, 0.034f }, new[] { 0.057f, 0.054f, 0.048f, 0.032f }, N(14, 7), q => q > 0.80f && q < 0.90f ? White : Suit);
                }
                else Limb(m, new[] { shoulder, Vector3.Lerp(shoulder, elbow, 0.45f), elbow, Vector3.Lerp(elbow, wrist, 0.4f), wrist }, new[] { 0.068f, 0.060f, 0.050f, 0.050f, 0.034f }, new[] { 0.070f, 0.062f, 0.052f, 0.050f, 0.032f }, N(14, 7), t => t > 0.42f && t < 0.58f ? Plastic : t < 0.30f ? White : Suit);
                // Luva fechada na manopla: palma, quatro dedos e polegar.
                Limb(m, new[] { wrist + (wrist - hand) * 0.35f, wrist, hand + P(0f, 0.026f, -0.014f) }, new[] { 0.042f, 0.040f, 0.046f }, new[] { 0.038f, 0.030f, 0.020f }, N(12, 6), Cloth);
                if (fine)
                {
                    for (int f = 0; f < 4; f++)
                    {
                        Vector3 k = hand + P(s * (0.036f - f * 0.024f), 0.024f, 0.006f);
                        Pipe(m, 0.0115f, f % 2 == 0 ? Cloth : Plastic, k, k + P(0f, 0.002f, 0.026f), k + P(0f, -0.030f, 0.030f), k + P(0f, -0.046f, 0.006f));
                    }
                    Pipe(m, 0.0115f, Cloth, hand + P(-s * 0.050f, 0.018f, -0.016f), hand + P(-s * 0.062f, -0.008f, 0.000f), hand + P(-s * 0.050f, -0.026f, 0.010f));
                }
                if (arms) continue;
                Ball(m, shoulder, P(0.080f, 0.072f, 0.078f), Suit);
                Ball(m, elbow, P(0.054f, 0.054f, 0.054f), Plastic);

                // Perna: coxa encostada no tanque, joelheira, canela e bota.
                Vector3 joint = hip + P(s * 0.088f, -0.015f, 0.02f), peg = P(s * shape.Peg.x, shape.Peg.y, shape.Peg.z), ankle = peg + P(s * 0.012f, 0.100f, -0.085f);
                Vector3 knee = Bend(joint, ankle, 0.425f, 0.425f, P(s * (sport ? 0.42f : 0.30f), sport ? 0.35f : 0.25f, 1f));
                knee.x = s * Mathf.Max(Mathf.Abs(knee.x), sport ? 0.215f : 0.225f);
                Limb(m, new[] { joint, Vector3.Lerp(joint, knee, 0.45f) + Vector3.up * 0.008f, knee }, new[] { 0.092f, 0.080f, 0.060f }, new[] { 0.096f, 0.082f, 0.062f }, N(16, 8), t => t > 0.5f && t < 0.66f ? White : Suit);
                Limb(m, new[] { knee, Vector3.Lerp(knee, ankle, 0.35f) + P(0f, 0f, -0.016f), Vector3.Lerp(knee, ankle, 0.62f) + P(0f, 0f, -0.010f) }, new[] { 0.058f, 0.056f, 0.047f }, new[] { 0.060f, 0.060f, 0.050f }, N(14, 7), Suit);
                Ball(m, knee + P(0f, 0.005f, 0.012f), P(0.060f, 0.062f, 0.060f), Plastic);
                Vector3 cuff = Vector3.Lerp(knee, ankle, 0.52f) + P(0f, 0f, -0.012f);
                Limb(m, new[] { cuff, Vector3.Lerp(cuff, ankle, 0.6f), ankle + P(0f, 0.01f, 0f), ankle + P(0f, -0.045f, 0.020f) }, new[] { 0.056f, 0.050f, 0.043f, 0.042f }, new[] { 0.060f, 0.052f, 0.050f, 0.052f }, N(14, 7), t => t > 0.35f && t < 0.55f ? White : Plastic);
                float tip = sport ? -0.030f : -0.012f;
                Limb(m, new[] { ankle + P(0f, -0.050f, -0.055f), ankle + P(0f, -0.052f, 0.010f), ankle + P(0f, -0.058f, 0.090f), ankle + P(0f, -0.066f + tip * 0.3f, 0.165f), ankle + P(0f, -0.070f + tip * 0.5f, 0.200f) }, new[] { 0.030f, 0.040f, 0.043f, 0.040f, 0.020f }, new[] { 0.034f, 0.044f, 0.036f, 0.026f, 0.014f }, N(14, 7), Plastic);
            }
            if (arms) return m.Smoothed(45f);

            // Tronco: quadril, cintura, peito e pescoço.
            Limb(m, new[] { hip + P(0f, -0.075f, sport ? -0.01f : 0f), hip, waist, chest, Vector3.Lerp(chest, neck, 0.62f), neck }, new[] { 0.10f, 0.165f, 0.155f, 0.192f, 0.150f, 0.072f }, new[] { 0.09f, 0.128f, 0.116f, 0.132f, 0.108f, 0.068f }, N(24, 10), t => t < 0.30f ? Suit : t < 0.38f ? Plastic : t < 0.78f ? Suit : White);
            Rod(m, neck - P(0f, 0.03f, 0f), neck + P(0f, 0.05f, sport ? 0.05f : 0.02f), 0.070f, 0.062f, Suit);
            if (sport) Ball(m, Vector3.Lerp(chest, neck, 0.55f) + P(0f, 0.100f, -0.075f), P(0.085f, 0.062f, 0.135f), White);
            else Ball(m, Vector3.Lerp(chest, neck, 0.2f) + P(0f, 0.02f, -0.125f), P(0.115f, 0.155f, 0.060f), Plastic); // mochila de água
            if (fine)
            {
                // Número nas costas.
                Vector3 back = sport ? Vector3.Lerp(waist, chest, 0.72f) : Vector3.Lerp(chest, neck, 0.2f) + P(0f, 0.02f, -0.186f), over = sport ? (chest - waist).normalized : Vector3.up, outward = Vector3.Cross(over, Vector3.right).normalized;
                if (outward.z > 0f || sport && outward.y < 0f) outward = outward * -1f;
                float off = sport ? 0.128f : 0.002f;
                m.Uv = new Vector2(0f, CarMeshes.Paint);
                StrokeText.Write(m, look.Number.ToString(), (x, y) => back + Vector3.right * x + over * y + outward * (off - 1.5f * x * x * (sport ? 1f : 2.2f)), 0.0155f, new Color(0.88f, 0.88f, 0.86f, 1f), 2f, 5);
            }
            Helmet(m, head);
            return m.Smoothed(45f);
        }

        void Helmet(MeshBuilder m, Vector3 c)
        {
            // Casco: a viseira é um recorte da mesma superfície, um pouco para fora.
            int across = N(40, 14), rows = N(26, 9);
            float nod = sport ? 0.12f : 0.06f;
            Func<float, float, float, Vector3> at = (a, b, grow) =>
            {
                float y = Mathf.Sin(b), q = Mathf.Cos(b), x = Mathf.Sin(a) * q, z = Mathf.Cos(a) * q;
                float chin = y < 0f && z > 0f ? 1f + 0.16f * z * Mathf.Min(1f, -y * 2.2f) : 1f, back = z < 0f ? 1.06f : 1f;
                Vector3 p = P(x * (0.122f + grow), y * (0.142f + grow) * (y < 0f ? 0.94f : 1f), z * (0.142f + grow) * chin * back);
                return c + P(p.x, p.y * Mathf.Cos(nod) - p.z * Mathf.Sin(nod), p.z * Mathf.Cos(nod) + p.y * Mathf.Sin(nod));
            };
            for (int i = 0; i < across; i++)
                for (int k = 0; k < rows; k++)
                {
                    float a0 = (i / (float)across - 0.5f) * 2f * Mathf.PI, a1 = ((i + 1f) / across - 0.5f) * 2f * Mathf.PI;
                    float b0 = Mathf.Lerp(-1.25f, 1.5708f, k / (float)rows), b1 = Mathf.Lerp(-1.25f, 1.5708f, (k + 1f) / rows), a = (a0 + a1) * 0.5f, b = (b0 + b1) * 0.5f;
                    float open = sport ? 1.28f : 1.20f;
                    bool visor = Mathf.Abs(a) < open && b > -0.20f - 0.06f * Mathf.Cos(a) && b < 0.44f;
                    float grow = visor ? 0.0035f : 0f;
                    int skin = visor ? Glass : b < -0.85f ? Plastic : Mathf.Abs(Mathf.Abs(a) - 2.1f) < 0.26f && b > -0.3f || Mathf.Abs(a) < 0.5f && b > 0.60f ? White : Painted;
                    Vector3 p0 = at(a0, b0, grow), p1 = at(a1, b0, grow), p2 = at(a1, b1, grow), p3 = at(a0, b1, grow);
                    m.Facing(p0, p1, p2, p3, (p0 + p2) * 0.5f - c, Use(m, skin));
                }
            if (sport)
                // Aba de ar atrás.
                Sheet(m, (u, v) => c + P(v * 0.060f, 0.108f - 0.070f * u - 0.02f * v * v, -0.118f - 0.060f * u), N(5, 2), N(8, 3), 0.008f, Painted);
            else
            {
                // Pala de terra e queixeira saliente.
                Sheet(m, (u, v) => c + P(v * Mathf.Lerp(0.100f, 0.080f, u), 0.112f + 0.016f * Mathf.Sin(u * 2.6f) - 0.022f * u - 0.030f * v * v, 0.055f + 0.145f * u), N(8, 3), N(8, 3), 0.005f, Painted);
                Limb(m, new[] { c + P(-0.085f, -0.075f, 0.105f), c + P(0f, -0.085f, 0.172f), c + P(0.085f, -0.075f, 0.105f) }, new[] { 0.022f, 0.026f, 0.022f }, new[] { 0.026f, 0.030f, 0.026f }, N(10, 5), Plastic);
            }
        }
    }
}
