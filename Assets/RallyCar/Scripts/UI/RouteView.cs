using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>
    /// Mapa redondo em volta do jogador, com a frente do carro sempre para cima: estradas, próximo checkpoint, chegada e carros.
    /// As estradas viram poucos traços retos ao carregar o mapa; só os que cabem no círculo são desenhados.
    /// </summary>
    public partial class RouteView : Sketch
    {
        struct Stroke
        {
            public Vector2 A, B;
            public float Half, Reach;
            public bool Main;
        }

        /// <summary>Metros do centro até a borda.</summary>
        const float Range = 260f;
        static readonly Color Friend = new Color(0.30f, 0.72f, 1f, 1f), Side = new Color(1f, 1f, 1f, 0.42f);

        readonly List<Stroke> strokes = new List<Stroke>();
        RaceManager race;
        Text north;
        Vector2 me, ahead = new Vector2(0f, 1f);
        float radius, scale;
        int wait;

        public void Setup(UiKit ui, RaceManager manager)
        {
            race = manager;
            north = ui.Label(UiKit.Rect("Norte", transform, new Vector2(0.5f, 0.5f), 0f, 0f, 30f, 30f), "N", 28, UiKit.Amber, TextAnchor.MiddleCenter, true);
            UiKit.Shade(north);
        }

        public void Build(TrackLayout track)
        {
            strokes.Clear();
            foreach (SideRoad e in track.Extra) Simplify(e, 4f, false);
            Simplify(track, 6f + track.Wide, true);
            wait = 0;
        }

        /// <summary>Junta os trechos quase retos: uma rua inteira vira um traço só.</summary>
        void Simplify(RoadPath road, float half, bool main)
        {
            RoadPath.Sample[] s = road.Samples;
            for (int i = 0; i < s.Length - 1;)
            {
                int to = i + 1;
                for (int k = i + 2; k < s.Length && k - i <= 80 && Straight(s, i, k); k++) to = k;
                Add(s[i].Position, s[to].Position, half, main);
                i = to;
            }
            // Circuito: fecha a volta.
            if (main && (s[0].Position - s[s.Length - 1].Position).magnitude < 30f) Add(s[s.Length - 1].Position, s[0].Position, half, true);
        }

        void Add(Vector3 a, Vector3 b, float half, bool main)
        {
            Stroke k = new Stroke { A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z), Half = half, Main = main };
            k.Reach = (k.B - k.A).magnitude * 0.5f;
            strokes.Add(k);
        }

        static bool Straight(RoadPath.Sample[] s, int from, int to)
        {
            float x = s[to].Position.x - s[from].Position.x, z = s[to].Position.z - s[from].Position.z, l = Mathf.Sqrt(x * x + z * z);
            if (l < 0.01f) return false;
            for (int i = from + 1; i < to; i += 2)
                if (Mathf.Abs((s[i].Position.x - s[from].Position.x) * z - (s[i].Position.z - s[from].Position.z) * x) > 1.3f * l) return false;
            return true;
        }

        /// <summary>Refaz o desenho quando o carro andou: a cada dois quadros no computador e três no celular.</summary>
        public void Follow()
        {
            if (--wait > 0) return;
            wait = GraphicsQuality.IsMobile ? 3 : 2;
            Transform car = race.Player.transform;
            Vector3 p = car.position, f = car.forward;
            me = new Vector2(p.x, p.z);
            float flat = Mathf.Sqrt(f.x * f.x + f.z * f.z);
            if (flat > 0.2f) ahead = new Vector2(f.x, f.z) / flat;
            radius = rectTransform.rect.width * 0.5f;
            scale = (radius - 5f) / Range;
            north.rectTransform.anchoredPosition = new Vector2(-ahead.x, ahead.y) * (radius - 15f);
            SetVerticesDirty();
        }

        /// <summary>Do mundo para o desenho, com a frente do carro para cima.</summary>
        Vector2 On(Vector2 at)
        {
            at -= me;
            return new Vector2(at.x * ahead.y - at.y * ahead.x, at.x * ahead.x + at.y * ahead.y) * scale;
        }

        protected override void Draw()
        {
            if (race == null || radius <= 0f) return;
            Arc(0f, radius - 1f, 0f, 360f, new Color(0.035f, 0.055f, 0.085f, 0.72f));
            float edge = radius - 5f;
            for (int i = 0; i < strokes.Count; i++)
            {
                Stroke k = strokes[i];
                float reach = Range + k.Reach;
                if (((k.A + k.B) * 0.5f - me).sqrMagnitude > reach * reach) continue;
                Vector2 a = On(k.A), b = On(k.B);
                if (!Inside(ref a, ref b, edge)) continue;
                // Um pouco mais comprido, para os traços se encontrarem nas curvas.
                Vector2 more = (b - a).normalized * 0.7f;
                float half = Mathf.Max(k.Half * scale, k.Main ? 2.6f : 1.5f);
                Line(a - more, b + more, half, half, k.Main ? UiKit.Paper : Side);
            }
            DrawTraffic();
            if (!race.Free) Gate();
            if (race.Cars != null)
                for (int i = Mathf.Min(race.Cars.Length, RaceManager.MaxCars) - 1; i > 0; i--)
                {
                    if (!race.Running(i)) continue;
                    Vector3 p = race.Cars[i].transform.position;
                    bool near;
                    Vector2 at = Keep(On(new Vector2(p.x, p.z)), edge - 5f, out near);
                    // Longe, fica na borda e menor: mostra só para que lado está.
                    Disc(at, near ? 7.5f : 5f, race.IsBot(i) ? UiKit.Amber : Friend);
                }
            Arc(radius - 4f, radius - 1f, 0f, 360f, new Color(0.75f, 0.82f, 0.92f, 0.45f));
            Triangle(new Vector2(0f, 15f), new Vector2(10f, -11f), new Vector2(0f, -5f), UiKit.Paper);
            Triangle(new Vector2(0f, 15f), new Vector2(0f, -5f), new Vector2(-10f, -11f), UiKit.Paper);
            Triangle(new Vector2(0f, 11f), new Vector2(7f, -8f), new Vector2(0f, -3.5f), UiKit.Red);
            Triangle(new Vector2(0f, 11f), new Vector2(0f, -3.5f), new Vector2(-7f, -8f), UiKit.Red);
        }

        /// <summary>Próximo checkpoint: anel verde. Na chegada, branco com o centro cheio.</summary>
        void Gate()
        {
            float[] gates = race.World.Track.Checkpoints;
            int next = race.PlayerProgress.NextCheckpoint;
            if (next < 0 || next >= gates.Length) return;
            Vector3 p = race.World.Track.At(gates[next]).Position;
            bool near, last = next == gates.Length - 1;
            Vector2 at = Keep(On(new Vector2(p.x, p.z)), radius - 15f, out near);
            Color c = last ? UiKit.Paper : new Color(0.35f, 0.95f, 0.55f, 1f);
            Disc(at, 10f, c);
            Disc(at, 6.5f, new Color(0.035f, 0.055f, 0.085f, 1f));
            if (near || last) Disc(at, 3.5f, c);
        }

        static Vector2 Keep(Vector2 at, float edge, out bool near)
        {
            float far = at.magnitude;
            near = far <= edge;
            return near ? at : at * (edge / far);
        }

        /// <summary>Corta um traço no círculo; falso se ele passa por fora.</summary>
        static bool Inside(ref Vector2 a, ref Vector2 b, float r)
        {
            Vector2 d = b - a;
            float q = d.sqrMagnitude, h = a.x * d.x + a.y * d.y, k = h * h - q * (a.sqrMagnitude - r * r);
            if (q < 0.0001f || k <= 0f) return false;
            k = Mathf.Sqrt(k);
            float from = Mathf.Max(0f, (-h - k) / q), to = Mathf.Min(1f, (-h + k) / q);
            if (from >= to) return false;
            b = a + d * to;
            a += d * from;
            return true;
        }

        /// <summary>Carros do trânsito (RouteViewTraffic.cs).</summary>
        partial void DrawTraffic();
    }
}
