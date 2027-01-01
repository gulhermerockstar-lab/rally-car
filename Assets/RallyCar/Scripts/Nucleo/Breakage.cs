using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Um objeto do cenário que pode ser quebrado. O número dele vai gravado na malha, e o shader esconde quem quebrou.</summary>
    public class Breakable
    {
        /// <summary>Voa inteiro; racha em pedaços; tomba pela base; é empurrado como um corpo pesado.</summary>
        public enum Way { Fling, Shatter, Topple, Push }
        public enum Source { Item, Rail, Pole, Post, Chevron }

        public int Id;
        public Way How;
        public Source From;
        /// <summary>Velocidade que derruba, em m/s para um carro de 1250 kg, e massa em kg.</summary>
        public float Strength, Mass;
        /// <summary>Em quantos pedaços racha.</summary>
        public int Pieces = 1;
        /// <summary>Comprido e fino (cerca, mureta): conta só a velocidade que entra de frente nele.</summary>
        public bool Thin;
        public readonly List<Props.Solid> Boxes = new List<Props.Solid>();
        public Vector3 Position;
        public float Yaw, Size = 1f;
        public Props.Item Item;
        /// <summary>Distância na pista e lado, para refazer a peça de cerca, poste ou placa.</summary>
        public float Along;
        public int Side;

        public bool Broken;
        public float Time;

        /// <summary>Aparência da peça com a origem em Position, sem o giro nem o tamanho.</summary>
        public MeshBuilder Shape(WorldTiles w)
        {
            if (From == Source.Item) return Props.ModelOf(w, Item);
            MeshBuilder m = new MeshBuilder { Uv = new Vector2(-1f, -1f) };
            Props.Solid box;
            switch (From)
            {
                case Source.Rail: Props.RailAt(w.Track, Along, Side, m, out box); break;
                case Source.Pole: Props.PoleAt(w, Along, m, false, out box); break;
                case Source.Post: Signs.PostAt(w.Track, Along, Side, m); break;
                default: Signs.ChevronAt(w.Track, Along, m); break;
            }
            MeshBuilder back = new MeshBuilder();
            back.Append(m, Turn(Position * -1f, -Yaw), -Yaw, Vector3.one, 1f);
            return back.Smoothed(30f);
        }

        static Vector3 Turn(Vector3 p, float yaw) { float s = Mathf.Sin(yaw), c = Mathf.Cos(yaw); return new Vector3(p.x * c + p.z * s, p.y, -p.x * s + p.z * c); }

        /// <summary>Como cada objeto quebra; nulo para o que é firme (pedra, prédio, ponte, arquibancada com gente).</summary>
        public static Breakable For(Props.Item o)
        {
            Breakable b = new Breakable { From = Source.Item, Item = o, Position = o.Position, Yaw = o.Yaw, Size = o.Size };
            switch (o.Kind)
            {
                case Props.Kind.Cone: b.Set(Way.Fling, 0f, 3f); b.Box(0f, 0.4f, 0f, 0.45f, 0.8f, 0.45f); break;
                case Props.Kind.Flag: b.Set(Way.Fling, 0f, 6f); b.Box(0f, 1f, 0f, 0.2f, 2f, 0.2f); break;
                case Props.Kind.Parasol: b.Set(Way.Fling, 0f, 8f); b.Box(0f, 1f, 0f, 0.4f, 2f, 0.4f); break;
                case Props.Kind.Bench: b.Set(Way.Shatter, 2f, 40f, 5); b.Box(0.3f, 0.45f, 0f, 2.6f, 0.9f, 0.5f); break;
                case Props.Kind.SnowFence: b.Set(Way.Shatter, 1f, 30f, 7); b.Box(0f, 0.6f, 0f, 6.2f, 1.3f, 0.2f); b.Thin = true; break;
                case Props.Kind.Pumpkins: b.Set(Way.Shatter, 0f, 30f, 10); b.Box(0f, 0.3f, 0.3f, 4.8f, 0.7f, 4f); break;
                case Props.Kind.Tent: b.Set(Way.Shatter, 2f, 45f, 7); break;
                case Props.Kind.Board: b.Set(Way.Fling, 2.5f, 55f); b.Thin = true; break;
                case Props.Kind.Bales: b.Set(Way.Shatter, 2f, 70f, 5); break;
                case Props.Kind.Tyres: b.Set(Way.Shatter, 2f, 90f, 12); break;
                case Props.Kind.Rolls: b.Set(Way.Push, 2f, 260f); break;
                case Props.Kind.Logs: b.Set(Way.Shatter, 4f, 220f, 9); break;
                case Props.Kind.Kiosk: b.Set(Way.Shatter, 7f, 320f, 12); break;
                case Props.Kind.Barn: b.Set(Way.Shatter, 11f, 650f, 16); break;
                case Props.Kind.NeonArch: b.Set(Way.Shatter, 8f, 260f, 12); break;
                case Props.Kind.Lamp: b.Set(Way.Topple, 6f, 130f); break;
                case Props.Kind.Windmill: b.Set(Way.Topple, 11f, 450f); break;
                case Props.Kind.WaterTower: b.Set(Way.Topple, 12f, 520f); break;
                case Props.Kind.Van: b.Set(Way.Push, 1.5f, 1900f); break;
                case Props.Kind.ParkedCar: b.Set(Way.Push, 1.5f, 1150f); break;
                case Props.Kind.Containers: b.Set(Way.Push, 9f, 4200f); break;
                case Props.Kind.StreetLamp: b.Set(Way.Topple, 5f, 90f); break;
                case Props.Kind.Semaphore: b.Set(Way.Topple, 6f, 130f); break;
                case Props.Kind.BusStop: b.Set(Way.Shatter, 5f, 160f, 10); break;
                case Props.Kind.Bin: case Props.Kind.StreetSign: b.Set(Way.Fling, 0f, 9f); break;
                case Props.Kind.Hydrant: b.Set(Way.Fling, 2f, 45f); break;
                case Props.Kind.Planter: b.Set(Way.Shatter, 4f, 190f, 7); break;
                case Props.Kind.Phone: b.Set(Way.Topple, 3f, 70f); break;
                case Props.Kind.Newsstand: b.Set(Way.Shatter, 7f, 380f, 12); break;
                default: return null;
            }
            if (b.Boxes.Count == 0) Props.Solids(o, b.Boxes);
            return b;
        }

        void Set(Way how, float strength, float mass, int pieces = 1) { How = how; Strength = strength; Mass = mass * Size; Pieces = pieces; }

        void Box(float x, float y, float z, float sx, float sy, float sz) { Props.Add(Boxes, Item, new Vector3(x, y, z), new Vector3(sx, sy, sz)); }

        /// <summary>
        /// Batida de um carro: diz se a peça cede e com que velocidade o carro sai. A energia que falta é a que quebrou a peça,
        /// e o resto divide o movimento com ela.
        /// </summary>
        public static bool Yields(float speed, float into, float strength, float mass, float carMass, out float after)
        {
            float limit = strength * Mathf.Sqrt(1250f / carMass);
            after = speed;
            if (into < limit) return false;
            float left = Mathf.Sqrt(Mathf.Max(0f, speed * speed - limit * limit * 0.5f * into / Mathf.Max(speed, 0.1f)));
            after = left * carMass / (carMass + mass * 0.85f);
            return true;
        }
    }

    /// <summary>Racha uma malha em pedaços: primeiro separa as partes soltas (tábuas, pneus, fardos); se for uma parte só, corta por região.</summary>
    public static class Fracture
    {
        public struct Chunk { public MeshBuilder Mesh; public Vector3 Center, Size; }

        static int Root(int[] up, int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }

        public static Chunk[] Split(MeshBuilder m, int pieces)
        {
            int n = m.Vertices.Count, faces = m.Triangles.Count / 3;
            int[] up = new int[n], owner = new int[faces];
            for (int i = 0; i < n; i++) up[i] = i;
            Dictionary<(int, int, int), int> same = new Dictionary<(int, int, int), int>();
            for (int i = 0; i < n; i++)
            {
                Vector3 v = m.Vertices[i];
                (int, int, int) k = (Mathf.RoundToInt(v.x * 500f), Mathf.RoundToInt(v.y * 500f), Mathf.RoundToInt(v.z * 500f));
                int j;
                if (same.TryGetValue(k, out j)) up[Root(up, i)] = Root(up, j); else same[k] = i;
            }
            for (int f = 0; f < faces; f++)
            {
                int a = Root(up, m.Triangles[f * 3]);
                up[Root(up, m.Triangles[f * 3 + 1])] = a;
                up[Root(up, m.Triangles[f * 3 + 2])] = a;
            }
            Dictionary<int, int> part = new Dictionary<int, int>();
            List<Vector3> middle = new List<Vector3>();
            List<float> area = new List<float>();
            for (int f = 0; f < faces; f++)
            {
                int r = Root(up, m.Triangles[f * 3]), p;
                if (!part.TryGetValue(r, out p)) { part[r] = p = middle.Count; middle.Add(Vector3.zero); area.Add(0f); }
                owner[f] = p;
                Vector3 a = m.Vertices[m.Triangles[f * 3]], b = m.Vertices[m.Triangles[f * 3 + 1]], c = m.Vertices[m.Triangles[f * 3 + 2]];
                float w = Vector3.Cross(b - a, c - a).magnitude + 1e-6f;
                middle[p] += (a + b + c) * (w / 3f);
                area[p] += w;
            }
            for (int p = 0; p < middle.Count; p++) middle[p] = middle[p] * (1f / area[p]);
            bool loose = middle.Count >= Mathf.Min(pieces, 3);
            List<Vector3> points = middle;
            if (!loose)
            {
                points = new List<Vector3>();
                for (int f = 0; f < faces; f++) points.Add((m.Vertices[m.Triangles[f * 3]] + m.Vertices[m.Triangles[f * 3 + 1]] + m.Vertices[m.Triangles[f * 3 + 2]]) * (1f / 3f));
            }
            // Sementes bem espalhadas: cada nova é o ponto mais longe das que já existem.
            int count = Mathf.Min(pieces, points.Count);
            int[] near = new int[points.Count];
            float[] far = new float[points.Count];
            int pick = 0;
            for (int i = 0; i < far.Length; i++) far[i] = float.MaxValue;
            for (int s = 0; s < count; s++)
            {
                Vector3 seed = points[pick];
                float best = -1f;
                for (int i = 0; i < points.Count; i++)
                {
                    float d = (points[i] - seed).sqrMagnitude;
                    if (d < far[i]) { far[i] = d; near[i] = s; }
                    if (far[i] > best) { best = far[i]; pick = i; }
                }
            }
            MeshBuilder[] made = new MeshBuilder[count];
            Dictionary<int, int>[] map = new Dictionary<int, int>[count];
            for (int f = 0; f < faces; f++)
            {
                int s = near[loose ? owner[f] : f];
                if (made[s] == null) { made[s] = new MeshBuilder(); map[s] = new Dictionary<int, int>(); }
                int[] t = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int v = m.Triangles[f * 3 + k], to;
                    if (!map[s].TryGetValue(v, out to)) map[s][v] = to = made[s].Vertex(m.Vertices[v], m.Normals[v], m.Uvs[v], m.Colors[v]);
                    t[k] = to;
                }
                made[s].Triangles.Add(t[0]); made[s].Triangles.Add(t[1]); made[s].Triangles.Add(t[2]);
                if (loose) continue;
                // Casca aberta: o lado de dentro também aparece.
                for (int k = 2; k >= 0; k--) { int v = m.Triangles[f * 3 + k]; made[s].Triangles.Add(made[s].Vertex(m.Vertices[v], m.Normals[v] * -1f, m.Uvs[v], m.Colors[v])); }
            }
            List<Chunk> all = new List<Chunk>();
            foreach (MeshBuilder b in made) if (b != null) all.Add(Centered(b));
            return all.ToArray();
        }

        /// <summary>Põe a origem no centro da peça e mede a caixa dela.</summary>
        public static Chunk Centered(MeshBuilder b)
        {
            Vector3 low = b.Vertices[0], high = low;
            foreach (Vector3 v in b.Vertices) { low = Vector3.Min(low, v); high = Vector3.Max(high, v); }
            Vector3 c = (low + high) * 0.5f;
            for (int i = 0; i < b.Vertices.Count; i++) b.Vertices[i] -= c;
            return new Chunk { Mesh = b, Center = c, Size = high - low };
        }
    }

    /// <summary>
    /// Lataria que amassa: cada batida empurra os pontos perto dela para dentro, com vincos, e as normais acompanham.
    /// A zona da frente e a de trás cedem mais; a cabine resiste; capô e tampa dobram para cima em telhado.
    /// Os pontos guardam onde estavam de fábrica.
    /// </summary>
    public class Crumple
    {
        public readonly Vector3[] Rest, Now, Normals;
        readonly Vector3[] straight;
        /// <summary>Estrago de cada ponto, de 0 a 1: tinta arranhada, vidro trincado, farol apagado.</summary>
        public readonly float[] Wear;
        readonly float front, rear, give;
        public const float Most = 0.58f;

        public Crumple(IList<Vector3> points, IList<Vector3> normals, CarSpec spec)
        {
            int n = points.Count;
            Rest = new Vector3[n]; Now = new Vector3[n]; Normals = new Vector3[n]; straight = new Vector3[n]; Wear = new float[n]; gone = new bool[n];
            for (int i = 0; i < n; i++) { Rest[i] = Now[i] = points[i]; Normals[i] = straight[i] = normals[i]; }
            front = spec.Cabin[0] + 0.05f;
            rear = spec.Cabin[4] - 0.25f;
            give = 1f;
            keys = spec.Keys;
            lift = spec.Lift;
        }

        readonly float[][] keys;
        readonly float lift;

        /// <summary>Quanto o ponto é do capô ou da tampa: 1 no alto da carroceria, 0 mais de um palmo abaixo. Depende só do lugar, para a chapa não abrir nas quinas.</summary>
        float Lid(Vector3 p)
        {
            int k = 1;
            while (k < keys.Length - 1 && keys[k][0] < p.z) k++;
            float top = Mathf.Lerp(keys[k - 1][2], keys[k][2], (p.z - keys[k - 1][0]) / (keys[k][0] - keys[k - 1][0])) + lift;
            return Mathf.Clamp01(1f - (top - p.y) / 0.12f);
        }

        /// <summary>Volta ao desenho de fábrica.</summary>
        public void Mend()
        {
            for (int i = 0; i < Rest.Length; i++) { Now[i] = Rest[i]; Normals[i] = straight[i]; Wear[i] = 0f; gone[i] = false; }
        }

        /// <summary>Fundo do amassado para uma mudança de velocidade, em m/s.</summary>
        public static float DepthOf(float change) { return Mathf.Clamp((change - 0.4f) * 0.034f, 0f, 0.46f); }

        /// <summary>Dobra de chapa: sobe e desce em linha reta entre -1 e 1, com quina no topo, em vez da onda lisa do mar.</summary>
        static float Crease(float x)
        {
            x = x * 0.5f - Mathf.Floor(x * 0.5f);
            return 1f - Mathf.Abs(x * 4f - 2f);
        }

        readonly bool[] gone;
        /// <summary>A peça caiu: os pontos dela viram um só, dentro do carro, e não desenham nada.</summary>
        public void Hide(sbyte[] map, int part)
        {
            for (int i = 0; i < Now.Length && i < map.Length; i++) if (map[i] == part) { gone[i] = true; Now[i] = new Vector3(0f, 0.55f, 0f); }
        }

        /// <summary>Chapa amarrotada: duas famílias de vincos cruzados, sem repetir igual dos dois lados.</summary>
        static float Wave(Vector3 p) { return 0.6f * Crease(p.x * 3.1f + p.y * 1.7f + p.z * 0.9f + 0.4f) + 0.4f * Crease(p.y * 4.3f - p.x * 1.9f + p.z * 3.7f); }

        Vector3 Push(Vector3 p, Vector3 at, Vector3 into, float depth, float radius, float left, float flat)
        {
            Vector3 q = p - at;
            float deep = Vector3.Dot(q, into), side = (q - into * deep).magnitude;
            float w = Mathf.Clamp01(1f - side / radius);
            // Meio redondo, meio cônico: o ponto da batida fica marcado.
            w = Mathf.Lerp(w * w * (3f - 2f * w), w * w, 0.25f) * Mathf.Exp(-Mathf.Max(0f, deep + 0.10f) * 1.9f);
            if (w < 0.004f) return Vector3.zero;
            // A cabine é uma gaiola: cede menos.
            float cage = Mathf.Clamp01((front - p.z) * 3f) * Mathf.Clamp01((p.z - rear) * 3f);
            w *= (1f - 0.55f * cage) * left * give;
            float fold = Wave(p);
            Vector3 d = into * (depth * w * (1f + (0.28f + 0.22f * Mathf.Abs(into.x)) * fold));
            // Chapa comprimida dobra em vincos ao longo da batida, cada vez mais fracos para longe dela.
            float ripple = Crease(deep * 6.5f + side * 1.6f + at.x);
            d.y += depth * w * (1f - w * 0.6f) * 0.26f * ripple * (1f - Mathf.Abs(into.y));
            // Capô e tampa (chapas deitadas) cedem no meio e sobem em telhado, com a quina atravessada.
            float roof = flat * Mathf.Abs(into.z) * (1f - cage);
            if (roof > 0.01f)
            {
                float ridge = 1f - Mathf.Abs(deep - 0.66f) / 0.34f, across = 1f - side / radius;
                if (ridge > 0f && across > 0f) d.y += depth * ridge * across * roof * left * 0.30f;
            }
            d.x += depth * w * 0.10f * fold;
            return d;
        }

        /// <param name="at">Ponto da batida e direção em que ela empurra, no espaço do carro.</param>
        /// <returns>Verdadeiro se algum ponto saiu do lugar.</returns>
        public bool Hit(Vector3 at, Vector3 into, float depth)
        {
            if (depth <= 0.002f) return false;
            float radius = 0.38f + depth * 2.1f;
            bool any = false;
            for (int i = 0; i < Now.Length; i++)
            {
                Vector3 p = Now[i];
                if (gone[i]) continue;
                if ((p - at).sqrMagnitude > 6.25f) continue;
                float used = (p - Rest[i]).magnitude, left = Mathf.Clamp01(1f - used / Most);
                float flat = Lid(Rest[i]);
                Vector3 d = Push(p, at, into, depth, radius, left, flat);
                float size = d.magnitude;
                if (size < 0.0008f) continue;
                any = true;
                // A normal gira junto com a chapa: mede-se a mesma deformação em dois pontos vizinhos.
                Vector3 n = Normals[i], u = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(n, u);
                const float e = 0.012f;
                Vector3 a = u * e + Push(p + u * e, at, into, depth, radius, left, flat) - d, b = v * e + Push(p + v * e, at, into, depth, radius, left, flat) - d;
                Vector3 turned = Vector3.Cross(a, b);
                if (Vector3.Dot(turned, n) < 0f) turned = turned * -1f;
                if (turned.sqrMagnitude > 1e-12f) Normals[i] = Vector3.Slerp(n, turned.normalized, 0.85f).normalized;
                Now[i] = p + d;
                Wear[i] = Mathf.Clamp01(Wear[i] + size * 4.2f);
            }
            return any;
        }
    }
}
