using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Peças que se soltam de um modelo de carro (Panels): quais pontos da malha são de cada uma e a malha pronta para voar.
    /// Calculado uma vez por modelo, ao vestir o carro na tela de carregamento, e dividido entre carros iguais.
    /// </summary>
    public class LooseParts
    {
        public sbyte[] Near, Far;
        /// <summary>Uma malha por peça, com a origem no meio dela; nulo se o carro não tem.</summary>
        public readonly Mesh[] Meshes = new Mesh[Panels.Count];
        public readonly Vector3[] Centers = new Vector3[Panels.Count];

        static readonly Dictionary<Mesh, LooseParts> known = new Dictionary<Mesh, LooseParts>();
        static readonly List<Mesh> old = new List<Mesh>();

        public static LooseParts Of(Mesh near, Mesh far, CarSpec spec)
        {
            LooseParts p;
            if (known.TryGetValue(near, out p)) return p;
            // Modelos que o CarModels já apagou levam as peças junto.
            old.Clear();
            foreach (KeyValuePair<Mesh, LooseParts> k in known) if (k.Key == null) old.Add(k.Key);
            foreach (Mesh m in old) { foreach (Mesh piece in known[m].Meshes) if (piece != null) Object.Destroy(piece); known.Remove(m); }
            known[near] = p = new LooseParts(near, far, spec);
            return p;
        }

        LooseParts(Mesh near, Mesh far, CarSpec spec)
        {
            Vector3[] points = near.vertices, normals = near.normals;
            int[] faces = near.triangles;
            Near = Panels.Map(points, faces, spec);
            Far = Panels.Map(far.vertices, far.triangles, spec);
            Vector2[] uv = near.uv;
            Color32[] colors = near.colors32;
            int[] to = new int[points.Length];
            for (int part = 0; part < Panels.Count; part++)
            {
                List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
                List<Vector2> u = new List<Vector2>();
                List<Vector4> rest = new List<Vector4>();
                List<Color32> c = new List<Color32>();
                List<int> t = new List<int>();
                Vector3 low = Vector3.zero, high = Vector3.zero;
                for (int i = 0; i < points.Length; i++)
                {
                    if (Near[i] != part) continue;
                    low = v.Count == 0 ? points[i] : Vector3.Min(low, points[i]);
                    high = v.Count == 0 ? points[i] : Vector3.Max(high, points[i]);
                    to[i] = v.Count;
                    v.Add(points[i]); n.Add(normals[i]); u.Add(uv[i]); c.Add(colors[i]);
                    // O shader do carro desenha pela posição de fábrica: a peça solta continua com a pintura que tinha.
                    rest.Add(new Vector4(points[i].x, points[i].y, points[i].z, 2.25f));
                }
                if (v.Count == 0) continue;
                Vector3 center = Centers[part] = (low + high) * 0.5f;
                for (int i = 0; i < v.Count; i++) v[i] -= center;
                for (int f = 0; f < faces.Length; f += 3) if (Near[faces[f]] == part && Near[faces[f + 1]] == part && Near[faces[f + 2]] == part) { t.Add(to[faces[f]]); t.Add(to[faces[f + 1]]); t.Add(to[faces[f + 2]]); }
                Mesh m = Meshes[part] = new Mesh();
                m.name = "Peça solta";
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetUVs(1, rest); m.SetColors(c);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
            }
        }
    }
}
