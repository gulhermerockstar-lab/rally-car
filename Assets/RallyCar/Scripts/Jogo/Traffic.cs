using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Os carros do trânsito no passeio livre: malhas, rodas que giram, luz de freio e a física das batidas. Quem decide para onde ir é
    /// TrafficSim. Enquanto ninguém encosta, cada carro é um corpo guiado, sem custo; perto de outro carro ele ganha massa e a batida é de verdade.
    /// </summary>
    public class Traffic : MonoBehaviour
    {
        const string Key = "rally.transito";
        public static readonly string[] Names = { "DESLIGADO", "POUCO", "NORMAL", "MUITO" };

        /// <summary>Quanto trânsito o jogador quer: 0 desligado, 1 pouco, 2 normal, 3 muito.</summary>
        public static int Wanted { get { if (wanted < 0) wanted = Mathf.Clamp(PlayerPrefs.GetInt(Key, 2), 0, 3); return wanted; } }
        static int wanted = -1;
        public static void SetWanted(int level)
        {
            wanted = Mathf.Clamp(level, 0, 3);
            PlayerPrefs.SetInt(Key, wanted);
            PlayerPrefs.Save();
        }

        const int Most = 16;
        static readonly string[] Keys = { "sedanovo", "familia", "vovozinho", "carregatudo", "madame", "patraofino", "cabrito" };
        /// <summary>De cada dez carros na rua, quantos são de cada modelo.</summary>
        static readonly int[] Deck = { 0, 0, 0, 1, 1, 2, 3, 4, 5, 6 };
        static readonly Color[] Paints =
        {
            C(0.80f, 0.80f, 0.79f), C(0.80f, 0.80f, 0.79f), C(0.42f, 0.44f, 0.46f), C(0.42f, 0.44f, 0.46f), C(0.03f, 0.03f, 0.034f), C(0.03f, 0.03f, 0.034f), C(0.17f, 0.18f, 0.20f),
            C(0.46f, 0.03f, 0.03f), C(0.04f, 0.10f, 0.30f), C(0.10f, 0.20f, 0.14f), C(0.52f, 0.44f, 0.32f), C(0.62f, 0.34f, 0.06f)
        };
        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        static readonly int Cor = Shader.PropertyToID("_Cor"), CorRoda = Shader.PropertyToID("_CorRoda"), CorFarol = Shader.PropertyToID("_CorFarol"), Adesivo = Shader.PropertyToID("_Adesivo"),
                            Acabamento = Shader.PropertyToID("_Acabamento"), Farol = Shader.PropertyToID("_Farol"), Freio = Shader.PropertyToID("_Freio"), Sujeira = Shader.PropertyToID("_Sujeira"),
                            CorBarro = Shader.PropertyToID("_CorBarro"), Cabine0 = Shader.PropertyToID("_Cabine0"), Cabine1 = Shader.PropertyToID("_Cabine1"), Colunas = Shader.PropertyToID("_Colunas"),
                            Portas = Shader.PropertyToID("_Portas"), Tampas = Shader.PropertyToID("_Tampas"), Noite = Shader.PropertyToID("_Noite");

        class Model
        {
            public CarSpec Spec;
            /// <summary>Corpo e rodas separados, para perto; e tudo junto, para longe.</summary>
            public Mesh Body, Left, Right, Whole;
            public float Nose, Tail;
        }

        class Car
        {
            public GameObject Holder;
            public Transform Hull, Shade;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public readonly Transform[] Wheels = new Transform[4];
            public readonly MeshFilter[] Tyres = new MeshFilter[4];
            public readonly MeshRenderer[] Treads = new MeshRenderer[4];
            public Rigidbody Body;
            public BoxCollider Box;
            public readonly SphereCollider[] Feet = new SphereCollider[4];
            public Material Paint;
            public Model Model;
            public Crumple Shape;
            public Mesh Dented;
            public float Spin, Steer, Lean, Yaw, Brake = -1f, Lamp = -1f, Worst, Calm, Since, Ease;
            public Vector3 Slip;
            public Quaternion Twist;
            public bool Close, Real;
        }

        World world;
        TrafficSim sim;
        readonly Model[] models = new Model[Keys.Length];
        readonly Car[] cars = new Car[Most];
        readonly List<Transform> shown = new List<Transform>();
        readonly List<int> index = new List<int>();
        readonly List<Vector4> rest = new List<Vector4>();
        readonly Plane[] planes = new Plane[6];
        PhysicsMaterial tyre, skin;
        Material paint, contact;
        Mesh quad;
        int limit = 11, step;
        float arrived, lastStep = -9f;
        Vector3 last;
        bool active;

        /// <summary>Carros na rua agora, e a velocidade de cada um em m/s.</summary>
        public IReadOnlyList<Transform> Cars { get { return shown; } }
        public float SpeedOf(int i) { return sim.Drivers[index[i]].Speed; }
        public TrafficNet Net { get { return sim.Net; } }
        /// <summary>Hora dos semáforos.</summary>
        public float Clock { get { return sim.Clock; } }

        public void Setup(World scenery)
        {
            world = scenery;
            sim = new TrafficSim(new TrafficNet(scenery.Track), Most, System.Environment.TickCount);
            sim.Seen = Seen;
            // Todos os jogadores veem o mesmo sinal: a hora vem do relógio do mundo.
            sim.Clock = (float)(System.DateTime.UtcNow.TimeOfDay.TotalSeconds % TrafficNet.Cycle);
            tyre = new PhysicsMaterial("Pneu travado") { dynamicFriction = 0.62f, staticFriction = 0.7f, bounciness = 0f };
            skin = new PhysicsMaterial("Lataria") { dynamicFriction = 0.25f, staticFriction = 0.25f, bounciness = 0.08f };
        }

        public void SetQuality(QualityTier tier) { limit = GraphicsQuality.IsMobile ? (tier == QualityTier.Low ? 5 : 7) : tier == QualityTier.Low ? 8 : tier == QualityTier.High ? 16 : 12; }

        int Target { get { return Wanted == 0 ? 0 : Wanted == 1 ? Mathf.Max(3, limit / 2) : Wanted == 2 ? Mathf.Max(4, limit * 3 / 4) : limit; } }

        void OnDestroy()
        {
            foreach (Car c in cars)
            {
                if (c == null) continue;
                if (c.Paint != null) Destroy(c.Paint);
                if (c.Dented != null) Destroy(c.Dented);
            }
            foreach (Model m in models)
            {
                if (m == null) continue;
                Destroy(m.Body); Destroy(m.Left); Destroy(m.Right); Destroy(m.Whole);
            }
            if (tyre != null) { Destroy(tyre); Destroy(skin); }
        }

        // ------------------------------------------------------------ malhas
        /// <summary>Faz um modelo por vez, antes de o passeio começar, para nenhum carro novo travar o jogo.</summary>
        public IEnumerable<int> Prepare()
        {
            if (Wanted == 0) yield break;
            for (int i = 0; i < models.Length; i++) if (models[i] == null) { Make(i); yield return i; }
        }

        Model Make(int i)
        {
            if (models[i] != null) return models[i];
            CarSpec spec = System.Array.Find(CarSpec.All, s => s.Key == Keys[i]);
            CarLook look = CarLook.For(spec);
            look.Decal = look.Wing = 0;
            look.Wheel = i % 3 == 0 ? 2 : i % 3 == 1 ? 0 : 4;
            CarMeshes far = new CarMeshes(spec, look, false);
            Model m = new Model { Spec = spec, Body = far.Body().ToMesh("Carro de rua"), Left = far.Wheel(-1).ToMesh("Roda de rua"), Right = far.Wheel(1).ToMesh("Roda de rua"), Nose = spec.Keys[spec.Keys.Length - 1][0], Tail = spec.Keys[0][0] };
            CombineInstance[] all = new CombineInstance[5];
            all[0] = new CombineInstance { mesh = m.Body, transform = Matrix4x4.identity };
            for (int k = 0; k < 4; k++) all[k + 1] = new CombineInstance { mesh = k % 2 == 0 ? m.Left : m.Right, transform = Matrix4x4.Translate(Hub(spec, k)) };
            m.Whole = new Mesh { name = "Carro de rua ao longe" };
            m.Whole.CombineMeshes(all, true, true);
            return models[i] = m;
        }

        static Vector3 Hub(CarSpec s, int k) { return new Vector3(k % 2 == 0 ? -s.HalfTrack : s.HalfTrack, s.WheelRadius, k < 2 ? s.FrontAxle : s.RearAxle); }

        MeshRenderer Part(string label, Transform parent, out MeshFilter filter)
        {
            GameObject o = new GameObject(label);
            o.transform.SetParent(parent, false);
            filter = o.AddComponent<MeshFilter>();
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return r;
        }

        Car Build(int i)
        {
            Car c = new Car();
            c.Holder = new GameObject("Carro de rua") { layer = Wreckage.HeavyLayer };
            c.Holder.transform.SetParent(transform, false);
            c.Renderer = Part("Carroceria", c.Holder.transform, out c.Filter);
            c.Hull = c.Filter.transform;
            c.Paint = new Material(paint);
            c.Renderer.sharedMaterial = c.Paint;
            for (int k = 0; k < 4; k++)
            {
                c.Treads[k] = Part("Roda", c.Holder.transform, out c.Tyres[k]);
                c.Treads[k].sharedMaterial = c.Paint;
                c.Wheels[k] = c.Tyres[k].transform;
                c.Feet[k] = c.Holder.AddComponent<SphereCollider>();
                c.Feet[k].sharedMaterial = tyre;
            }
            if (quad != null)
            {
                MeshFilter f;
                MeshRenderer r = Part("Sombra de contato", c.Holder.transform, out f);
                f.sharedMesh = quad;
                r.sharedMaterial = contact;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                c.Shade = f.transform;
            }
            c.Box = c.Holder.AddComponent<BoxCollider>();
            c.Box.sharedMaterial = skin;
            c.Body = c.Holder.AddComponent<Rigidbody>();
            c.Body.isKinematic = true;
            c.Body.interpolation = RigidbodyInterpolation.Interpolate;
            c.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            c.Body.angularDamping = 0.6f;
            c.Holder.AddComponent<TrafficCar>().Setup(this, i);
            c.Holder.SetActive(false);
            return cars[i] = c;
        }

        /// <summary>Um carro sorteado entra na rua: modelo, cor e um pouco de sujeira.</summary>
        void Dress(Car c, TrafficSim.Driver d)
        {
            Model m = Make(Deck[d.Roll % Deck.Length]);
            CarSpec s = m.Spec;
            if (c.Dented != null) { Destroy(c.Dented); c.Dented = null; }
            c.Shape = null;
            c.Model = m;
            d.Half = Mathf.Max(m.Nose, -m.Tail);
            for (int k = 0; k < 4; k++)
            {
                c.Tyres[k].sharedMesh = k % 2 == 0 ? m.Left : m.Right;
                c.Wheels[k].localPosition = c.Feet[k].center = Hub(s, k);
                c.Feet[k].radius = s.WheelRadius;
            }
            float roof = s.Cabin[7] + s.Lift;
            c.Box.center = new Vector3(0f, (roof + 0.24f) * 0.5f, (m.Nose + m.Tail) * 0.5f);
            c.Box.size = new Vector3(2f * s.HalfTrack + s.TyreWidth, roof - 0.24f, m.Nose - m.Tail - 0.06f);
            c.Body.mass = s.Mass;
            c.Body.centerOfMass = new Vector3(0f, 0.48f, 0f);
            if (c.Shade != null)
            {
                c.Shade.localPosition = Vector3.up * 0.04f;
                c.Shade.localScale = new Vector3(s.HalfTrack * 2.98f, 1f, (m.Nose - m.Tail) * 1.12f);
            }
            c.Paint.SetColor(Cor, Paints[d.Roll / 16 % Paints.Length]);
            c.Paint.SetColor(CorRoda, CarLook.Rims[d.Roll / 256 % 3 == 0 ? 2 : 1]);
            c.Paint.SetColor(CorFarol, CarLook.LightColors[0]);
            c.Paint.SetFloat(Adesivo, 0f);
            c.Paint.SetFloat(Acabamento, d.Roll / 512 % 4 == 0 ? 0f : 1f);
            c.Paint.SetFloat(Sujeira, world.Map.Snow > 0.5f ? 0.3f : 0.05f + 0.25f * (d.Roll / 64 % 8) / 8f);
            c.Paint.SetColor(CorBarro, world.Map.Snow > 0.5f ? new Color(0.915f, 0.934f, 0.957f, 1f) : Color.Lerp(world.Map.PatchB, world.Map.Dust, 0.35f));
            c.Paint.SetVector(Cabine0, s.CabinBase);
            c.Paint.SetVector(Cabine1, s.CabinTop);
            c.Paint.SetVector(Colunas, s.Pillars);
            c.Paint.SetVector(Portas, s.Doors);
            c.Paint.SetVector(Tampas, s.Lids);
            c.Brake = c.Lamp = -1f;
            c.Worst = c.Calm = c.Ease = c.Lean = c.Steer = 0f;
            c.Real = false;
            c.Body.isKinematic = true;
            c.Body.useGravity = false;
            Quaternion turn = Quaternion.LookRotation(d.Forward);
            c.Yaw = turn.eulerAngles.y;
            c.Holder.transform.SetPositionAndRotation(d.Position, turn);
            c.Body.position = d.Position;
            c.Body.rotation = turn;
            c.Close = true;
            Level(c, d, true);
            c.Holder.SetActive(true);
        }

        // ------------------------------------------------------------ um passo
        /// <summary>Um passo, antes da física. "on" = passeio livre, fora das salas online.</summary>
        public void Step(CarController[] players, bool on, float dt)
        {
            lastStep = Time.time;
            if (on != active) { active = on; if (!on) Empty(); arrived = 1.5f; }
            if (!on) return;
            if (paint == null && !Borrow(players[0])) return;
            Vector3 eye = players[0].Body.position, way = players[0].Body.linearVelocity;
            // Chegou de repente a outro lugar: abre espaço e enche a rua em volta.
            if ((eye - last).sqrMagnitude > 30f * 30f) { arrived = 1.5f; for (int i = 0; i < Most; i++) if (sim.Drivers[i].On && (sim.Drivers[i].Position - eye).sqrMagnitude < 45f * 45f) Remove(i); }
            last = eye;

            sim.OtherCount = 0;
            for (int i = 0; i < players.Length && sim.OtherCount < sim.Others.Length; i++)
            {
                if (!players[i].gameObject.activeSelf || players[i].Spec == null) continue;
                CarSpec s = players[i].Spec;
                sim.Others[sim.OtherCount++] = new TrafficSim.Body
                {
                    Position = players[i].Body.position, Velocity = players[i].Body.linearVelocity, Forward = players[i].Body.rotation * Vector3.forward,
                    Half = Mathf.Max(s.Keys[s.Keys.Length - 1][0], -s.Keys[0][0]), Wide = s.HalfTrack + s.TyreWidth * 0.5f
                };
            }

            arrived -= dt;
            if (++step % 10 == 0) Manage(eye, way);
            sim.Step(dt);
            for (int i = 0; i < Most; i++) if (sim.Drivers[i].On) Guide(cars[i], sim.Drivers[i], dt);
        }

        /// <summary>A pintura e a sombra de contato são as mesmas do carro do jogador.</summary>
        bool Borrow(CarController player)
        {
            CarEffects e = player.GetComponent<CarEffects>();
            if (e == null || e.Body == null) return false;
            paint = e.Body.GetComponent<Renderer>().sharedMaterial;
            if (e.ContactShadow != null)
            {
                quad = e.ContactShadow.GetComponent<MeshFilter>().sharedMesh;
                contact = e.ContactShadow.GetComponent<Renderer>().sharedMaterial;
            }
            return paint != null;
        }

        void Manage(Vector3 eye, Vector3 way)
        {
            if (world.Eye != null) GeometryUtility.CalculateFrustumPlanes(world.Eye, planes);
            int on = 0, want = Target;
            for (int i = 0; i < Most; i++)
            {
                TrafficSim.Driver d = sim.Drivers[i];
                if (!d.On) continue;
                if (sim.Gone(d, eye, way) || d.Loose && Done(cars[i], d, eye)) { Remove(i); continue; }
                if (++on > want && !Seen(d.Position + Vector3.up)) { Remove(i); on--; continue; }
                Level(cars[i], d, false);
            }
            for (int i = 0; i < Most && on < want; i++)
            {
                TrafficSim.Driver d = sim.Drivers[i];
                if (d.On) continue;
                bool found = false;
                for (int k = 0; k < (arrived > 0f ? 12 : 4) && !found; k++) found = sim.Spawn(d, eye, way, arrived > 0f);
                if (!found) return;
                if (cars[i] == null) Build(i);
                Dress(cars[i], d);
                on++;
                shown.Add(cars[i].Holder.transform);
                index.Add(i);
                if (arrived <= 0f) return; // um por vez
            }
        }

        void Remove(int i)
        {
            sim.Drivers[i].On = false;
            if (cars[i] == null) return;
            cars[i].Holder.SetActive(false);
            int k = index.IndexOf(i);
            if (k < 0) return;
            index.RemoveAt(k);
            shown.RemoveAt(k);
        }

        void Empty() { for (int i = 0; i < Most; i++) if (sim.Drivers[i].On) Remove(i); }

        /// <summary>Dentro da tela e sem prédio na frente.</summary>
        bool Seen(Vector3 p)
        {
            if (world.Eye == null) return false;
            for (int i = 0; i < 4; i++) if (planes[i].GetDistanceToPoint(p) < -3f) return false;
            Vector3 e = world.Eye.transform.position;
            return (p - e).sqrMagnitude < 40f * 40f || !world.Tiles.Hidden(e, p - new Vector3(1.5f, 1f, 1.5f), p + new Vector3(1.5f, 0.6f, 1.5f));
        }

        /// <summary>Perto: rodas separadas, que giram. Longe: uma malha só e sem sombra projetada.</summary>
        void Level(Car c, TrafficSim.Driver d, bool force)
        {
            float away = world.Eye != null ? (d.Position - world.Eye.transform.position).magnitude : 0f;
            bool close = away < (c.Close ? 62f : 55f) || c.Dented != null, shade = away < 110f;
            if (c.Renderer.shadowCastingMode == ShadowCastingMode.On != shade) c.Renderer.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off;
            if (close == c.Close && !force) return;
            c.Close = close;
            c.Filter.sharedMesh = c.Dented != null ? c.Dented : close ? c.Model.Body : c.Model.Whole;
            for (int k = 0; k < 4; k++) c.Treads[k].enabled = close;
            if (c.Shade != null) c.Shade.gameObject.SetActive(close);
        }

        /// <summary>Leva o corpo até onde o motorista quer estar no fim deste passo.</summary>
        void Guide(Car c, TrafficSim.Driver d, float dt)
        {
            if (d.Loose) { Slide(c, d, dt); return; }
            Vector3 at = d.Position;
            Quaternion turn = Quaternion.LookRotation(d.Forward);
            if (c.Ease > 0f)
            {
                // Voltou de um encostão: retoma a linha aos poucos.
                c.Ease = Mathf.Max(0f, c.Ease - dt * 0.8f);
                float k = Mathf.SmoothStep(0f, 1f, c.Ease);
                at += c.Slip * k;
                turn = Quaternion.Slerp(Quaternion.identity, c.Twist, k) * turn;
            }
            bool real = false;
            for (int i = 0; i < sim.OtherCount && !real; i++)
            {
                Vector3 to = sim.Others[i].Position - d.Position;
                float far = to.magnitude;
                if (far > 40f) continue;
                float closing = Vector3.Dot(d.Velocity - sim.Others[i].Velocity, to) / Mathf.Max(far, 0.5f);
                real = far < 7.5f || far - 5f < closing * 0.25f;
            }
            if (!real)
            {
                if (c.Real) { c.Real = false; c.Body.isKinematic = true; }
                c.Body.MovePosition(at);
                c.Body.MoveRotation(turn);
                return;
            }
            // Com massa de verdade: a velocidade certa leva ao mesmo lugar, e a batida divide o impulso entre os dois carros.
            if (!c.Real) { c.Real = true; c.Body.isKinematic = false; c.Body.useGravity = false; }
            c.Body.linearVelocity = Vector3.ClampMagnitude((at - c.Body.position) / dt, 60f);
            Quaternion off = turn * Quaternion.Inverse(c.Body.rotation);
            float angle;
            Vector3 axis;
            off.ToAngleAxis(out angle, out axis);
            if (angle > 180f) angle -= 360f;
            c.Body.angularVelocity = Mathf.Abs(angle) < 0.01f ? Vector3.zero : axis * (angle * Mathf.Deg2Rad / dt);
        }

        /// <summary>Solto: a física manda, e o simulador só acompanha.</summary>
        void Slide(Car c, TrafficSim.Driver d, float dt)
        {
            Vector3 v = c.Body.linearVelocity;
            d.Position = c.Body.position;
            d.Forward = c.Body.rotation * Vector3.forward;
            d.Velocity = v;
            d.Speed = v.magnitude;
            d.Accel = 0f;
            c.Since += dt;
            c.Calm = d.Speed < 0.35f ? c.Calm + dt : 0f;
            // Só um encostão: o motorista se recompõe e segue viagem.
            if (c.Worst > 3.2f || c.Calm < 2.2f || Vector3.Dot(c.Body.rotation * Vector3.up, Vector3.up) < 0.9f) return;
            Vector3 was = d.Position;
            Quaternion turned = c.Body.rotation;
            if (!sim.Resume(d, was, d.Forward)) { c.Worst = 99f; return; }
            c.Slip = was - d.Position;
            c.Twist = turned * Quaternion.Inverse(Quaternion.LookRotation(d.Forward));
            c.Ease = 1f;
            c.Worst = 0f;
            c.Body.useGravity = false;
        }

        /// <summary>O carro batido vai embora quando ninguém está olhando.</summary>
        bool Done(Car c, TrafficSim.Driver d, Vector3 eye)
        {
            float away = (d.Position - eye).magnitude;
            return away > 260f || c.Since > 12f && away > 45f && !Seen(d.Position + Vector3.up) || d.Position.y < world.Track.CityLevel - 80f && c.Body.linearVelocity.y < -20f;
        }

        // ------------------------------------------------------------ batidas
        /// <summary>Alguém encostou neste carro.</summary>
        public void Bump(int i, Collision hit, bool stay)
        {
            TrafficSim.Driver d = sim.Drivers[i];
            Car c = cars[i];
            if (!d.On || hit.contactCount == 0 || c.Body.isKinematic || hit.rigidbody == null && !d.Loose) return;
            float change = hit.impulse.magnitude / c.Body.mass;
            if (change < (stay ? 0.25f : 0.35f)) return;
            if (!d.Loose)
            {
                d.Loose = true;
                d.Passing = 0f;
                c.Body.useGravity = true;
                c.Since = c.Calm = c.Worst = 0f;
                c.Real = true;
            }
            c.Worst = Mathf.Max(c.Worst, change);
            if (stay || change < 0.8f) return;
            ContactPoint p = hit.GetContact(0);
            if (hit.rigidbody == null && p.normal.y > 0.7f) return; // o próprio chão
            Vector3 normal = p.normal;
            if (Vector3.Dot(normal, c.Body.worldCenterOfMass - p.point) < 0f) normal = -normal;
            if (change > 3f && world.Wreck != null) world.Wreck.Shards(p.point, c.Body.linearVelocity, Mathf.RoundToInt(Mathf.Clamp(change * 0.7f, 2f, 9f)), -1);
            Dent(c, c.Holder.transform.InverseTransformPoint(p.point), c.Holder.transform.InverseTransformDirection(normal), Crumple.DepthOf(change));
        }

        void Dent(Car c, Vector3 at, Vector3 into, float depth)
        {
            if (depth < 0.006f) return;
            if (c.Shape == null) c.Shape = new Crumple(c.Model.Body.vertices, c.Model.Body.normals, c.Model.Spec);
            if (!c.Shape.Hit(at, into, depth)) return;
            if (c.Dented == null) { c.Dented = Instantiate(c.Model.Body); c.Dented.MarkDynamic(); }
            rest.Clear();
            for (int i = 0; i < c.Shape.Rest.Length; i++) { Vector3 v = c.Shape.Rest[i]; rest.Add(new Vector4(v.x, v.y, v.z, 2f + c.Shape.Wear[i])); }
            c.Dented.SetVertices(c.Shape.Now);
            c.Dented.SetNormals(c.Shape.Normals);
            c.Dented.SetUVs(1, rest);
            c.Close = true;
            c.Filter.sharedMesh = c.Dented;
            for (int k = 0; k < 4; k++) c.Treads[k].enabled = true;
        }

        // ------------------------------------------------------------ rivais do passeio
        /// <summary>Para os carros do computador no passeio: o carro de rua mais próximo à frente, na mesma estrada.</summary>
        public void Ahead(CarController car, ref float gap, ref float side)
        {
            if (!active) return;
            Vector3 p = car.Body.position, f = car.Body.rotation * Vector3.forward;
            for (int i = 0; i < Most; i++)
            {
                TrafficSim.Driver d = sim.Drivers[i];
                if (!d.On) continue;
                float x = d.Position.x - p.x, z = d.Position.z - p.z, along = x * f.x + z * f.z;
                if (along < 0.5f || along > 30f || along >= gap || Mathf.Abs(x * f.z - z * f.x) > 9f) continue;
                float at, lateral, height;
                world.Track.Project(d.Position.x, d.Position.z, out at, out lateral, out height);
                if (Mathf.Abs(lateral) > 9f) continue;
                gap = along;
                side = lateral;
            }
        }

        /// <summary>Com trânsito na rua, os rivais do passeio andam na mão certa.</summary>
        public static Nature OnRight(Nature n)
        {
            if (Wanted == 0) return n;
            n.Lane = 2.3f + 0.25f * n.Lane;
            n.Wander *= 0.3f;
            return n;
        }

        // ------------------------------------------------------------ o que aparece
        void Update()
        {
            float dt = Time.deltaTime;
            // Ninguém chama Step no menu e na garagem: as ruas ficam vazias e os semáforos continuam.
            if (Time.time - lastStep > 0.4f)
            {
                if (active) { active = false; Empty(); }
                sim.Clock += dt;
                return;
            }
            if (!active) { sim.Clock += dt; return; }
            float night = Shader.GetGlobalVector(Noite).x, blink = Mathf.Repeat(Time.time, 0.9f) < 0.45f ? 5f : 0.2f;
            for (int i = 0; i < Most; i++)
            {
                TrafficSim.Driver d = sim.Drivers[i];
                if (!d.On) continue;
                Car c = cars[i];
                // Batido: pisca-alerta. Andando: lanterna acesa de noite e mais forte ao frear.
                float brake = d.Loose ? c.Since > 1.5f ? blink : 5f : d.Braking ? 5f : Mathf.Lerp(0.3f, 1.3f, night), lamp = Mathf.Lerp(0.5f, 3.5f, night);
                if (Mathf.Abs(brake - c.Brake) > 0.02f) { c.Brake = brake; c.Paint.SetFloat(Freio, brake); }
                if (Mathf.Abs(lamp - c.Lamp) > 0.02f) { c.Lamp = lamp; c.Paint.SetFloat(Farol, lamp); }
                if (!c.Close || dt <= 0f) continue;
                // Rodas, volante e a frente que abaixa na freada.
                float yaw = c.Holder.transform.eulerAngles.y, rate = Mathf.DeltaAngle(c.Yaw, yaw) / dt, along = d.Loose ? Vector3.Dot(d.Velocity, d.Forward) * 0.2f : d.Speed;
                c.Yaw = yaw;
                c.Spin = Mathf.Repeat(c.Spin + along / c.Model.Spec.WheelRadius * Mathf.Rad2Deg * dt, 360f);
                float wheel = d.Loose || d.Speed < 1f ? c.Steer : Mathf.Clamp(Mathf.Atan(2.7f * rate * Mathf.Deg2Rad / d.Speed) * Mathf.Rad2Deg, -32f, 32f);
                c.Steer = Mathf.Lerp(c.Steer, wheel, 1f - Mathf.Exp(-8f * dt));
                c.Lean = Mathf.Lerp(c.Lean, Mathf.Clamp(-d.Accel * 0.42f, -0.9f, 1.9f) * (d.Speed > 0.2f ? 1f : 0f), 1f - Mathf.Exp(-5f * dt));
                c.Hull.localRotation = Quaternion.Euler(c.Lean, 0f, Mathf.Clamp(rate * d.Speed * 0.005f, -1.8f, 1.8f));
                for (int k = 0; k < 4; k++) c.Wheels[k].localRotation = Quaternion.Euler(0f, k < 2 ? c.Steer : 0f, 0f) * Quaternion.Euler(c.Spin, 0f, 0f);
            }
        }
    }

    /// <summary>Avisa o trânsito quando um carro dele é tocado.</summary>
    public class TrafficCar : MonoBehaviour
    {
        Traffic owner;
        int index;
        public void Setup(Traffic traffic, int i) { owner = traffic; index = i; }
        void OnCollisionEnter(Collision hit) { owner.Bump(index, hit, false); }
        void OnCollisionStay(Collision hit) { owner.Bump(index, hit, true); }
    }
}
