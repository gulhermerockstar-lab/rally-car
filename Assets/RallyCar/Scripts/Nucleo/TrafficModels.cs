using System;
using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Veículos prontos do trânsito, lidos de Resources/Transito/(nome).bytes. Quem prepara os arquivos é Ferramentas/transito.py:
    /// cada um traz as próprias cores e materiais, a carroceria, uma roda da frente e uma de trás, a versão para longe e as luzes do teto.
    /// </summary>
    public class TrafficModels
    {
        /// <summary>Quem lê o arquivo. O jogo usa Resources; os testes, o disco.</summary>
        public static Func<string, byte[]> Read = n => null;

        public MeshBuilder Body, Front, Rear, Far, BeaconLeft, BeaconRight;
        /// <summary>Medidas em metros: para-choques, meia largura, teto, assoalho e linha das janelas.</summary>
        public float Nose, Tail, Wide, Top, Floor, Belt;
        /// <summary>Lugar das rodas da direita (x e z), raio e largura.</summary>
        public float FrontX, FrontZ, RearX, RearZ, FrontRadius, RearRadius, FrontWidth, RearWidth;

        struct Ink { public Vector2 Uv; public Color Color; }

        /// <summary>null se o arquivo não existir.</summary>
        public static TrafficModels Load(string name)
        {
            byte[] b = Read(name);
            if (b == null || b.Length < 64) return null;
            Ink[] inks = new Ink[b[0]];
            int at = 1;
            for (int i = 0; i < inks.Length; i++, at += 5) inks[i] = new Ink { Uv = new Vector2(b[at], b[at + 1]), Color = new Color(b[at + 2] / 255f, b[at + 3] / 255f, b[at + 4] / 255f, 1f) };
            float[] f = new float[14];
            for (int i = 0; i < f.Length; i++, at += 4) f[i] = BitConverter.ToSingle(b, at);
            return new TrafficModels
            {
                Nose = f[0], Tail = f[1], Wide = f[2], Top = f[3], Floor = f[4], Belt = f[5], FrontX = f[6], FrontZ = f[7], RearX = f[8], RearZ = f[9],
                FrontRadius = f[10], RearRadius = f[11], FrontWidth = f[12], RearWidth = f[13],
                Body = Parse(b, ref at, inks), Front = Parse(b, ref at, inks), Rear = Parse(b, ref at, inks), Far = Parse(b, ref at, inks), BeaconLeft = Parse(b, ref at, inks), BeaconRight = Parse(b, ref at, inks)
            };
        }

        static MeshBuilder Parse(byte[] b, ref int at, Ink[] inks)
        {
            MeshBuilder m = new MeshBuilder();
            int n = BitConverter.ToInt32(b, at), t = BitConverter.ToInt32(b, at + 4), p = at + 8, d = p + n * 6, c = d + n * 3, x = c + n;
            for (int i = 0; i < n; i++)
            {
                Ink ink = inks[b[c + i]];
                Vector3 v = new Vector3(BitConverter.ToInt16(b, p + i * 6), BitConverter.ToInt16(b, p + i * 6 + 2), BitConverter.ToInt16(b, p + i * 6 + 4)) * 0.0002f;
                m.Vertex(v, new Vector3((sbyte)b[d + i * 3], (sbyte)b[d + i * 3 + 1], (sbyte)b[d + i * 3 + 2]).normalized, ink.Uv, ink.Color);
            }
            for (int i = 0; i < t; i++) m.Triangles.Add(BitConverter.ToUInt16(b, x + i * 2));
            at = x + t * 2;
            return m;
        }

        /// <summary>A roda do outro lado: a mesma, girada meia volta.</summary>
        public static MeshBuilder Turned(MeshBuilder wheel)
        {
            MeshBuilder m = wheel.Copy();
            for (int i = 0; i < m.Vertices.Count; i++)
            {
                Vector3 v = m.Vertices[i], n = m.Normals[i];
                m.Vertices[i] = new Vector3(-v.x, v.y, -v.z);
                m.Normals[i] = new Vector3(-n.x, n.y, -n.z);
            }
            return m;
        }

        /// <summary>Divide os lados compridos ao meio até caberem em "most" metros: chapa grande também precisa de pontos para amassar.</summary>
        public static MeshBuilder Divided(MeshBuilder from, float most)
        {
            MeshBuilder m = from.Copy();
            float limit = most * most;
            Dictionary<long, int> halves = new Dictionary<long, int>();
            List<int> now = new List<int>(m.Triangles), next = new List<int>();
            m.Triangles.Clear();
            for (int pass = 0; pass < 5 && now.Count > 0; pass++)
            {
                // O critério é só o tamanho do lado: os dois triângulos que o dividem cortam no mesmo lugar e não abre fresta.
                next.Clear();
                for (int t = 0; t < now.Count; t += 3)
                {
                    int a = now[t], b = now[t + 1], c = now[t + 2];
                    bool ab = Long(m, a, b, limit), bc = Long(m, b, c, limit), ca = Long(m, c, a, limit);
                    if (!ab && !bc && !ca || pass == 4) { Tri(m.Triangles, a, b, c); continue; }
                    // Gira até o lado cortado (ou o não cortado) ficar na posição esperada.
                    int cuts = (ab ? 1 : 0) + (bc ? 1 : 0) + (ca ? 1 : 0);
                    while (cuts == 1 && !ab || cuts == 2 && ca) { int o = a; a = b; b = c; c = o; bool q = ab; ab = bc; bc = ca; ca = q; }
                    int u = Half(m, halves, a, b), v = cuts > 1 ? Half(m, halves, b, c) : 0, w = cuts > 2 ? Half(m, halves, c, a) : 0;
                    if (cuts == 1) { Tri(next, a, u, c); Tri(next, u, b, c); }
                    else if (cuts == 2) { Tri(next, a, u, c); Tri(next, u, v, c); Tri(next, u, b, v); }
                    else { Tri(next, a, u, w); Tri(next, u, b, v); Tri(next, w, v, c); Tri(next, u, v, w); }
                }
                List<int> swap = now; now = next; next = swap;
            }
            return m;
        }

        static bool Long(MeshBuilder m, int a, int b, float limit) { return (m.Vertices[a] - m.Vertices[b]).sqrMagnitude > limit; }
        static void Tri(List<int> l, int a, int b, int c) { l.Add(a); l.Add(b); l.Add(c); }
        static int Half(MeshBuilder m, Dictionary<long, int> halves, int a, int b)
        {
            long key = a < b ? (long)a << 32 | (uint)b : (long)b << 32 | (uint)a;
            int at;
            if (halves.TryGetValue(key, out at)) return at;
            at = m.Vertex((m.Vertices[a] + m.Vertices[b]) * 0.5f, (m.Normals[a] + m.Normals[b]).normalized, (m.Uvs[a] + m.Uvs[b]) * 0.5f, Color.Lerp(m.Colors[a], m.Colors[b], 0.5f));
            halves[key] = at;
            return at;
        }

        // ------------------------------------------------------------ setas
        /// <summary>
        /// Luzes de seta de um lado, recortadas da ponta de fora dos faróis e das lanternas que o carro já tem e um fio à frente deles.
        /// Serve para qualquer carroceria; só aparece enquanto pisca.
        /// </summary>
        public static MeshBuilder Signals(MeshBuilder body, int side)
        {
            MeshBuilder m = new MeshBuilder();
            Color glow = new Color(0.55f, 0.5f, 0f, 1f);
            for (int lamp = 4; lamp <= 5; lamp++)
            {
                float outer = 0f, inner = 99f;
                for (int i = 0; i < body.Vertices.Count; i++)
                {
                    if (Mathf.Abs(body.Uvs[i].y - lamp) > 0.5f || body.Vertices[i].x * side < 0.3f) continue;
                    outer = Mathf.Max(outer, body.Vertices[i].x * side);
                    inner = Mathf.Min(inner, body.Vertices[i].x * side);
                }
                if (outer <= 0f) continue;
                float cut = outer - Mathf.Clamp((outer - inner) * 0.34f, 0.05f, 0.15f);
                for (int t = 0; t < body.Triangles.Count; t += 3)
                {
                    int a = body.Triangles[t];
                    if (Mathf.Abs(body.Uvs[a].y - lamp) > 0.5f || body.Vertices[a].x * side < 0.2f) continue;
                    // Recorta o triângulo pelo plano "cut": sobram no máximo quatro pontos.
                    int first = -1, last = -1;
                    for (int k = 0; k < 3; k++)
                    {
                        int i = body.Triangles[t + k], j = body.Triangles[t + (k + 1) % 3];
                        Vector3 p = body.Vertices[i], q = body.Vertices[j], n = body.Normals[i];
                        float u = p.x * side - cut, v = q.x * side - cut;
                        if (u >= 0f) Fan(m, p + n * 0.008f, n, glow, ref first, ref last);
                        if (u >= 0f != v >= 0f) { Vector3 o = Vector3.Lerp(n, body.Normals[j], u / (u - v)).normalized; Fan(m, Vector3.Lerp(p, q, u / (u - v)) + o * 0.008f, o, glow, ref first, ref last); }
                    }
                }
            }
            return m;
        }

        static void Fan(MeshBuilder m, Vector3 p, Vector3 n, Color c, ref int first, ref int last)
        {
            int i = m.Vertex(p, n, new Vector2(1f, CarMeshes.HeadLight), c);
            if (first < 0) { first = i; return; }
            if (last >= 0) Tri(m.Triangles, first, last, i);
            last = i;
        }

        /// <summary>Ficha só com o que o amassado lê: onde fica a cabine e a altura da cintura.</summary>
        public CarSpec Shell(string key)
        {
            float hood = Mathf.Min(Nose - 0.3f, FrontZ);
            return new CarSpec
            {
                Key = key, Name = key, WheelRadius = FrontRadius, HalfTrack = FrontX, FrontAxle = FrontZ, RearAxle = RearZ,
                Keys = new[] { new[] { Tail, Floor, Belt, Wide }, new[] { Nose, Floor, Belt, Wide } },
                Cabin = new[] { hood, Tail + 0.4f, Wide, hood - 0.6f, Tail + 0.6f, Wide, Belt, Top }
            };
        }
    }
}
