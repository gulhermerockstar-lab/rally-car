using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Mapa pequeno. Girando: o que está perto, com a frente do carro para cima (RouteView). Inteiro: o percurso todo, parado.</summary>
    public class MiniMap : MonoBehaviour
    {
        const int Size = 192;
        RouteView near;
        RectTransform whole, round;
        int kind = -1;
        RaceManager race;
        RawImage picture;
        readonly RectTransform[] dots = new RectTransform[RaceManager.MaxCars];
        readonly Image[] marks = new Image[RaceManager.MaxCars];
        static readonly Color Friend = new Color(0.30f, 0.72f, 1f, 1f);
        Texture2D texture;
        Rect area;

        public void Setup(UiKit ui, RaceManager manager)
        {
            race = manager;
            round = UiKit.Fill("Redondo", transform);
            Sketch.On<MapRing>(UiKit.Fill("Fundo", round));
            near = Sketch.On<RouteView>(UiKit.Fill("Perto", round));
            near.Setup(ui, manager);
            RectTransform r = whole = UiKit.Fill("Desenho", transform);
            HudPlate.On(UiKit.Fill("Fundo", r), new Color(0.03f, 0.05f, 0.085f, 0.74f), 26f, false).Border(new Color(0.84f, 0.91f, 1f, 0.60f), 3f);
            r = UiKit.Fill("Estradas", r);
            r.offsetMin = new Vector2(7f, 7f);
            r.offsetMax = new Vector2(-7f, -7f);
            picture = r.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            for (int i = dots.Length - 1; i >= 0; i--)
            {
                dots[i] = UiKit.Rect("Carro", r, new Vector2(0.5f, 0.5f), 0f, 0f, i == 0 ? 20f : 14f, i == 0 ? 20f : 14f);
                marks[i] = ui.Box(dots[i], ui.Disc, i == 0 ? UiKit.Red : UiKit.Amber, false);
            }
        }

        void OnDestroy() { if (texture != null) Destroy(texture); }

        public void Draw()
        {
            if (texture != null) Destroy(texture);
            texture = Paint(race.World.Track, Size, out area);
            picture.texture = texture;
            near.Build(race.World.Track);
        }

        /// <summary>Desenha as estradas de um mapa em branco sobre fundo transparente.</summary>
        public static Texture2D Paint(TrackLayout track, int size, out Rect area)
        {
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            foreach (RoadPath.Sample s in track.Samples) { min = Vector3.Min(min, s.Position); max = Vector3.Max(max, s.Position); }
            foreach (SideRoad e in track.Extra) foreach (RoadPath.Sample s in e.Samples) { min = Vector3.Min(min, s.Position); max = Vector3.Max(max, s.Position); }
            float side = Mathf.Max(max.x - min.x, max.z - min.z) * 1.14f;
            Vector3 c = (min + max) * 0.5f;
            area = new Rect(c.x - side * 0.5f, c.z - side * 0.5f, side, side);
            Color32[] p = new Color32[size * size];
            for (int i = 0; i < p.Length; i++) p[i] = new Color32(255, 255, 255, 0);
            foreach (SideRoad e in track.Extra) Line(p, size, e, area, 1.5f, 120);
            Line(p, size, track, area, 2.4f, 235);
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }

        /// <summary>Fundo do mapa grande: a cor do chão de cada região, água, cidade e o relevo sombreado.</summary>
        public static Texture2D Land(World world, int size, Rect area)
        {
            TrackLayout track = world.Track;
            Biomes b = track.Biomes;
            float[] mix = b != null ? new float[b.Sheets.Length] : null;
            float[] high = new float[size * size];
            Color32[] p = new Color32[size * size];
            float step = area.width / size;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float x = area.x + (i + 0.5f) * step, z = area.y + (j + 0.5f) * step, h = world.Tiles.GroundHeight(x, z);
                    high[j * size + i] = h;
                    Color c = Color.clear;
                    if (b == null) c = track.Map.LooseA;
                    else
                    {
                        b.Weigh(x, z, mix);
                        for (int k = 0; k < mix.Length; k++) c += b.Sheets[k].LooseA * mix[k];
                    }
                    if (track.CityDistance(x, z) < 0f) c = new Color(0.36f, 0.37f, 0.40f);
                    float light = Mathf.Clamp(1f + (i > 0 ? h - high[j * size + i - 1] : 0f) / step * 1.2f - (j > 0 ? h - high[(j - 1) * size + i] : 0f) / step * 0.8f, 0.55f, 1.35f) * 0.72f;
                    c = h < track.WaterLevel(x, z) ? new Color(0.10f, 0.28f, 0.42f) : c * light;
                    c.a = 1f;
                    p[j * size + i] = c;
                }
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(p);
            t.Apply(false, true);
            return t;
        }

        static void Line(Color32[] p, int size, RoadPath road, Rect area, float radius, byte alpha)
        {
            int n = Mathf.CeilToInt(radius + 1f);
            for (int i = 0; i < road.Samples.Length; i++)
            {
                float x = (road.Samples[i].Position.x - area.x) / area.width * size, y = (road.Samples[i].Position.z - area.y) / area.height * size;
                for (int a = -n; a <= n; a++)
                    for (int b = -n; b <= n; b++)
                    {
                        int px = (int)x + a, py = (int)y + b;
                        if (px < 0 || py < 0 || px >= size || py >= size) continue;
                        float d = Mathf.Sqrt((px + 0.5f - x) * (px + 0.5f - x) + (py + 0.5f - y) * (py + 0.5f - y));
                        byte v = (byte)(alpha * Mathf.Clamp01(radius + 0.5f - d));
                        if (p[py * size + px].a < v) p[py * size + px].a = v;
                    }
            }
        }

        void LateUpdate()
        {
            if (texture == null || race.Cars == null) return;
            int want0 = ControlSettings.WholeMap ? 1 : 0;
            if (want0 != kind)
            {
                kind = want0;
                round.gameObject.SetActive(kind == 0);
                whole.gameObject.SetActive(kind == 1);
            }
            if (kind == 0) { near.Follow(); return; }
            for (int i = 0; i < dots.Length; i++)
            {
                // Quem saiu da corrida não aparece no mapa. Azul é gente, amarelo é o computador.
                bool there = race.Running(i);
                if (dots[i].gameObject.activeSelf != there) dots[i].gameObject.SetActive(there);
                if (!there) continue;
                Color want = i == 0 ? UiKit.Red : race.IsBot(i) ? UiKit.Amber : Friend;
                if (marks[i].color != want) marks[i].color = want;
                Vector3 p = race.Cars[i].transform.position;
                Vector2 at = new Vector2(Mathf.Clamp01((p.x - area.x) / area.width), Mathf.Clamp01((p.z - area.y) / area.height));
                // Movimento menor que um pixel não refaz a interface.
                if ((dots[i].anchorMin - at).sqrMagnitude < 0.00002f) continue;
                dots[i].anchorMin = dots[i].anchorMax = at;
            }
        }
    }
}
