using UnityEngine;

namespace RallyCar
{
    /// <summary>A ordem é a coluna de cada espécie na foto das árvores (TreeCards).</summary>
    public enum TreeKind { SnowPine, GreenPine, Dry, Round, Palm, Cactus, Maple }
    /// <summary>Onde aparece o segundo tipo de chão: na praia, nas encostas ou em manchas.</summary>
    public enum Blend { None, Shore, Slope, Patches, Town }
    /// <summary>Que objetos enfeitam o mapa (Props.cs).</summary>
    public enum Theme { Snow, Mountain, Dry, Town, Coast, Canyon, Autumn, Neon }
    public enum Rail { None, Steel, Wood, Concrete }

    /// <summary>Estrada extra do mundo aberto, que liga pontos fora do circuito.</summary>
    public class RoadPlan
    {
        public Vector2[] Points;
        public float[] Radii;
        public Surface Surface;
        /// <summary>Mapa que empresta as cores da pista; vazio usa as do próprio mapa.</summary>
        public string Look;
        /// <summary>As pontas que caem perto da estrada principal vão até o meio dela.</summary>
        public bool Snap;
    }

    /// <summary>
    /// Ficha de um mapa: traçado, relevo, pisos, vegetação e cores. Para criar um mapa novo basta mais uma ficha em All.
    /// </summary>
    public class MapInfo
    {
        public string Key, Name, Summary;
        public int Price, Laps = 2;
        /// <summary>Multiplica as moedas ganhas na corrida.</summary>
        public float Reward = 1f;

        // Traçado. Com Radii nulo a curva passa pelos pontos; com Radii os pontos são cantos arredondados por esse raio.
        public Vector2[] Controls;
        public float[] Radii;
        public float StartOffset = 24f;
        public int Checkpoints = 6;
        public float[] JumpAt = new float[0], JumpHeight = new float[0];
        public RoadPlan[] Extra = new RoadPlan[0];

        /// <summary>Metros a mais de cada lado da pista: rodovia de quatro faixas.</summary>
        public float Wide;
        /// <summary>Só para explorar: sem corrida, voltas ou largada.</summary>
        public bool Explore;
        /// <summary>Regiões do mundo aberto; nulo nos mapas de uma paisagem só.</summary>
        public Biomes.Zone[] Zones;
        /// <summary>O dia vira noite e a noite vira dia.</summary>
        public bool Cycle;

        // Relevo.
        public Vector2 Center;
        public int TilesX = 8, TilesZ = 8;
        public float Hills = 13f, HillsScale = 210f, Bumps = 4f, Edge = 18f, Offset;
        /// <summary>Altura das serras que nascem longe das estradas.</summary>
        public float Range = 50f;
        /// <summary>Maciços que a própria estrada sobe: x, z, raio e altura.</summary>
        public Vector4[] Massifs = new Vector4[0];
        /// <summary>Outros lagos, no nível do primeiro: x, z e os dois raios.</summary>
        public Vector4[] Ponds = new Vector4[0];
        /// <summary>Vilas: x, z e número de casas, em volta da estrada mais próxima.</summary>
        public Vector3[] Villages = new Vector3[0];
        public int RoadSmooth = 20;
        public float Berm = 0.72f;
        public bool Lake;
        public Vector2 LakeCenter = V(352f, 214f), LakeRadius = V(62f, 66f);
        /// <summary>Lago de água, em vez de gelo.</summary>
        public bool Water;
        /// <summary>Mar a oeste da linha x = CoastLine.</summary>
        public bool Sea;
        public float CoastLine;
        /// <summary>Altura dos platôs de pedra; 0 = sem eles.</summary>
        public float Mesa;
        /// <summary>Distância da pista em que o relevo natural volta a valer, e altura das montanhas do horizonte.</summary>
        public float Verge = 62f, Peaks = 1f;
        /// <summary>Área da cidade (x mínimo, z mínimo) e número de quarteirões por lado; 0 = sem cidade.</summary>
        public Vector2 CityMin;
        public int CityBlocks;
        public float CityTall = 1f;
        /// <summary>Casas espalhadas pelo campo.</summary>
        public int Houses;
        public const float Street = 96f, StreetHalf = 8f;

        // Pisos.
        public Surface Road = Surface.PackedSnow, Ground = Surface.DeepSnow, Patch = Surface.Ice;
        public float PatchFrom = 0.22f, PatchTo = 0.42f;
        /// <summary>Piso alternado a cada trecho de 6 pedaços de estrada (só mundo aberto).</summary>
        public Surface RoadAlt = Surface.PackedSnow;
        public bool Alternate;

        // Vegetação e pedras.
        public TreeKind Trees = TreeKind.SnowPine;
        public float TreeDensity = 1f, RockChance = 0.17f;
        /// <summary>Moitas perto da estrada; 0 = nenhuma.</summary>
        public float Shrubs;
        /// <summary>Capim alto na beira da estrada, de 0 a 1, e a cor dele.</summary>
        public float Grass;
        public Color GrassLeaf = C(0.40f, 0.46f, 0.20f);
        public Color ShrubLeaf = C(0.30f, 0.36f, 0.16f);
        public Theme Theme = Theme.Snow;
        public Rail Rail = Rail.None;

