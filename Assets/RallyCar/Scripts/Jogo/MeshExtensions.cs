using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    public static class MeshExtensions
    {
        /// <summary>Converte os dados gerados por código em uma malha da Unity, usando índices de 16 bits quando dá.</summary>
        public static Mesh ToMesh(this MeshBuilder data, string name)
        {
            Mesh m = new Mesh();
            m.name = name;
            m.indexFormat = data.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(data.Vertices);
            m.SetNormals(data.Normals);
            m.SetUVs(0, data.Uvs);
            // 8 bits por canal: um quarto da memória de cores em ponto flutuante.
            Color32[] colors = new Color32[data.Colors.Count];
            for (int i = 0; i < colors.Length; i++) colors[i] = data.Colors[i];
            m.SetColors(colors);
            m.SetTriangles(data.Triangles, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
