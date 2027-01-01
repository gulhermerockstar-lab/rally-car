using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Montador de malhas em listas. Não depende do Editor nem da cena, por isso pode ser testado fora da Unity.
    /// Convenção: quadriláteros em sentido horário vistos de fora (padrão da Unity).
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<int> Triangles = new List<int>();

        /// <summary>UV gravado nos próximos vértices (nos carros guarda "quanto pinta" e "qual material").</summary>
        public Vector2 Uv;

        /// <summary>Número da peça que pode quebrar (Breakable), gravado nos próximos vértices. A lista só existe se algum número foi usado.</summary>
        public int Id;
        public readonly List<Vector2> Ids = new List<Vector2>();

        /// <summary>Terreno ou estrada: o material deles não usa o número da peça.</summary>
        public bool Floor;

        /// <summary>Cópia que pode ser mudada sem estragar o original.</summary>
        public MeshBuilder Copy()
        {
            MeshBuilder m = new MeshBuilder();
            m.Vertices.AddRange(Vertices); m.Normals.AddRange(Normals); m.Uvs.AddRange(Uvs); m.Colors.AddRange(Colors); m.Triangles.AddRange(Triangles);
            return m;
        }

        public void Clear()
        {
            Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Colors.Clear(); Triangles.Clear(); Ids.Clear();
            Id = 0;
        }

        public int Vertex(Vector3 p, Vector3 n, Vector2 uv, Color c)
        {
            if (Id > 0 || Ids.Count > 0)
            {
                while (Ids.Count < Vertices.Count) Ids.Add(Vector2.zero);
                Ids.Add(new Vector2(Id, 0f));
            }
            Vertices.Add(p); Normals.Add(n); Uvs.Add(uv); Colors.Add(c);
            return Vertices.Count - 1;
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-14f) return;
            n = n / n.magnitude;
            int i = Vertex(a, n, Uv, color);
            Vertex(b, n, Uv, color);
            Vertex(c, n, Uv, color);
            Triangles.Add(i); Triangles.Add(i + 1); Triangles.Add(i + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Triangle(a, b, c, color);
            Triangle(a, c, d, color);
        }

        public void Box(Vector3 center, Vector3 size, Color color) { Box(center, size, Vector3.right, Vector3.up, Vector3.forward, color); }

        public void Box(Vector3 center, Vector3 size, Vector3 right, Vector3 up, Vector3 forward, Color color)
        {
            Vector3 x = right * (size.x * 0.5f), y = up * (size.y * 0.5f), z = forward * (size.z * 0.5f);
            Hexahedron(center - x - y - z, center + x - y - z, center + x - y + z, center - x - y + z,
                       center - x + y - z, center + x + y - z, center + x + y + z, center - x + y + z, color);
        }

        /// <summary>Anel de baixo a,b,c,d e de cima e,f,g,h, ambos: trás-esq, trás-dir, frente-dir, frente-esq.</summary>
        public void Hexahedron(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 f, Vector3 g, Vector3 h, Color color)
        {
            Quad(e, h, g, f, color);
            Quad(a, b, c, d, color);
            Quad(a, e, f, b, color);
            Quad(d, c, g, h, color);
            Quad(a, d, h, e, color);
            Quad(b, f, g, c, color);
        }

        /// <summary>Cilindro ou cone entre dois pontos.</summary>
        public void Cylinder(Vector3 from, Vector3 to, float r0, float r1, int sides, Color side, Color cap)
        {
            Vector3 axis = (to - from).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            for (int i = 0; i < sides; i++)
            {
                float t0 = i * 2f * Mathf.PI / sides, t1 = (i + 1) * 2f * Mathf.PI / sides;
                Vector3 d0 = u * Mathf.Cos(t0) + v * Mathf.Sin(t0), d1 = u * Mathf.Cos(t1) + v * Mathf.Sin(t1);
                Triangle(from + d0 * r0, from + d1 * r0, to + d1 * r1, side);
                Triangle(from + d0 * r0, to + d1 * r1, to + d0 * r1, side);
                if (r1 > 0.001f) Triangle(to, to + d0 * r1, to + d1 * r1, cap);
                if (r0 > 0.001f) Triangle(from, from + d1 * r0, from + d0 * r0, cap);
            }
        }

        /// <summary>Quadrilátero virado para "outward", qualquer que seja a ordem dos pontos.</summary>
        public void Facing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color color)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a), outward) >= 0f) Quad(a, b, c, d, color); else Quad(d, c, b, a, color);
        }

        /// <summary>Elipsoide; "square" acima de 1 deixa os lados mais retos.</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int sides, int rings, float square, Color color)
        {
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = Round(r, s, rings, sides, radii, square), b = Round(r + 1, s, rings, sides, radii, square), c = Round(r + 1, s + 1, rings, sides, radii, square), d = Round(r, s + 1, rings, sides, radii, square);
                    Facing(center + a, center + b, center + c, center + d, a + b + c + d, color);
                }
        }

        static Vector3 Round(int r, int s, int rings, int sides, Vector3 radii, float square)
        {
            float v = Mathf.PI * r / rings, u = 2f * Mathf.PI * s / sides, k = 1f / square;
            float x = Mathf.Sin(v) * Mathf.Cos(u), y = Mathf.Cos(v), z = Mathf.Sin(v) * Mathf.Sin(u);
            return new Vector3(Power(x, k) * radii.x, Power(y, k) * radii.y, Power(z, k) * radii.z);
        }

        static float Power(float v, float k) { return Mathf.Abs(v) < 1e-5f ? 0f : Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), k); }

        /// <summary>Tubo que passa pelos pontos (gaiola de proteção, volante).</summary>
        public void Tube(IList<Vector3> path, float radius, int sides, Color color, bool closed)
        {
            int n = path.Count;
            for (int i = 0; i < (closed ? n : n - 1); i++) Cylinder(path[i], path[(i + 1) % n], radius, radius, sides, color, color);
        }

        /// <summary>Acrescenta outra malha girada em Y, escalada e movida.</summary>
        public void Append(MeshBuilder other, Vector3 position, float yawRadians, Vector3 scale, float shade)
        {
            float s = Mathf.Sin(yawRadians), c = Mathf.Cos(yawRadians);
            int start = Vertices.Count;
            for (int i = 0; i < other.Vertices.Count; i++)
            {
                Vector3 p = Vector3.Scale(other.Vertices[i], scale), n = other.Normals[i];
                Color k = other.Colors[i];
                Vertex(position + new Vector3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c), new Vector3(n.x * c + n.z * s, n.y, -n.x * s + n.z * c),
                       other.Uvs[i], new Color(k.r * shade, k.g * shade, k.b * shade, k.a));
            }
            for (int i = 0; i < other.Triangles.Count; i++) Triangles.Add(start + other.Triangles[i]);
        }

        struct Key : System.IEquatable<Key>
        {
            public long P; public int N; public int C;
            public bool Equals(Key o) { return P == o.P && N == o.N && C == o.C; }
            public override int GetHashCode() { unchecked { return (int)(P ^ (P >> 32)) * 397 ^ N * 31 ^ C; } }
        }

        /// <summary>
        /// Suaviza as normais entre faces com menos de "angle" graus entre si e junta os vértices iguais.
        /// É o que faz a lataria parecer curva em vez de facetada.
        /// </summary>
        public MeshBuilder Smoothed(float angle)
        {
            float limit = Mathf.Cos(angle * Mathf.Deg2Rad);
            // Vértices no mesmo lugar em corrente (o seguinte de cada um), e não em uma lista por lugar: no navegador, milhares
            // de listas pequenas enchem uma memória que nunca é devolvida.
            int total = Vertices.Count;
            Dictionary<long, int> places = new Dictionary<long, int>(total / 3);
            int[] first = new int[total], after = new int[total];
            for (int i = total - 1; i >= 0; i--)
            {
                long k = Quantize(Vertices[i], 1000f);
                int head;
                after[i] = places.TryGetValue(k, out head) ? head : -1;
                places[k] = i;
            }
            for (int i = 0; i < total; i++) first[i] = places[Quantize(Vertices[i], 1000f)];
            MeshBuilder m = new MeshBuilder();
            Dictionary<Key, int> welded = new Dictionary<Key, int>();
            int[] map = new int[Vertices.Count];
            for (int i = 0; i < Vertices.Count; i++)
            {
                Vector3 sum = Vector3.zero;
                for (int j = first[i]; j >= 0; j = after[j])
                {
                    if (Vector3.Dot(Normals[i], Normals[j]) < limit) continue;
                    // Peso pela área da face.
                    int t = j - j % 3;
                    sum += Normals[j] * Vector3.Cross(Vertices[t + 1] - Vertices[t], Vertices[t + 2] - Vertices[t]).magnitude;
                }
                Vector3 n = sum.sqrMagnitude > 0f ? sum / sum.magnitude : Normals[i];
                Color c = Colors[i];
                Key key;
                key.P = Quantize(Vertices[i], 1000f);
                key.N = (int)(Quantize(n, 60f) % 1000003L);
                key.C = (int)(c.r * 255f) * 65536 + (int)(c.g * 255f) * 256 + (int)(c.b * 255f) + ((int)(c.a * 63f) << 24) + (int)(Uvs[i].x * 16f) * 7919 + (int)(Uvs[i].y * 16f) * 104729;
                if (Ids.Count > 0) { m.Id = (int)Ids[i].x; key.N ^= m.Id * 7919; }
                int index;
                if (!welded.TryGetValue(key, out index)) welded[key] = index = m.Vertex(Vertices[i], n, Uvs[i], c);
                map[i] = index;
            }
            foreach (int i in Triangles) m.Triangles.Add(map[i]);
            return m;
        }

        /// <summary>
        /// Versão para longe: junta em um ponto só tudo que cai no mesmo cubo de "cell" metros e joga fora os triângulos que
        /// somem com isso. Cada lado da peça guarda a sua normal e a sua cor, para a luz continuar batendo igual.
        /// </summary>
        public MeshBuilder Reduced(float cell)
        {
            Dictionary<long, int> places = new Dictionary<long, int>();
            List<Vector3> sums = new List<Vector3>();
            List<int> counts = new List<int>();
            int[] place = new int[Vertices.Count];
            for (int i = 0; i < Vertices.Count; i++)
            {
                long k = Quantize(Vertices[i], 1f / cell);
                int at;
                if (!places.TryGetValue(k, out at)) { places[k] = at = sums.Count; sums.Add(Vector3.zero); counts.Add(0); }
                place[i] = at;
                sums[at] += Vertices[i];
                counts[at]++;
            }
            MeshBuilder m = new MeshBuilder() { Floor = Floor };
            Dictionary<Key, int> welded = new Dictionary<Key, int>();
            int[] map = new int[Vertices.Count];
            for (int i = 0; i < map.Length; i++) map[i] = -1;
            HashSet<Key> made = new HashSet<Key>();
            for (int t = 0; t + 2 < Triangles.Count; t += 3)
            {
                int a = place[Triangles[t]], b = place[Triangles[t + 1]], c = place[Triangles[t + 2]];
                if (a == b || b == c || a == c) continue;
                Vector3 pa = sums[a] / counts[a], pb = sums[b] / counts[b], pc = sums[c] / counts[c], face = Vector3.Cross(pb - pa, pc - pa);
                if (face.sqrMagnitude < 1e-10f) continue;
                // O mesmo triângulo, começando por qualquer uma das pontas, só entra uma vez.
                int low = Mathf.Min(a, Mathf.Min(b, c));
                Key same;
                same.P = low == a ? (long)b << 32 | (uint)c : low == b ? (long)c << 32 | (uint)a : (long)a << 32 | (uint)b;
                same.N = low;
                same.C = 0;
                if (!made.Add(same)) continue;
                for (int k = 0; k < 3; k++)
                {
                    int i = Triangles[t + k];
                    if (map[i] < 0)
                    {
                        Vector3 n = Normals[i];
                        float x = Mathf.Abs(n.x), y = Mathf.Abs(n.y), z = Mathf.Abs(n.z);
                        Color o = Colors[i];
                        Key key;
                        key.P = place[i];
                        key.N = x >= y && x >= z ? n.x > 0f ? 0 : 1 : y >= z ? n.y > 0f ? 2 : 3 : n.z > 0f ? 4 : 5;
                        key.C = (int)(o.r * 7f) * 64 + (int)(o.g * 7f) * 8 + (int)(o.b * 7f) + Mathf.RoundToInt(Uvs[i].x * 4f) * 4096 + Mathf.RoundToInt(Uvs[i].y * 4f) * 65536;
                        int index;
                        if (!welded.TryGetValue(key, out index))
                        {
                            if (Ids.Count > 0) m.Id = (int)Ids[i].x;
                            welded[key] = index = m.Vertex(sums[place[i]] / counts[place[i]], n, Uvs[i], o);
                        }
                        else m.Normals[index] += n;
                        map[i] = index;
                    }
                    m.Triangles.Add(map[i]);
                }
            }
            for (int i = 0; i < m.Normals.Count; i++) m.Normals[i] = m.Normals[i].sqrMagnitude > 1e-6f ? m.Normals[i].normalized : Vector3.up;
            return m;
        }

        /// <summary>Posição em milímetros empacotada em 63 bits; cobre de -1000 m a +1000 m sem colisão.</summary>
        static long Quantize(Vector3 v, float k)
        {
            long x = Mathf.RoundToInt(v.x * k) + 1000000L, y = Mathf.RoundToInt(v.y * k) + 1000000L, z = Mathf.RoundToInt(v.z * k) + 1000000L;
            return x * 4398046511104L + y * 2097152L + z;
        }
    }
}
