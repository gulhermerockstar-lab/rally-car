using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Tudo que quebra no mapa. Antes de cada passo da física, procura o que está na frente de cada carro: se a batida é mais forte que o
    /// objeto, ele some da malha do cenário (um ponto na textura _Quebrados), perde a caixa de colisão e vira pedaços com física,
    /// uma peça que tomba ou um corpo pesado que o carro empurra. Mais fraca, o objeto segura o carro.
    /// </summary>
    public class Wreckage : MonoBehaviour
    {
        /// <summary>Pedaços leves não tocam nos carros; os pesados, sim.</summary>
        public const int LightLayer = 11, HeavyLayer = 12;
        /// <summary>Quantos pedaços podem existir ao mesmo tempo.</summary>
        public static int Most = 70;
        const float Cell = 16f, Seen = 140f;
        static readonly int Quebrados = Shader.PropertyToID("_Quebrados");

        class Part { public Mesh Mesh; public Vector3 Center, Size; }
        class Bit { public GameObject Holder; public MeshFilter Filter; public MeshRenderer Renderer; public BoxCollider Box; public Rigidbody Body; public float Until; public Vector3 Scale; public bool Heavy; }
        class Falling { public GameObject Holder; public Vector3 Axis, Foot; public Quaternion Start; public float Angle, Rate, Last, Pull, Until; public bool Down; }
        public class Stem { public int Place, Index; public Vector3 Position; public float Thick, Tall; }
        class Near { public Vector3 At = Vector3.one * 1e6f; public readonly List<Stem> Stems = new List<Stem>(); }

        World world;
        Material city;
        PhysicsMaterial skin;
        readonly List<Object> created = new List<Object>();
        List<Breakable> all = new List<Breakable>();
        readonly Dictionary<long, List<Breakable>> grid = new Dictionary<long, List<Breakable>>();
        readonly Dictionary<int, Part[]> parts = new Dictionary<int, Part[]>();
        readonly List<Breakable> broken = new List<Breakable>();
        BoxCollider[][] walls = new BoxCollider[0][];
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Falling> falls = new List<Falling>();
        Near[] nears = new Near[0];
        Texture2D mask;
        byte[] dots = new byte[0];
        bool dirty;
        Part[] chips;
        Mesh stump;
        float review;

        static bool layered;

        /// <summary>Nada quebrado: também vale para a cena aberta no Editor.</summary>
        public static void Blank() { Shader.SetGlobalTexture(Quebrados, Texture2D.blackTexture); }

        public void Setup(World scenery, List<Breakable> list, Transform root, Material material, PhysicsMaterial ground)
        {
            Clear();
            world = scenery;
            city = material;
            skin = ground;
            all = new List<Breakable>(list);
            if (!layered)
            {
                layered = true;
                Physics.IgnoreLayerCollision(LightLayer, LightLayer, true);
                Physics.IgnoreLayerCollision(LightLayer, 8, true);
                Physics.IgnoreLayerCollision(LightLayer, 9, true);
            }
            int high = Mathf.Max(1, (all.Count + 256) / 256);
            dots = new byte[256 * high];
            mask = Keep(new Texture2D(256, high, TextureFormat.R8, false, true));
            mask.filterMode = FilterMode.Point;
            mask.wrapMode = TextureWrapMode.Clamp;
            dirty = true;
            Refresh();
            walls = new BoxCollider[all.Count][];
            for (int i = 0; i < all.Count; i++)
            {
                Breakable b = all[i];
                foreach (Props.Solid s in b.Boxes) Enter(b, s);
                if (b.Strength <= 0f) continue; // leve demais para segurar um carro
                walls[i] = new BoxCollider[b.Boxes.Count];
                for (int k = 0; k < b.Boxes.Count; k++)
                {
                    GameObject o = new GameObject("Fragil");
                    o.transform.SetParent(root, false);
                    o.transform.SetPositionAndRotation(b.Boxes[k].Center, Quaternion.Euler(0f, b.Boxes[k].Yaw * Mathf.Rad2Deg, 0f));
                    BoxCollider c = o.AddComponent<BoxCollider>();
                    c.size = b.Boxes[k].Size;
                    c.sharedMaterial = ground;
                    walls[i][k] = c;
                }
            }
            chips = new[] { Chip(new Color(0.02f, 0.02f, 0.022f, 1f)), Chip(new Color(0.55f, 0.58f, 0.60f, 1f)), Chip(new Color(0.10f, 0.10f, 0.11f, 1f)) };
            MeshBuilder m = new MeshBuilder { Uv = Vector2.one * -1f };
            Color bark = new Color(0.16f, 0.11f, 0.07f, 1f);
            m.Cylinder(Vector3.down * 0.5f, Vector3.up * 0.42f, 0.30f, 0.25f, 9, bark, new Color(0.62f, 0.45f, 0.26f, 1f));
            stump = Keep(m.ToMesh("Toco"));
        }

        /// <summary>Racha um modelo de cada tipo durante o carregamento, para nenhuma batida travar o jogo.</summary>
        public IEnumerable<int> Prepare()
        {
            int done = 0;
            foreach (Breakable b in all)
            {
                if (parts.ContainsKey(KeyOf(b))) continue;
                PartsOf(b);
                yield return ++done;
            }
        }

        T Keep<T>(T o) where T : Object { created.Add(o); return o; }

        Part Chip(Color c)
        {
            MeshBuilder m = new MeshBuilder { Uv = Vector2.one * -1f };
            m.Hexahedron(new Vector3(-0.5f, -0.2f, -0.4f), new Vector3(0.4f, -0.25f, -0.5f), new Vector3(0.5f, -0.2f, 0.3f), new Vector3(-0.3f, -0.2f, 0.5f),
                         new Vector3(-0.4f, 0.2f, -0.3f), new Vector3(0.3f, 0.15f, -0.4f), new Vector3(0.4f, 0.2f, 0.2f), new Vector3(-0.2f, 0.2f, 0.4f), c);
            return new Part { Mesh = Keep(m.ToMesh("Caco")), Size = new Vector3(0.9f, 0.4f, 0.9f) };
        }

        static long KeyOf(int x, int z) { return ((long)x << 32) ^ (uint)z; }

        void Enter(Breakable b, Props.Solid s)
        {
            float r = Mathf.Sqrt(s.Size.x * s.Size.x + s.Size.z * s.Size.z) * 0.5f;
            int x1 = Mathf.FloorToInt((s.Center.x + r) / Cell), z1 = Mathf.FloorToInt((s.Center.z + r) / Cell);
            for (int x = Mathf.FloorToInt((s.Center.x - r) / Cell); x <= x1; x++)
                for (int z = Mathf.FloorToInt((s.Center.z - r) / Cell); z <= z1; z++)
                {
                    List<Breakable> cell;
                    if (!grid.TryGetValue(KeyOf(x, z), out cell)) grid[KeyOf(x, z)] = cell = new List<Breakable>();
                    if (!cell.Contains(b)) cell.Add(b);
                }
        }

        public void Clear()
        {
            foreach (Bit b in bits) Destroy(b.Holder);
            bits.Clear();
            foreach (Falling f in falls) Destroy(f.Holder);
            falls.Clear();
            foreach (Object o in created) if (o != null) Destroy(o);
            created.Clear();
            parts.Clear();
            grid.Clear();
            broken.Clear();
            all = new List<Breakable>();
            walls = new BoxCollider[0][];
            nears = new Near[0];
            mask = null;
            Blank();
        }

        void Refresh()
        {
            if (!dirty || mask == null) return;
            dirty = false;
            mask.SetPixelData(dots, 0);
            mask.Apply(false);
            Shader.SetGlobalTexture(Quebrados, mask);
        }

        // ------------------------------------------------------------ batidas
        /// <summary>Um passo, antes da física. "free" = passeio: o que ficou longe volta a aparecer depois de um tempo.</summary>
        public void Step(CarController[] cars, bool free, float dt)
        {
            if (mask == null) return;
            if (nears.Length < cars.Length) { nears = new Near[cars.Length]; for (int i = 0; i < nears.Length; i++) nears[i] = new Near(); }
            for (int i = 0; i < cars.Length; i++) if (cars[i].gameObject.activeSelf) Sweep(cars[i], nears[i], dt);
            for (int i = 0; i < falls.Count; i++) Fall(falls[i], dt);
            review -= dt;
            if (review <= 0f) { review = 1f; Review(cars, free); }
        }

        void Sweep(CarController car, Near near, float dt)
        {
            Vector3 v = car.Body.linearVelocity;
            float speed = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (speed < 0.6f) return;
            Quaternion turned = car.Body.rotation;
            Vector3 f = turned * Vector3.forward, r = turned * Vector3.right, p = car.Body.position;
            CarSpec spec = car.Spec;
            float half = spec.Bike ? 0.35f : spec.HalfTrack + 0.12f, nose = spec.Keys[spec.Keys.Length - 1][0], tail = spec.Keys[0][0];
            // A caixa avança até onde o carro estará no próximo passo: a peça cede antes do contato.
            Vector3 mid = p + f * ((nose + tail) * 0.5f) + v * (dt * 0.9f);
            float length = (nose - tail) * 0.5f + Mathf.Abs(Vector3.Dot(v, f)) * dt * 0.9f + 0.06f, width = half + Mathf.Abs(Vector3.Dot(v, r)) * dt * 0.9f + 0.05f, bottom = p.y + 0.1f, top = p.y + spec.Cabin[7] + 0.1f;
            Vector2 fd = new Vector2(f.x, f.z).normalized, rd = new Vector2(fd.y, -fd.x);
            int x1 = Mathf.FloorToInt((mid.x + length) / Cell), z1 = Mathf.FloorToInt((mid.z + length) / Cell);
            for (int x = Mathf.FloorToInt((mid.x - length) / Cell); x <= x1; x++)
                for (int z = Mathf.FloorToInt((mid.z - length) / Cell); z <= z1; z++)
                {
                    List<Breakable> cell;
                    if (!grid.TryGetValue(KeyOf(x, z), out cell)) continue;
                    for (int i = 0; i < cell.Count; i++)
                    {
                        Breakable b = cell[i];
                        if (b.Broken) continue;
                        for (int k = 0; k < b.Boxes.Count; k++)
                        {
                            Props.Solid s = b.Boxes[k];
                            if (s.Center.y - s.Size.y * 0.5f > top || s.Center.y + s.Size.y * 0.5f < bottom) continue;
                            if (!Touch(mid, fd, rd, length, width, s)) continue;
                            if (Meet(car, b, s, v, mid)) { v = car.Body.linearVelocity; break; }
                        }
                    }
                }

            // Árvores: lista curta, refeita quando o carro anda alguns metros.
            if ((near.At - p).sqrMagnitude > 64f) { near.At = p; near.Stems.Clear(); world.StemsNear(p, 22f, near.Stems); }
            for (int i = near.Stems.Count - 1; i >= 0; i--)
            {
                Stem s = near.Stems[i];
                float dx = s.Position.x - mid.x, dz = s.Position.z - mid.z;
                float along = Mathf.Abs(dx * fd.x + dz * fd.y), across = Mathf.Abs(dx * rd.x + dz * rd.y);
                if (along > length + s.Thick || across > width + s.Thick || s.Position.y > top) continue;
                Vector3 to = new Vector3(dx, 0f, dz).normalized;
                float into = Vector3.Dot(v, to), after;
                if (into <= 0f || !Breakable.Yields(into, into, Mathf.Clamp(8.5f * s.Thick / 0.24f, 5f, 13f), 900f * s.Thick, car.Body.mass, out after)) continue;
                if (!world.Fell(s)) { near.Stems.RemoveAt(i); continue; }
                Vector3 way = new Vector3(v.x, 0f, v.z).normalized;
                Strike(car, to * (after - into), new Vector3(s.Position.x, p.y + 0.6f, s.Position.z));
                v = car.Body.linearVelocity;
                near.Stems.RemoveAt(i);
                if (!Visible(s.Position)) continue;
                Material leaf;
                Mesh model = world.TreeModel(s, out leaf);
                WorldTiles.Tree tree = world.TreeOf(s);
                Topple(model, leaf, s.Position + Vector3.up * (0.34f * tree.Scale.y), Quaternion.Euler(0f, tree.Yaw * Mathf.Rad2Deg, 0f), tree.Scale, way, s.Tall, speed);
                Falling base0 = Hold(stump, city, s.Position, Quaternion.Euler(0f, tree.Yaw * 57f, 0f), Vector3.one * (s.Thick / 0.24f));
                base0.Down = true;
                base0.Until = Time.time + 1e6f;
                Shards(s.Position + Vector3.up * 0.5f, v * 0.5f, 3, 2);
            }
        }

        /// <summary>Retângulos no plano: o do carro e o do objeto se tocam?</summary>
        static bool Touch(Vector3 mid, Vector2 f, Vector2 r, float length, float width, Props.Solid s)
        {
            float sin = Mathf.Sin(s.Yaw), cos = Mathf.Cos(s.Yaw), hx = s.Size.x * 0.5f, hz = s.Size.z * 0.5f;
            Vector2 a = new Vector2(cos, -sin), b = new Vector2(sin, cos), d = new Vector2(s.Center.x - mid.x, s.Center.z - mid.z);
            float fa = Mathf.Abs(Vector2.Dot(f, a)), fb = Mathf.Abs(Vector2.Dot(f, b)), ra = Mathf.Abs(Vector2.Dot(r, a)), rb = Mathf.Abs(Vector2.Dot(r, b));
            return Mathf.Abs(Vector2.Dot(d, f)) <= length + hx * fa + hz * fb && Mathf.Abs(Vector2.Dot(d, r)) <= width + hx * ra + hz * rb
                && Mathf.Abs(Vector2.Dot(d, a)) <= hx + length * fa + width * ra && Mathf.Abs(Vector2.Dot(d, b)) <= hz + length * fb + width * rb;
        }

        /// <summary>O carro encontrou um objeto: quebra, se a batida for forte o bastante.</summary>
        bool Meet(CarController car, Breakable b, Props.Solid s, Vector3 v, Vector3 mid)
        {
            Vector3 across = s.Size.x < s.Size.z ? new Vector3(Mathf.Cos(s.Yaw), 0f, -Mathf.Sin(s.Yaw)) : new Vector3(Mathf.Sin(s.Yaw), 0f, Mathf.Cos(s.Yaw));
            Vector3 to = new Vector3(s.Center.x - mid.x, 0f, s.Center.z - mid.z);
            float gap = to.magnitude;
            if (b.Thin) to = Vector3.Dot(to, across) < 0f ? across * -1f : across;
            else if (s.Size.x > 3f || s.Size.z > 3f)
            {
                // Objeto grande: conta a face em que o carro entra, e não o centro dele.
                float sx = s.Size.x * 0.5f, sz = s.Size.z * 0.5f, sin = Mathf.Sin(s.Yaw), cos = Mathf.Cos(s.Yaw), lx = to.x * cos - to.z * sin, lz = to.x * sin + to.z * cos;
                to = Mathf.Abs(lx) / sx > Mathf.Abs(lz) / sz ? new Vector3(cos, 0f, -sin) * Mathf.Sign(lx) : new Vector3(sin, 0f, cos) * Mathf.Sign(lz);
            }
            else to = gap > 0.01f ? to / gap : v.normalized;
            float into = Vector3.Dot(v, to), after, flat = Mathf.Sqrt(v.x * v.x + v.z * v.z);
            if (into <= 0.2f) { if (b.Strength > 0f) return false; into = flat; }
            if (b.How == Breakable.Way.Push)
            {
                // Vira um corpo solto: a própria física divide a batida entre os dois.
                if (into < b.Strength) return false;
                Break(b, v, car);
                return true;
            }
            if (!Breakable.Yields(into, into, b.Strength, b.Mass, car.Body.mass, out after)) return false;
            Vector3 point = new Vector3(s.Center.x, Mathf.Clamp(s.Center.y, car.Body.position.y + 0.3f, car.Body.position.y + 0.9f), s.Center.z) - to * Mathf.Min(gap * 0.3f, 1f);
            Strike(car, to * (after - into), point);
            Break(b, v, car);
            return true;
        }

        /// <summary>Tira do carro o movimento que a peça levou; fora do centro, a batida também gira o carro.</summary>
        static void Strike(CarController car, Vector3 change, Vector3 point)
        {
            car.Body.linearVelocity += change;
            Vector3 arm = point - car.Body.position;
            float twist = Mathf.Clamp((arm.z * change.x - arm.x * change.z) * 0.22f, -1.6f, 1.6f);
            if (!car.Spec.Bike) car.Body.angularVelocity += Vector3.up * twist;
            car.Struck(point, change);
        }

        bool Visible(Vector3 p)
        {
            if (world.Eye == null) return true;
            Vector3 e = world.Eye.transform.position;
            float dx = e.x - p.x, dz = e.z - p.z;
            return dx * dx + dz * dz < Seen * Seen;
        }

        void Break(Breakable b, Vector3 v, CarController car)
        {
            b.Broken = true;
            b.Time = Time.time;
            broken.Add(b);
            dots[b.Id] = 255;
            dirty = true;
            BoxCollider[] w = walls[b.Id - 1];
            if (w != null) foreach (BoxCollider c in w) c.enabled = false;
            bool heavy = b.How == Breakable.Way.Push;
            if (!heavy && !Visible(b.Position)) return;
            Part[] split = PartsOf(b);
            Quaternion turn = Quaternion.Euler(0f, b.Yaw * Mathf.Rad2Deg, 0f);
            if (b.How == Breakable.Way.Topple)
            {
                Topple(split[0].Mesh, city, b.Position, turn, Vector3.one * b.Size, new Vector3(v.x, 0f, v.z).normalized, split[0].Size.y * b.Size, v.magnitude);
                return;
            }
            Vector3 from = car.Body.position + Vector3.up * 0.3f;
            for (int i = 0; i < split.Length; i++)
            {
                Part p = split[i];
                Vector3 at = b.Position + turn * (p.Center * b.Size);
                Bit o = Take(p, at, turn, Vector3.one * b.Size, Mathf.Max(1f, b.Mass / split.Length), heavy);
                if (heavy) { o.Body.linearVelocity = Vector3.zero; o.Body.angularVelocity = Vector3.zero; continue; }
                // Quem está mais perto do carro leva mais velocidade; os pedaços abrem em leque.
                Vector3 away = at - from;
                float d = away.magnitude, share = Mathf.Clamp(1.25f - d * 0.16f, 0.15f, 1.1f);
                away = d > 0.05f ? away / d : Vector3.up;
                float s = v.magnitude;
                o.Body.linearVelocity = v * (share * Random.Range(0.7f, 1.05f)) + away * (s * 0.16f * share) + Vector3.up * (Mathf.Min(s * 0.17f, 5f) * share * Random.Range(0.6f, 1.3f));
                o.Body.angularVelocity = Random.insideUnitSphere * Mathf.Min(s * 0.55f * share + 0.5f, 14f);
            }
        }

        static int KeyOf(Breakable b)
        {
            if (b.From == Breakable.Source.Item) return (int)b.Item.Kind * 100 + Props.Looks(b.Item.Kind, b.Item.Variant);
            return 100000 + (int)b.From * 10 + b.Side;
        }

        Part[] PartsOf(Breakable b)
        {
            Part[] found;
            int key = KeyOf(b);
            if (parts.TryGetValue(key, out found)) return found;
            MeshBuilder shape = b.Shape(world.Tiles);
            if (b.How == Breakable.Way.Topple)
            {
                float top = 0f;
                foreach (Vector3 v in shape.Vertices) top = Mathf.Max(top, v.y);
                found = new[] { new Part { Mesh = Keep(shape.ToMesh("Tombo")), Size = new Vector3(0f, top, 0f) } };
            }
            else
            {
                Fracture.Chunk[] chunks = b.How == Breakable.Way.Shatter ? Fracture.Split(shape, b.Pieces) : new[] { Fracture.Centered(shape.Copy()) };
                found = new Part[chunks.Length];
                for (int i = 0; i < found.Length; i++) found[i] = new Part { Mesh = Keep(chunks[i].Mesh.ToMesh("Pedaco")), Center = chunks[i].Center, Size = chunks[i].Size };
            }
            parts[key] = found;
            return found;
        }

        // ------------------------------------------------------------ pedaços
        Bit Take(Part p, Vector3 at, Quaternion turned, Vector3 scale, float mass, bool heavy)
        {
            Bit b = null;
            float oldest = float.MaxValue;
            if (bits.Count >= Most)
                foreach (Bit o in bits)
                {
                    // Reaproveita o que já sumiu ou o mais velho; corpo pesado só em último caso.
                    float worth = !o.Holder.activeSelf ? -1f : o.Until + (o.Heavy ? 1000f : 0f);
                    if (worth < oldest) { oldest = worth; b = o; }
                }
            else foreach (Bit o in bits) if (!o.Holder.activeSelf) { b = o; break; }
            if (b == null)
            {
                b = new Bit { Holder = new GameObject("Pedaco") };
                b.Holder.transform.SetParent(transform, false);
                b.Filter = b.Holder.AddComponent<MeshFilter>();
                b.Renderer = b.Holder.AddComponent<MeshRenderer>();
                b.Box = b.Holder.AddComponent<BoxCollider>();
                b.Box.sharedMaterial = skin;
                b.Body = b.Holder.AddComponent<Rigidbody>();
                b.Body.interpolation = RigidbodyInterpolation.Interpolate;
                b.Body.maxDepenetrationVelocity = 3f;
                bits.Add(b);
            }
            b.Heavy = heavy;
            b.Holder.layer = heavy ? HeavyLayer : LightLayer;
            b.Holder.transform.SetPositionAndRotation(at, turned);
            b.Holder.transform.localScale = b.Scale = scale;
            b.Filter.sharedMesh = p.Mesh;
            b.Renderer.sharedMaterial = city;
            b.Renderer.shadowCastingMode = p.Size.sqrMagnitude > 0.3f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            b.Box.size = Vector3.Max(p.Size * 0.92f, Vector3.one * 0.04f);
            b.Holder.SetActive(true);
            b.Body.position = at;
            b.Body.rotation = turned;
            b.Body.mass = mass;
            b.Body.linearDamping = heavy ? 0.35f : 0.12f;
            b.Body.angularDamping = heavy ? 0.8f : 0.5f;
            b.Until = Time.time + (heavy ? 45f : Random.Range(9f, 14f));
            return b;
        }

        /// <summary>Cacos de plástico e vidro que saltam de uma batida.</summary>
        /// <param name="kind">0 plástico, 1 vidro, 2 casca; -1 mistura plástico e vidro.</param>
        public void Shards(Vector3 at, Vector3 velocity, int count, int kind)
        {
            if (chips == null || !Visible(at)) return;
            for (int i = 0; i < count; i++)
            {
                Part p = chips[kind < 0 ? i % 2 : kind];
                float s = Random.Range(0.05f, 0.16f);
                Bit b = Take(p, at + Random.insideUnitSphere * 0.25f, Random.rotation, new Vector3(s * 1.5f, s * 0.5f, s), 0.4f, false);
                b.Body.linearVelocity = velocity * Random.Range(0.3f, 0.9f) + Random.insideUnitSphere * 3.2f + Vector3.up * Random.Range(1f, 3.5f);
                b.Body.angularVelocity = Random.insideUnitSphere * 14f;
                b.Until = Time.time + Random.Range(5f, 8f);
            }
        }

        // ------------------------------------------------------------ o que tomba
        Falling Hold(Mesh mesh, Material material, Vector3 at, Quaternion turned, Vector3 scale)
        {
            Falling f = null;
            foreach (Falling o in falls) if (!o.Holder.activeSelf) { f = o; break; }
            if (f == null)
            {
                f = new Falling { Holder = new GameObject("Tombado") };
                f.Holder.transform.SetParent(transform, false);
                f.Holder.AddComponent<MeshFilter>();
                f.Holder.AddComponent<MeshRenderer>();
                falls.Add(f);
            }
            f.Holder.SetActive(true);
            f.Holder.transform.SetPositionAndRotation(at, turned);
            f.Holder.transform.localScale = scale;
            f.Holder.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = f.Holder.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.On;
            f.Foot = at;
            f.Start = turned;
            f.Angle = f.Rate = 0f;
            f.Down = false;
            return f;
        }

        /// <summary>Cai girando em volta do pé, cada vez mais depressa, até encostar no chão daquele lado; quica um pouco e para.</summary>
        void Topple(Mesh mesh, Material material, Vector3 foot, Quaternion turned, Vector3 scale, Vector3 way, float tall, float speed)
        {
            Falling f = Hold(mesh, material, foot, turned, scale);
            way = Quaternion.Euler(0f, Random.Range(-22f, 22f), 0f) * way;
            f.Axis = new Vector3(way.z, 0f, -way.x);
            f.Pull = 14.7f / Mathf.Max(2f, tall);
            f.Rate = Mathf.Clamp(speed * 1.1f / Mathf.Max(3f, tall), 0.35f, 2.4f);
            float reach = Mathf.Max(1.5f, tall * 0.7f);
            Vector3 tip = foot + way * reach;
            f.Last = Mathf.Clamp(Mathf.PI * 0.5f - Mathf.Atan2(world.Tiles.GroundHeight(tip.x, tip.z) + 0.15f - foot.y, reach), 0.5f, 2.3f);
            f.Until = Time.time + 40f;
        }

        void Fall(Falling f, float dt)
        {
            if (!f.Holder.activeSelf) return;
            if (f.Down)
            {
                float left = f.Until - Time.time;
                if (left > 2f) return;
                f.Holder.transform.position = f.Foot + Vector3.down * ((2f - left) * 0.9f);
                if (left <= 0f) f.Holder.SetActive(false);
                return;
            }
            f.Rate += f.Pull * Mathf.Sin(f.Angle) * dt;
            f.Angle += f.Rate * dt;
            if (f.Angle >= f.Last && f.Rate > 0f)
            {
                f.Angle = f.Last;
                f.Rate *= -0.2f;
                if (f.Rate > -0.12f) f.Down = true;
            }
            f.Holder.transform.rotation = Quaternion.AngleAxis(f.Angle * Mathf.Rad2Deg, f.Axis) * f.Start;
        }

        // ------------------------------------------------------------ tempo
        void LateUpdate()
        {
            Refresh();
            // Alguns pedaços por quadro: encolhem no fim da vida e somem.
            for (int k = 0; k < bits.Count; k++)
            {
                Bit b = bits[k];
                if (!b.Holder.activeSelf) continue;
                float left = b.Until - Time.time;
                if (left <= 0f || b.Body.position.y < -80f) b.Holder.SetActive(false);
                else if (left < 0.5f) b.Holder.transform.localScale = b.Scale * (left * 2f);
            }
        }

        void Review(CarController[] cars, bool free)
        {
            // Corpo pesado perto de alguém continua ali.
            foreach (Bit b in bits) if (b.Heavy && b.Holder.activeSelf && b.Until - Time.time < 2f && Close(cars, b.Body.position, 90f)) b.Until = Time.time + 10f;
            if (!free) return;
            for (int i = broken.Count - 1; i >= 0; i--)
            {
                Breakable b = broken[i];
                if (Time.time - b.Time < 60f || Close(cars, b.Position, 170f)) continue;
                Mend(b);
                broken.RemoveAt(i);
            }
            world.Regrow(cars, false);
        }

        public static bool Close(CarController[] cars, Vector3 p, float range)
        {
            foreach (CarController c in cars)
                if (c.gameObject.activeSelf && (c.Body.position - p).sqrMagnitude < range * range) return true;
            return false;
        }

        void Mend(Breakable b)
        {
            b.Broken = false;
            dots[b.Id] = 0;
            dirty = true;
            BoxCollider[] w = walls[b.Id - 1];
            if (w != null) foreach (BoxCollider c in w) c.enabled = true;
        }

        /// <summary>Mapa inteiro de novo, a cada largada.</summary>
        public void Heal()
        {
            if (mask == null) return;
            foreach (Breakable b in broken) Mend(b);
            broken.Clear();
            foreach (Bit b in bits) b.Holder.SetActive(false);
            foreach (Falling f in falls) f.Holder.SetActive(false);
            foreach (Near n in nears) n.At = Vector3.one * 1e6f;
            world.Regrow(null, true);
            Refresh();
        }
    }
}