        // Aparência (cores em sRGB).
        public Color LooseA = C(0.906f, 0.93f, 0.963f), LooseB = C(0.978f, 0.982f, 0.989f);
        public Color RoadA = C(0.765f, 0.797f, 0.839f), RoadB = C(0.925f, 0.94f, 0.958f);
        public Color AltA, AltB;
        public Color PatchA = C(0.397f, 0.496f, 0.557f), PatchB = C(0.767f, 0.832f, 0.872f);
        public Color Leaf = new Color(0f, 0f, 0f, 0f), RockTop = C(0.945f, 0.958f, 0.977f), Mountain = C(0.945f, 0.958f, 0.977f);
        /// <summary>Segundo chão: areia, rocha ou folhas caídas.</summary>
        public Blend Blend = Blend.None;
        public Color BlendA = C(0.6f, 0.5f, 0.4f), BlendB = C(0.7f, 0.6f, 0.5f);
        /// <summary>Camadas coloridas nas encostas, como em um cânion.</summary>
        public float Strata;
        /// <summary>Cor que multiplica as pedras e as montanhas.</summary>
        public Color Stone = Color.white;
        /// <summary>Quanto o piso brilha por dentro e solta cristais: 1 na neve, 0 na terra.</summary>
        public float Snow = 1f, RockCover = 1f, MountainCover = 1f;
        public Color Dust = new Color(0.95f, 0.97f, 1f, 1f);
        public Color Fog = new Color(0.42f, 0.47f, 0.60f), FogSun = new Color(1.05f, 0.68f, 0.42f);
        public float FogDensity = 0.00125f;
        public bool Snowfall = true;
        /// <summary>Hora do dia na opção automática: 1 manhã, 2 dia, 3 entardecer, 4 noite.</summary>
        public int Hour = 3;
        /// <summary>Prédios com contorno de neon e holograma no parque.</summary>
        public bool Neon;
        /// <summary>Asfalto molhado mesmo sem chuva.</summary>
        public float Wet;

        public float HalfX { get { return TilesX * WorldTiles.TileSize * 0.5f; } }
        public float HalfZ { get { return TilesZ * WorldTiles.TileSize * 0.5f; } }

