using System.Collections.Generic;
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
            Mesh m = data.ToMesh(name);
            if (Application.isPlaying) m.UploadMeshData(true);
            return m;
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
