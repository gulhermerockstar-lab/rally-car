using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Constrói o cenário por código (terreno, estrada, lago, floresta, pedras, montanhas e placas).
    /// Nada disso é baixado: as malhas nascem no aparelho. Também aparece no Editor, sem ser salvo na cena.
    /// </summary>
    [ExecuteAlways]
    public class World : MonoBehaviour
    {
        /// <summary>Camada "Water", que já existe em todo projeto Unity.</summary>
        public const int WaterLayer = 4;

        [Header("Materiais (preenchidos por Rally Car > Montar cena)")]
        public Material Snow;
        public Material Lake;
        public Material Trees;
        public Material Rocks;
        public Material Mountains;
        public Material Props;
        public PhysicsMaterial Ground;

        public TrackLayout Track { get; private set; }
        public WorldMeshes Meshes { get; private set; }
        public Renderer LakeRenderer { get; private set; }

        readonly List<Object> created = new List<Object>();
        Transform root;

        void OnEnable() { if (!Application.isPlaying) Build(0); }
        void OnDisable() { Clear(); }

        /// <param name="detail">0 = árvores simples (celular), 1 = completas.</param>
        public void Build(int detail)
        {
            Clear();
            Track = new TrackLayout();
            Meshes = new WorldMeshes(Track, detail);
            GameObject holder = new GameObject("Cenario (gerado)");
            holder.hideFlags = HideFlags.DontSave;
            root = holder.transform;
            root.SetParent(transform, false);

            foreach (MeshBuilder m in Meshes.Terrain) Add("Terreno", m, Snow, true, true);
            foreach (MeshBuilder m in Meshes.Road) Add("Estrada", m, Snow, false, true);
            foreach (MeshBuilder m in Meshes.Forest) Add("Floresta", m, Trees, true, false);
            Add("Pedras", Meshes.Rocks, Rocks, true, true);
            Add("Montanhas", Meshes.Mountains, Mountains, false, false);
            Add("Placas", Meshes.Props, Props, true, false);
            LakeRenderer = Add("Lago", Meshes.Lake, Lake, false, true).GetComponent<Renderer>();
            LakeRenderer.gameObject.layer = WaterLayer;
            if (Application.isPlaying) AddColliders();
        }

        GameObject Add(string name, MeshBuilder data, Material material, bool shadows, bool solid)
        {
            Mesh mesh = data.ToMesh(name);
            created.Add(mesh);
            GameObject o = new GameObject(name);
            o.hideFlags = HideFlags.DontSave;
            o.transform.SetParent(root, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (solid && Application.isPlaying)
            {
                MeshCollider c = o.AddComponent<MeshCollider>();
                c.sharedMesh = mesh;
                c.sharedMaterial = Ground;
            }
            return o;
        }

        /// <summary>Troncos perto da pista e torres dos pórticos: formas simples, baratas no celular.</summary>
        void AddColliders()
        {
            GameObject trunks = new GameObject("Troncos");
            trunks.transform.SetParent(root, false);
            foreach (WorldMeshes.Tree t in Meshes.Trees)
            {
                if (!t.NearRoad) continue;
                CapsuleCollider c = trunks.AddComponent<CapsuleCollider>();
                c.center = t.Position + Vector3.up * 2f;
                c.radius = 0.24f * t.Scale;
                c.height = 5f;
                c.sharedMaterial = Ground;
            }
            for (int i = 0; i < Track.Checkpoints.Length; i++)
            {
                TrackLayout.Sample s = Track.At(Track.Checkpoints[i]);
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject tower = new GameObject("Torre");
                    tower.transform.SetParent(root, false);
                    tower.transform.SetPositionAndRotation(s.Position + s.Right * (side * WorldMeshes.GateHalfWidth) + Vector3.up * 2.5f, Quaternion.LookRotation(s.Forward));
                    BoxCollider c = tower.AddComponent<BoxCollider>();
                    c.size = new Vector3(0.7f, 5.4f, 0.7f);
                    c.sharedMaterial = Ground;
                }
            }
        }

        void Clear()
        {
            if (root != null) Kill(root.gameObject);
            root = null;
            foreach (Object o in created) if (o != null) Kill(o);
            created.Clear();
        }

        static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }
    }
}
