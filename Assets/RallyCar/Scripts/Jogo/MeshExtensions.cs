using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    public static class MeshExtensions
    {
        static readonly List<Color32> Colors = new List<Color32>();

        /// <summary>Converte os dados gerados por código em uma malha da Unity.</summary>
        public static Mesh ToMesh(this MeshBuilder data, string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            data.Fill(m);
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
            if (data.Ids.Count == data.Vertices.Count && data.Ids.Count > 0) m.SetUVs(1, data.Ids);
            // 8 bits por canal: um quarto da memória de cores em ponto flutuante.
            Colors.Clear();
            for (int i = 0; i < data.Colors.Count; i++) Colors.Add(data.Colors[i]);
            m.SetColors(Colors);
            m.SetTriangles(data.Triangles, 0);
            m.RecalculateBounds();
        }
    }
}
