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
    /// Menu "Rally Car > Montar cena": gera texturas, materiais, peças do carro, níveis de qualidade e a cena pronta para jogar.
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
                Color[] branchPixels = TextureFactory.Branch(512), leafPixels = TextureFactory.Leaves(512);
                Texture2D branch = AssetFactory.Texture("Galho", 512, 512, branchPixels, true, true);
                Texture2D leaves = AssetFactory.Texture("Folhas", 512, 512, leafPixels, true, true);
                Texture2D grass = AssetFactory.Texture("Capim", 512, 512, TextureFactory.Grass(512), true, true);
                Texture2D cardsAtlas = AssetFactory.Texture("ArvoresAoLonge", TreeCards.Width, TreeCards.Height, TreeCards.Atlas(branchPixels, 512, leafPixels, 512), true, true);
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
                // Desenhadas em lote: sem isto a versão de shader com instancing seria removida do build.
                trees.enableInstancing = true;
                Material cards = Solid("ArvoresAoLonge", snow, 0.10f, 0f, 0f, 0.5f);
                cards.SetTexture("_BaseMap", cardsAtlas);
                cards.SetFloat("_Translucido", 0.35f);
                cards.SetFloat("_Recorte", 1f);
                cards.SetFloat("_Folha", 0f);
                cards.SetFloat("_Cull", (float)CullMode.Off);
                cards.EnableKeyword("_ALPHATEST_ON");
                cards.renderQueue = (int)RenderQueue.AlphaTest;
                cards.enableInstancing = true;
                EditorUtility.SetDirty(cards);
                Material city = AssetFactory.Material("Cidade", "Predio", delegate { });
                Material rocks = Solid("Pedras", snow, 0.30f, 1f, 1f, 0.45f);
                Material mountains = Solid("Montanhas", snow, 0.10f, 1f, 0.6f, 0.021f);
                Material props = Solid("Placas", snow, 0.35f, 0f, 0f, 0.5f);
                Material particle = AssetFactory.Material("NeveSolta", "Particula", delegate (Material m) { m.SetTexture("_BaseMap", puff); });
                Material flakes = AssetFactory.Material("Flocos", "Particula", delegate (Material m) { m.SetTexture("_BaseMap", flake); m.SetFloat("_Suave", 0.1f); });
                Material track = AssetFactory.Material("Rastro", "Rastro", delegate (Material m) { m.SetTexture("_RastroMapa", tread); });
                Material contact = AssetFactory.Material("SombraDeContato", "SombraContato", delegate { });
                Material cone = AssetFactory.Material("Facho", "Feixe", delegate (Material m) { m.SetTexture("_NeveMapa", snow); m.SetFloat("_Forca", 0.55f); });
                Material fire = AssetFactory.Material("Fogo", "Fogo", delegate (Material m) { m.SetTexture("_BaseMap", puff); });
                Material line = AssetFactory.Material("Tracado", "Tracado", delegate { });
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
                CarController car = CarPrefab(paint, inside, contact, cone, particle, track, fire, slippery);

                Step("Cena", 0.88f);
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                World world = new GameObject("Mundo").AddComponent<World>();
                world.Snow = snowMaterial;
                world.Lake = lake;
                world.Trees = trees;
                world.Cards = cards;
                world.City = city;
                world.Branch = branch;
                world.Leaves = leaves;
                world.Grass = grass;
                world.Rocks = rocks;
                world.Mountains = mountains;
                world.Props = props;
                world.Ground = slippery;
                world.Build(MapInfo.All[0]);

                Light sun = new GameObject("Sol").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 1f;
                Atmosphere air = new GameObject("Atmosfera").AddComponent<Atmosphere>();
                air.Sun = sun;
                air.Sky = skyMaterial;
                air.Reflection = reflection;
                air.Apply(MapInfo.All[0]);

                Camera main = new GameObject("Camera principal").AddComponent<Camera>();
                main.tag = "MainCamera";
                main.nearClipPlane = 0.12f;
                main.farClipPlane = 2600f;
                main.allowMSAA = true;
                main.gameObject.AddComponent<AudioListener>();
                world.Eye = main;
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
                quality.Scenery = world;
                PlayerInput input = game.AddComponent<PlayerInput>();
                RaceManager race = game.AddComponent<RaceManager>();
                race.World = world;
                race.CarPrefab = car;
                race.CameraRig = rig;
                race.PlayerInput = input;
                race.Quality = quality;
                race.Snowfall = snowfall;
                race.Atmosphere = air;
                race.LineMaterial = line;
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
        /// <summary>
        /// Esqueleto que serve para todos os carros: física, luzes e peças vazias. As malhas são geradas no jogo
        /// (CarModels), então os 8 carros não ocupam espaço no download.
        /// </summary>
        static CarController CarPrefab(Material paint, Material inside, Material contact, Material cone, Material particle, Material track, Material fire, PhysicsMaterial slippery)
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

                CarController car = root.AddComponent<CarController>();
                CarEffects effects = root.AddComponent<CarEffects>();
                root.AddComponent<CarAudio>();
                car.LowerBox = Box(root, slippery);
                car.CabinBox = Box(root, slippery);

                effects.Body = Part("Carroceria", root.transform, null, paint, true);
                effects.BodyFar = Part("Carroceria leve", root.transform, null, paint, true);
                Renderer[] near = new Renderer[5], far = new Renderer[5];
                near[0] = effects.Body.GetComponent<Renderer>();
                far[0] = effects.BodyFar.GetComponent<Renderer>();
                string[] names = { "FE", "FD", "TE", "TD" };
                for (int i = 0; i < 4; i++)
                {
                    GameObject w = new GameObject("Roda " + names[i]);
                    w.transform.SetParent(root.transform, false);
                    w.transform.localPosition = new Vector3(i % 2 == 0 ? -0.79f : 0.79f, 0.45f, i < 2 ? 1.28f : -1.27f);
                    car.Wheels[i] = Wheel(w);
                    GameObject visual = new GameObject("Pneu " + names[i]);
                    visual.transform.SetParent(root.transform, false);
                    car.WheelVisuals[i] = visual.transform;
                    effects.Wheels[i] = Part("Perto", visual.transform, null, paint, true);
                    effects.WheelsFar[i] = Part("Longe", visual.transform, null, paint, true);
                    near[i + 1] = effects.Wheels[i].GetComponent<Renderer>();
                    far[i + 1] = effects.WheelsFar[i].GetComponent<Renderer>();
                }
                // Carro longe da câmera usa a versão com um terço dos triângulos.
                LODGroup levels = root.AddComponent<LODGroup>();
                levels.SetLODs(new[] { new LOD(0.16f, near), new LOD(0.004f, far) });
                effects.Levels = levels;

                GameObject interior = new GameObject("Interior");
                interior.transform.SetParent(root.transform, false);
                effects.Cabin = Part("Painel e gaiola", interior.transform, null, inside, false);
                effects.Steering = Part("Volante", interior.transform, null, inside, false);
                car.SteeringWheel = effects.Steering.transform;
                interior.SetActive(false);

                MeshFilter shadow = Part("Sombra de contato", root.transform, AssetFactory.Mesh("Quadrado", AssetFactory.GroundQuad()), contact, false);
                shadow.GetComponent<Renderer>().receiveShadows = false;

                // Dois fachos, um por farol, levemente inclinados para o chão.
                GameObject cones = new GameObject("Fachos");
                cones.transform.SetParent(root.transform, false);
                Mesh coneMesh = AssetFactory.Mesh("Cone", AssetFactory.Cone(0.09f, 1.5f, 9f, 20, 8));
                for (int side = -1; side <= 1; side += 2)
                {
                    Transform c = Part("Facho", cones.transform, coneMesh, cone, false).transform;
                    c.localRotation = Quaternion.Euler(3.5f, side * 2f, 0f);
                }

                GameObject lamp = new GameObject("Farol");
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                Light light = lamp.AddComponent<Light>();
                light.type = LightType.Spot;
                light.range = 38f;
                light.spotAngle = 62f;
                light.innerSpotAngle = 24f;
                light.intensity = 55f;
                light.shadows = LightShadows.None;

                effects.Interior = interior;
                effects.ContactShadow = shadow.transform;
                effects.LightCones = cones;
                effects.HeadLight = light;
                effects.SnowParticle = particle;
                effects.TrackMaterial = track;
                effects.FireMaterial = fire;
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath).GetComponent<CarController>();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static WheelCollider Wheel(GameObject o)
        {
            WheelCollider w = o.AddComponent<WheelCollider>();
            w.mass = 22f;
            w.radius = 0.33f; // raio, curso e mola de cada carro entram em CarController.Configure
            w.wheelDampingRate = 0.35f;
            w.suspensionDistance = 0.24f;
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

        static BoxCollider Box(GameObject o, PhysicsMaterial material)
        {
            BoxCollider c = o.AddComponent<BoxCollider>();
            c.sharedMaterial = material;
            return c;
        }

        static MeshFilter Part(string name, Transform parent, Mesh mesh, Material material, bool shadows)
        {
            GameObject o = new GameObject(name);
            o.transform.SetParent(parent, false);
            MeshFilter f = o.AddComponent<MeshFilter>();
            f.sharedMesh = mesh;
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return f;
        }
    }
}
