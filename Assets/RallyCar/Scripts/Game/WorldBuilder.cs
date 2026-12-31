using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>Turns generated geometry into scene objects, colliders, light, fog and sky.</summary>
    public static class WorldBuilder
    {
        public static readonly Vector3 ToSun = new Vector3(0.72f, 0.52f, 0.42f);

        public static WorldMesh Build(TrackLayout track, Transform parent)
        {
            WorldMesh world = new WorldMesh(track);
            Transform root = new GameObject("World").transform;
            root.SetParent(parent, false);

            Material snow = LitMaterial("Snow", 1f), props = LitMaterial("Props", 0f);
            AddAll(root, "Terrain", world.Terrain, snow, true);
            AddAll(root, "Road", world.Road, snow, true);
            AddAll(root, "Forest", world.Forest, props, false);
            MeshObject("Props", world.Props, props, root);
            GameObject mountains = MeshObject("Mountains", world.Mountains, new Material(FindShader("RallyUnlit")), root);
            mountains.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            GameObject obstacles = new GameObject("Obstacle Colliders");
            obstacles.transform.SetParent(root, false);
            foreach (WorldMesh.Obstacle o in world.Obstacles)
            {
                CapsuleCollider c = obstacles.AddComponent<CapsuleCollider>();
                c.center = o.Position + Vector3.up * (o.Height * 0.5f);
                c.radius = o.Radius;
                c.height = Mathf.Max(o.Height + o.Radius * 2f, o.Radius * 2f);
                c.sharedMaterial = SlipperySurface();
            }

            Atmosphere(root);
            return world;
        }

        static void AddAll(Transform root, string label, List<MeshData> meshes, Material material, bool solid)
        {
            for (int i = 0; i < meshes.Count; i++)
            {
                GameObject go = MeshObject(label + " " + i, meshes[i], material, root);
                if (!solid) continue;
                MeshCollider c = go.AddComponent<MeshCollider>();
                c.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
                c.sharedMaterial = SlipperySurface();
            }
        }

        static void Atmosphere(Transform root)
        {
            GameObject sunObject = new GameObject("Low Winter Sun");
            sunObject.transform.SetParent(root, false);
            sunObject.transform.rotation = Quaternion.LookRotation(-ToSun);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.Sun;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.4f;

            Material sky = new Material(FindShader("RallySky"));
            sky.SetColor("_Top", Palette.SkyTop);
            sky.SetColor("_Horizon", Palette.SkyHorizon);
            sky.SetColor("_Sun", Palette.Sun);
            sky.SetVector("_SunDir", ToSun);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.Mix(Palette.SkyTop, Palette.SkyHorizon, 0.35f);
            RenderSettings.ambientEquatorColor = Palette.Mix(Palette.Mountain, Palette.SkyHorizon, 0.2f);
            RenderSettings.ambientGroundColor = Palette.Mountain;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0021f;
            RenderSettings.fogColor = Palette.SkyHorizon;
            DynamicGI.UpdateEnvironment();

            bool mobile = Application.isMobilePlatform;
            QualitySettings.shadowDistance = mobile ? 70f : 130f;
            QualitySettings.shadowCascades = mobile ? 2 : 4;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.antiAliasing = mobile ? 2 : 4;
        }

        public static Material LitMaterial(string label, float detail)
        {
            Material m = new Material(FindShader("RallyLit"));
            m.name = label;
            m.SetFloat("_Detail", detail);
            return m;
        }

        public static Material SoftMaterial(float shape)
        {
            Material m = new Material(FindShader("RallySoft"));
            m.SetFloat("_Shape", shape);
            return m;
        }

        // Shaders live in Resources so player builds always include them.
        static Shader FindShader(string file)
        {
            Shader shader = Resources.Load<Shader>("Shaders/" + file);
            if (shader == null) Debug.LogError("Rally Car: missing shader Resources/Shaders/" + file);
            return shader;
        }

#if UNITY_6000_0_OR_NEWER
        static PhysicsMaterial slippery;

        public static PhysicsMaterial SlipperySurface()
        {
            if (slippery == null)
            {
                slippery = new PhysicsMaterial("Slippery Snow")
                {
                    dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum
                };
            }
            return slippery;
        }
#else
        static PhysicMaterial slippery;

        public static PhysicMaterial SlipperySurface()
        {
            if (slippery == null)
            {
                slippery = new PhysicMaterial("Slippery Snow")
                {
                    dynamicFriction = 0.12f, staticFriction = 0.12f, bounciness = 0.05f, frictionCombine = PhysicMaterialCombine.Minimum
                };
            }
            return slippery;
        }
#endif

        public static Mesh ToMesh(string label, MeshData data)
        {
            Mesh mesh = new Mesh { name = label };
            if (data.Vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(data.Vertices);
            mesh.SetNormals(data.Normals);
            mesh.SetColors(data.Colors);
            mesh.SetTriangles(data.Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static GameObject MeshObject(string label, MeshData data, Material material, Transform parent)
        {
            return MeshObject(label, ToMesh(label, data), material, parent);
        }

        public static GameObject MeshObject(string label, Mesh mesh, Material material, Transform parent)
        {
            GameObject go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
    }
}
