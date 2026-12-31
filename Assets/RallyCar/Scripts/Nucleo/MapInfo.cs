using UnityEngine;

namespace RallyCar
{
    public enum TreeKind { SnowPine, GreenPine, Dry, Round }

    /// <summary>Estrada extra do mundo aberto, que liga pontos fora do circuito.</summary>
    public class RoadPlan
    {
        public Vector2[] Points;
        public float[] Radii;
        public Surface Surface;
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

        // Relevo.
        public Vector2 Center;
        public int TilesX = 8, TilesZ = 8;
        public float Hills = 13f, HillsScale = 210f, Bumps = 4f, Edge = 18f, Offset;
        public int RoadSmooth = 20;
        public float Berm = 0.72f;
        public bool Lake;
        /// <summary>Área da cidade (x mínimo, z mínimo) e número de quarteirões por lado; 0 = sem cidade.</summary>
        public Vector2 CityMin;
        public int CityBlocks;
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

        // Aparência (cores em sRGB).
        public Color LooseA = C(0.906f, 0.93f, 0.963f), LooseB = C(0.978f, 0.982f, 0.989f);
        public Color RoadA = C(0.765f, 0.797f, 0.839f), RoadB = C(0.925f, 0.94f, 0.958f);
        public Color AltA, AltB;
        public Color PatchA = C(0.397f, 0.496f, 0.557f), PatchB = C(0.767f, 0.832f, 0.872f);
        public Color Leaf = new Color(0f, 0f, 0f, 0f), RockTop = C(0.945f, 0.958f, 0.977f), Mountain = C(0.945f, 0.958f, 0.977f);
        /// <summary>Quanto o piso brilha por dentro e solta cristais: 1 na neve, 0 na terra.</summary>
        public float Snow = 1f, RockCover = 1f, MountainCover = 1f;
        public Color Dust = new Color(0.95f, 0.97f, 1f, 1f);
        public Color Fog = new Color(0.42f, 0.47f, 0.60f), FogSun = new Color(1.05f, 0.68f, 0.42f);
        public float FogDensity = 0.00125f;
        public bool Snowfall = true;

        public float HalfX { get { return TilesX * WorldTiles.TileSize * 0.5f; } }
        public float HalfZ { get { return TilesZ * WorldTiles.TileSize * 0.5f; } }

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }
        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        public static readonly MapInfo[] All =
        {
            // Mapa original: os números são os mesmos de sempre, para os recordes continuarem valendo.
            new MapInfo
            {
                Key = "neve", Name = "VALE BRANCO", Summary = "Neve, gelo e um lago congelado", Price = 0, Laps = 2, Reward = 1f,
                Center = V(340f, 125f), Lake = true,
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
                Key = "serra", Name = "SERRA ALTA", Summary = "Cascalho, grampos e subidas fortes", Price = 800, Laps = 2, Reward = 1.25f,
                Center = V(330f, 110f), Hills = 46f, HillsScale = 330f, Bumps = 6f, Edge = 46f, RoadSmooth = 46, Berm = 0.30f, Offset = 61f,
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
                Snow = 0f, RockCover = 0.55f, MountainCover = 0.85f, Dust = new Color(0.66f, 0.60f, 0.52f, 1f),
                Fog = new Color(0.36f, 0.43f, 0.55f), FogDensity = 0.00105f, Snowfall = false
            },
            new MapInfo
            {
                Key = "terra", Name = "SERTÃO", Summary = "Terra solta, poeira, lama e saltos", Price = 1500, Laps = 2, Reward = 1.5f,
                Center = V(330f, 110f), Hills = 11f, HillsScale = 170f, Bumps = 3.5f, Edge = 15f, Berm = 0.45f, Offset = 143f,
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
                Snow = 0f, RockCover = 0.4f, MountainCover = 0.5f, Dust = new Color(0.78f, 0.56f, 0.38f, 1f),
                Fog = new Color(0.56f, 0.46f, 0.42f), FogSun = new Color(1.10f, 0.70f, 0.42f), FogDensity = 0.0016f, Snowfall = false
            },
            new MapInfo
            {
                Key = "aberto", Name = "MUNDO ABERTO", Summary = "Cidade, asfalto e estradas do campo", Price = 2500, Laps = 1, Reward = 1.8f,
                Center = V(0f, 0f), TilesX = 12, TilesZ = 10, Hills = 15f, HillsScale = 260f, Bumps = 3f, Edge = 14f, RoadSmooth = 34, Berm = 0.10f, Offset = 217f,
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
                    new RoadPlan { Points = new[] { V(-336, 240), V(-336, 420), V(-60, 500), V(220, 430), V(400, 266) }, Radii = new[] { 0f, 90f, 130f, 120f, 0f }, Surface = Surface.Dirt }
                },
                JumpAt = new[] { 2005f, 2860f }, JumpHeight = new[] { 1.1f, 1.2f },
                Road = Surface.Asphalt, RoadAlt = Surface.Dirt, Alternate = true, Ground = Surface.Grass, Patch = Surface.Mud, PatchFrom = 0.42f, PatchTo = 0.62f,
                Trees = TreeKind.Round, TreeDensity = 0.75f, RockChance = 0.10f,
                LooseA = C(0.33f, 0.41f, 0.19f), LooseB = C(0.52f, 0.55f, 0.27f), RoadA = C(0.215f, 0.22f, 0.235f), RoadB = C(0.33f, 0.335f, 0.35f),
                AltA = C(0.47f, 0.35f, 0.23f), AltB = C(0.66f, 0.52f, 0.36f),
                PatchA = C(0.22f, 0.16f, 0.11f), PatchB = C(0.34f, 0.25f, 0.17f), Leaf = new Color(0.27f, 0.37f, 0.14f, 1f), RockTop = C(0.45f, 0.48f, 0.28f),
                Snow = 0f, RockCover = 0.5f, MountainCover = 0.7f, Dust = new Color(0.72f, 0.60f, 0.46f, 1f),
                Fog = new Color(0.45f, 0.49f, 0.60f), FogDensity = 0.00115f, Snowfall = false
            }
        };
    }
}
