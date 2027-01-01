using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Malha viária de um mapa para o trânsito: faixas (rodovia, avenidas e ruas da cidade), cruzamentos e as curvas que ligam uma faixa
    /// à outra. É montada uma vez, a partir do traçado; mão direita em todo lugar.
    /// </summary>
    public class TrafficNet
    {
        /// <summary>Uma faixa de rolamento, ou a ligação entre duas dentro de um cruzamento (Inside não nulo).</summary>
        public class Lane
        {
            public int Id;
            public Vector3[] Points;
            /// <summary>Espaço entre os pontos, e velocidade que as curvas permitem em cada um.</summary>
            public float Step, Length, Cruise;
            public float[] Limit;
            /// <summary>Cruzamento onde a faixa termina; nulo quando ela emenda em outra.</summary>
            public Node End;
            /// <summary>Cruzamento que esta ligação atravessa.</summary>
            public Node Inside;
            public readonly List<Lane> Next = new List<Lane>();
            /// <summary>Faixas vizinhas no mesmo sentido.</summary>
            public Lane Left, Right;
            // Só nas ligações.
            public Lane From, Out;
            public Lane[] Against;
            /// <summary>Quem tem o número maior passa primeiro.</summary>
            public int Rank;
            public float Slowest;
            /// <summary>Quanto dá para desviar para a direita sem sair da pista.</summary>
            public float Shoulder = 1.6f;
            /// <summary>0 = norte e sul, 1 = leste e oeste: qual dos dois sinais vale para quem chega por aqui.</summary>
            public int Axis;

            public void At(float s, out Vector3 p, out Vector3 f)
            {
                float t = Mathf.Clamp(s / Step, 0f, Points.Length - 1.001f);
                int i = (int)t;
                t -= i;
                Vector3 a = Points[i], b = Points[i + 1], d = b - a;
                p = a + d * t;
                // A direção também passa aos poucos de um trecho para o outro: o carro não vira em degraus.
                int k = t < 0.5f ? Mathf.Max(i - 1, 0) : Mathf.Min(i + 2, Points.Length - 1);
                Vector3 e = t < 0.5f ? a - Points[k] : Points[k] - b;
                if (e.sqrMagnitude > 1e-4f) d = d.normalized * (0.5f + Mathf.Min(t, 1f - t)) + e.normalized * (0.5f - Mathf.Min(t, 1f - t));
                f = d.normalized;
            }

            public float LimitAt(float s) { return Limit[Mathf.Clamp((int)(s / Step + 0.5f), 0, Limit.Length - 1)]; }
        }

        public class Node
        {
            public int Id, I = -1, J = -1;
            public Vector3 Position;
            public bool Light;
            /// <summary>Atraso do sinal deste cruzamento, em segundos.</summary>
            public float Delay;
            public readonly List<Lane> In = new List<Lane>(), Out = new List<Lane>(), Turns = new List<Lane>();
        }

        public const float Green = 13f, Yellow = 3f, Cycle = 2f * (Green + Yellow + 1.5f);
        public enum Signal { Red, Yellow, Green }

        /// <summary>O sinal para quem chega por um dos eixos. Depende só da hora: é igual para todo mundo.</summary>
        public static Signal SignalAt(float delay, int axis, float time)
        {
            float t = Mathf.Repeat(time + delay + axis * Cycle * 0.5f, Cycle);
            return t < Green ? Signal.Green : t < Green + Yellow ? Signal.Yellow : Signal.Red;
        }

        /// <summary>Semáforo só onde quatro ruas se encontram: as da borda da cidade, só com a avenida que sai dali.</summary>
        public static float DelayOf(int i, int j) { return (i + j) * 7f % Cycle; }

        public readonly List<Lane> Lanes = new List<Lane>();
        public readonly List<Node> Nodes = new List<Node>();
        readonly TrackLayout track;

        const float Cell = 64f;
        const int Every = 4, Pack = 8192;
        /// <summary>Pontos de faixa por quadrado do mapa, para achar onde pôr um carro: faixa e ponto.</summary>
        readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();

        /// <summary>Mapas com cidade ou com estrada asfaltada têm trânsito.</summary>
        public static bool Fits(MapInfo map) { return map.CityBlocks > 0 || map.Road == Surface.Asphalt; }

        public TrafficNet(TrackLayout layout)
        {
            track = layout;
            Streets();
            Roads();
            foreach (Node n in Nodes) Join(n);
            Lanes.RemoveAll(Dead);
            for (int i = 0; i < Lanes.Count; i++)
            {
                Lanes[i].Id = i;
                if (Lanes[i].Inside != null) continue;
                for (int k = 0; k < Lanes[i].Points.Length; k += Every)
                {
                    List<int> list;
                    long key = Key(Lanes[i].Points[k].x, Lanes[i].Points[k].z);
                    if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<int>();
                    list.Add(i * Pack + k);
                }
            }
        }

        static bool Dead(Lane l) { return l.Next.Count == 0; }

        static long Key(float x, float z) { return ((long)Mathf.FloorToInt(x / Cell) << 32) ^ (uint)Mathf.FloorToInt(z / Cell); }

        /// <summary>Ponto de faixa perto de um lugar; "pick" de 0 a 1 escolhe qual.</summary>
        public bool Near(Vector3 at, float pick, out Lane lane, out float s)
        {
            List<int> list;
            lane = null;
            s = 0f;
            if (!cells.TryGetValue(Key(at.x, at.z), out list)) return false;
            int found = list[Mathf.Min((int)(pick * list.Count), list.Count - 1)];
            lane = Lanes[found / Pack];
            s = Mathf.Min(found % Pack * lane.Step, lane.Length - 1f);
            return true;
        }

        // ------------------------------------------------------------ montagem
        Node[,] corners;

        /// <summary>Chão das ruas: a pista do circuito passa um pouco acima delas.</summary>
        float StreetHeight(float x, float z)
        {
            float h = track.CityLevel + WorldTiles.StreetDrop;
            if (!track.Near(x, z, 11f)) return h;
            float d, l, r;
            track.Project(x, z, out d, out l, out r);
            return Mathf.Abs(l) < TrackLayout.RoadMeshHalfWidth ? Mathf.Max(h, r + track.RoadProfile(l)) : h;
        }

        /// <summary>Até onde vai a faixa de retenção, a partir do centro da esquina, e o meio da faixa de cada mão.</summary>
        public const float StopLine = 16.5f, LaneCenter = 2.75f;

        void Streets()
        {
            int n = track.Map.CityBlocks;
            if (n == 0) return;
            corners = new Node[n + 1, n + 1];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    Vector3 p = new Vector3(track.Map.CityMin.x + i * MapInfo.Street, track.CityLevel, track.Map.CityMin.y + j * MapInfo.Street);
                    corners[i, j] = Add(new Node { Position = p, I = i, J = j, Delay = DelayOf(i, j), Light = i > 0 && j > 0 && i < n && j < n });
                }
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    if (i < n) { Street(corners[i, j], corners[i + 1, j]); Street(corners[i + 1, j], corners[i, j]); }
                    if (j < n) { Street(corners[i, j], corners[i, j + 1]); Street(corners[i, j + 1], corners[i, j]); }
                }
        }

        Node Add(Node n) { n.Id = Nodes.Count; Nodes.Add(n); return n; }

        void Street(Node a, Node b)
        {
            Vector3 f = (b.Position - a.Position).normalized, r = new Vector3(f.z, 0f, -f.x);
            float length = (b.Position - a.Position).magnitude - StopLine * 2f;
            int count = Mathf.CeilToInt(length / 4f);
            Vector3[] p = new Vector3[count + 1];
            for (int i = 0; i <= count; i++)
            {
                p[i] = a.Position + f * (StopLine + length * i / count) + r * LaneCenter;
                p[i].y = StreetHeight(p[i].x, p[i].z);
            }
            Finish(new Lane { Points = p, Cruise = 13.5f, Axis = Mathf.Abs(f.x) > 0.5f ? 1 : 0 }, a, b);
        }

        void Finish(Lane l, Node from, Node to)
        {
            Measure(l);
            l.End = to;
            Lanes.Add(l);
            if (from != null) from.Out.Add(l);
            if (to != null) to.In.Add(l);
        }

        /// <summary>Comprimento e velocidade de curva em cada ponto, já contando a freada até ela.</summary>
        static void Measure(Lane l)
        {
            int n = l.Points.Length;
            float total = 0f;
            for (int i = 1; i < n; i++) total += (l.Points[i] - l.Points[i - 1]).magnitude;
            l.Length = total;
            l.Step = total / (n - 1);
            l.Limit = new float[n];
            l.Slowest = l.Cruise;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = l.Points[Mathf.Max(i - 2, 0)], b = l.Points[i], c = l.Points[Mathf.Min(i + 2, n - 1)];
                Vector3 u = b - a, v = c - b;
                u.y = v.y = 0f;
                float bend = u.sqrMagnitude > 0.01f && v.sqrMagnitude > 0.01f ? Vector3.Angle(u, v) * Mathf.Deg2Rad / (0.5f * (u.magnitude + v.magnitude)) : 0f;
                l.Limit[i] = Mathf.Min(l.Cruise, Mathf.Sqrt(2.9f / Mathf.Max(bend, 0.0005f)));
                l.Slowest = Mathf.Min(l.Slowest, l.Limit[i]);
            }
            for (int i = n - 2; i >= 0; i--) l.Limit[i] = Mathf.Min(l.Limit[i], Mathf.Sqrt(l.Limit[i + 1] * l.Limit[i + 1] + 2f * 1.9f * l.Step));
        }

        class Cut { public float At, Room; public Node Node; }

        void Roads()
        {
            MapInfo map = track.Map;
            // Avenidas: começam em uma esquina da cidade e chegam à estrada principal.
            List<Cut> cuts = new List<Cut>();
            foreach (SideRoad road in track.Extra)
            {
                if (road.Surface != Surface.Asphalt) continue;
                Node a = Corner(road.Samples[0].Position, 12f);
                Vector3 end = road.Samples[road.Samples.Length - 1].Position;
                float d, l, h;
                track.Project(end.x, end.z, out d, out l, out h);
                float room = map.Wide > 0f ? 32f : 24f;
                if (Mathf.Abs(l) > 12f) continue;
                // Anel: sai da estrada principal e volta para ela mais adiante.
                bool ring = a == null && Meets(road.Samples[0].Position, room, cuts, out a);
                if (a == null) continue;
                Cut cut = new Cut { At = d, Room = room, Node = Add(new Node { Position = track.At(d).Position }) };
                cuts.Add(cut);
                if (!ring) Light(a);
                float from = 0f, to = road.Length;
                while (from < to && Flat(road.At(from).Position - a.Position) < (ring ? room - 2f : StopLine + 1.5f)) from += 1f;
                while (to > from && Flat(road.At(to).Position - cut.Node.Position) < room - 2f) to -= 1f;
                Strip(road, from, to, a, cut.Node, 18f);
            }
            if (track.HasCity && map.Wide <= 0f)
            {
                // Circuito que atravessa a cidade: lá dentro valem as ruas; só os trechos de fora viram estrada.
                float first = 0f, length = track.Length;
                while (first < length && Outside(first)) first += 4f;
                float d = first, stop = first + length;
                while (d < stop)
                {
                    if (!Outside(d)) { d += 2f; continue; }
                    float from = d;
                    while (d < stop && Outside(d)) d += 2f;
                    Node a = Corner(track.At(from).Position, 40f), b = Corner(track.At(d).Position, 40f);
                    if (a == null || b == null || a == b || d - from < 120f) continue;
                    float to = d, s0 = from, s1 = to;
                    while (s0 < to && Flat(track.At(s0).Position - a.Position) < StopLine + 1.5f) s0 += 1f;
                    while (s1 > s0 && Flat(track.At(s1).Position - b.Position) < StopLine + 1.5f) s1 -= 1f;
                    Light(a);
                    Light(b);
                    Main(s0, s1, a, b, cuts);
                }
            }
            else if (map.Road == Surface.Asphalt) Main(0f, track.Length, null, null, cuts);
        }

        /// <summary>Cruzamento novo na estrada principal, onde começa uma estrada que não vem da cidade.</summary>
        bool Meets(Vector3 p, float room, List<Cut> cuts, out Node node)
        {
            float d, l, h;
            node = null;
            track.Project(p.x, p.z, out d, out l, out h);
            if (Mathf.Abs(l) > 12f) return false;
            cuts.Add(new Cut { At = d, Room = room, Node = node = Add(new Node { Position = track.At(d).Position }) });
            return true;
        }

        bool Outside(float d) { Vector3 p = track.At(d).Position; return track.CityDistance(p.x, p.z) > 0f; }
        static float Flat(Vector3 v) { return Mathf.Sqrt(v.x * v.x + v.z * v.z); }

        /// <summary>A esquina da borda que ganhou uma quarta rua também ganha semáforo; a do canto, não.</summary>
        void Light(Node n) { int last = track.Map.CityBlocks; n.Light = !((n.I == 0 || n.I == last) && (n.J == 0 || n.J == last)); }

        Node Corner(Vector3 p, float reach)
        {
            if (corners == null) return null;
            int i = Mathf.RoundToInt((p.x - track.Map.CityMin.x) / MapInfo.Street), j = Mathf.RoundToInt((p.z - track.Map.CityMin.y) / MapInfo.Street), n = track.Map.CityBlocks;
            if (i < 0 || j < 0 || i > n || j > n) return null;
            return Flat(corners[i, j].Position - p) < reach ? corners[i, j] : null;
        }

        /// <summary>Estrada principal de um ponto a outro, partida onde as avenidas chegam; sem pontas, é a volta inteira.</summary>
        void Main(float from, float to, Node a, Node b, List<Cut> cuts)
        {
            float length = track.Length;
            List<Cut> on = new List<Cut>();
            foreach (Cut c in cuts)
            {
                float d = from + Mathf.Repeat(c.At - from, length);
                if (d > from + c.Room && d < to - c.Room || a == null) on.Add(new Cut { At = d, Room = c.Room, Node = c.Node });
            }
            on.Sort((x, y) => x.At.CompareTo(y.At));
            float cruise = track.Wide > 0f ? 25f : 18f;
            if (a == null)
            {
                if (on.Count == 0) { Strip(track, 0f, length, null, null, cruise); return; }
                for (int i = 0; i < on.Count; i++)
                {
                    Cut c = on[i], next = on[(i + 1) % on.Count];
                    Strip(track, c.At + c.Room, next.At - next.Room + (i == on.Count - 1 ? length : 0f), c.Node, next.Node, cruise);
                }
            }
            else
            {
                Node last = a;
                float start = from;
                foreach (Cut c in on) { Strip(track, start, c.At - c.Room, last, c.Node, cruise); last = c.Node; start = c.At + c.Room; }
                Strip(track, start, to, last, b, cruise);
            }
            foreach (Cut c in on) Pass(c, cruise);
        }

        /// <summary>Faixas de cada sentido, da mais de dentro para a de fora, em metros a partir do centro.</summary>
        static readonly float[] Single = { LaneCenter }, Double = { 2.27f, 6.8f };

        void Strip(RoadPath road, float from, float to, Node a, Node b, float cruise)
        {
            float[] side = road.Wide > 0f ? Double : Single;
            for (int way = 1; way >= -1; way -= 2)
            {
                Lane inner = null;
                for (int k = 0; k < side.Length; k++)
                {
                    Lane l = Along(road, from, to, way, side[k], cruise * (side.Length > 1 && k == 0 ? 1.16f : 1f));
                    l.Shoulder = road.Wide > 0f ? 1.5f : 1.9f;
                    Finish(l, way > 0 ? a : b, way > 0 ? b : a);
                    l.Left = inner;
                    if (inner != null) inner.Right = l;
                    inner = l;
                    if (a == null && b == null) l.Next.Add(l);
                }
            }
        }

        Lane Along(RoadPath road, float from, float to, int way, float side, float cruise)
        {
            int count = Mathf.Max(2, Mathf.CeilToInt((to - from) / 4f));
            Vector3[] p = new Vector3[count + 1];
            bool main = road == track, city = track.HasCity;
            for (int i = 0; i <= count; i++)
            {
                RoadPath.Sample s = road.At(way > 0 ? from + (to - from) * i / count : to - (to - from) * i / count);
                p[i] = s.Position + s.Right * (way * side);
                p[i].y += -0.012f * Mathf.Min(side, 6f);
                // Perto do asfalto da outra pista vale a mais alta das duas.
                if (!main && track.Near(p[i].x, p[i].z, 11f))
                {
                    float d, l, h;
                    track.Project(p[i].x, p[i].z, out d, out l, out h);
                    if (Mathf.Abs(l) < TrackLayout.RoadMeshHalfWidth) p[i].y = Mathf.Max(p[i].y, h + track.RoadProfile(l));
                }
                if (city && track.CityDistance(p[i].x, p[i].z) < 0f) p[i].y = Mathf.Max(p[i].y, StreetHeight(p[i].x, p[i].z));
            }
            float soft = main && track.Map.Alternate ? 0.85f : 1f;
            return new Lane { Points = p, Cruise = cruise * soft };
        }

        /// <summary>Quem segue pela estrada principal passa direto pelo cruzamento, na própria faixa.</summary>
        void Pass(Cut c, float cruise)
        {
            foreach (Lane from in c.Node.In)
                foreach (Lane to in c.Node.Out)
                {
                    Vector3 a = from.Points[from.Points.Length - 1], b = to.Points[0], f, g, q;
                    from.At(from.Length, out q, out f);
                    to.At(0f, out q, out g);
                    if (Vector3.Dot(f, g) < 0.6f || Vector3.Dot((b - a).normalized, f) < 0.6f) continue;
                    RoadPath.Sample s = track.At(c.At);
                    if (Mathf.Abs(Vector3.Dot(s.Forward, f)) < 0.6f) continue;
                    int way = Vector3.Dot(s.Forward, f) > 0f ? 1 : -1;
                    float side = Mathf.Abs(Vector3.Dot(a - track.At(c.At - way * c.Room).Position, track.At(c.At - way * c.Room).Right)), other = Mathf.Abs(Vector3.Dot(b - track.At(c.At + way * c.Room).Position, track.At(c.At + way * c.Room).Right));
                    if (Mathf.Abs(side - other) > 0.8f) continue;
                    Lane l = Along(track, c.At - c.Room, c.At + c.Room, way, side, from.Cruise);
                    l.Rank = 5;
                    Turn(c.Node, from, to, l);
                }
        }

        void Turn(Node n, Lane from, Lane to, Lane l)
        {
            l.Inside = n;
            l.From = from;
            l.Out = to;
            l.Axis = from.Axis;
            Measure(l);
            l.Next.Add(to);
            from.Next.Add(l);
            n.Turns.Add(l);
            Lanes.Add(l);
        }

        /// <summary>Liga cada entrada às saídas de um cruzamento e descobre quais caminhos se cruzam.</summary>
        void Join(Node n)
        {
            bool main = n.I < 0;
            int arms = n.In.Count;
            foreach (Lane from in n.In)
                foreach (Lane to in n.Out)
                {
                    Vector3 p, q, f, g;
                    from.At(from.Length, out p, out f);
                    to.At(0f, out q, out g);
                    Vector3 d = q - p;
                    d.y = 0f;
                    if (Vector3.Dot(f, g) < -0.6f) continue; // meia-volta
                    if (Vector3.Dot(d, f) < 3f || Linked(from, to)) continue;
                    float turn = f.z * g.x - f.x * g.z; // positivo = direita
                    if (main)
                    {
                        // Na estrada, quem passa direto já está ligado. Com canteiro de faixa dupla só se entra e se sai pela direita.
                        if (Mathf.Abs(turn) < 0.5f) continue;
                        if (track.Wide > 0f && (turn < 0f || from.Right != null || to.Right != null)) continue;
                    }
                    float handle = Mathf.Abs(turn) > 0.5f ? 0.39f : 0.33f, length = d.magnitude;
                    int count = Mathf.Max(4, Mathf.CeilToInt(length * 1.1f / 2f));
                    Vector3[] points = new Vector3[count + 1];
                    Vector3 b = p + f * (length * handle), c = q - g * (length * handle);
                    for (int i = 0; i <= count; i++)
                    {
                        float t = i / (float)count, u = 1f - t;
                        points[i] = p * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + q * (t * t * t);
                        if (!main && track.CityDistance(points[i].x, points[i].z) < 0f) points[i].y = StreetHeight(points[i].x, points[i].z);
                    }
                    Turn(n, from, to, new Lane { Points = points, Cruise = Mathf.Min(from.Cruise, to.Cruise), Rank = (Mathf.Abs(turn) < 0.5f ? 3 : turn > 0f ? 2 : 1) });
                }
            // Três ruas: a que termina ali dá passagem.
            if (!n.Light)
                foreach (Lane t in n.Turns)
                {
                    bool through = false;
                    foreach (Lane o in t.From.Next) if (o.Rank == 3 || o.Rank == 5) through = true;
                    if (!through) t.Rank = 0;
                }
            List<Lane> against = new List<Lane>();
            foreach (Lane a in n.Turns)
            {
                against.Clear();
                foreach (Lane b in n.Turns) if (a != b && a.From != b.From && Cross(a, b)) against.Add(b);
                a.Against = against.ToArray();
            }
        }

        static bool Linked(Lane a, Lane b) { foreach (Lane t in a.Next) if (t.Out == b) return true; return false; }

        static bool Cross(Lane a, Lane b)
        {
            for (float s = 0f; s <= a.Length; s += 1.5f)
            {
                Vector3 p, q, f;
                a.At(s, out p, out f);
                for (float t = 0f; t <= b.Length; t += 1.5f)
                {
                    b.At(t, out q, out f);
                    float x = p.x - q.x, z = p.z - q.z;
                    if (x * x + z * z < 2.5f * 2.5f) return true;
                }
            }
            return false;
        }
    }
}
