using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Rastros de pneu com mapa de normais. É uma fita circular colada no chão, dividida em pedaços:
    /// só o pedaço que está sendo escrito vai para a placa de vídeo, e os mais antigos somem e são reaproveitados.
    /// </summary>
    public class TireTracks : MonoBehaviour
    {
        const float Step = 0.55f;
        const int PerPart = 24, Quads = PerPart * 4;
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex { public Vector3 Position, Normal; public Vector4 Tangent; public Color32 Color; public Vector2 Uv; }

        class Part { public Mesh Mesh; public MeshRenderer Renderer; public readonly Vertex[] Data = new Vertex[Quads * 4]; public bool Dirty, Used; }

        CarController car;
        Part[] parts = new Part[0];
        int perWheel;
        /// <summary>Longe da câmera não vale a pena marcar o chão.</summary>
        public bool Paused;
        readonly int[] next = new int[4];
        readonly bool[] linked = new bool[4];
        readonly Vector3[] lastPoint = new Vector3[4], lastLeft = new Vector3[4], lastRight = new Vector3[4];
        readonly float[] lastAlpha = new float[4], length = new float[4];

        public void Setup(CarController target, Material material, int count)
        {
            car = target;
            perWheel = count * PerPart;
            parts = new Part[count];
            ushort[] triangles = new ushort[Quads * 6];
            for (int i = 0; i < Quads; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = (ushort)v; triangles[t + 1] = (ushort)(v + 2); triangles[t + 2] = (ushort)(v + 1);
                triangles[t + 3] = (ushort)(v + 1); triangles[t + 4] = (ushort)(v + 2); triangles[t + 5] = (ushort)(v + 3);
            }
            VertexAttributeDescriptor[] layout =
            {
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)
            };
            for (int i = 0; i < count; i++)
            {
                Part p = parts[i] = new Part();
                p.Mesh = new Mesh();
                p.Mesh.name = "Rastros";
                p.Mesh.MarkDynamic();
                p.Mesh.SetVertexBufferParams(p.Data.Length, layout);
                p.Mesh.SetIndexBufferParams(triangles.Length, IndexFormat.UInt16);
                p.Mesh.SetIndexBufferData(triangles, 0, 0, triangles.Length, Quiet);
                p.Mesh.SetSubMesh(0, new SubMeshDescriptor(0, triangles.Length), Quiet);
                GameObject o = new GameObject("Pedaco");
                o.transform.SetParent(transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                p.Renderer = o.AddComponent<MeshRenderer>();
                p.Renderer.sharedMaterial = material;
                p.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                p.Renderer.lightProbeUsage = LightProbeUsage.Off;
                p.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                p.Renderer.enabled = false;
            }
        }

        void OnDestroy() { foreach (Part p in parts) if (p.Mesh != null) Destroy(p.Mesh); }

        /// <summary>Interrompe a fita, por exemplo quando o carro é recolocado na pista.</summary>
        public void Break() { for (int i = 0; i < 4; i++) linked[i] = false; }

        readonly Color32[] tints = new Color32[(int)Surface.Sand + 1];

        /// <summary>Troca de mapa: apaga tudo e escolhe a cor da marca em cada piso.</summary>
        public void SetMap(MapInfo map)
        {
            for (int i = 0; i < tints.Length; i++)
            {
                Surface s = (Surface)i;
                Color c = s == Surface.Mud ? map.PatchA.linear * 0.6f : s == Surface.Asphalt ? new Color(0.012f, 0.012f, 0.014f) : s == Surface.Sand ? map.BlendA.linear * 0.6f : s == Surface.Grass ? map.LooseA.linear * 0.45f
                        : (map.Road == Surface.Asphalt ? map.AltA : map.RoadA).linear * 0.62f;
                if (map.Snow > 0.5f) c = new Color(0.80f, 0.84f, 0.89f);
                c.a = 1f;
                tints[i] = c;
            }
            Break();
            foreach (Part p in parts)
            {
                System.Array.Clear(p.Data, 0, p.Data.Length);
                p.Used = p.Dirty = false;
                p.Renderer.enabled = false;
            }
        }

        void LateUpdate()
        {
            if (car == null) return;
            if (Paused) { Break(); return; }
            for (int i = 0; i < 4; i++) Wheel(i);
            for (int i = 0; i < parts.Length; i++) if (parts[i].Dirty) Upload(parts[i]);
        }

        static void Upload(Part p)
        {
            p.Dirty = false;
            p.Mesh.SetVertexBufferData(p.Data, 0, 0, p.Data.Length, 0, Quiet);
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < p.Data.Length; i += 4)
            {
                if (p.Data[i + 2].Color.a == 0 && p.Data[i].Color.a == 0) continue;
                min = Vector3.Min(min, p.Data[i].Position);
                max = Vector3.Max(max, p.Data[i].Position);
            }
            p.Used = min.x <= max.x;
            if (p.Used) p.Mesh.bounds = new Bounds((min + max) * 0.5f, max - min + Vector3.one * 2f);
            if (p.Renderer.enabled != p.Used) p.Renderer.enabled = p.Used;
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
            float alpha = Depth(s);
            Part part = parts[next[i] / PerPart];
            int v = (i * PerPart + next[i] % PerPart) * 4;
            Vector3 across = (lastRight[i] - lastLeft[i]).normalized;
            Vector4 tangent = new Vector4(across.x, across.y, across.z, 1f);
            float from = length[i];
            tint = tints[(int)s.Surface];
            length[i] += d;
            Set(part.Data, v, left, s.Normal, tangent, 0f, from, lastAlpha[i]);
            Set(part.Data, v + 1, right, s.Normal, tangent, 1f, from, lastAlpha[i]);
            Set(part.Data, v + 2, lastLeft[i], s.Normal, tangent, 0f, length[i], alpha);
            Set(part.Data, v + 3, lastRight[i], s.Normal, tangent, 1f, length[i], alpha);
            if (length[i] > 500f) length[i] -= 500f;
            part.Dirty = true;
            lastAlpha[i] = alpha;
            lastPoint[i] = point;
            next[i] = (next[i] + 1) % perWheel;

            // Ao entrar em um pedaço, o seguinte (o mais antigo) já começa a sumir: uma escrita a cada 4 passos.
            if (next[i] % 4 != 0) return;
            int old = next[i] / PerPart;
            if (next[i] % PerPart != 0) old = (old + 1) % parts.Length;
            Fade(parts[old], i);
        }

        void Fade(Part p, int wheel)
        {
            if (!p.Used) return;
            for (int q = wheel * PerPart * 4; q < (wheel + 1) * PerPart * 4; q++)
            {
                byte a = p.Data[q].Color.a;
                p.Data[q].Color.a = (byte)(a > 48 ? a - 48 : 0);
            }
            p.Dirty = true;
        }

        /// <summary>Marca funda na neve solta e na lama, um risco no gelo; no asfalto só quando o pneu passa do limite, e mais escura quanto mais peso ele leva.</summary>
        static float Depth(CarController.WheelState w)
        {
            float slide = w.Slide;
            switch (w.Surface)
            {
                case Surface.Ice: return 0.22f + Mathf.Clamp01(slide / 8f) * 0.3f;
                case Surface.DeepSnow: case Surface.Mud: case Surface.Sand: return 1f;
                case Surface.PackedSnow: return 0.62f + Mathf.Clamp01(slide / 6f) * 0.38f;
                case Surface.Dirt: return 0.42f + Mathf.Clamp01(slide / 6f) * 0.45f;
                case Surface.Grass: return 0.30f + Mathf.Clamp01(slide / 6f) * 0.4f;
                case Surface.Gravel: return 0.18f + Mathf.Clamp01(slide / 6f) * 0.5f;
                default: return w.Skid * Mathf.Clamp01((slide - 1.2f) / 3f) * Mathf.Clamp(0.35f + 0.35f * w.Load, 0.3f, 0.85f);
            }
        }

        void Edge(int i, Vector3 point, Vector3 direction, Vector3 normal)
        {
            Vector3 across = Vector3.Cross(normal, direction).normalized * (car.Spec.TyreWidth * 0.54f);
            lastLeft[i] = point - across;
            lastRight[i] = point + across;
        }

        Color32 tint;

        void Set(Vertex[] data, int v, Vector3 position, Vector3 normal, Vector4 tangent, float u, float along, float alpha)
        {
            data[v].Position = position;
            data[v].Normal = normal;
            data[v].Tangent = tangent;
            data[v].Uv = new Vector2(u, along);
            tint.a = (byte)(255f * alpha);
            data[v].Color = tint;
        }
    }
}
