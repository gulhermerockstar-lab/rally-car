using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    public static class MeshExtensions
    {
        static readonly List<Vector2> None = new List<Vector2>();
        static readonly List<Color32> Colors = new List<Color32>();

        /// <summary>Converte os dados gerados por código em uma malha da Unity.</summary>
        public static Mesh ToMesh(this MeshBuilder data, string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            data.Fill(m);
            return m;
        }

        /// <summary>
        /// Malha que não muda mais: depois de ir para a placa de vídeo, a cópia da memória é apagada. Não serve para quem lê os
        /// vértices depois (as de CarModels, que amassam e se soltam) nem para quem é preenchida de novo.
        /// </summary>
        public static Mesh ToSealed(this MeshBuilder data, string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            data.Pack(m);
            if (Application.isPlaying) m.UploadMeshData(true);
            return m;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Solid { public Vector3 Position; public short X, Y, Z, W; public Color32 Color; }
        [StructLayout(LayoutKind.Sequential)]
        struct Small { public ushort U, V, Id, None; }
        [StructLayout(LayoutKind.Sequential)]
        struct Large { public Vector2 Uv, Id; }

        static Solid[] solids = new Solid[0];
        static Small[] smalls = new Small[0];
        static Large[] larges = new Large[0];
        static readonly VertexAttributeDescriptor[] Half = Layout(VertexAttributeFormat.Float16), Whole = Layout(VertexAttributeFormat.Float32);

        static VertexAttributeDescriptor[] Layout(VertexAttributeFormat uv)
        {
            return new[]
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3, 0), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4, 0),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4, 0),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, uv, 2, 1), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, uv, 2, 1)
            };
        }

        static short Short(float v) { return (short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f); }

        /// <summary>
        /// Como Fill, com 32 bytes por vértice em vez de 44: a cidade do mundo aberto tem dois milhões deles. Coordenada grande ou
        /// número de peça alto demais para meia precisão continua inteiro.
        /// </summary>
        static void Pack(this MeshBuilder data, Mesh m)
        {
            int n = data.Vertices.Count;
            bool ids = data.Ids.Count == n && n > 0, small = true;
            for (int i = 0; i < n && small; i++)
            {
                Vector2 uv = data.Uvs[i];
                small = Mathf.Abs(uv.x) <= 4f && Mathf.Abs(uv.y) <= 4f && (!ids || data.Ids[i].x <= 2048f);
            }
            if (solids.Length < n) solids = new Solid[Mathf.NextPowerOfTwo(n)];
            for (int i = 0; i < n; i++)
            {
                Vector3 o = data.Normals[i];
                solids[i] = new Solid { Position = data.Vertices[i], X = Short(o.x), Y = Short(o.y), Z = Short(o.z), Color = data.Colors[i] };
            }
            m.indexFormat = n > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertexBufferParams(n, small ? Half : Whole);
            m.SetVertexBufferData(solids, 0, 0, n, 0);
            if (small)
            {
                if (smalls.Length < n) smalls = new Small[Mathf.NextPowerOfTwo(n)];
                for (int i = 0; i < n; i++) smalls[i] = new Small { U = Mathf.FloatToHalf(data.Uvs[i].x), V = Mathf.FloatToHalf(data.Uvs[i].y), Id = ids ? Mathf.FloatToHalf(data.Ids[i].x) : (ushort)0 };
                m.SetVertexBufferData(smalls, 0, 0, n, 1);
            }
            else
            {
                if (larges.Length < n) larges = new Large[Mathf.NextPowerOfTwo(n)];
                for (int i = 0; i < n; i++) larges[i] = new Large { Uv = data.Uvs[i], Id = ids ? data.Ids[i] : Vector2.zero };
                m.SetVertexBufferData(larges, 0, 0, n, 1);
            }
            m.SetTriangles(data.Triangles, 0);
            m.RecalculateBounds();
        }

        /// <summary>Com o mapa pronto, as listas de montagem (do tamanho da maior malha) não fazem mais falta.</summary>
        public static void Trim()
        {
            solids = new Solid[0]; smalls = new Small[0]; larges = new Large[0];
            None.Clear(); None.Capacity = 0;
            Colors.Clear(); Colors.Capacity = 0;
        }

        /// <summary>Preenche uma malha que já existe: é assim que os ladrilhos do mundo aberto são reaproveitados.</summary>
        public static void Fill(this MeshBuilder data, Mesh m)
        {
            m.Clear();
            // Índices de 16 bits quando dá: metade da memória.
            m.indexFormat = data.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(data.Vertices);
            m.SetNormals(data.Normals);
            m.SetUVs(0, data.Uvs);
            // O número da peça vai em todas as malhas que não são chão: sem ele, a placa de vídeo leria lixo no lugar e esticaria triângulos pelo mapa.
            if (data.Ids.Count == data.Vertices.Count && data.Ids.Count > 0) m.SetUVs(1, data.Ids);
            else if (!data.Floor)
            {
                while (None.Count < data.Vertices.Count) None.Add(Vector2.zero);
                m.SetUVs(1, None, 0, data.Vertices.Count);
            }
            // 8 bits por canal: um quarto da memória de cores em ponto flutuante.
            Colors.Clear();
            for (int i = 0; i < data.Colors.Count; i++) Colors.Add(data.Colors[i]);
            m.SetColors(Colors);
            m.SetTriangles(data.Triangles, 0);
            m.RecalculateBounds();
        }
    }
}