        public static int IndexOf(string key)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Key == key) return i;
            return 0;
        }
        public static MapInfo Of(string key) { return Landscape(key) ?? All[IndexOf(key)]; }

        static MapInfo peaks, jungle, dunes;
        /// <summary>
        /// Paisagens que só existem dentro da GRANDE ROTA: cópias de um mapa com outro chão, relevo e vegetação. A chave delas
        /// continua a do mapa de origem, para as placas e os objetos.
        /// </summary>
        static MapInfo Landscape(string key)
        {
            MapInfo m;
            switch (key)
            {
                case "picos":
                    if (peaks != null) return peaks;
                    m = peaks = (MapInfo)All[IndexOf("neve")].MemberwiseClone();
                    m.Name = "PICOS GELADOS"; m.Hills = 22f; m.Edge = 30f; m.Range = 210f; m.TreeDensity = 0.8f; m.RockChance = 0.30f;
                    return m;
                case "mata":
                    if (jungle != null) return jungle;
                    m = jungle = (MapInfo)All[IndexOf("litoral")].MemberwiseClone();
                    m.Name = "MATA TROPICAL"; m.Hills = 20f; m.Range = 85f; m.TreeDensity = 1.9f; m.Blend = Blend.Slope; m.RockChance = 0.2f;
                    m.LooseA = C(0.20f, 0.30f, 0.12f); m.LooseB = C(0.34f, 0.43f, 0.18f); m.BlendA = C(0.30f, 0.25f, 0.18f); m.BlendB = C(0.42f, 0.36f, 0.26f);
                    m.RoadA = C(0.42f, 0.24f, 0.15f); m.RoadB = C(0.60f, 0.38f, 0.25f); m.GrassLeaf = C(0.34f, 0.47f, 0.18f); m.RockTop = C(0.30f, 0.38f, 0.18f);
                    m.Fog = new Color(0.44f, 0.56f, 0.58f); m.FogDensity = 0.0014f;
                    return m;
                case "dunas":
                    if (dunes != null) return dunes;
                    m = dunes = (MapInfo)All[IndexOf("canion")].MemberwiseClone();
                    m.Name = "DUNAS DO SOL"; m.Hills = 15f; m.Bumps = 7f; m.Mesa = 0f; m.Verge = 62f; m.Range = 46f; m.Strata = 0f; m.TreeDensity = 0.14f; m.RockChance = 0.05f; m.Shrubs = 0.25f; m.Grass = 0.1f;
                    m.Ground = Surface.Sand; m.Blend = Blend.Patches; m.Stone = new Color(1.5f, 1.15f, 0.8f, 1f);
                    m.LooseA = C(0.76f, 0.59f, 0.37f); m.LooseB = C(0.90f, 0.76f, 0.53f); m.BlendA = C(0.70f, 0.52f, 0.32f); m.BlendB = C(0.84f, 0.67f, 0.44f);
                    m.RoadA = C(0.60f, 0.45f, 0.29f); m.RoadB = C(0.78f, 0.63f, 0.44f);
                    return m;
                default: return null;
            }
        }

        static Biomes.Zone Z(string key, float x, float z, float pull = 0f) { return new Biomes.Zone { Key = key, At = V(x, z), Pull = pull }; }
        static RoadPlan R(Surface surface, string look, float radius, params Vector2[] points)
        {
            float[] radii = new float[points.Length];
            for (int i = 0; i < radii.Length; i++) radii[i] = radius;
            return new RoadPlan { Surface = surface, Look = look, Points = points, Radii = radii };
        }
        /// <summary>Estrada que sai da principal e volta para ela, ou para outra que já foi feita.</summary>
        static RoadPlan Loop(Surface surface, string look, float radius, params Vector2[] points) { RoadPlan p = R(surface, look, radius, points); p.Snap = true; return p; }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        public static readonly MapInfo[] All =
        {
            // Mapa original: os números são os mesmos de sempre, para os recordes continuarem valendo.
            new MapInfo
            {
                Key = "neve", Name = "VALE BRANCO", Summary = "Neve, gelo e um lago congelado", Price = 0, Laps = 2, Reward = 1f,
                Center = V(340f, 125f), TilesX = 12, TilesZ = 12, Range = 75f, Lake = true,
                Extra = new[]
                {
                    Loop(Surface.PackedSnow, null, 90f, V(0, 60), V(-140, 90), V(-300, 40), V(-420, 180), V(-380, 380), V(-220, 520), V(0, 560), V(150, 470), V(150, 350)),
                    Loop(Surface.PackedSnow, null, 100f, V(662, 140), V(800, 150), V(930, 60), V(1010, -120), V(900, -300), V(700, -380), V(500, -330), V(455, -200), V(455, -52))
                },
                Controls = new[]
                {
                    V(0, 0), V(0, 130), V(18, 250), V(90, 340), V(205, 345), V(275, 265), V(235, 165), V(290, 80),
                    V(395, 95), V(455, 205), V(425, 330), V(490, 440), V(620, 435), V(690, 325), V(640, 205), V(670, 80),
                    V(625, -45), V(510, -75), V(400, -20), V(290, -45), V(230, -150), V(110, -200), V(15, -125)
                },
                JumpAt = new[] { 250f, 955f, 1850f, 2470f }, JumpHeight = new[] { 1.2f, 1.45f, 1.7f, 1.4f }
            },
            new MapInfo
            {
                Hour = 1, Key = "serra", Name = "SERRA ALTA", Summary = "Cascalho, grampos e subidas fortes", Price = 800, Laps = 2, Reward = 1.25f,
                Center = V(330f, 110f), TilesX = 12, TilesZ = 12, Range = 150f,
                Extra = new[]
                {
                    Loop(Surface.Gravel, null, 70f, V(0, 60), V(-150, 40), V(-300, 120), V(-400, 280), V(-330, 440), V(-380, 600), V(-200, 680), V(-20, 620), V(70, 500), V(105, 375)),
                    Loop(Surface.Gravel, null, 70f, V(697, 65), V(840, 90), V(980, 200), V(1060, 380), V(940, 520), V(980, 680), V(780, 740), V(620, 640), V(570, 520), V(545, 400))
                }, Hills = 46f, HillsScale = 330f, Bumps = 6f, Edge = 46f, RoadSmooth = 46, Berm = 0.30f, Offset = 61f,
                Controls = new[]
                {
                    V(0, 0), V(0, 120), V(-20, 240), V(50, 350), V(160, 390), V(230, 320), V(170, 230), V(210, 140), V(310, 130),
                    V(370, 220), V(330, 320), V(390, 420), V(510, 440), V(570, 350), V(500, 260), V(560, 160), V(680, 130), V(700, 0),
                    V(600, -70), V(500, 0), V(400, -20), V(390, -130), V(270, -190), V(130, -150), V(30, -130)
                },
                JumpAt = new[] { 330f, 1215f, 2560f }, JumpHeight = new[] { 0.9f, 1.1f, 1.2f },
                Road = Surface.Gravel, Ground = Surface.Grass, Patch = Surface.Mud, PatchFrom = 0.46f, PatchTo = 0.66f,
                Trees = TreeKind.GreenPine, TreeDensity = 1.25f, RockChance = 0.30f,
                LooseA = C(0.30f, 0.35f, 0.20f), LooseB = C(0.47f, 0.49f, 0.29f), RoadA = C(0.40f, 0.37f, 0.34f), RoadB = C(0.63f, 0.59f, 0.54f),
                PatchA = C(0.20f, 0.17f, 0.14f), PatchB = C(0.34f, 0.28f, 0.22f), Leaf = new Color(0.22f, 0.31f, 0.16f, 1f), RockTop = C(0.42f, 0.45f, 0.28f),
                Theme = Theme.Mountain, Grass = 0.8f, GrassLeaf = C(0.42f, 0.46f, 0.24f), Shrubs = 0.8f, ShrubLeaf = C(0.26f, 0.34f, 0.15f), Blend = Blend.Slope, BlendA = C(0.33f, 0.31f, 0.28f), BlendB = C(0.47f, 0.45f, 0.40f),
                Snow = 0f, RockCover = 0.55f, MountainCover = 0.85f, Dust = new Color(0.66f, 0.60f, 0.52f, 1f),
                Fog = new Color(0.36f, 0.43f, 0.55f), FogDensity = 0.00105f, Snowfall = false
            },
            new MapInfo
            {
                Hour = 2, Key = "terra", Name = "SERTÃO", Summary = "Terra solta, poeira, lama e saltos", Price = 1500, Laps = 2, Reward = 1.5f,
                Center = V(330f, 110f), TilesX = 12, TilesZ = 12, Range = 42f,
                Extra = new[]
                {
                    Loop(Surface.Dirt, null, 80f, V(0, 75), V(-160, 90), V(-320, -20), V(-430, 160), V(-400, 360), V(-240, 500), V(-60, 480), V(40, 420), V(92, 308)),
                    Loop(Surface.Dirt, null, 80f, V(648, -60), V(800, -80), V(960, 40), V(1040, 240), V(960, 440), V(800, 560), V(640, 590), V(570, 510), V(566, 418))
                }, Hills = 11f, HillsScale = 170f, Bumps = 3.5f, Edge = 15f, Berm = 0.45f, Offset = 143f,
                Controls = new[]
                {
                    V(0, 0), V(0, 150), V(40, 280), V(150, 330), V(250, 270), V(290, 160), V(390, 130), V(450, 220), V(420, 340),
                    V(500, 430), V(630, 400), V(690, 280), V(600, 190), V(560, 90), V(650, 0), V(640, -120), V(520, -170), V(420, -90),
                    V(320, -30), V(210, -70), V(180, -180), V(80, -210), V(5, -130)
                },
                JumpAt = new[] { 235f, 1225f, 1485f, 2120f, 2700f }, JumpHeight = new[] { 1.4f, 1.7f, 1.3f, 1.8f, 1.4f },
                Road = Surface.Dirt, Ground = Surface.Grass, Patch = Surface.Mud, PatchFrom = 0.25f, PatchTo = 0.45f,
                Trees = TreeKind.Dry, TreeDensity = 0.55f, RockChance = 0.16f,
                LooseA = C(0.52f, 0.40f, 0.24f), LooseB = C(0.68f, 0.56f, 0.35f), RoadA = C(0.52f, 0.31f, 0.18f), RoadB = C(0.74f, 0.49f, 0.30f),
                PatchA = C(0.23f, 0.14f, 0.09f), PatchB = C(0.38f, 0.24f, 0.15f), Leaf = new Color(0.40f, 0.37f, 0.17f, 1f), RockTop = C(0.60f, 0.45f, 0.30f), Mountain = C(0.55f, 0.42f, 0.32f),
                Theme = Theme.Dry, Grass = 0.75f, GrassLeaf = C(0.66f, 0.54f, 0.30f), Shrubs = 0.9f, ShrubLeaf = C(0.44f, 0.40f, 0.20f), Blend = Blend.Patches, BlendA = C(0.43f, 0.38f, 0.20f), BlendB = C(0.58f, 0.52f, 0.30f),
                Snow = 0f, RockCover = 0.4f, MountainCover = 0.5f, Dust = new Color(0.78f, 0.56f, 0.38f, 1f),
                Fog = new Color(0.56f, 0.46f, 0.42f), FogSun = new Color(1.10f, 0.70f, 0.42f), FogDensity = 0.0016f, Snowfall = false
            },
            new MapInfo
            {
                Hour = 2, Key = "aberto", Name = "MUNDO ABERTO", Summary = "Cidade, asfalto e estradas do campo", Price = 2500, Laps = 1, Reward = 1.8f,
                Center = V(0f, 0f), TilesX = 18, TilesZ = 16, Range = 60f, Villages = new[] { new Vector3(-940f, 480f, 9f), new Vector3(1120f, 320f, 9f), new Vector3(240f, -1000f, 9f) }, Hills = 15f, HillsScale = 260f, Bumps = 3f, Edge = 14f, RoadSmooth = 34, Berm = 0.10f, Offset = 217f,
                StartOffset = 60f, Checkpoints = 8, CityMin = V(-720f, -240f), CityBlocks = 5,
                Controls = new[]
                {
                    V(-624, 144), V(-432, 144), V(-432, 48), V(60, 48), V(240, 200), V(560, 330), V(760, 120), V(640, -160),
                    V(760, -420), V(480, -560), V(200, -380), V(0, -560), V(-300, -480), V(-624, -500)
                },
                Radii = new[] { 20f, 20f, 20f, 150f, 130f, 110f, 90f, 80f, 85f, 110f, 80f, 85f, 160f, 60f },
                Extra = new[]
                {
                    new RoadPlan { Points = new[] { V(-240, -48), V(100, -70), V(330, -170), V(640, -150) }, Radii = new[] { 0f, 160f, 140f, 0f }, Surface = Surface.Asphalt },
                    new RoadPlan { Points = new[] { V(-336, 240), V(-336, 420), V(-60, 500), V(220, 430), V(400, 266) }, Radii = new[] { 0f, 90f, 130f, 120f, 0f }, Surface = Surface.Dirt },
                    // Avenida do oeste e três voltas pelo campo, com vilas.
                    Loop(Surface.Asphalt, null, 130f, V(-720, -48), V(-880, -60), V(-1060, -180), V(-1160, -420), V(-1020, -600), V(-820, -500), V(-624, -380)),
                    Loop(Surface.Dirt, null, 110f, V(80, 465), V(20, 620), V(-60, 760), V(-280, 880), V(-560, 900), V(-820, 780), V(-940, 480), V(-880, 260), V(-720, 240)),
                    Loop(Surface.Dirt, null, 110f, V(700, -20), V(880, -40), V(1060, 80), V(1140, 320), V(1020, 560), V(760, 680), V(540, 620), V(460, 460), V(470, 293)),
                    Loop(Surface.Dirt, null, 110f, V(620, -490), V(680, -640), V(840, -780), V(760, -980), V(520, -1060), V(240, -1000), V(40, -880), V(-130, -740), V(-150, -520))
                },
                JumpAt = new[] { 2005f, 2860f }, JumpHeight = new[] { 1.1f, 1.2f },
                Road = Surface.Asphalt, RoadAlt = Surface.Dirt, Alternate = true, Ground = Surface.Grass, Patch = Surface.Mud, PatchFrom = 0.42f, PatchTo = 0.62f,
                Trees = TreeKind.Round, TreeDensity = 0.75f, RockChance = 0.10f,
                LooseA = C(0.33f, 0.41f, 0.19f), LooseB = C(0.52f, 0.55f, 0.27f), RoadA = C(0.215f, 0.22f, 0.235f), RoadB = C(0.33f, 0.335f, 0.35f),
                AltA = C(0.47f, 0.35f, 0.23f), AltB = C(0.66f, 0.52f, 0.36f),
                PatchA = C(0.22f, 0.16f, 0.11f), PatchB = C(0.34f, 0.25f, 0.17f), Leaf = new Color(0.27f, 0.37f, 0.14f, 1f), RockTop = C(0.45f, 0.48f, 0.28f),
                Theme = Theme.Town, Grass = 1f, GrassLeaf = C(0.46f, 0.52f, 0.22f), Houses = 16, Shrubs = 0.6f, ShrubLeaf = C(0.29f, 0.39f, 0.16f), Blend = Blend.Town, BlendA = C(0.40f, 0.39f, 0.37f), BlendB = C(0.55f, 0.54f, 0.52f),
                Snow = 0f, RockCover = 0.5f, MountainCover = 0.7f, Dust = new Color(0.72f, 0.60f, 0.46f, 1f),
                Fog = new Color(0.45f, 0.49f, 0.60f), FogDensity = 0.00115f, Snowfall = false
            },
            new MapInfo
            {
                Hour = 2, Key = "litoral", Name = "COSTA AZUL", Summary = "Asfalto na beira da praia e coqueiros", Price = 3200, Laps = 2, Reward = 1.9f,
                Center = V(60f, -20f), TilesX = 12, TilesZ = 12, Range = 85f,
                Extra = new[]
                {
                    Loop(Surface.Asphalt, null, 100f, V(-85, 417), V(-120, 540), V(-160, 680), V(-40, 790), V(150, 790), V(330, 700), V(440, 560), V(420, 440), V(420, 320)),
                    Loop(Surface.Asphalt, null, 100f, V(535, -20), V(680, -30), V(800, -160), V(840, -360), V(700, -520), V(520, -640), V(380, -580), V(350, -430), V(212, -395))
                }, Hills = 24f, HillsScale = 300f, Bumps = 4f, Edge = 26f, RoadSmooth = 40, Berm = 0.10f, Offset = 311f,
                Sea = true, CoastLine = -262f, Peaks = 0.55f, Houses = 12,
                Controls = new[]
                {
                    V(-190, -330), V(-172, -190), V(-196, -40), V(-168, 110), V(-196, 260), V(-150, 390), V(-20, 430), V(70, 340), V(30, 220), V(100, 110),
                    V(230, 130), V(310, 250), V(420, 320), V(530, 240), V(490, 100), V(540, -50), V(470, -190), V(330, -170), V(210, -70), V(90, -100),
                    V(90, -240), V(220, -330), V(200, -460), V(60, -500), V(-90, -470)
                },
                JumpAt = new[] { 420f, 2184f, 3400f }, JumpHeight = new[] { 0.9f, 1.1f, 1.0f },
                Road = Surface.Asphalt, Ground = Surface.Grass, Patch = Surface.Sand, PatchFrom = 2f, PatchTo = 3f,
                Trees = TreeKind.Palm, TreeDensity = 1.15f, RockChance = 0.12f, Shrubs = 1f, ShrubLeaf = C(0.24f, 0.40f, 0.15f), Theme = Theme.Coast, Grass = 1f, GrassLeaf = C(0.48f, 0.55f, 0.24f), Rail = Rail.Steel,
                LooseA = C(0.31f, 0.39f, 0.19f), LooseB = C(0.50f, 0.54f, 0.28f), RoadA = C(0.225f, 0.23f, 0.245f), RoadB = C(0.35f, 0.355f, 0.37f),
                Blend = Blend.Shore, BlendA = C(0.80f, 0.70f, 0.52f), BlendB = C(0.93f, 0.86f, 0.70f),
                PatchA = C(0.55f, 0.46f, 0.33f), PatchB = C(0.76f, 0.67f, 0.50f), Leaf = new Color(0.24f, 0.42f, 0.13f, 1f), RockTop = C(0.55f, 0.55f, 0.38f), Mountain = C(0.33f, 0.43f, 0.27f),
                Snow = 0f, RockCover = 0.35f, MountainCover = 0.9f, Dust = new Color(0.90f, 0.82f, 0.68f, 1f),
                Fog = new Color(0.50f, 0.64f, 0.80f), FogSun = new Color(1.10f, 0.82f, 0.58f), FogDensity = 0.00085f, Snowfall = false
            },
            new MapInfo
            {
                Hour = 1, Key = "outono", Name = "BOSQUE DOURADO", Summary = "Folhas caídas, lago e ponte coberta", Price = 4000, Laps = 2, Reward = 2f,
                Center = V(40f, -30f), TilesX = 12, TilesZ = 12, Range = 75f,
                Extra = new[]
                {
                    Loop(Surface.Dirt, null, 80f, V(-385, 170), V(-520, 190), V(-680, 100), V(-740, -100), V(-640, -290), V(-480, -310), V(-330, -295)),
                    Loop(Surface.Dirt, null, 80f, V(230, 350), V(240, 480), V(120, 600), V(200, 740), V(420, 740), V(620, 640), V(700, 440), V(640, 250), V(530, 190), V(412, 200))
                }, Hills = 26f, HillsScale = 240f, Bumps = 5f, Edge = 24f, RoadSmooth = 36, Berm = 0.32f, Offset = 407f,
                Lake = true, Water = true, LakeCenter = V(170f, 20f), LakeRadius = V(96f, 78f), Houses = 14,
                Controls = new[]
                {
                    V(-190, -410), V(-310, -360), V(-340, -230), V(-240, -130), V(-250, 10), V(-370, 100), V(-390, 240), V(-280, 340), V(-140, 300), V(-70, 170),
                    V(50, 160), V(110, 270), V(230, 350), V(370, 310), V(420, 180), V(345, 60), V(390, -70), V(470, -190), V(400, -330), V(260, -370),
                    V(150, -290), V(50, -190), V(-60, -220), V(-110, -330)
                },
                JumpAt = new[] { 900f, 1600f, 2560f }, JumpHeight = new[] { 1.1f, 1.4f, 1.3f },
                Road = Surface.Dirt, Ground = Surface.Grass, Patch = Surface.Mud, PatchFrom = 0.38f, PatchTo = 0.58f,
                Trees = TreeKind.Maple, TreeDensity = 1.2f, RockChance = 0.18f, Shrubs = 1f, ShrubLeaf = C(0.62f, 0.36f, 0.10f), Theme = Theme.Autumn, Grass = 1f, GrassLeaf = C(0.66f, 0.50f, 0.20f), Rail = Rail.Wood,
                LooseA = C(0.38f, 0.36f, 0.15f), LooseB = C(0.56f, 0.49f, 0.22f), RoadA = C(0.42f, 0.31f, 0.21f), RoadB = C(0.57f, 0.44f, 0.31f),
                Blend = Blend.Patches, BlendA = C(0.52f, 0.23f, 0.08f), BlendB = C(0.80f, 0.49f, 0.14f),
                PatchA = C(0.20f, 0.14f, 0.10f), PatchB = C(0.34f, 0.24f, 0.16f), Leaf = new Color(0.90f, 0.90f, 0.90f, 1f), RockTop = C(0.50f, 0.36f, 0.16f), Mountain = C(0.56f, 0.34f, 0.15f),
                Snow = 0f, RockCover = 0.6f, MountainCover = 0.85f, Peaks = 0.75f, Dust = new Color(0.68f, 0.55f, 0.42f, 1f),
                Fog = new Color(0.60f, 0.53f, 0.50f), FogSun = new Color(1.25f, 0.82f, 0.46f), FogDensity = 0.0017f, Snowfall = false
            },
            new MapInfo
            {
                Key = "canion", Name = "CÂNION RUBRO", Summary = "Paredões vermelhos, arcos e cactos", Price = 5000, Laps = 2, Reward = 2.2f,
                Center = V(40f, -10f), TilesX = 12, TilesZ = 12, Range = 75f,
                Extra = new[]
                {
                    Loop(Surface.Gravel, null, 80f, V(-326, 205), V(-470, 210), V(-620, 120), V(-700, -80), V(-600, -280), V(-430, -280), V(-265, -230)),
                    Loop(Surface.Gravel, null, 80f, V(235, 390), V(250, 520), V(400, 640), V(600, 620), V(720, 440), V(700, 220), V(580, 90), V(560, -60), V(412, -85))
                }, Hills = 20f, HillsScale = 260f, Bumps = 4f, Edge = 10f, RoadSmooth = 34, Berm = 0.40f, Offset = 523f, Mesa = 19f, Verge = 36f,
                Controls = new[]
                {
                    V(-60, -420), V(-200, -370), V(-265, -230), V(-180, -110), V(-235, 20), V(-335, 130), V(-300, 280), V(-160, 340), V(-55, 250), V(30, 330),
                    V(160, 400), V(300, 360), V(335, 230), V(235, 140), V(255, 20), V(385, -20), V(425, -150), V(335, -255), V(195, -210), V(85, -120),
                    V(-25, -190), V(40, -300), V(50, -400)
                },
                JumpAt = new[] { 570f, 958f, 1366f, 2516f }, JumpHeight = new[] { 1.5f, 1.3f, 1.8f, 1.5f },
                Road = Surface.Gravel, Ground = Surface.Dirt, Patch = Surface.Dirt, PatchFrom = 2f, PatchTo = 3f,
                Trees = TreeKind.Cactus, TreeDensity = 0.42f, RockChance = 0.34f, Shrubs = 0.8f, ShrubLeaf = C(0.47f, 0.43f, 0.24f), Theme = Theme.Canyon, Grass = 0.35f, GrassLeaf = C(0.70f, 0.52f, 0.30f),
                LooseA = C(0.60f, 0.33f, 0.19f), LooseB = C(0.80f, 0.52f, 0.33f), RoadA = C(0.58f, 0.36f, 0.25f), RoadB = C(0.74f, 0.51f, 0.37f),
                Blend = Blend.Slope, BlendA = C(0.50f, 0.21f, 0.12f), BlendB = C(0.78f, 0.42f, 0.25f), Strata = 1f, Stone = new Color(1.75f, 1.0f, 0.68f, 1f),
                PatchA = C(0.55f, 0.30f, 0.17f), PatchB = C(0.76f, 0.47f, 0.28f), Leaf = new Color(0.30f, 0.42f, 0.20f, 1f), RockTop = C(0.74f, 0.43f, 0.27f), Mountain = C(0.62f, 0.33f, 0.21f),
                Snow = 0f, RockCover = 0.4f, MountainCover = 0.5f, Peaks = 0.7f, Dust = new Color(0.84f, 0.56f, 0.38f, 1f),
                Fog = new Color(0.66f, 0.45f, 0.40f), FogSun = new Color(1.30f, 0.72f, 0.38f), FogDensity = 0.00125f, Snowfall = false
            },
            new MapInfo
            {
                Hour = 4, Neon = true, Key = "neon", Name = "CIDADE NEON", Summary = "Noite, asfalto molhado e letreiros", Price = 7000, Laps = 1, Reward = 2.5f,
                Center = V(70f, 20f), TilesX = 13, TilesZ = 13, Range = 45f,
                Extra = new[]
                {
                    Loop(Surface.Asphalt, null, 110f, V(-384, 0), V(-560, 0), V(-700, 140), V(-680, 380), V(-500, 520), V(-380, 450), V(-288, 430)),
                    Loop(Surface.Asphalt, null, 110f, V(384, 192), V(560, 200), V(740, 110), V(820, -100), V(720, -290), V(560, -300))
                }, Hills = 5f, HillsScale = 300f, Bumps = 1.5f, Edge = 16f, RoadSmooth = 40, Berm = 0.08f, Offset = 631f,
                StartOffset = 60f, Checkpoints = 8, CityMin = V(-384f, -384f), CityBlocks = 8, CityTall = 2.3f,
                Controls = new[]
                {
                    V(-288, -288), V(-288, 0), V(-96, 0), V(-96, 192), V(-288, 192), V(-288, 500), V(60, 560), V(288, 400), V(288, 96), V(96, 96),
                    V(96, -96), V(288, -96), V(560, -96), V(560, -480), V(96, -520), V(96, -288)
                },
                Radii = new[] { 26f, 26f, 26f, 26f, 26f, 100f, 100f, 90f, 28f, 26f, 26f, 28f, 90f, 100f, 80f, 28f },
                JumpAt = new[] { 1420f, 3500f }, JumpHeight = new[] { 0.8f, 0.9f },
                Road = Surface.Asphalt, Ground = Surface.Grass, Patch = Surface.Asphalt, PatchFrom = 2f, PatchTo = 3f,
                Trees = TreeKind.Round, TreeDensity = 0.7f, RockChance = 0.05f, Shrubs = 0.7f, ShrubLeaf = C(0.22f, 0.32f, 0.18f), Theme = Theme.Neon, Grass = 0.7f, GrassLeaf = C(0.30f, 0.38f, 0.22f), Blend = Blend.Town, BlendA = C(0.30f, 0.30f, 0.33f), BlendB = C(0.42f, 0.42f, 0.45f), Rail = Rail.Concrete,
                LooseA = C(0.24f, 0.29f, 0.19f), LooseB = C(0.36f, 0.40f, 0.26f), RoadA = C(0.150f, 0.155f, 0.175f), RoadB = C(0.25f, 0.255f, 0.28f),
                PatchA = C(0.15f, 0.15f, 0.17f), PatchB = C(0.25f, 0.25f, 0.28f), Leaf = new Color(0.27f, 0.37f, 0.14f, 1f), RockTop = C(0.40f, 0.42f, 0.35f), Mountain = C(0.30f, 0.33f, 0.40f),
                Snow = 0f, RockCover = 0.5f, MountainCover = 0.6f, Peaks = 0.5f, Dust = new Color(0.55f, 0.57f, 0.66f, 1f),
                Fog = new Color(0.050f, 0.050f, 0.115f), FogSun = new Color(0.22f, 0.08f, 0.24f), FogDensity = 0.0016f, Snowfall = false, Wet = 1f
            },
            // Mundo aberto: uma rodovia de quatro faixas dá a volta e passa por todas as paisagens do jogo; avenidas e trilhas ligam tudo à cidade.
            new MapInfo
            {
                Neon = true, Key = "mundo", Name = "GRANDE ROTA", Summary = "Todas as paisagens ligadas por rodovia", Price = 0, Laps = 1, Reward = 1f, Explore = true, Cycle = true,
                Center = V(624f, 0f), TilesX = 32, TilesZ = 30, HillsScale = 270f,
                Massifs = new[] { new Vector4(-330f, 2080f, 820f, 84f), new Vector4(1700f, 1560f, 760f, 46f) },
                Ponds = new[] { new Vector4(1830f, 560f, 190f, 150f), new Vector4(-90f, -1700f, 210f, 120f) },
                Villages = new[] { new Vector3(-850f, 1420f, 9f), new Vector3(640f, 1570f, 9f), new Vector3(2170f, 620f, 10f), new Vector3(2040f, -490f, 9f), new Vector3(1000f, -1640f, 10f), new Vector3(-760f, -1750f, 10f), new Vector3(2780f, -400f, 7f), new Vector3(1700f, -1910f, 7f), new Vector3(200f, -1880f, 7f) },
                RoadSmooth = 60, Berm = 0.10f, Offset = 757f, Wide = 4f,
                StartOffset = 0f, Checkpoints = 1, CityMin = V(-384f, -384f), CityBlocks = 8, CityTall = 2.1f, Houses = 60, Peaks = 0.8f,
                Zones = new[]
                {
                    Z("aberto", 0f, 0f, 210f), Z("aberto", -640f, 120f), Z("litoral", -1330f, -100f, 90f), Z("litoral", -1300f, -800f), Z("litoral", -1300f, 560f),
                    Z("neve", -760f, 1180f, 60f), Z("neve", -120f, 1230f, 60f), Z("serra", 700f, 1080f, 40f), Z("serra", 1180f, 960f), Z("canion", 1300f, 120f, 80f), Z("canion", 1240f, -420f),
                    Z("terra", 960f, -1080f, 60f), Z("terra", 380f, -1190f), Z("outono", -330f, -980f, 60f), Z("outono", -860f, -1160f),
                    // O que fica depois da rodovia.
                    Z("picos", -330f, 2060f, 170f), Z("neve", -980f, 1750f, 60f), Z("neve", 420f, 1650f), Z("litoral", -1560f, 1350f, 60f), Z("serra", 1060f, 1800f, 60f), Z("serra", 2500f, 1900f, 120f),
                    Z("mata", 1830f, 800f, 190f), Z("mata", 1750f, 1400f, 60f), Z("aberto", 2650f, 800f, 60f), Z("canion", 1800f, 20f, 20f), Z("dunas", 2500f, -450f, 260f), Z("dunas", 1950f, -900f, 60f),
                    Z("terra", 1150f, -1750f, 130f), Z("terra", 1900f, -1650f, 60f), Z("serra", 2800f, -1800f, 40f), Z("outono", -560f, -1700f, 130f), Z("aberto", 160f, -2050f, 90f), Z("litoral", -1560f, -1500f, 40f)
                },
                Sea = true, CoastLine = -1235f, Lake = true, Water = true, LakeCenter = V(-420f, -850f), LakeRadius = V(118f, 84f),
                Controls = new[]
                {
                    V(-1080f, -260f), V(-1105f, 180f), V(-1010f, 620f), V(-880f, 980f), V(-420f, 1100f), V(60f, 1010f), V(420f, 1150f), V(900f, 1120f), V(1220f, 780f), V(1060f, 380f),
                    V(1210f, -40f), V(1130f, -520f), V(1180f, -900f), V(780f, -1160f), V(330f, -1010f), V(-60f, -1160f), V(-520f, -1120f), V(-960f, -1020f), V(-1120f, -660f)
                },
                Radii = new[] { 420f, 420f, 380f, 260f, 420f, 330f, 380f, 300f, 230f, 240f, 330f, 380f, 240f, 280f, 320f, 330f, 420f, 260f, 260f },
                Extra = new[]
                {
                    // Avenidas da cidade até a rodovia.
                    R(Surface.Asphalt, "aberto", 160f, V(-384, 0), V(-620, 0), V(-860, -90), V(-1098, -60)), R(Surface.Asphalt, "aberto", 160f, V(0, 384), V(0, 600), V(70, 800), V(60, 1032)),
                    R(Surface.Asphalt, "aberto", 160f, V(384, 0), V(620, 0), V(860, 70), V(1170, 90)), R(Surface.Asphalt, "aberto", 160f, V(0, -384), V(0, -600), V(120, -800), V(140, -1070)),
                    // Trilha de neve, com volta por trás da rodovia.
                    R(Surface.PackedSnow, "neve", 70f, V(34, 700), V(-160, 760), V(-330, 700), V(-520, 800), V(-690, 740), V(-960, 790)),
                    R(Surface.PackedSnow, "neve", 80f, V(-700, 1030), V(-660, 1210), V(-420, 1290), V(-160, 1250), V(120, 1300), V(300, 1220), V(330, 1110)),
                    // Subida da serra em grampos.
                    R(Surface.Gravel, "serra", 34f, V(560, 1150), V(600, 960), V(780, 980), V(840, 860), V(640, 800), V(620, 690), V(860, 700), V(960, 560), V(1095, 520)),
                    // Trilhas do cânion.
                    R(Surface.Gravel, "canion", 60f, V(1085, 320), V(1260, 420), V(1420, 280), V(1360, 90), V(1440, -120), V(1340, -300), V(1155, -360)),
                    R(Surface.Gravel, "canion", 70f, V(760, 40), V(840, -150), V(760, -330), V(900, -470), V(1130, -480)),
                    // Sertão.
                    R(Surface.Dirt, "terra", 80f, V(1165, -760), V(980, -800), V(900, -680), V(700, -760), V(600, -930), V(420, -860), V(300, -1020)),
                    R(Surface.Dirt, "terra", 80f, V(640, -1100), V(660, -1270), V(900, -1310), V(1160, -1260), V(1330, -1080), V(1180, -940)),
                    // Bosque, em volta do lago.
                    R(Surface.Dirt, "outono", 70f, V(46, -690), V(-160, -650), V(-420, -690), V(-640, -760), V(-690, -930), V(-620, -1112)),
                    // Estrada do campo, da cidade à praia.
                    R(Surface.Dirt, "aberto", 80f, V(-384, 288), V(-520, 300), V(-660, 440), V(-860, 420), V(-1050, 440)),
                    R(Surface.Dirt, "aberto", 80f, V(384, -192), V(520, -190), V(560, -420), V(480, -600), V(260, -640), V(40, -655)),
                    // Anéis de asfalto por fora da rodovia, cada um com as suas vilas: picos, mata e dunas, sertão e lagoas do sul.
                    Loop(Surface.Asphalt, "aberto", 170f, V(-800, 1010), V(-900, 1180), V(-860, 1450), V(-600, 1640), V(-240, 1700), V(60, 1560), V(330, 1640), V(640, 1570), V(860, 1380), V(900, 1120)),
                    Loop(Surface.Asphalt, "aberto", 190f, V(1180, 700), V(1400, 790), V(1640, 920), V(1920, 880), V(2160, 700), V(2200, 400), V(2320, 100), V(2270, -260), V(2040, -490), V(1760, -520), V(1480, -640), V(1160, -700)),
                    Loop(Surface.Asphalt, "aberto", 190f, V(560, -1085), V(560, -1300), V(700, -1540), V(1000, -1640), V(1340, -1600), V(1660, -1440), V(1840, -1180), V(1700, -960), V(1400, -850), V(1170, -840)),
                    Loop(Surface.Asphalt, "aberto", 180f, V(-280, -1141), V(-270, -1340), V(-420, -1600), V(-760, -1750), V(-1060, -1640), V(-1110, -1380), V(-1060, -1180), V(-970, -1010)),
                    // Trilha até o alto dos picos.
                    Loop(Surface.PackedSnow, "neve", 46f, V(-420, 1670), V(-470, 1800), V(-640, 1880), V(-560, 2010), V(-380, 1930), V(-250, 2060), V(-40, 1990), V(-20, 1830), V(-130, 1760), V(-90, 1630)),
                    Loop(Surface.PackedSnow, "neve", 70f, V(-730, 1545), V(-940, 1640), V(-1080, 1840), V(-930, 2040), V(-720, 2010), V(-690, 1940), V(-630, 1885)),
                    // Mata, dunas, sertão do sul e a ligação entre os dois anéis de baixo.
                    Loop(Surface.Dirt, "mata", 80f, V(1920, 880), V(1990, 1080), V(1820, 1290), V(1560, 1400), V(1240, 1500), V(960, 1420), V(750, 1470)),
                    Loop(Surface.Dirt, "mata", 70f, V(1640, 920), V(1560, 720), V(1600, 440), V(1780, 330), V(2000, 360), V(2200, 400)),
                    Loop(Surface.Dirt, "dunas", 90f, V(2300, -60), V(2500, -40), V(2740, -220), V(2800, -560), V(2600, -800), V(2300, -820), V(2060, -700), V(2030, -490)),
                    Loop(Surface.Dirt, "terra", 90f, V(1170, -1620), V(1180, -1800), V(1400, -1960), V(1720, -1910), V(1960, -1760), V(1980, -1500), V(1750, -1310)),
                    Loop(Surface.Dirt, "outono", 90f, V(-590, -1680), V(-560, -1860), V(-320, -2000), V(40, -1960), V(300, -1830), V(430, -1600), V(630, -1420))
                },
                Road = Surface.Asphalt, Ground = Surface.Grass, Patch = Surface.Asphalt, PatchFrom = 2f, PatchTo = 3f,
                Trees = TreeKind.Round, TreeDensity = 0.95f, RockChance = 0.16f, Shrubs = 0.8f, Theme = Theme.Neon, Grass = 0.75f, Rail = Rail.Steel, Blend = Blend.Town,
                LooseA = C(0.33f, 0.41f, 0.19f), LooseB = C(0.52f, 0.55f, 0.27f), RoadA = C(0.185f, 0.19f, 0.205f), RoadB = C(0.30f, 0.305f, 0.32f),
                PatchA = C(0.15f, 0.15f, 0.17f), PatchB = C(0.25f, 0.25f, 0.28f), Leaf = new Color(0.27f, 0.37f, 0.14f, 1f), RockTop = C(0.45f, 0.48f, 0.28f), Mountain = C(0.86f, 0.88f, 0.92f),
                Snow = 0f, RockCover = 0.5f, MountainCover = 0.9f, Dust = new Color(0.72f, 0.60f, 0.46f, 1f),
                Fog = new Color(0.45f, 0.49f, 0.60f), FogDensity = 0.00085f, Snowfall = false
            }
        };
    }
}
