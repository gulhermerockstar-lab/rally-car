using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Flat-shaded mesh builder. Vertex colour alpha carries smoothness.</summary>
    public class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<int> Triangles = new List<int>();

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            n = n / n.magnitude;
            int i = Vertices.Count;
            Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
            for (int k = 0; k < 3; k++) { Normals.Add(n); Colors.Add(color); Triangles.Add(i + k); }
        }

        /// <summary>Corners in clockwise order as seen from outside.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Triangle(a, b, c, color);
            Triangle(a, c, d, color);
        }

        public int Vertex(Vector3 p, Vector3 n, Color c)
        {
            Vertices.Add(p); Normals.Add(n); Colors.Add(c);
            return Vertices.Count - 1;
        }

        public void Box(Vector3 center, Vector3 size, Color color) { Box(center, size, Vector3.right, Vector3.up, Vector3.forward, color); }

        public void Box(Vector3 center, Vector3 size, Vector3 right, Vector3 up, Vector3 forward, Color color)
        {
            Vector3 x = right * (size.x * 0.5f), y = up * (size.y * 0.5f), z = forward * (size.z * 0.5f);
            Hexahedron(center - x - y - z, center + x - y - z, center + x - y + z, center - x - y + z,
                       center - x + y - z, center + x + y - z, center + x + y + z, center - x + y + z, color);
        }

        /// <summary>Bottom ring a,b,c,d and top ring e,f,g,h, both counted: back-left, back-right, front-right, front-left.</summary>
        public void Hexahedron(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 e, Vector3 f, Vector3 g, Vector3 h, Color color)
        {
            Quad(e, h, g, f, color); // top
            Quad(a, b, c, d, color); // bottom
            Quad(a, e, f, b, color); // back
            Quad(d, c, g, h, color); // front
            Quad(a, d, h, e, color); // left
            Quad(b, f, g, c, color); // right
        }

        /// <summary>Tapered cylinder between two points. A radius of zero makes a cone.</summary>
        public void Cylinder(Vector3 from, Vector3 to, float r0, float r1, int sides, Color side, Color cap)
        {
            Vector3 axis = (to - from) / (to - from).magnitude;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right);
            u = u / u.magnitude;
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
    }
}
