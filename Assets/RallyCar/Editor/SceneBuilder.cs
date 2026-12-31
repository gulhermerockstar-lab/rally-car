using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace RallyCar.EditorTools
{
    /// <summary>
    /// Menu "Rally Car > Montar cena": gera texturas, materiais, carro, níveis de qualidade e a cena pronta para jogar.
    /// Roda sozinho na primeira vez que o projeto é aberto.
    /// </summary>
    public static class SceneBuilder
    {
        public const string ScenePath = AssetFactory.Root + "/Cenas/RallyCar.unity";
        const string PrefabPath = AssetFactory.Folder + "/CarroRally.prefab";

        [InitializeOnLoadMethod]
        static void FirstTime()
        {
            if (Application.isBatchMode) return; // no build automático quem chama é o WebBuild
            EditorApplication.delayCall += delegate
            {
                if (File.Exists(ScenePath) || EditorApplication.isPlayingOrWillChangePlaymode) return;
                Build();
            };
        }

        [MenuItem("Rally Car/Montar cena", priority = 0)]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Rally Car: pare o Play antes de montar a cena."); return; }
            if (!Application.isBatchMode && File.Exists(ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            try
            {
                Step("Pastas", 0.02f);
                AssetFactory.EnsureFolder(AssetFactory.Folder);
                AssetFactory.EnsureFolder(AssetFactory.Root + "/Cenas");
                ProjectSetup.Apply();
                Step("Níveis de qualidade", 0.08f);
                PipelineFactory.Create();

                Step("Texturas da neve e do gelo", 0.15f);
                Texture2D snow = AssetFactory.Texture("Neve", 512, 512, TextureFactory.Snow(512), false, false);
                Texture2D ice = AssetFactory.Texture("Gelo", 512, 512, TextureFactory.Ice(512), false, false);
                Texture2D tread = AssetFactory.Texture("Banda", 128, 256, TextureFactory.Tread(128, 256), false, false);
                Texture2D branch = AssetFactory.Texture("Galho", 512, 512, TextureFactory.Branch(512), true, true);
                Texture2D puff = AssetFactory.Texture("Nuvem", 128, 128, TextureFactory.Puff(128), true, true);
                Texture2D flake = AssetFactory.Texture("Floco", 32, 32, TextureFactory.Flake(32), true, true);
                Step("Céu de fim de tarde", 0.45f);
                Texture2D sky = AssetFactory.Sky();
                Cubemap reflection = AssetFactory.Reflection();

                Step("Materiais", 0.65f);
                Material skyMaterial = AssetFactory.Material("Ceu", "Ceu", delegate (Material m) { m.SetTexture("_CeuMapa", sky); });
                Material snowMaterial = AssetFactory.Material("Neve", "Neve", delegate (Material m)
                {
                    m.SetTexture("_NeveMapa", snow);
                    m.SetTexture("_GeloMapa", ice);
                });
                Material lake = AssetFactory.Material("Lago", "Lago", delegate (Material m)
                {
                    m.SetTexture("_GeloMapa", ice);
                    m.SetTexture("_NeveMapa", snow);
                });
                Material trees = Solid("Arvores", snow, 0.15f, 0f, 0f, 0.5f);
                trees.SetTexture("_BaseMap", branch);
                trees.SetFloat("_Translucido", 0.55f);
                trees.SetFloat("_Recorte", 1f);
                trees.SetFloat("_Cull", (float)CullMode.Off);
                trees.EnableKeyword("_ALPHATEST_ON");
                trees.renderQueue = (int)RenderQueue.AlphaTest;
                EditorUtility.SetDirty(trees);
                Material rocks = Solid("Pedras", snow, 0.30f, 1f, 1f, 0.45f);
                Material mountains = Solid("Montanhas", snow, 0.10f, 1f, 0.6f, 0.021f);
                Material props = Solid("Placas", snow, 0.35f, 0f, 0f, 0.5f);
                Material particle = AssetFactory.Material("NeveSolta", "Particula", delegate (Material m) { m.SetTexture("_BaseMap", puff); });
                Material flakes = AssetFactory.Material("Flocos", "Particula", delegate (Material m) { m.SetTexture("_BaseMap", flake); m.SetFloat("_Suave", 0.1f); });
                Material track = AssetFactory.Material("Rastro", "Rastro", delegate (Material m) { m.SetTexture("_RastroMapa", tread); });
                Material contact = AssetFactory.Material("SombraDeContato", "SombraContato", delegate { });
                Material cone = AssetFactory.Material("Facho", "Feixe", delegate (Material m) { m.SetTexture("_NeveMapa", snow); m.SetFloat("_Forca", 0.55f); });
                Material paint = AssetFactory.Material("Carro", "Carro", delegate (Material m) { m.SetTexture("_NeveMapa", snow); });
                // Dentro da cabine não gruda neve.
                Material inside = AssetFactory.Material("Cabine", "Carro", delegate (Material m) { m.SetTexture("_NeveMapa", snow); m.SetFloat("_Sujeira", 0f); });

                Step("Carro", 0.78f);
                PhysicsMaterial slippery = new PhysicsMaterial("Escorregadio");
                slippery.dynamicFriction = 0.12f;
                slippery.staticFriction = 0.12f;
                slippery.bounciness = 0.08f;
                slippery.frictionCombine = PhysicsMaterialCombine.Minimum;
                slippery = AssetFactory.Save(slippery, AssetFactory.Folder + "/Escorregadio.asset");
                CarController car = CarPrefab(paint, inside, contact, cone, particle, track, slippery);

                Step("Cena", 0.88f);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                World world = new GameObject("Mundo").AddComponent<World>();
                world.Snow = snowMaterial;
                world.Lake = lake;
                world.Trees = trees;
                world.Rocks = rocks;
                world.Mountains = mountains;
                world.Props = props;
                world.Ground = slippery;
                world.Build(0);

                Light sun = new GameObject("Sol").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 1f;
                Atmosphere air = new GameObject("Atmosfera").AddComponent<Atmosphere>();
                air.Sun = sun;
                air.Sky = skyMaterial;
                air.Reflection = reflection;
                air.Apply();

                Camera main = new GameObject("Camera principal").AddComponent<Camera>();
                main.tag = "MainCamera";
                main.nearClipPlane = 0.12f;
                main.farClipPlane = 2600f;
                main.allowMSAA = true;
                main.gameObject.AddComponent<AudioListener>();
                CameraRig rig = main.gameObject.AddComponent<CameraRig>();
                UniversalAdditionalCameraData data = main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                main.transform.SetPositionAndRotation(world.Track.At(-18f).Position + new Vector3(0f, 2.2f, 0f), Quaternion.LookRotation(world.Track.At(0f).Forward));

                Camera mirror = new GameObject("Camera do reflexo").AddComponent<Camera>();
                mirror.depth = -10f; // desenha antes da principal
                mirror.enabled = false;
                UniversalAdditionalCameraData mirrorData = mirror.GetUniversalAdditionalCameraData();
                mirrorData.renderShadows = false;
                mirrorData.renderPostProcessing = false;
                mirrorData.requiresDepthTexture = false;
                LakeReflection lakeReflection = mirror.gameObject.AddComponent<LakeReflection>();
                lakeReflection.Source = main;
                lakeReflection.Scenery = world;

                Volume volume = new GameObject("Acabamento de cinema").AddComponent<Volume>();
                volume.isGlobal = true;
                VolumeProfile[] profiles = { AssetFactory.Grade(0), AssetFactory.Grade(1), AssetFactory.Grade(2) };
                volume.sharedProfile = profiles[1];

                Snowfall snowfall = new GameObject("Neve caindo").AddComponent<Snowfall>();
                snowfall.Flake = flakes;

                GameObject game = new GameObject("Jogo");
                GraphicsQuality quality = game.AddComponent<GraphicsQuality>();
                quality.Volume = volume;
                quality.Profiles = profiles;
                quality.Reflection = lakeReflection;
                quality.Snow = snowfall;
                quality.Main = main;
                PlayerInput input = game.AddComponent<PlayerInput>();
                RaceManager race = game.AddComponent<RaceManager>();
                race.World = world;
                race.CarPrefab = car;
                race.CameraRig = rig;
                race.PlayerInput = input;
                race.Quality = quality;
                race.Snowfall = snowfall;
                Hud hud = game.AddComponent<Hud>();
                hud.Race = race;
                hud.PlayerInput = input;
                hud.Quality = quality;
                hud.Bold = FontAsset("SairaCondensed-Bold");
                hud.Black = FontAsset("SairaCondensed-Black");

                EditorSceneManager.SaveScene(scene, ScenePath);
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                AssetDatabase.SaveAssets();
                Debug.Log("Rally Car: cena montada em " + ScenePath + ". Aperte Play para jogar.");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        static void Step(string text, float progress) { if (!Application.isBatchMode) EditorUtility.DisplayProgressBar("Rally Car", text, progress); }

        static Font FontAsset(string name)
        {
            Font f = AssetDatabase.LoadAssetAtPath<Font>(AssetFactory.Root + "/Fontes/" + name + ".ttf");
            if (f == null) throw new Exception("Fonte " + name + " não encontrada em " + AssetFactory.Root + "/Fontes.");
            return f;
        }

        static Material Solid(string name, Texture2D detail, float smooth, float snowOnTop, float relief, float scale)
        {
            return AssetFactory.Material(name, "Objeto", delegate (Material m)
            {
                m.SetTexture("_DetalheMapa", detail);
                m.SetFloat("_Liso", smooth);
                m.SetFloat("_NeveTopo", snowOnTop);
                m.SetFloat("_Detalhe", relief);
                m.SetFloat("_DetalheEscala", scale);
            });
        }

        // ------------------------------------------------------------ carro
        static CarController CarPrefab(Material paint, Material inside, Material contact, Material cone, Material particle, Material track, PhysicsMaterial slippery)
        {
            GameObject root = new GameObject("CarroRally");
            try
            {
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.mass = 1250f;
                body.linearDamping = 0f;
                body.angularDamping = 0.05f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                // Colisores acima do chão, para as rodas cuidarem do contato com a pista.
                Box(root, new Vector3(0f, 0.62f, 0f), new Vector3(1.62f, 0.50f, 3.95f), slippery);
                Box(root, new Vector3(0f, 1.08f, -0.55f), new Vector3(1.25f, 0.55f, 1.9f), slippery);

                CarController car = root.AddComponent<CarController>();
                CarEffects effects = root.AddComponent<CarEffects>();
                root.AddComponent<CarAudio>();

                Renderer shell = Part("Carroceria", root.transform, AssetFactory.Mesh("Carroceria", CarMeshes.Body("7")), paint, true);
                Mesh wheelRight = AssetFactory.Mesh("RodaDireita", CarMeshes.Wheel(1)), wheelLeft = AssetFactory.Mesh("RodaEsquerda", CarMeshes.Wheel(-1));
                Renderer[] painted = new Renderer[5];
                painted[0] = shell;
                string[] names = { "FE", "FD", "TE", "TD" };
                for (int i = 0; i < 4; i++)
                {
                    int side = i % 2 == 0 ? -1 : 1;
                    float z = i < 2 ? CarMeshes.FrontAxle : CarMeshes.RearAxle;
                    GameObject w = new GameObject("Roda " + names[i]);
                    w.transform.SetParent(root.transform, false);
                    // O ponto fica no alto do curso; em repouso a roda desce metade e apoia no chão.
                    w.transform.localPosition = new Vector3(side * CarMeshes.HalfTrack, CarMeshes.WheelRadius + SuspensionTravel * 0.5f, z);
                    car.Wheels[i] = Wheel(w);
                    Renderer r = Part("Pneu " + names[i], root.transform, side > 0 ? wheelRight : wheelLeft, paint, true);
                    r.transform.localPosition = new Vector3(side * CarMeshes.HalfTrack, CarMeshes.WheelRadius, z);
                    car.WheelVisuals[i] = r.transform;
                    painted[i + 1] = r;
                }

                GameObject interior = new GameObject("Interior");
                interior.transform.SetParent(root.transform, false);
                Part("Painel e gaiola", interior.transform, AssetFactory.Mesh("Interior", CarMeshes.Interior()), inside, false);
                Transform wheel = Part("Volante", interior.transform, AssetFactory.Mesh("Volante", CarMeshes.SteeringWheel()), inside, false).transform;
                wheel.localPosition = CarMeshes.SteeringPivot;
                car.SteeringWheel = wheel;
                interior.SetActive(false);

                Renderer shadow = Part("Sombra de contato", root.transform, AssetFactory.Mesh("Quadrado", AssetFactory.GroundQuad()), contact, false);
                shadow.receiveShadows = false;

                // Dois fachos, um por farol, levemente inclinados para o chão.
                GameObject cones = new GameObject("Fachos");
                cones.transform.SetParent(root.transform, false);
                Mesh coneMesh = AssetFactory.Mesh("Cone", AssetFactory.Cone(0.09f, 1.5f, 9f, 20, 8));
                for (int side = -1; side <= 1; side += 2)
                {
                    Transform c = Part("Facho", cones.transform, coneMesh, cone, false).transform;
                    c.localPosition = new Vector3(side * 0.55f, 0.68f, 2.0f);
                    c.localRotation = Quaternion.Euler(3.5f, side * 2f, 0f);
                }

                GameObject lamp = new GameObject("Farol");
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 0.9f, 2.1f);
                lamp.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                Light light = lamp.AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = 38f;
                light.spotAngle = 62f;
                light.innerSpotAngle = 24f;
                light.color = new Color(1f, 0.93f, 0.80f);
                light.intensity = 55f;
                light.shadows = LightShadows.None;

                effects.Painted = painted;
                effects.Interior = interior;
                effects.ContactShadow = shadow.transform;
                effects.LightCones = cones;
                effects.HeadLight = light;
                effects.SnowParticle = particle;
                effects.TrackMaterial = track;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath).GetComponent<CarController>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        const float SuspensionTravel = 0.24f;

        static WheelCollider Wheel(GameObject o)
        {
            WheelCollider w = o.AddComponent<WheelCollider>();
            w.mass = 22f;
            w.radius = CarMeshes.WheelRadius;
            w.wheelDampingRate = 0.35f;
            w.suspensionDistance = SuspensionTravel;
            w.forceAppPointDistance = 0.12f; // reduz a inclinação nas curvas sem travar a transferência de peso
            JointSpring spring = new JointSpring();
            spring.spring = 38000f;
            spring.damper = 4200f;
            spring.targetPosition = 0.5f;
            w.suspensionSpring = spring;
            // Curvas de neve: o pico chega cedo e a queda é suave, então o carro escorrega de forma previsível.
            WheelFrictionCurve f = new WheelFrictionCurve();
            f.extremumSlip = 0.35f;
            f.extremumValue = 1f;
            f.asymptoteSlip = 1.0f;
            f.asymptoteValue = 0.78f;
            f.stiffness = 1f;
            w.forwardFriction = f;
            f.extremumSlip = 0.24f;
            f.asymptoteSlip = 0.70f;
            f.asymptoteValue = 0.80f;
            w.sidewaysFriction = f;
            return w;
        }

        static void Box(GameObject o, Vector3 center, Vector3 size, PhysicsMaterial material)
        {
            BoxCollider c = o.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
            c.sharedMaterial = material;
        }

        static Renderer Part(string name, Transform parent, Mesh mesh, Material material, bool shadows)
        {
            GameObject o = new GameObject(name);
            o.transform.SetParent(parent, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }
    }
}
