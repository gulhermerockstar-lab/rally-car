using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Constrói o cenário por código e decide, a cada quadro, o que precisa existir e o que precisa ser desenhado:
    /// ladrilhos perto do jogador completos e longe simplificados (LOD), o que está atrás de morro ou prédio escondido
    /// (occlusion culling), árvores desenhadas em lote (GPU instancing) e, no mundo aberto, ladrilhos carregados
    /// e pedaços de estrada carregados conforme o carro anda, reaproveitando objetos e malhas (streaming com pooling).
    /// </summary>
    [ExecuteAlways, DefaultExecutionOrder(50)] // depois da câmera
    public class World : MonoBehaviour
    {
        /// <summary>Camada "Water", que já existe em todo projeto Unity.</summary>
        public const int WaterLayer = 4;

        [Header("Materiais (preenchidos por Rally Car > Montar cena)")]
        public Material Snow;
        public Material Lake;
        public Material Trees;
        public Material Cards;
        public Material Rocks;
        public Material Mountains;
        public Material Props;
        public Material City;
        public Texture2D Branch, Leaves, Grass;
        public PhysicsMaterial Ground;

        public MapInfo Map { get; private set; }
        public TrackLayout Track { get; private set; }
        public WorldTiles Tiles { get; private set; }
        public Renderer LakeRenderer { get; private set; }
        public bool Streaming { get; private set; }
        /// <summary>Quem precisa de chão sólido por perto: os carros.</summary>
        public readonly List<Transform> Anchors = new List<Transform>();
        public Camera Eye;

        // Ajustados pela qualidade.
        int treeDetail = 1;
        float treeNear = 45f, treeFar = 110f, treeShadow = 70f, view = 1f;
        /// <summary>Distância de visão pedida nas opções; vale a partir do próximo SetQuality.</summary>
        public float Sight = 1f;

        /// <summary>Uma malha do cenário, com a versão de perto e a de longe.</summary>
        class Piece
        {
            public GameObject Holder;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public MeshCollider Solid;
            public Mesh Near, Far;
            public Bounds Box;
            public float Swap = 260f, Range = float.MaxValue;
            public bool Active, Card, Fixed;
        }

        class Place
        {
            public WorldTiles.Tile Data;
            public Piece Ground, Cards, Rocks, City;
            public GameObject Trunks;
            public Matrix4x4[] Trees;
            public Vector4[] Spheres;
            /// <summary>Árvores derrubadas e o colisor de cada tronco; nulos enquanto não fazem falta.</summary>
            public bool[] Down;
            public CapsuleCollider[] Stems;
            public Bounds Box;
            /// <summary>Etapas prontas, de 0 a 4: estradas, relevo, chão sólido, pedras e troncos.</summary>
            public int Stage;
            /// <summary>Pedaços de estrada que passam por aqui, e quantos deles já estão de pé por causa deste ladrilho.</summary>
            public readonly List<Stretch> Roads = new List<Stretch>();
            public int Laid;
            public bool Empty { get { return Stage == 0 && Laid == 0; } }
            public bool Loaded { get { return Stage >= 4; } }
        }

        /// <summary>Pedaço de estrada. Nos mapas grandes a versão fina e sólida só existe perto de alguém.</summary>
        class Stretch
        {
            public RoadPath Path;
            public int Chunk, Users;
            public Piece Piece;
        }

        /// <summary>Lista fixa de árvores do mesmo modelo, desenhada em uma chamada só.</summary>
        class Batch
        {
            public const int Max = 400;
            public Mesh Mesh;
            public readonly Matrix4x4[] Items = new Matrix4x4[Max];
            public int Count;
            public void Add(ref Matrix4x4 m) { if (Count < Max) Items[Count++] = m; }
        }

        const float LoadRange = 300f, UnloadRange = 400f;

        static readonly int SombraMapa = Shader.PropertyToID("_SombraMapa"), SombraArea = Shader.PropertyToID("_SombraArea"), SombraMista = Shader.PropertyToID("_SombraMista");

        readonly List<Object> created = new List<Object>();
        readonly List<Piece> pieces = new List<Piece>();
        readonly Stack<Piece> pool = new Stack<Piece>();
        readonly Plane[] planes = new Plane[6];
        Place[] places = new Place[0];
        Batch[] near = new Batch[0], middle = new Batch[0], shadow = new Batch[0];
        Batch[] cards = new Batch[0];
        Material ground, alternate, cardMaterial;
        /// <summary>Materiais das plantas e das pedras de cada região (WorldTiles.Flora).</summary>
        Material[] treeMaterial, shrubMaterial, grassMaterial, rockMaterial;
        readonly Dictionary<string, Material> floors = new Dictionary<string, Material>();
        const int Kinds = Vegetation.Variants + Vegetation.Shrubs + Vegetation.Tufts;
        Transform root;
        int next;

        // Sem materiais, o componente acabou de ser criado por SceneBuilder, que chama Build em seguida.
        void OnEnable() { if (!Application.isPlaying && Snow != null) Build(MapInfo.All[0]); }
        void OnDisable() { Clear(); }

        /// <summary>Constrói de uma vez, sem pausas.</summary>
        public void Build(MapInfo map)
        {
            IEnumerator e = Load(map, null);
            while (e.MoveNext()) { }
        }

        /// <param name="tier">Baixa: árvores mais simples e sombra em tempo real só dos carros.</param>
        public void SetQuality(QualityTier tier)
        {
            bool low = tier == QualityTier.Low, high = tier >= QualityTier.High, extreme = tier == QualityTier.Extreme;
            int detail = low ? 1 : 2;
            level = tier;
            if (Traffic != null) Traffic.SetQuality(tier);
            if (Life != null) Life.SetQuality(tier);
            if (Field != null) Field.SetQuality(tier);
            treeNear = low ? 32f : extreme ? 130f : high ? 60f : 45f;
            treeFar = (low ? 75f : extreme ? 260f : high ? 150f : 110f) * Sight;
            treeShadow = low ? 0f : extreme ? 180f : high ? 105f : 75f;
            view = (low ? 0.7f : extreme ? 1.5f : 1f) * Sight;
            Wreckage.Most = low ? 36 : extreme ? 160 : high ? 90 : 60;
            Shader.SetGlobalFloat(SombraMista, low ? 0f : 1f);
            if (detail == treeDetail || Map == null) { treeDetail = detail; return; }
            treeDetail = detail;
            for (int i = 0; i < near.Length; i++) Vegetation.Model(Tiles.Flora[i / Kinds], i % Kinds, treeDetail).Fill(near[i].Mesh);
        }

        // ------------------------------------------------------------ carregamento
        /// <summary>Monta o mapa aos poucos, para a tela de carregamento continuar viva. "progress" vai de 0 a 1.</summary>
        public IEnumerator Load(MapInfo map, System.Action<float> progress)
        {
            Clear();
            Map = map;
            Track = new TrackLayout(map);
            yield return Report(progress, 0.12f);
            // Em fatias: a tela de carregamento continua viva também no celular.
            WorldTiles tiles = new WorldTiles(Track, false);
            IEnumerator<bool> plan = tiles.Prepare();
            for (float stop = Time.realtimeSinceStartup + 0.03f; plan.MoveNext();)
            {
                if (progress == null || Time.realtimeSinceStartup < stop) continue;
                yield return Report(progress, Mathf.Lerp(0.12f, 0.35f, tiles.Done));
                stop = Time.realtimeSinceStartup + 0.03f;
            }
            Tiles = tiles;
            Streaming = Tiles.Tiles.Length > 64;
            yield return Report(progress, 0.35f);

            GameObject holder = new GameObject("Cenario (gerado)");
            holder.hideFlags = HideFlags.DontSave;
            root = holder.transform;
            root.SetParent(transform, false);
            Paint();
            UploadShade();
            UploadBiomes();
            UploadLamps();

            Piece mountains = Fixed("Montanhas", Tiles.Mountains(), Copy(Mountains, m => { m.SetColor("_TopoCor", map.Mountain); m.SetFloat("_NeveTopo", map.MountainCover); m.SetFloat("_NeveVertice", 1f); }), false);
            mountains.Fixed = true;
            if (map.Lake)
            {
                Piece lake = Fixed("Lago", Tiles.Lake(), map.Water ? Water(new Color(0.05f, 0.09f, 0.07f), new Color(0.24f, 0.22f, 0.13f), 0.4f) : Lake, !map.Water);
                LakeRenderer = lake.Renderer;
                lake.Holder.layer = WaterLayer;
                lake.Fixed = true; // o reflexo cuida da visibilidade dele
                lakes.Add(lake.Renderer);
                for (int i = 1; i <= map.Ponds.Length; i++)
                {
                    Piece pond = Fixed("Lago", Tiles.Lake(i), lake.Renderer.sharedMaterial, false);
                    pond.Holder.layer = WaterLayer;
                    pond.Fixed = true;
                    lakes.Add(pond.Renderer);
                }
            }
            if (map.Sea) Fixed("Mar", Tiles.Sea(), Water(new Color(0.012f, 0.085f, 0.16f), new Color(0.10f, 0.46f, 0.48f), 1f), false).Fixed = true;
            MeshBuilder streets = Tiles.Streets();
            if (streets != null) Fixed("Ruas", streets, map.Wide > 0f ? FloorOf(null, Surface.Asphalt) : ground, true);
            yield return Report(progress, 0.42f);

            // A versão de longe das estradas existe sempre; a fina e sólida também, menos nos mapas grandes, onde vem com os ladrilhos.
            List<int> under = new List<int>();
            places = new Place[Tiles.Tiles.Length];
            List<Stretch>[] roadsOf = new List<Stretch>[places.Length];
            for (int p = -1; p < Track.Extra.Length; p++)
            {
                RoadPath path = p < 0 ? (RoadPath)Track : Track.Extra[p];
                int chunks = WorldTiles.ChunksOf(path);
                for (int c = 0; c < chunks; c++)
                {
                    Surface s = p < 0 ? Track.ChunkSurface(c) : Track.Extra[p].Surface;
                    Material floor = p >= 0 && map.Explore ? FloorOf(Track.Extra[p].Look, s) : s == map.Road ? ground : alternate;
                    Mesh far = Keep(Tiles.Road(path, c, true, scratch).ToSealed("Estrada longe"));
                    Piece road;
                    if (Streaming && Application.isPlaying)
                    {
                        road = Take("Estrada", floor);
                        road.Near = null;
                        road.Far = far;
                        Show(road, false);
                        road.Range = 2100f;
                        Stretch stretch = new Stretch { Path = path, Chunk = c, Piece = road };
                        Tiles.TilesOf(path, c, under);
                        foreach (int i in under) { if (roadsOf[i] == null) roadsOf[i] = new List<Stretch>(); roadsOf[i].Add(stretch); }
                    }
                    else
                    {
                        road = Fixed("Estrada", Tiles.Road(path, c, false, scratch), floor, true);
                        road.Far = far;
                    }
                    road.Swap = 170f;
                    if (c % 12 == 11) yield return Report(progress, 0.42f + 0.18f * c / chunks);
                }
            }
            // Bandeiras dos checkpoints: só para ver, sem colisão.
            gates = new Piece[map.Explore ? 0 : Track.Checkpoints.Length];
            for (int i = 0; i < gates.Length; i++)
            {
                gates[i] = Fixed("Checkpoint", Signs.GateMesh(Track, i), City, false);
                gates[i].Range = 620f;
            }
            for (float d = 0f; d < Track.Length; d += 100f)
            {
                MeshBuilder signs = Signs.Roadside(Track, d, Mathf.Min(d + 100f, Track.Length), weak);
                if (signs.Vertices.Count > 0) Fixed("Placas", signs, Props, false).Range = 300f;
                MeshBuilder rails = new MeshBuilder();
                RallyCar.Props.Roadside(Tiles, d, Mathf.Min(d + 100f, Track.Length), rails, solids, weak);
                if (rails.Vertices.Count > 0) Fixed("Cercas e fios", rails, City, false).Range = 330f;
                if (d % 1000f == 900f) yield return Report(progress, 0.60f);
            }
            foreach (WorldTiles.Tile t in Tiles.Tiles)
            {
                if (t.X == 0) yield return Report(progress, 0.62f);
                MeshBuilder small = RallyCar.Props.Build(Tiles, t, weak, 2);
                if (small != null)
                {
                    Piece s = Fixed("Mobília das ruas", small, City, false);
                    s.Range = 260f;
                    s.Renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                MeshBuilder props = RallyCar.Props.Build(Tiles, t, weak, 1);
                foreach (RallyCar.Props.Item item in t.Items) if (Breakable.For(item) == null) RallyCar.Props.Solids(item, solids);
                // No nível baixo e no celular os prédios ficam lisos: numa cidade grande, os detalhes somam quase 30 MB.
                MeshBuilder trim = level == QualityTier.Low || GraphicsQuality.IsMobile && level < QualityTier.Extreme ? null : RallyCar.Props.Trim(Tiles, t);
                if (trim != null)
                {
                    Piece d = Fixed("Detalhes dos prédios", trim, City, false);
                    d.Range = 270f;
                    d.Renderer.shadowCastingMode = ShadowCastingMode.On;
                }
                if (props == null) continue;
                Piece p = Fixed("Enfeites", props, City, false);
                p.Range = map.Explore ? 1100f : map.Neon ? 900f : map.Sea ? 620f : 430f;
                p.Renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            if (Application.isPlaying)
            {
                Barriers();
                if (Wreck == null) Wreck = new GameObject("Destrocos").AddComponent<Wreckage>();
                Wreck.Setup(this, weak, root, City, Ground);
                foreach (int k in Wreck.Prepare()) if (k % 6 == 0) yield return Report(progress, 0.63f);
                if (TrafficNet.Fits(map))
                {
                    Traffic = new GameObject("Transito").AddComponent<Traffic>();
                    Traffic.transform.SetParent(root, false);
                    Traffic.Setup(this);
                    Traffic.SetQuality(level);
                }
                Life = new GameObject("Vida").AddComponent<CityLife>();
                Life.transform.SetParent(root, false);
                Snowfall flakes = FindAnyObjectByType<Snowfall>(FindObjectsInactive.Include);
                Life.Setup(this, weak, flakes != null ? flakes.Flake : null);
                Life.SetQuality(level);
            }
            else Wreckage.Blank();
            yield return Report(progress, 0.65f);

            MakeTrees();
            if (Application.isPlaying)
            {
                Field = new GameObject("Mato").AddComponent<Meadow>();
                Field.transform.SetParent(root, false);
                Field.Setup(this, grassMaterial, shrubMaterial, rockMaterial);
                Field.SetQuality(level);
            }
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = MakePlace(Tiles.Tiles[i]);
                if (roadsOf[i] != null) places[i].Roads.AddRange(roadsOf[i]);
                if (!Streaming && Application.isPlaying) Raise(places[i]);
                if (i % 8 == 7) yield return Report(progress, 0.65f + 0.35f * i / places.Length);
            }
            yield return Report(progress, 1f);
        }

        /// <summary>Montador dos ladrilhos e estradas: sempre o mesmo, para o carregamento não gerar lixo de memória.</summary>
        readonly MeshBuilder scratch = new MeshBuilder();
        readonly List<Renderer> lakes = new List<Renderer>();

        readonly List<Breakable> weak = new List<Breakable>();
        /// <summary>Quem cuida do que quebra; nulo fora do jogo.</summary>
        public Wreckage Wreck { get; private set; }
        /// <summary>Carros de rua do passeio livre; nulo nos mapas sem cidade nem asfalto e fora do jogo.</summary>
        public Traffic Traffic { get; private set; }
        /// <summary>Semáforos, pássaros, folhas e fumaça em volta da câmera; nulo fora do jogo.</summary>
        public CityLife Life { get; private set; }
        /// <summary>Capim, moitas e pedras soltas em volta da câmera (Média e Alta); nulo fora do jogo.</summary>
        public Meadow Field { get; private set; }
        QualityTier level = QualityTier.Medium;
        readonly List<RallyCar.Props.Solid> solids = new List<RallyCar.Props.Solid>();

        /// <summary>Caixas dos objetos em que o carro bate.</summary>
        void Barriers()
        {
            foreach (RallyCar.Props.Solid s in solids)
            {
                GameObject o = new GameObject("Obstaculo");
                o.transform.SetParent(root, false);
                o.transform.SetPositionAndRotation(s.Center, Quaternion.Euler(0f, s.Yaw * Mathf.Rad2Deg, 0f));
                BoxCollider c = o.AddComponent<BoxCollider>();
                c.size = s.Size;
                c.sharedMaterial = Ground;
            }
            solids.Clear();
        }

        Material Water(Color deep, Color shallow, float waves)
        {
            return Copy(Lake, m => { m.SetFloat("_Agua", waves); m.SetColor("_Fundo", deep.gamma); m.SetColor("_Raso", shallow.gamma); });
        }

        static object Report(System.Action<float> progress, float value) { if (progress != null) progress(value); return null; }

        /// <summary>Cópias dos materiais com as cores do mapa.</summary>
        void Paint()
        {
            ground = Copy(Snow, m => Floor(m, Map.RoadA, Map.RoadB, Map.Road == Surface.Asphalt));
            alternate = Map.AltA.a > 0f ? Copy(Snow, m => Floor(m, Map.AltA, Map.AltB, false)) : ground;
            floors.Clear();
            int flora = Tiles.Flora.Length;
            treeMaterial = new Material[flora];
            shrubMaterial = new Material[flora];
            grassMaterial = new Material[flora];
            rockMaterial = new Material[flora];
            for (int i = 0; i < flora; i++)
            {
                MapInfo sheet = Tiles.Flora[i];
                treeMaterial[i] = Copy(Trees, m =>
                {
                    m.SetTexture("_BaseMap", TreeCards.Broad(sheet.Trees) ? Leaves : Branch);
                    m.SetFloat("_Folha", sheet.Leaf.a > 0f ? 1f : 0f);
                });
                shrubMaterial[i] = i > 0 ? shrubMaterial[0] : Copy(Trees, m => { m.SetTexture("_BaseMap", Leaves); m.SetFloat("_Folha", 1f); });
                grassMaterial[i] = i > 0 ? grassMaterial[0] : Copy(Trees, m => { m.SetTexture("_BaseMap", Grass); m.SetFloat("_Folha", 1f); m.SetFloat("_Translucido", 0.8f); });
                rockMaterial[i] = Copy(Rocks, m => { m.SetColor("_TopoCor", sheet.RockTop); m.SetFloat("_NeveTopo", sheet.RockCover); });
            }
            cardMaterial = Cards;
        }

        void Floor(Material m, Color a, Color b, bool asphalt)
        {
            m.SetColor("_SoltaA", Map.LooseA);
            m.SetColor("_SoltaB", Map.LooseB);
            m.SetColor("_BatidaA", a);
            m.SetColor("_BatidaB", b);
            m.SetColor("_PlacaA", Map.PatchA);
            m.SetColor("_PlacaB", Map.PatchB);
            m.SetColor("_SoltaC", Map.BlendA);
            m.SetColor("_SoltaD", Map.BlendB);
            m.SetFloat("_Camadas", Map.Strata);
            m.SetFloat("_Molhado", Map.Wet);
            m.SetFloat("_Neve", Map.Snow);
            m.SetFloat("_Asfalto", asphalt ? Map.Wide > 0f ? 2f : 1f : 0f);
        }

        /// <summary>Piso das ruas e trilhas do mundo aberto, com as cores da pista do mapa que elas imitam.</summary>
        Material FloorOf(MapInfo look, Surface surface)
        {
            string key = (look == null ? "" : look.Key) + surface;
            Material m;
            if (floors.TryGetValue(key, out m)) return m;
            MapInfo from = look ?? Map;
            m = Copy(Snow, k =>
            {
                Floor(k, from.RoadA, from.RoadB, surface == Surface.Asphalt);
                if (surface == Surface.Asphalt) k.SetFloat("_Asfalto", 1f);
            });
            floors[key] = m;
            return m;
        }

        static readonly int BiomaMapa = Shader.PropertyToID("_BiomaMapa"), BiomaArea = Shader.PropertyToID("_BiomaArea"), Bioma = Shader.PropertyToID("_Bioma");

        /// <summary>Cores do chão de cada região do mundo aberto.</summary>
        void UploadBiomes()
        {
            Biomes b = Track.Biomes;
            Shader.SetGlobalVector(Bioma, b == null ? Vector4.zero : new Vector4(1f, 0.5f / b.Width, Map.CoastLine + 25f, 0f));
            if (b == null) return;
            Texture2D t = new Texture2D(b.Width * Biomes.Frames, b.Height, TextureFormat.RGBA32, false, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.LoadRawTextureData(b.Paint());
            t.Apply(false, true);
            created.Add(t);
            Shader.SetGlobalTexture(BiomaMapa, t);
            Shader.SetGlobalVector(BiomaArea, b.Area);
        }

        Material Copy(Material source, System.Action<Material> change)
        {
            Material m = new Material(source);
            change(m);
            created.Add(m);
            return m;
        }

        Texture2D shade;
        Coroutine shading;
        Vector3 casting;
        bool behind;

        /// <summary>O sol mudou de lugar: refaz a sombra do cenário aos poucos, sem travar.</summary>
        public void MoveSun()
        {
            if (Tiles == null || shade == null) return;
            if (shading != null)
            {
                // O sol anda devagar: termina a conta que já começou e só depois faz a próxima.
                if (Vector3.Angle(casting, SkyModel.SunDirection) < 15f) { behind = true; return; }
                StopCoroutine(shading);
            }
            behind = false;
            casting = SkyModel.SunDirection;
            shading = StartCoroutine(Shading(Tiles, shade));
        }

        IEnumerator Shading(WorldTiles tiles, Texture2D into)
        {
            byte[] map = tiles.TakeShade();
            IEnumerator<bool> work = tiles.BakeSun(SkyModel.SunDirection, map);
            while (true)
            {
                float stop = Time.realtimeSinceStartup + 0.004f;
                bool more = true;
                while (more && Time.realtimeSinceStartup < stop) more = work.MoveNext();
                if (into == null || tiles != Tiles) { shading = null; yield break; } // trocou de mapa no meio
                if (!more) break;
                yield return null;
            }
            into.LoadRawTextureData(map);
            into.Apply(false, false);
            tiles.Return(map);
            shading = null;
            if (behind) MoveSun();
        }

        /// <summary>Sombra do cenário fixo, calculada no carregamento: um byte por ponto de 1,2 m.</summary>
        void UploadShade()
        {
            Texture2D t = new Texture2D(Tiles.ShadeWidth, Tiles.ShadeHeight, TextureFormat.R8, false, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.LoadRawTextureData(Tiles.Shade);
            t.Apply(false, false); // continua editável: a sombra é refeita quando o sol muda
            created.Add(t);
            shade = t;
            Shader.SetGlobalTexture(SombraMapa, t);
            Shader.SetGlobalVector(SombraArea, new Vector4(Map.Center.x - Map.HalfX, Map.Center.y - Map.HalfZ, 0.5f / Map.HalfX, 0.5f / Map.HalfZ));
        }

        static readonly int LuzMapa = Shader.PropertyToID("_LuzMapa");

        /// <summary>Luz dos postes e letreiros no chão: qualquer mapa pode estar de noite.</summary>
        void UploadLamps()
        {
            Texture2D t = new Texture2D(Tiles.GlowWidth, Tiles.GlowHeight, TextureFormat.RGBA32, false, true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.LoadRawTextureData(Tiles.BakeLamps());
            t.Apply(false, true);
            created.Add(t);
            Shader.SetGlobalTexture(LuzMapa, t);
        }

        Mesh Keep(Mesh m) { created.Add(m); return m; }

        Piece Fixed(string label, MeshBuilder data, Material material, bool solid)
        {
            Piece p = Take(label, material);
            // Peça fixa não muda mais: basta a cópia da placa de vídeo, em formato menor. A sólida a física ainda lê.
            p.Near = Keep(solid ? data.ToMesh(label) : data.ToSealed(label));
            Show(p, solid);
            return p;
        }

        // ------------------------------------------------------------ peças e reaproveitamento
        Piece Take(string label, Material material)
        {
            Piece p;
            if (pool.Count > 0) { p = pool.Pop(); p.Holder.name = label; }
            else
            {
                p = new Piece();
                p.Holder = new GameObject(label);
                p.Holder.hideFlags = HideFlags.DontSave;
                p.Holder.transform.SetParent(root, false);
                p.Filter = p.Holder.AddComponent<MeshFilter>();
                p.Renderer = p.Holder.AddComponent<MeshRenderer>();
                p.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                p.Renderer.lightProbeUsage = LightProbeUsage.Off;
                p.Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                p.Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                p.Renderer.allowOcclusionWhenDynamic = false;
            }
            p.Renderer.sharedMaterial = material;
            p.Swap = 260f;
            p.Range = float.MaxValue;
            p.Far = null;
            p.Card = p.Fixed = false;
            p.Active = true;
            p.Renderer.forceRenderingOff = false;
            p.Holder.SetActive(true);
            pieces.Add(p);
            return p;
        }

        void Show(Piece p, bool solid)
        {
            p.Filter.sharedMesh = p.Near != null ? p.Near : p.Far;
            p.Box = p.Filter.sharedMesh.bounds;
            if (!solid || !Application.isPlaying) { if (p.Solid != null) p.Solid.enabled = false; return; }
            if (p.Solid == null)
            {
                p.Solid = p.Holder.AddComponent<MeshCollider>();
                p.Solid.sharedMaterial = Ground;
                p.Solid.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.UseFastMidphase;
            }
            p.Solid.sharedMesh = null;
            p.Solid.sharedMesh = p.Near;
            p.Solid.enabled = true;
        }

        /// <summary>Guarda a peça para o próximo ladrilho; a malha continua com ela.</summary>
        void Give(Piece p)
        {
            if (p == null) return;
            pieces.Remove(p);
            p.Active = false;
            if (p.Solid != null) p.Solid.enabled = false;
            p.Holder.SetActive(false);
            pool.Push(p);
        }

        Piece Streamed(string label, MeshBuilder data, Material material, float range)
        {
            if (data == null) return null;
            Piece p = Take(label, material);
            p.Range = range;
            // A malha de longe pertence ao ladrilho; a de perto acompanha a peça reaproveitada.
            p.Far = null;
            if (p.Near == null) p.Near = Keep(data.ToMesh(label)); else data.Fill(p.Near);
            Show(p, true);
            return p;
        }

        // ------------------------------------------------------------ ladrilhos
        Place MakePlace(WorldTiles.Tile tile)
        {
            Place o = new Place { Data = tile };
            Vector2 c = Tiles.TileCenter(tile);
            float high = Vegetation.HeightOf(Tiles.Flora[tile.Region].Trees) * 1.7f;
            o.Box = new Bounds(new Vector3(c.x, (tile.Low + tile.High + high) * 0.5f, c.y), new Vector3(WorldTiles.TileSize, tile.High - tile.Low + high, WorldTiles.TileSize));
            // Terreno: a versão de longe existe sempre; a de perto entra quando o ladrilho é carregado.
            Piece g = Take("Terreno", ground);
            g.Near = null;
            g.Far = Keep(Tiles.Terrain(tile, 2, scratch).ToSealed("Terreno longe"));
            Show(g, false);
            if (Streaming) g.Range = 2100f;
            o.Ground = g;
            // Prédios e casas ficam sempre: fazem parte do horizonte e são poucas malhas.
            MeshBuilder city = Tiles.City(tile);
            if (city != null)
            {
                o.City = Fixed("Predios", city, City, true);
                o.City.Renderer.shadowCastingMode = ShadowCastingMode.On;
            }
            MeshBuilder cards = Tiles.Cards(tile);
            if (cards != null)
            {
                o.Cards = Take("Arvores ao longe", cardMaterial);
                o.Cards.Near = Keep(cards.ToSealed("Arvores ao longe"));
                o.Cards.Card = true;
                if (Streaming) o.Cards.Range = 1500f;
                Show(o.Cards, false);
            }
            if (tile.Trees.Count == 0) return o;
            o.Trees = new Matrix4x4[tile.Trees.Count];
            o.Spheres = new Vector4[tile.Trees.Count];
            for (int i = 0; i < o.Trees.Length; i++)
            {
                WorldTiles.Tree t = tile.Trees[i];
                o.Trees[i] = Matrix4x4.TRS(t.Position, Quaternion.Euler(0f, t.Yaw * Mathf.Rad2Deg, 0f), t.Scale);
                float h = (t.Variant < Vegetation.Variants ? Vegetation.HeightOf(Tiles.Flora[t.Flora].Trees) : 1.4f) * t.Scale.y * 0.5f;
                o.Spheres[i] = new Vector4(t.Position.x, t.Position.y + h, t.Position.z, h + 1f);
            }
            return o;
        }

        readonly Stack<Mesh> spare = new Stack<Mesh>();

        /// <summary>Completa o ladrilho: relevo fino, pedras, prédios e tudo que é sólido.</summary>
        void Raise(Place o)
        {
            while (!o.Loaded) Advance(o);
        }

        /// <summary>Faz uma etapa só. No mundo aberto cada etapa cai em um quadro diferente, e o carregamento não trava o jogo.</summary>
        void Advance(Place o)
        {
            switch (o.Stage)
            {
                case 0:
                    // A estrada vem primeiro, um pedaço por vez: é nela que os carros estão.
                    if (o.Laid < o.Roads.Count) { Lay(o.Roads[o.Laid++]); return; }
                    MeshBuilder data = Tiles.Terrain(o.Data, 1, scratch);
                    if (spare.Count > 0) { o.Ground.Near = spare.Pop(); data.Fill(o.Ground.Near); }
                    else o.Ground.Near = Keep(data.ToMesh("Terreno"));
                    Show(o.Ground, false);
                    break;
                case 1: Show(o.Ground, true); break;
                case 2: o.Rocks = Streamed("Pedras", Tiles.Rocks(o.Data), rockMaterial[o.Data.Region], 420f); break;
                default: Trunks(o); break;
            }
            o.Stage++;
        }

        /// <summary>Volta para a versão de longe e devolve as peças para o estoque.</summary>
        void Lower(Place o)
        {
            while (o.Laid > 0) Lift(o.Roads[--o.Laid]);
            if (o.Stage == 0) return;
            o.Stage = 0;
            if (o.Ground.Solid != null) { o.Ground.Solid.sharedMesh = null; o.Ground.Solid.enabled = false; }
            spare.Push(o.Ground.Near);
            o.Ground.Near = null;
            Show(o.Ground, false);
            Give(o.Rocks);
            o.Rocks = null;
            if (o.Trunks != null) Kill(o.Trunks);
            o.Trunks = null;
            o.Stems = null;
        }

        readonly Stack<Mesh> spareRoad = new Stack<Mesh>();

        /// <summary>Põe de pé um pedaço de estrada; se outro ladrilho já pôs, só conta mais um.</summary>
        void Lay(Stretch s)
        {
            if (s.Users++ > 0) return;
            MeshBuilder data = Tiles.Road(s.Path, s.Chunk, false, scratch);
            if (spareRoad.Count > 0) { s.Piece.Near = spareRoad.Pop(); data.Fill(s.Piece.Near); }
            else s.Piece.Near = Keep(data.ToMesh("Estrada"));
            Show(s.Piece, true);
        }

        void Lift(Stretch s)
        {
            if (--s.Users > 0) return;
            if (s.Piece.Solid != null) { s.Piece.Solid.sharedMesh = null; s.Piece.Solid.enabled = false; }
            spareRoad.Push(s.Piece.Near);
            s.Piece.Near = null;
            Show(s.Piece, false);
        }

        void Trunks(Place o)
        {
            for (int i = 0; i < o.Data.Trees.Count; i++)
            {
                WorldTiles.Tree t = o.Data.Trees[i];
                if (!t.NearRoad && !Streaming || t.Variant >= Vegetation.Variants) continue;
                if (o.Trunks == null)
                {
                    o.Trunks = new GameObject("Troncos");
                    o.Trunks.transform.SetParent(root, false);
                    o.Stems = new CapsuleCollider[o.Data.Trees.Count];
                }
                CapsuleCollider c = o.Trunks.AddComponent<CapsuleCollider>();
                c.center = t.Position + Vector3.up * 2f;
                c.radius = 0.24f * t.Scale.x;
                c.height = 5f;
                c.sharedMaterial = Ground;
                c.enabled = o.Down == null || !o.Down[i];
                o.Stems[i] = c;
            }
        }

        // ------------------------------------------------------------ árvores que caem
        struct Felled { public int Place, Index; public float Time; }
        readonly List<Felled> felled = new List<Felled>();

        public WorldTiles.Tree TreeOf(Wreckage.Stem s) { return places[s.Place].Data.Trees[s.Index]; }

        /// <summary>Troncos em pé perto de um ponto, só nos ladrilhos prontos.</summary>
        public void StemsNear(Vector3 p, float range, List<Wreckage.Stem> into)
        {
            int last = -1, before = -1, old = -1;
            for (int k = 0; k < 4; k++)
            {
                int i = Tiles.TileIndex(p.x + (k % 2 == 0 ? -range : range), p.z + (k < 2 ? -range : range));
                if (i == last || i == before || i == old || places[i] == null || !places[i].Loaded) continue;
                old = before; before = last; last = i;
                Place o = places[i];
                for (int t = 0; t < o.Data.Trees.Count; t++)
                {
                    WorldTiles.Tree tree = o.Data.Trees[t];
                    if (tree.Variant >= Vegetation.Variants || o.Down != null && o.Down[t]) continue;
                    float dx = tree.Position.x - p.x, dz = tree.Position.z - p.z;
                    if (dx * dx + dz * dz > range * range) continue;
                    into.Add(new Wreckage.Stem { Place = i, Index = t, Position = tree.Position, Thick = 0.24f * tree.Scale.x, Tall = Vegetation.HeightOf(Tiles.Flora[tree.Flora].Trees) * tree.Scale.y });
                }
            }
        }

        /// <summary>Tira a árvore do lugar; falso se outro carro já derrubou.</summary>
        public bool Fell(Wreckage.Stem s)
        {
            Place o = places[s.Place];
            if (o.Down == null) o.Down = new bool[o.Data.Trees.Count];
            if (o.Down[s.Index]) return false;
            o.Down[s.Index] = true;
            if (o.Stems != null && o.Stems[s.Index] != null) o.Stems[s.Index].enabled = false;
            felled.Add(new Felled { Place = s.Place, Index = s.Index, Time = Time.time });
            return true;
        }

        public Mesh TreeModel(Wreckage.Stem s, out Material material)
        {
            WorldTiles.Tree t = TreeOf(s);
            material = treeMaterial[t.Flora];
            return near[t.Variant + t.Flora * Kinds].Mesh;
        }

        /// <summary>Devolve as árvores: todas, ou só as que caíram faz tempo e estão longe de todo mundo.</summary>
        public void Regrow(CarController[] cars, bool every)
        {
            for (int i = felled.Count - 1; i >= 0; i--)
            {
                Place o = places[felled[i].Place];
                int k = felled[i].Index;
                if (!every && (Time.time - felled[i].Time < 60f || Wreckage.Close(cars, o.Data.Trees[k].Position, 220f))) continue;
                o.Down[k] = false;
                if (o.Stems != null && o.Stems[k] != null) o.Stems[k].enabled = true;
                felled.RemoveAt(i);
            }
        }

        Piece[] gates = new Piece[0];
        MaterialPropertyBlock shine;
        static readonly int Realce = Shader.PropertyToID("_Realce");

        /// <summary>Destaca o próximo checkpoint, que pulsa; os outros ficam mais apagados. -1 esconde todos (passeio livre).</summary>
        public void MarkGate(int next, float time)
        {
            if (shine == null) shine = new MaterialPropertyBlock();
            for (int i = 0; i < gates.Length; i++)
            {
                GameObject o = gates[i].Holder;
                if (o.activeSelf != next >= 0) o.SetActive(next >= 0);
                if (next < 0) continue;
                bool last = i == gates.Length - 1;
                shine.SetFloat(Realce, i == next ? 1.35f + 0.55f * Mathf.Sin(time * 5f) : last ? 0.9f : 0.45f);
                gates[i].Renderer.SetPropertyBlock(shine);
            }
        }

        /// <summary>Garante chão sólido em volta de um ponto, já. Usado ao recolocar um carro na pista.</summary>
        public void Require(Vector3 p, float margin)
        {
            if (!Streaming) return;
            for (int k = 0; k < 4; k++) Raise(places[Tiles.TileIndex(p.x + (k % 2 * 2 - 1) * margin, p.z + (k / 2 * 2 - 1) * margin)]);
        }

        void Stream(Vector3 eye)
        {
            // No máximo uma etapa de um ladrilho por quadro: o trabalho fica diluído e não trava.
            Place best = null;
            float bestDistance = LoadRange * LoadRange;
            for (int i = 0; i < places.Length; i++)
            {
                Place o = places[i];
                if (o.Empty && Mathf.Abs(o.Box.center.x - eye.x) > LoadRange + WorldTiles.TileSize) continue;
                float d = Flat(o.Box, eye);
                if (!o.Loaded && d < bestDistance) { bestDistance = d; best = o; }
                if (!o.Empty && d > UnloadRange * UnloadRange && !Anchored(o)) Lower(o);
            }
            // Carros longe da câmera também ganham o chão adiantado: 40 m antes de entrar no ladrilho, e não em cima da hora.
            for (int i = 0; i < Anchors.Count; i++)
            {
                if (Anchors[i] == null || !Anchors[i].gameObject.activeInHierarchy) continue;
                Vector3 p = Anchors[i].position;
                Require(p, 12f);
                for (int k = 0; k < 4; k++)
                {
                    Place o = places[Tiles.TileIndex(p.x + (k % 2 * 2 - 1) * 55f, p.z + (k / 2 * 2 - 1) * 55f)];
                    if (o.Loaded) continue;
                    float d = Flat(o.Box, p);
                    if (d < bestDistance) { bestDistance = d; best = o; }
                }
            }
            // Um carro pode ter acabado de completar este mesmo ladrilho.
            if (best != null && !best.Loaded) Advance(best);
        }

        bool Anchored(Place o)
        {
            for (int i = 0; i < Anchors.Count; i++) if (Anchors[i] != null && Anchors[i].gameObject.activeInHierarchy && Flat(o.Box, Anchors[i].position) < 90f * 90f) return true;
            return false;
        }

        /// <summary>Distância ao quadrado até a caixa, sem contar a altura.</summary>
        static float Flat(Bounds b, Vector3 p)
        {
            float x = Mathf.Max(0f, Mathf.Abs(p.x - b.center.x) - b.extents.x), z = Mathf.Max(0f, Mathf.Abs(p.z - b.center.z) - b.extents.z);
            return x * x + z * z;
        }

        // ------------------------------------------------------------ o que desenhar
        void LateUpdate()
        {
            if (!Application.isPlaying || places.Length == 0 || places[places.Length - 1] == null || Eye == null) return;
            Vector3 eye = Eye.transform.position;
            if (Streaming) Stream(eye);
            // O reflexo acompanha o lago mais perto.
            for (int i = 0; i < lakes.Count && lakes.Count > 1; i++) if (lakes[i].bounds.SqrDistance(eye) < LakeRenderer.bounds.SqrDistance(eye)) LakeRenderer = lakes[i];
            // Um lote de peças por quadro: em poucos quadros todas são revistas.
            // As que estão além do alcance custam quase nada e não gastam a vez das outras.
            int most = Mathf.Min(200, pieces.Count);
            for (int i = 0, full = 0; i < most && full < 32; i++)
            {
                next = next + 1 < pieces.Count ? next + 1 : 0;
                if (Review(pieces[next], eye)) full++;
            }
            DrawTrees(eye);
        }

        /// <summary>Revê tudo de uma vez, por exemplo quando a câmera muda de lugar.</summary>
        public void ReviewAll()
        {
            if (Eye == null || Tiles == null) return;
            Vector3 eye = Eye.transform.position;
            for (int i = 0; i < pieces.Count; i++) Review(pieces[i], eye);
        }

        /// <summary>Decide se a peça aparece e com que detalhe; falso quando ela estava fora de alcance.</summary>
        bool Review(Piece p, Vector3 eye)
        {
            if (p.Fixed) return false;
            float d = Mathf.Sqrt(Flat(p.Box, eye));
            bool near = d <= p.Range * view, off = !near || d > 40f && Tiles.Hidden(eye, p.Box.min, p.Box.max);
            if (p.Card) { p.Active = !off; return near; } // quem liga é DrawTrees
            if (p.Renderer.forceRenderingOff != off) p.Renderer.forceRenderingOff = off;
            if (p.Far == null || p.Near == null) return near;
            Mesh want = d < p.Swap * view ? p.Near : p.Far;
            if (p.Filter.sharedMesh != want) p.Filter.sharedMesh = want;
            return near;
        }

        void MakeTrees()
        {
            int flora = Tiles.Flora.Length, kinds = Kinds * flora;
            near = new Batch[kinds];
            middle = new Batch[kinds];
            shadow = new Batch[kinds];
            cards = new Batch[kinds];
            for (int i = 0; i < kinds; i++)
            {
                near[i] = new Batch { Mesh = Keep(Vegetation.Model(Tiles.Flora[i / Kinds], i % Kinds, treeDetail).ToMesh("Arvore")) };
                middle[i] = new Batch { Mesh = Keep(Vegetation.Model(Tiles.Flora[i / Kinds], i % Kinds, 0).ToMesh("Arvore simples")) };
                shadow[i] = new Batch { Mesh = middle[i].Mesh };
                if (i % Kinds >= Vegetation.Variants) continue;
                MeshBuilder one = new MeshBuilder();
                Vegetation.Card(one, Tiles.Flora[i / Kinds].Trees, i % Kinds, Vector3.zero, 0f, Vector3.one);
                cards[i] = new Batch { Mesh = Keep(one.ToMesh("Cartao")) };
            }
        }

        void DrawTrees(Vector3 eye)
        {
            GeometryUtility.CalculateFrustumPlanes(Eye, planes);
            for (int i = 0; i < cards.Length; i++) if (cards[i] != null) cards[i].Count = 0;
            for (int i = 0; i < near.Length; i++) near[i].Count = middle[i].Count = shadow[i].Count = 0;
            float range = treeFar + 40f;
            Vector3 sun = SkyModel.SunDirection;
            for (int k = 0; k < places.Length; k++)
            {
                Place o = places[k];
                if (o.Trees == null) continue;
                bool far = Flat(o.Box, eye) > range * range;
                if (o.Cards != null)
                {
                    bool off = !far || !o.Cards.Active;
                    if (o.Cards.Renderer.forceRenderingOff != off) o.Cards.Renderer.forceRenderingOff = off;
                }
                if (far) continue;
                for (int i = 0; i < o.Trees.Length; i++)
                {
                    if (o.Down != null && o.Down[i]) continue;
                    Vector4 s = o.Spheres[i];
                    float dx = s.x - eye.x, dz = s.z - eye.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    int variant = o.Data.Trees[i].Variant + o.Data.Trees[i].Flora * Kinds;
                    if (cards[variant] == null)
                    {
                        // Moita: some aos poucos de vista, com metade da distância das árvores.
                        if (d < treeFar * 0.75f && !Outside(s)) (d < treeNear * 0.6f ? near[variant] : middle[variant]).Add(ref o.Trees[i]);
                        continue;
                    }
                    // Quem está fora da tela mas do lado do sol ainda pode fazer sombra no que aparece.
                    if (d < treeShadow && (d < treeShadow * 0.6f || dx * sun.x + dz * sun.z > 0f)) shadow[variant].Add(ref o.Trees[i]);
                    if (Outside(s)) continue;
                    (d < treeNear ? near[variant] : d < treeFar ? middle[variant] : cards[variant]).Add(ref o.Trees[i]);
                }
            }
            Bounds all = new Bounds(eye, Vector3.one * 900f);
            for (int i = 0; i < near.Length; i++)
            {
                int kind = i % Kinds, f = i / Kinds;
                Material m = kind < Vegetation.Variants ? treeMaterial[f] : kind < Vegetation.Variants + Vegetation.Shrubs ? shrubMaterial[f] : grassMaterial[f];
                Draw(near[i], m, ShadowCastingMode.Off, all);
                Draw(middle[i], m, ShadowCastingMode.Off, all);
                Draw(shadow[i], treeMaterial[f], ShadowCastingMode.ShadowsOnly, all);
            }
            for (int i = 0; i < cards.Length; i++) if (cards[i] != null) Draw(cards[i], cardMaterial, ShadowCastingMode.Off, all);
        }

        bool Outside(Vector4 s)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 n = planes[i].normal;
                if (n.x * s.x + n.y * s.y + n.z * s.z + planes[i].distance < -s.w) return true;
            }
            return false;
        }

        static void Draw(Batch b, Material material, ShadowCastingMode mode, Bounds area)
        {
            if (b.Count == 0) return;
            RenderParams p = new RenderParams(material);
            p.worldBounds = area;
            p.shadowCastingMode = mode;
            p.receiveShadows = true;
            p.lightProbeUsage = LightProbeUsage.Off;
            Graphics.RenderMeshInstanced(p, b.Mesh, 0, b.Items, b.Count);
        }

        // ------------------------------------------------------------ limpeza
        void Clear()
        {
            pieces.Clear();
            pool.Clear();
            spare.Clear();
            spareRoad.Clear();
            lakes.Clear();
            places = new Place[0];
            near = middle = shadow = cards = new Batch[0];
            solids.Clear();
            weak.Clear();
            felled.Clear();
            if (Wreck != null) Wreck.Clear();
            Life = null;
            Field = null;
            Traffic = null; // o objeto vai embora junto com o cenário
            LakeRenderer = null;
            next = 0;
            if (root != null) { root.gameObject.SetActive(false); Kill(root.gameObject); }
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
