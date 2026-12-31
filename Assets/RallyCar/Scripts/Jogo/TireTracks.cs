using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Item 2: rastros de pneu com mapa de normais. É uma fita circular de quadros colada no chão;
    /// os mais antigos somem aos poucos e são reaproveitados.
    /// </summary>
    public class TireTracks : MonoBehaviour
    {
        const float Step = 0.55f, HalfWidth = 0.125f;

        CarController car;
        Mesh mesh;
        int perWheel;
        Vector3[] vertices, normals;
        Vector4[] tangents;
        Vector2[] uvs;
        Color32[] colors;
        readonly int[] next = new int[4];
        readonly bool[] linked = new bool[4];
        readonly Vector3[] lastPoint = new Vector3[4], lastLeft = new Vector3[4], lastRight = new Vector3[4];
        readonly float[] lastAlpha = new float[4], length = new float[4];
        bool dirty;

        public void Setup(CarController target, Material material, int segmentsPerWheel)
        {
            car = target;
            perWheel = segmentsPerWheel;
            int quads = perWheel * 4;
            vertices = new Vector3[quads * 4];
            normals = new Vector3[quads * 4];
            tangents = new Vector4[quads * 4];
            uvs = new Vector2[quads * 4];
            colors = new Color32[quads * 4];
            int[] triangles = new int[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            for (int i = 0; i < vertices.Length; i++) normals[i] = Vector3.up;
            mesh = new Mesh();
            mesh.name = "Rastros";
            mesh.MarkDynamic();
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(340f, 0f, 125f), Vector3.one * 3000f);
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy() { if (mesh != null) Destroy(mesh); }

        /// <summary>Interrompe a fita, por exemplo quando o carro é recolocado na pista.</summary>
        public void Break() { for (int i = 0; i < 4; i++) linked[i] = false; }

        void LateUpdate()
        {
            if (car == null) return;
            for (int i = 0; i < 4; i++) Wheel(i);
            if (!dirty) return;
            dirty = false;
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.uv = uvs;
            mesh.colors32 = colors;
        }

        void Wheel(int i)
        {
            CarController.WheelState s = car.States[i];
            if (!s.Grounded) { linked[i] = false; return; }
            Vector3 point = s.Point + s.Normal * 0.025f;
            if (!linked[i])
            {
                linked[i] = true;
                lastPoint[i] = point;
                lastAlpha[i] = 0f;
                Edge(i, point, car.transform.forward, s.Normal);
                return;
            }
            Vector3 move = point - lastPoint[i];
            float d = move.magnitude;
            if (d < Step) return;
            if (d > 6f) { linked[i] = false; return; }

            Vector3 left = lastLeft[i], right = lastRight[i];
            Edge(i, point, move, s.Normal);
            // No gelo a marca é só um risco; na neve funda é bem marcada.
            float alpha = s.Surface == Surface.Ice ? 0.22f + Mathf.Clamp01(s.Slide / 8f) * 0.3f : s.Surface == Surface.DeepSnow ? 1f : 0.62f + Mathf.Clamp01(s.Slide / 6f) * 0.38f;
            int quad = i * perWheel + next[i], v = quad * 4;
            vertices[v] = left; vertices[v + 1] = right; vertices[v + 2] = lastLeft[i]; vertices[v + 3] = lastRight[i];
            Vector3 across = (lastRight[i] - lastLeft[i]).normalized;
            for (int k = 0; k < 4; k++)
            {
                normals[v + k] = s.Normal;
                tangents[v + k] = new Vector4(across.x, across.y, across.z, 1f);
            }
            uvs[v] = new Vector2(0f, length[i]); uvs[v + 1] = new Vector2(1f, length[i]);
            length[i] += d;
            uvs[v + 2] = new Vector2(0f, length[i]); uvs[v + 3] = new Vector2(1f, length[i]);
            if (length[i] > 500f) length[i] -= 500f;
            Tint(v, lastAlpha[i]); Tint(v + 1, lastAlpha[i]); Tint(v + 2, alpha); Tint(v + 3, alpha);
            lastAlpha[i] = alpha;
            lastPoint[i] = point;
            next[i] = (next[i] + 1) % perWheel;

            // Os próximos a serem reaproveitados vão sumindo.
            int tail = Mathf.Min(24, perWheel / 4);
            for (int k = 0; k < tail; k++)
            {
                int q = (i * perWheel + (next[i] + k) % perWheel) * 4;
                byte limit = (byte)(255 * (k + 1) / (tail + 1));
                for (int c = 0; c < 4; c++) if (colors[q + c].a > limit) colors[q + c].a = limit;
            }
            dirty = true;
        }

        void Edge(int i, Vector3 point, Vector3 direction, Vector3 normal)
        {
            Vector3 across = Vector3.Cross(normal, direction).normalized * HalfWidth;
            lastLeft[i] = point - across;
            lastRight[i] = point + across;
        }

        void Tint(int v, float alpha) { colors[v] = new Color32(255, 255, 255, (byte)(255f * alpha)); }
    }
}
