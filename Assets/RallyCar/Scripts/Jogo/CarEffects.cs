using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Aparência e efeitos de um carro: malhas e pintura escolhidas, neve, poeira ou lama levantada por cada roda,
    /// sombra de contato, rastros, luz de freio, sujeira, amassados, rodas que caem e a explosão.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarEffects : MonoBehaviour
    {
        [Header("Peças (preenchidas por Rally Car > Montar cena)")]
        public MeshFilter Body;
        public MeshFilter BodyFar;
        public MeshFilter[] Wheels = new MeshFilter[4];
        public MeshFilter[] WheelsFar = new MeshFilter[4];
        public MeshFilter Cabin;
        public MeshFilter Steering;
        public GameObject Interior;
        public LODGroup Levels;
        public Transform ContactShadow;
        /// <summary>Clarão da explosão.</summary>
        public Light Flash;
        public Material SnowParticle;
        public Material TrackMaterial;
        public Material FireMaterial;

        static readonly int Cor = Shader.PropertyToID("_Cor"), Cor2 = Shader.PropertyToID("_Cor2"), CorRoda = Shader.PropertyToID("_CorRoda"), CorFarol = Shader.PropertyToID("_CorFarol"),
                            CorBarro = Shader.PropertyToID("_CorBarro"), Adesivo = Shader.PropertyToID("_Adesivo"), Acabamento = Shader.PropertyToID("_Acabamento"),
                            Farol = Shader.PropertyToID("_Farol"), Freio = Shader.PropertyToID("_Freio"), Sujeira = Shader.PropertyToID("_Sujeira"),
                            Cabine0 = Shader.PropertyToID("_Cabine0"), Cabine1 = Shader.PropertyToID("_Cabine1"), Colunas = Shader.PropertyToID("_Colunas"), Portas = Shader.PropertyToID("_Portas"), Tampas = Shader.PropertyToID("_Tampas");
        const float EffectRange = 75f;

        CarController car;
        World world;
        CarModels.Set model;
        Material paint;
        ParticleSystem spray, fire;
        CarAudio sound;
        Backfire backfire;
        Vector3[] pipes = new Vector3[0];
        Vector3 exit = Vector3.back;
        ParticleSystem.EmitParams emit;
        TireTracks tracks;
        bool player;
        float amount = 1f, brake, dirt = 0.25f, shownBrake = -1f, shownDirt = -1f;
        Color dust = Color.white, mud = new Color(0.20f, 0.14f, 0.10f, 1f);
        readonly float[] debt = new float[4];

        public void Setup(World scenery, bool isPlayer)
        {
            car = GetComponent<CarController>();
            world = scenery;
            player = isPlayer;
            // Cada carro tem a sua cópia do material, com as cores escolhidas.
            paint = new Material(Body.GetComponent<Renderer>().sharedMaterial);
            paint.SetFloat(Farol, 0.5f); // só o brilho da lente: farol não ilumina
            Body.GetComponent<Renderer>().sharedMaterial = paint;
            BodyFar.GetComponent<Renderer>().sharedMaterial = paint;
            for (int i = 0; i < 4; i++)
            {
                Wheels[i].GetComponent<Renderer>().sharedMaterial = paint;
                WheelsFar[i].GetComponent<Renderer>().sharedMaterial = paint;
            }
            Flash.gameObject.SetActive(false);
            spray = MakeSpray(player ? 420 : 160);
            fire = MakeFire(player ? 260 : 130);
            sound = GetComponent<CarAudio>();
            backfire = new Backfire(GetInstanceID());
            tracks = new GameObject("Rastros").AddComponent<TireTracks>();
            tracks.Setup(car, TrackMaterial, player ? 11 : 3);
            car.Impact += OnImpact;
            car.Crash += OnCrash;
            car.Scraped += OnScraped;
            car.WheelHurt += OnWheel;
            car.Exploded += OnExploded;
        }

        void OnDestroy()
        {
            if (car != null) { car.Impact -= OnImpact; car.Crash -= OnCrash; car.Scraped -= OnScraped; car.WheelHurt -= OnWheel; car.Exploded -= OnExploded; }
            Mend();
            if (paint != null) Destroy(paint);
            if (tracks != null) Destroy(tracks.gameObject);
            CarModels.Release(model);
        }

        /// <summary>Veste o carro com as malhas e as cores escolhidas.</summary>
        public void Dress(CarSpec spec, CarLook look)
        {
            Mend();
            CarModels.Set next = CarModels.Take(spec, look);
            CarModels.Release(model);
            model = next;
            parts = LooseParts.Of(model.Body, model.BodyFar, spec);
            Body.sharedMesh = model.Body;
            BodyFar.sharedMesh = model.BodyFar;
            for (int i = 0; i < 4; i++)
            {
                Wheels[i].sharedMesh = model.Near[i];
                WheelsFar[i].sharedMesh = model.Far[i];
            }
            Cabin.sharedMesh = model.Interior;
            Steering.sharedMesh = model.Steering;
            Steering.transform.localPosition = spec.SteeringPivot;
            Levels.RecalculateBounds();

            this.look = look;
            paint.SetColor(Cor2, CarLook.Paints[look.DecalColor]);
            paint.SetColor(CorFarol, CarLook.LightColors[look.Light]);
            Repaint(1f);
            paint.SetFloat(Adesivo, look.Decal);
            paint.SetVector(Cabine0, spec.CabinBase);
            paint.SetVector(Cabine1, spec.CabinTop);
            paint.SetVector(Colunas, spec.Pillars);
            paint.SetVector(Portas, spec.Doors);
            paint.SetVector(Tampas, spec.Lids);
            pipes = spec.Pipes(out exit);
        }

        CarLook look;
        float burnt = 1f;

        /// <summary>Cores da lataria e das rodas; o carro que explodiu fica queimado (1 = pintura nova, 0 = carvão).</summary>
        void Repaint(float fresh)
        {
            burnt = fresh;
            paint.SetColor(Cor, Color.Lerp(new Color(0.06f, 0.05f, 0.045f, 1f), CarLook.Paints[look.Paint], fresh));
            paint.SetColor(CorRoda, Color.Lerp(new Color(0.10f, 0.09f, 0.085f, 1f), CarLook.Rims[look.Rim], fresh));
            paint.SetFloat(Acabamento, fresh > 0.5f ? look.Finish : 2f);
        }

        /// <summary>Cor da poeira e do que gruda na lataria neste mapa.</summary>
        public void SetMap(MapInfo map)
        {
            dust = map.Dust;
            mud = map.PatchA;
            paint.SetColor(CorBarro, map.Snow > 0.5f ? new Color(0.915f, 0.934f, 0.957f, 1f) : Color.Lerp(map.PatchB, map.Dust, 0.35f));
            dirt = map.Snow > 0.5f ? 0.25f : 0.12f;
            tracks.SetMap(map);
        }

        /// <param name="particles">Fator de quantidade: 0,4 no Baixo, 1 no Alto.</param>
        public void SetQuality(float particles)
        {
            amount = particles;
            if (spray == null) return;
            ParticleSystem.MainModule m = spray.main;
            m.maxParticles = Mathf.RoundToInt((player ? 420f : 160f) * Mathf.Max(1f, particles * 1.5f));
        }

        public void ShowInterior(bool visible) { if (Interior.activeSelf != visible) Interior.SetActive(visible); }

        /// <summary>Na garagem o carro aparece lavado.</summary>
        public void Wash() { dirt = 0f; }

        public void OnPlaced()
        {
            Mend();
            tracks.Break();
            spray.Clear();
            fire.Clear();
            for (int i = 0; i < 4; i++) aloft[i] = 0f;
            backfire.Reset();
        }

        ParticleSystem MakeSpray(int max)
        {
            GameObject o = new GameObject("Poeira das rodas");
            o.transform.SetParent(transform, false);
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = 0.42f;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.startSize = 1f;
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false; // emitimos à mão, roda por roda
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 0.85f), new Keyframe(1f, 1.35f)));
            ParticleSystem.ColorOverLifetimeModule color = p.colorOverLifetime;
            color.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            ParticleSystem.LimitVelocityOverLifetimeModule drag = p.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.limit = 100f;
            drag.dampen = 0f;
            drag.drag = 1.6f;
            ParticleSystemRenderer r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = SnowParticle;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -5f;
            p.Play();
            return p;
        }

        /// <summary>Chama curta e forte, que cresce e some em um décimo de segundo.</summary>
        ParticleSystem MakeFire(int max)
        {
            GameObject o = new GameObject("Fogo do escapamento");
            o.transform.SetParent(transform, false);
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.5f)));
            ParticleSystem.ColorOverLifetimeModule color = p.colorOverLifetime;
            color.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.45f, 1f, 0f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
            ParticleSystemRenderer r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FireMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = -10f;
            p.Play();
            return p;
        }

        // R = calor, G = quanto cobre o fundo, B = azul (RallyFogo.shader).
        static readonly Color Core = new Color(1f, 1f, 0.8f, 1f), Flame = new Color(0.6f, 1f, 0f, 1f), Glow = new Color(0.3f, 0f, 0f, 1f), Smoke = new Color(0.16f, 0.16f, 0.17f, 1f);

        /// <summary>Labareda em cada ponteira: miolo azulado, língua laranja, clarão em volta, faíscas e um pouco de fumaça.</summary>
        void Burst(float strength)
        {
            Vector3 way = transform.TransformDirection(exit), drift = car.Body.linearVelocity;
            int tongue = Mathf.RoundToInt(Mathf.Lerp(5f, 11f, strength) * Mathf.Lerp(0.6f, 1f, amount));
            float reach = 0.25f + 0.75f * strength;
            for (int k = 0; k < pipes.Length; k++)
            {
                Vector3 from = transform.TransformPoint(pipes[k]);
                Flare(from + way * 0.2f, drift, 0.5f + 0.6f * strength, Glow, 0.10f, 0.12f);
                // Da ponta para o cano: o miolo quente fica por cima.
                for (int i = tongue - 1; i >= 0; i--)
                {
                    float t = (i + 0.5f) / tongue;
                    Vector3 side = Random.insideUnitSphere * (0.07f * t);
                    float size = (0.27f * Mathf.Pow(1f - t, 0.6f) + 0.13f) * (0.7f + 0.6f * strength);
                    Flare(from + way * (0.03f + t * reach * 0.7f) + side, drift + way * (1f + 5f * t * strength) + side * 10f, size, new Color(1f - 0.7f * t, 1f, 0f), 0.95f - 0.3f * t, Random.Range(0.08f, 0.17f));
                }
                Flare(from + way * 0.03f, drift + way * 1.5f, 0.13f, Core, 0.8f, 0.10f);
                for (int i = 0; i < 2 && player; i++) Flare(from, drift * 0.8f + way * Random.Range(4f, 9f) + Random.insideUnitSphere * 2f, 0.03f, Flame, 1f, Random.Range(0.15f, 0.35f));
                Puff(from + way * 0.3f, drift * 0.6f + way * 1.5f + Vector3.up * 0.8f, 0.28f + 0.2f * strength, Smoke, 0.22f, 0.7f);
            }
        }

        void Flare(Vector3 position, Vector3 velocity, float size, Color color, float alpha, float life)
        {
            color.a = alpha;
            emit.position = position;
            emit.velocity = velocity;
            emit.startSize = size;
            emit.startLifetime = life;
            emit.rotation = Random.value * 360f;
            emit.startColor = color;
            fire.Emit(emit, 1);
        }

        /// <summary>Atrás da tela de carregamento: desenha uma vez cada efeito, para o primeiro uso não travar a corrida.</summary>
        public void Warm()
        {
            Burst(1f);
            for (int i = 0; i < 4; i++) Puff(transform.position + Vector3.up * 0.3f, Vector3.up, 0.8f, dust, 0.4f, 1f);
        }

        void OnImpact(float speed, Vector3 point)
        {
            int n = Mathf.RoundToInt(Mathf.Clamp(speed * 1.6f, 4f, 24f) * amount);
            for (int i = 0; i < n; i++) Puff(point, Random.onUnitSphere * speed * 0.35f + Vector3.up * 2f, Random.Range(0.4f, 1.1f), dust, 0.7f, 1f);
            if (speed > 5f && Close) Sparks(point, car.Body.linearVelocity * 0.4f, Mathf.Min(speed * 0.3f, 6f), Mathf.RoundToInt(Mathf.Min(speed * 0.8f, 14f) * amount));
        }

        bool Close { get { return player || world.Eye == null || (world.Eye.transform.position - transform.position).sqrMagnitude < EffectRange * EffectRange; } }

        void Sparks(Vector3 at, Vector3 along, float spread, int n)
        {
            for (int i = 0; i < n; i++) Flare(at, along * Random.Range(0.4f, 1f) + Random.insideUnitSphere * spread + Vector3.up * Random.Range(0.3f, 2f), Random.Range(0.025f, 0.06f), Flame, 1f, Random.Range(0.12f, 0.4f));
        }

        /// <summary>Lataria na mureta ou no asfalto solta faíscas para trás; arrastando em terra ou neve, levanta poeira.</summary>
        void OnScraped(Vector3 point, Vector3 away, float speed)
        {
            if (model == null || !Close) return;
            bool floor = away.y > 0.6f, hard = !floor;
            if (floor) for (int i = 0; i < 4; i++) if (car.States[i].Grounded) { hard = car.States[i].Surface == Surface.Asphalt; break; }
            if (hard) Sparks(point + away * 0.03f, car.Body.linearVelocity * 0.55f + away * 1.5f, 1.2f, Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp(speed * 0.16f, 1f, 5f) * amount)));
            else Puff(point, car.Body.linearVelocity * 0.3f + Vector3.up * 1.5f + Random.insideUnitSphere, Random.Range(0.4f, 0.9f), dust, 0.5f, 1f);
        }

        readonly float[] aloft = new float[4];

        /// <summary>Roda que volta ao chão depois de um salto espirra para os lados o que houver no piso.</summary>
        void Land(int i, float dt)
        {
            CarController.WheelState s = car.States[i];
            if (!s.Grounded) { aloft[i] += dt; return; }
            float air = aloft[i];
            aloft[i] = 0f;
            if (air < 0.25f) return;
            bool paved = s.Surface == Surface.Asphalt && Weather.Wet < 0.3f;
            Color color = paved ? new Color(0.80f, 0.81f, 0.83f, 1f) : s.Surface == Surface.Mud ? mud : dust;
            int n = Mathf.RoundToInt(Mathf.Clamp(air * 14f, 4f, 12f) * (paved ? 0.5f : 1f) * amount);
            for (int k = 0; k < n; k++)
            {
                float turn = Random.value * 6.2832f, push = Random.Range(1.5f, 4f);
                Puff(s.Point, car.Body.linearVelocity * 0.45f + new Vector3(Mathf.Cos(turn) * push, Random.Range(0.6f, 2.2f), Mathf.Sin(turn) * push), Random.Range(0.5f, 1.2f), color, paved ? 0.3f : 0.55f, 1.3f);
            }
        }

        // ------------------------------------------------------------ lataria
        /// <summary>Uma das duas malhas do carro (perto e longe) com os amassados dele.</summary>
        class Dented
        {
            public Crumple Shape;
            public Mesh Mesh;
            public readonly List<Vector4> Rest = new List<Vector4>();
            /// <summary>Peças já escondidas nesta malha, um bit cada.</summary>
            public int Hidden;
        }
        struct Hit { public Vector3 At, Into; public float Depth; }

        Dented dentNear, dentFar;
        readonly List<Hit> hits = new List<Hit>();
        int pending;
        float smoke;
        static int busy = -1;

        // Peças que já caíram (um bit cada), quanto cada uma está bamba e as que estão rolando pelo chão.
        LooseParts parts;
        int shed;
        readonly float[] shaken = new float[Panels.Count];
        readonly List<GameObject> flying = new List<GameObject>();

        /// <summary>Uma pancada perto da peça a afrouxa; forte o bastante, ou depois de várias, ela se solta e sai rolando.</summary>
        void Shake(Vector3 at, Vector3 into, float change)
        {
            if (parts == null) return;
            for (int k = 0; k < Panels.Count; k++)
            {
                if ((shed & 1 << k) != 0 || parts.Meshes[k] == null) continue;
                bool struck;
                if (k == Panels.MirrorLeft || k == Panels.MirrorRight) struck = (at - parts.Centers[k]).sqrMagnitude < 0.8f || Mathf.Abs(into.x) > 0.5f && at.x * parts.Centers[k].x > 0f && Mathf.Abs(at.z - parts.Centers[k].z) < 1.5f;
                else if (k == Panels.Splitter) struck = into.z < -0.5f;
                else if (k == Panels.Diffuser) struck = into.z > 0.5f;
                else struck = into.z > 0.5f || into.y < -0.6f;
                if (!struck) continue;
                shaken[k] += change;
                float strength = Panels.Strength(k);
                if (change >= strength || shaken[k] > strength * 3f) Shed(k, change);
            }
        }

        void Shed(int k, float change)
        {
            shed |= 1 << k;
            pending = 2;
            if (k == Panels.Wing) car.WingLost = true;
            bool close = player || world.Eye == null || (world.Eye.transform.position - transform.position).sqrMagnitude < EffectRange * EffectRange;
            if (!close) return;
            GameObject o = new GameObject("Peça solta") { layer = Wreckage.LightLayer };
            o.transform.SetPositionAndRotation(transform.TransformPoint(parts.Centers[k]), transform.rotation);
            o.AddComponent<MeshFilter>().sharedMesh = parts.Meshes[k];
            o.AddComponent<MeshRenderer>().sharedMaterial = paint;
            o.AddComponent<BoxCollider>().size = Vector3.Max(parts.Meshes[k].bounds.size * 0.9f, Vector3.one * 0.05f);
            Rigidbody body = o.AddComponent<Rigidbody>();
            body.mass = k < 2 ? 1.5f : 6f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            Vector3 away = transform.TransformDirection(new Vector3(parts.Centers[k].x, 0f, parts.Centers[k].z * 0.5f).normalized);
            body.linearVelocity = car.Body.linearVelocity * 0.75f + away * Random.Range(1f, 2.5f) + Vector3.up * Random.Range(1.2f, 2f + Mathf.Min(change, 12f) * 0.15f);
            body.angularVelocity = Random.insideUnitSphere * 7f;
            flying.Add(o);
            Destroy(o, 14f);
        }

        void OnCrash(Vector3 point, Vector3 into, float change)
        {
            Hit h = new Hit { At = transform.InverseTransformPoint(point), Into = transform.InverseTransformDirection(into), Depth = Crumple.DepthOf(change) };
            if (change > 3f && world.Wreck != null) world.Wreck.Shards(point, car.Body.linearVelocity, Mathf.RoundToInt(Mathf.Clamp(change * 0.9f, 2f, 12f) * amount), -1);
            if (model == null) return;
            Shake(h.At, h.Into, change);
            if (h.Depth < 0.006f) return;
            // Pancadas seguidas no mesmo instante: ficam as maiores.
            if (hits.Count >= 4) { int least = 0; for (int i = 1; i < hits.Count; i++) if (hits[i].Depth < hits[least].Depth) least = i; if (hits[least].Depth >= h.Depth) return; hits.RemoveAt(least); }
            hits.Add(h);
            pending = 2;
        }

        /// <summary>Amassa uma malha por quadro, entre todos os carros: primeiro a de perto, depois a de longe.</summary>
        void Bend()
        {
            if (pending == 0 || busy == Time.frameCount) return;
            busy = Time.frameCount;
            bool fine = pending == 2;
            if (fine) dentNear = Press(dentNear, model.Body, Body, parts.Near); else dentFar = Press(dentFar, model.BodyFar, BodyFar, parts.Far);
            pending--;
            if (pending == 0) hits.Clear();
        }

        Dented Press(Dented d, Mesh original, MeshFilter filter, sbyte[] map)
        {
            if (d == null)
            {
                d = new Dented { Shape = new Crumple(original.vertices, original.normals, car.Spec), Mesh = Instantiate(original) };
                d.Mesh.MarkDynamic();
                foreach (Vector3 p in d.Shape.Rest) d.Rest.Add(new Vector4(p.x, p.y, p.z, 2f));
            }
            bool moved = false;
            foreach (Hit h in hits) moved |= d.Shape.Hit(h.At, h.Into, h.Depth);
            for (int k = 0; k < Panels.Count; k++) if ((shed & ~d.Hidden & 1 << k) != 0) { d.Shape.Hide(map, k); moved = true; }
            d.Hidden = shed;
            if (!moved) return d;
            // O shader desenha janelas, vãos e adesivos pela posição de fábrica (xyz); w = 2 + estrago.
            for (int i = 0; i < d.Rest.Count; i++) { Vector4 v = d.Rest[i]; v.w = 2f + d.Shape.Wear[i]; d.Rest[i] = v; }
            d.Mesh.SetVertices(d.Shape.Now);
            d.Mesh.SetNormals(d.Shape.Normals);
            d.Mesh.SetUVs(1, d.Rest);
            filter.sharedMesh = d.Mesh;
            return d;
        }

        /// <summary>Carro inteiro de novo.</summary>
        void Mend()
        {
            hits.Clear();
            pending = shed = 0;
            for (int i = 0; i < shaken.Length; i++) shaken[i] = 0f;
            foreach (GameObject o in flying) if (o != null) Destroy(o);
            flying.Clear();
            if (car != null) car.Mend();
            for (int i = 0; i < 4; i++)
            {
                if (loose[i] != null) Destroy(loose[i]);
                loose[i] = null;
                if (!car.WheelVisuals[i].gameObject.activeSelf) car.WheelVisuals[i].gameObject.SetActive(true);
            }
            burning = 0f;
            if (Flash != null) Flash.gameObject.SetActive(false);
            if (burnt < 1f) Repaint(1f);
            if (dentNear != null) { Destroy(dentNear.Mesh); dentNear = null; if (model != null) Body.sharedMesh = model.Body; }
            if (dentFar != null) { Destroy(dentFar.Mesh); dentFar = null; if (model != null) BodyFar.sharedMesh = model.BodyFar; }
        }

        // ------------------------------------------------------------ roda solta e explosão
        readonly GameObject[] loose = new GameObject[4];
        float burning;

        void OnWheel(int i)
        {
            if (model == null) return;
            bool lost = car.Tyres[i] == CarController.Tyre.Lost;
            Vector3 at = car.WheelVisuals[i].position;
            sound.Burst(lost);
            if (world.Wreck != null) world.Wreck.Shards(at, car.Body.linearVelocity, Mathf.RoundToInt(7f * amount), 0);
            for (int k = 0; k < 8f * amount; k++) Puff(at, car.Body.linearVelocity * 0.6f + Random.insideUnitSphere * 3.5f, Random.Range(0.3f, 0.9f), new Color(0.35f, 0.35f, 0.36f, 1f), 0.5f, 0.9f);
            if (!lost) return;
            car.WheelVisuals[i].gameObject.SetActive(false);
            loose[i] = Free(i, at);
        }

        /// <summary>A roda arrancada vira um corpo com física: rola, quica e deita.</summary>
        GameObject Free(int i, Vector3 at)
        {
            float side = i % 2 == 0 ? -1f : 1f, r = car.Spec.WheelRadius, w = car.Spec.TyreWidth;
            GameObject o = new GameObject("Roda solta") { layer = Wreckage.LightLayer };
            o.transform.SetPositionAndRotation(at + transform.right * (side * (w + 0.12f)) + Vector3.up * 0.06f, car.WheelVisuals[i].rotation);
            o.AddComponent<MeshFilter>().sharedMesh = model.Near[i];
            o.AddComponent<MeshRenderer>().sharedMaterial = paint;
            // Seis caixas giradas formam um cilindro de doze lados.
            for (int k = 0; k < 6; k++)
            {
                GameObject b = new GameObject("Lado") { layer = Wreckage.LightLayer };
                b.transform.SetParent(o.transform, false);
                b.transform.localRotation = Quaternion.Euler(k * 30f, 0f, 0f);
                b.AddComponent<BoxCollider>().size = new Vector3(w, r * 1.93f, r * 0.52f);
            }
            Rigidbody body = o.AddComponent<Rigidbody>();
            body.mass = 22f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.maxAngularVelocity = 60f;
            Vector3 v = car.Body.linearVelocity;
            body.linearVelocity = v * 0.85f + transform.right * (side * Random.Range(2f, 4.5f)) + Vector3.up * Random.Range(2f, 4f);
            body.angularVelocity = transform.right * Mathf.Clamp(Vector3.Dot(v, transform.forward) / r, -50f, 50f) + Random.insideUnitSphere * 2f;
            return o;
        }

        /// <summary>Cubo arrastando: faíscas no piso duro, terra nos outros.</summary>
        void Scrape(int i, float dt)
        {
            CarController.WheelState s = car.States[i];
            float speed = Mathf.Abs(car.ForwardSpeed);
            if (!s.Grounded || speed < 2f) { debt[i] = 0f; return; }
            bool hard = s.Surface == Surface.Asphalt || s.Surface == Surface.Gravel || s.Surface == Surface.Ice;
            debt[i] = Mathf.Min(debt[i] + Mathf.Clamp(speed * 2.4f, 4f, 50f) * amount * dt, 4f);
            for (; debt[i] >= 1f; debt[i] -= 1f)
            {
                Vector3 v = car.Body.linearVelocity * Random.Range(0.1f, 0.5f) + Random.insideUnitSphere * 2.5f + Vector3.up * Random.Range(0.5f, 2.5f);
                if (hard) Flare(s.Point + Vector3.up * 0.04f, v, Random.Range(0.03f, 0.07f), Flame, 1f, Random.Range(0.12f, 0.35f));
                else Puff(s.Point, v, Random.Range(0.25f, 0.6f), dust, 0.6f, 0.8f);
            }
        }

        void OnExploded()
        {
            if (model == null) return;
            Vector3 at = car.Body.worldCenterOfMass, drift = car.Body.linearVelocity * 0.4f;
            sound.Boom();
            burning = 14f;
            Repaint(0f);
            int n = Mathf.RoundToInt(Mathf.Lerp(26f, 52f, amount));
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 1.2f + 0.15f;
                float t = (float)i / n;
                Flare(at + way * Random.Range(0.1f, 0.9f), drift + way * Random.Range(2f, 9f), Mathf.Lerp(3.4f, 1.0f, t), new Color(Random.Range(0.45f, 0.95f), 1f, 0f), 0.9f, Random.Range(0.35f, 0.95f));
            }
            for (int i = 0; i < 24; i++) Flare(at, drift + Random.onUnitSphere * Random.Range(7f, 17f) + Vector3.up * 5f, Random.Range(0.05f, 0.12f), Flame, 1f, Random.Range(0.5f, 1.2f));
            for (int i = 0; i < 26f * Mathf.Max(0.5f, amount); i++) Puff(at + Random.insideUnitSphere * 1.2f, drift + Random.insideUnitSphere * 4f + Vector3.up * Random.Range(2f, 7f), Random.Range(1.4f, 3.2f), new Color(0.05f, 0.048f, 0.045f, 1f), 0.75f, 2.6f);
            if (world.Wreck != null) { world.Wreck.Shards(at, drift + Vector3.up * 3f, Mathf.RoundToInt(18f * amount), 1); world.Wreck.Shards(at, drift + Vector3.up * 4f, Mathf.RoundToInt(10f * amount), 0); }
            Flash.transform.position = at + Vector3.up * 1.2f;
            Flash.intensity = 900f;
            Flash.gameObject.SetActive(true);
            // A lataria estufa e rasga em vários pontos, e o que estava preso voa.
            for (int k = 0; k < Panels.Count; k++) if ((shed & 1 << k) == 0 && parts.Meshes[k] != null) Shed(k, 12f);
            hits.Clear();
            CarSpec s = car.Spec;
            float front = s.Keys[s.Keys.Length - 1][0], rear = s.Keys[0][0];
            hits.Add(new Hit { At = new Vector3(0.4f, s.Cabin[6] + s.Lift, front * 0.7f), Into = new Vector3(0.2f, 0.9f, -0.3f).normalized, Depth = 0.34f });
            hits.Add(new Hit { At = new Vector3(-0.5f, 0.6f, front), Into = Vector3.back, Depth = 0.30f });
            hits.Add(new Hit { At = new Vector3(0.3f, s.Cabin[7] + s.Lift, 0f), Into = Vector3.down, Depth = 0.28f });
            hits.Add(new Hit { At = new Vector3(0.2f, 0.7f, rear), Into = Vector3.forward, Depth = 0.28f });
            pending = 2;
        }

        float flicker;

        /// <summary>Carro explodido: labaredas no cofre por alguns segundos e o clarão sumindo.</summary>
        void Blaze(float dt, bool close)
        {
            if (Flash.gameObject.activeSelf)
            {
                Flash.intensity *= Mathf.Exp(-dt * 7f);
                if (Flash.intensity < 4f) Flash.gameObject.SetActive(false);
            }
            if (burning <= 0f) return;
            burning -= dt;
            if (!close) return;
            flicker = Mathf.Min(flicker + dt * 34f * Mathf.Clamp01(burning / 5f) * Mathf.Max(0.5f, amount), 3f);
            for (; flicker >= 1f; flicker -= 1f)
            {
                Vector3 p = transform.TransformPoint(new Vector3(Random.Range(-0.55f, 0.55f), car.Spec.Cabin[6] + car.Spec.Lift, car.Spec.Cabin[0] + Random.Range(-0.4f, 0.9f)));
                Flare(p, car.Body.linearVelocity * 0.8f + Vector3.up * Random.Range(1.4f, 3.4f) + Random.insideUnitSphere * 0.5f, Random.Range(0.4f, 1.0f), new Color(Random.Range(0.4f, 0.9f), 1f, 0f), 0.75f, Random.Range(0.25f, 0.55f));
            }
        }

        /// <summary>Motor batido solta fumaça: clara no começo, preta quando o estrago é grande.</summary>
        void Fume(float dt)
        {
            smoke += dt * Mathf.Lerp(6f, 22f, Mathf.InverseLerp(0.55f, 0.1f, car.Health)) * amount;
            if (smoke < 1f) return;
            smoke = Mathf.Min(smoke - 1f, 1f);
            float dark = Mathf.InverseLerp(0.5f, 0.1f, car.Health);
            Vector3 hood = new Vector3(Random.Range(-0.4f, 0.4f), car.Spec.Cabin[6] + car.Spec.Lift, car.Spec.Cabin[0] + 0.55f);
            Puff(transform.TransformPoint(hood), car.Body.linearVelocity * 0.55f + Vector3.up * Random.Range(1.2f, 2.4f), Random.Range(0.5f, 1.1f), Color.Lerp(new Color(0.75f, 0.75f, 0.76f, 1f), new Color(0.05f, 0.05f, 0.05f, 1f), dark), 0.4f, 1.7f);
        }

        /// <summary>Radiador furado: vapor branco saindo pela frente do capô.</summary>
        void Steam(float dt)
        {
            smoke += dt * Mathf.Lerp(3f, 13f, Mathf.InverseLerp(0.5f, 1f, car.Overheat)) * amount;
            if (smoke < 1f) return;
            smoke = Mathf.Min(smoke - 1f, 1f);
            CarSpec s = car.Spec;
            Vector3 hood = new Vector3(Random.Range(-0.35f, 0.35f), s.Keys[s.Keys.Length - 3][2] + s.Lift, s.Keys[s.Keys.Length - 3][0]);
            Puff(transform.TransformPoint(hood), car.Body.linearVelocity * 0.6f + Vector3.up * Random.Range(1f, 2f), Random.Range(0.35f, 0.8f), new Color(0.86f, 0.88f, 0.9f, 1f), 0.3f, 1.3f);
        }

        void Puff(Vector3 position, Vector3 velocity, float size, Color color, float alpha, float life)
        {
            color.a = alpha;
            emit.position = position;
            emit.velocity = velocity;
            emit.startSize = size;
            emit.startLifetime = Random.Range(0.45f, 1.0f) * life;
            emit.rotation = Random.value * 360f;
            emit.startColor = color;
            spray.Emit(emit, 1);
        }

        void Update()
        {
            if (car == null || model == null) return;
            float dt = Time.deltaTime;
            bool close = Close;
            tracks.Paused = !close;
            bool muddy = false;
            for (int i = 0; i < 4; i++)
            {
                if (close) { if (car.Tyres[i] == CarController.Tyre.Lost) Scrape(i, dt); else { Land(i, dt); Spray(i, dt); } }
                muddy |= car.States[i].Grounded && car.States[i].Surface == Surface.Mud;
            }

            Bend();
            if (close && car.Health < 0.55f) Fume(dt);
            else if (close && car.Overheat > 0.5f) Steam(dt);
            Blaze(dt, close);
            Drivetrain engine = car.Drivetrain;
            float pop = backfire.Step(dt, car.Spec, car.Engaged ? car.EffectiveThrottle : car.Input.Throttle, car.DisplayRpm / engine.RedlineRpm, engine.OnLimiter, engine.ShiftCount);
            if (pop > 0f && close) { Burst(pop); sound.Pop(pop); }

            float target = car.EffectiveBrake > 0.05f && car.Drivetrain.Gear >= 0 ? 5f : 0.4f;
            brake = Mathf.MoveTowards(brake, target, dt * 40f);
            dirt = Mathf.MoveTowards(dirt, 0.9f, dt * (muddy ? 0.03f : 0.004f) * Mathf.Clamp01(car.SpeedKmh / 60f));
            // Só mexe no material quando o valor muda de verdade.
            if (Mathf.Abs(brake - shownBrake) > 0.01f) { shownBrake = brake; paint.SetFloat(Freio, brake); }
            if (Mathf.Abs(dirt - shownDirt) > 0.004f) { shownDirt = dirt; paint.SetFloat(Sujeira, dirt); }
            if (close) Contact(); else if (ContactShadow.gameObject.activeSelf) ContactShadow.gameObject.SetActive(false);
        }

        /// <summary>Quantidade proporcional ao que cada pneu escorrega e à velocidade; cor e peso mudam com o piso.</summary>
        void Spray(int i, float dt)
        {
            CarController.WheelState s = car.States[i];
            if (!s.Grounded) { debt[i] = 0f; return; }
            float speed = Mathf.Abs(car.ForwardSpeed), soft, dense = 1f, life = 1f;
            Color color = dust;
            bool clods = false;
            switch (s.Surface)
            {
                case Surface.Ice: soft = 0.15f; break;
                case Surface.DeepSnow: soft = 1.7f; break;
                case Surface.Sand: soft = 1.5f; dense = 0.8f; break;
                case Surface.Dirt: soft = 1.25f; dense = 0.85f; life = 1.7f; break;   // poeira fina demora a baixar
                case Surface.Gravel: soft = 0.85f; dense = 0.7f; life = 1.3f; break;
                case Surface.Mud: soft = 1.5f; color = mud; dense = 1.25f; life = 0.8f; clods = true; break;
                case Surface.Grass: soft = 0.45f; dense = 0.7f; break;
                case Surface.Asphalt: soft = 0f; color = new Color(0.80f, 0.81f, 0.83f, 1f); dense = 0.55f; life = 1.6f; break; // só fumaça de pneu
                default: soft = 1f; break;
            }
            // Chão molhado: a poeira some e as rodas levantam uma névoa de água.
            if (Weather.Wet > 0.3f && s.Surface != Surface.DeepSnow && s.Surface != Surface.PackedSnow && s.Surface != Surface.Ice)
            {
                bool earth = s.Surface != Surface.Asphalt;
                soft = 1.25f * Weather.Wet; life = 1.1f; dense = earth ? 0.8f : 0.42f;
                color = earth ? Color.Lerp(mud, new Color(0.7f, 0.72f, 0.75f, 1f), 0.45f) : new Color(0.74f, 0.77f, 0.81f, 1f);
            }
            // No asfalto seco a fumaça sai do atrito de verdade: quanto o pneu passou do limite, o peso sobre ele e a velocidade do arrasto.
            // Pneu quente fumega mais e mais branco.
            bool rubber = soft == 0f;
            float heat = car.TyreHeat(i), rub = rubber ? s.Skid * Mathf.Min(1.5f, s.Load) * Mathf.Clamp01((s.Slide - 1.5f) / 9f) * (0.55f + 0.6f * heat) : Mathf.Clamp01((s.Slide - 1f) / 10f) * Mathf.Lerp(0.6f, 1.2f, Mathf.Clamp01(s.Load * 0.6f));
            if (rubber) { dense = Mathf.Lerp(0.35f, 0.75f, rub); life = Mathf.Lerp(1.1f, 2f, rub); }
            float rate = (Mathf.Clamp01((speed - 5f) / 30f) * 20f * soft + rub * 55f * Mathf.Max(soft, 0.65f)) * amount;
            debt[i] = Mathf.Min(debt[i] + rate * dt, 6f);
            if (debt[i] < 1f) return;
            Vector3 back = car.Body.GetPointVelocity(s.Point);
            Vector3 thrown = -transform.forward * Mathf.Clamp(car.Wheels[i].rpm * 0.105f * car.Spec.WheelRadius - car.ForwardSpeed, -6f, 9f) * 0.5f;
            while (debt[i] >= 1f)
            {
                debt[i] -= 1f;
                Vector3 v = back * Random.Range(0.25f, 0.55f) + thrown + Vector3.up * Random.Range(0.8f, 2.6f) + Random.insideUnitSphere * 0.9f;
                // Dois tamanhos na proporção 1:2: grãos e nuvens. Lama sai em pelotas.
                bool cloud = Random.value < 0.4f && !clods;
                // Fumaça de pneu: nuvens largas que ficam para trás do carro e crescem com o arrasto.
                if (rubber) { Puff(s.Point + Random.insideUnitSphere * 0.15f, back * Random.Range(0.1f, 0.3f) + thrown * 0.5f + Vector3.up * Random.Range(0.4f, 1.3f) + Random.insideUnitSphere * 0.6f, Random.Range(0.7f, 1.1f) * (1f + 0.8f * rub), color, 0.42f * dense, life); continue; }
                // Terra e cascalho: a roda que patina também atira torrões e pedrinhas.
                if (rub > 0.35f && (s.Surface == Surface.Gravel || s.Surface == Surface.Dirt) && Random.value < 0.25f) { Puff(s.Point + Vector3.up * 0.05f, v * 1.5f + Vector3.up * 1.2f, Random.Range(0.05f, 0.13f), color * 0.45f, 0.95f, 0.8f); continue; }
                Puff(s.Point + Random.insideUnitSphere * 0.12f, clods ? v * 1.35f : v, clods ? Random.Range(0.12f, 0.34f) : cloud ? 0.9f : 0.45f, color, Mathf.Min(1f, (cloud ? 0.34f : 0.62f) * dense), life);
            }
        }

        /// <summary>Sombra de contato: fica no chão sob o carro e some quando ele salta.</summary>
        void Contact()
        {
            Vector3 p = transform.position;
            Vector3 f = transform.forward, r = transform.right;
            float front = Ground(p + f * 1.5f), rear = Ground(p - f * 1.5f), left = Ground(p - r * 0.8f), right = Ground(p + r * 0.8f);
            Vector3 along = new Vector3(f.x * 3f, front - rear, f.z * 3f), across = new Vector3(r.x * 1.6f, right - left, r.z * 1.6f);
            Vector3 up = Vector3.Cross(along, across).normalized;
            float ground = (front + rear + left + right) * 0.25f, height = p.y - ground;
            bool visible = height < 0.9f && transform.up.y > 0.4f;
            if (ContactShadow.gameObject.activeSelf != visible) ContactShadow.gameObject.SetActive(visible);
            if (!visible) return;
            ContactShadow.SetPositionAndRotation(new Vector3(p.x, ground, p.z) + up * 0.035f, Quaternion.LookRotation(along, up));
            float grow = 1f + Mathf.Max(0f, height) * 0.5f, length = car.Spec.Keys[car.Spec.Keys.Length - 1][0] - car.Spec.Keys[0][0];
            ContactShadow.localScale = new Vector3(car.Spec.HalfTrack * 2.98f * grow, 1f, length * 1.12f * grow);
        }

        float Ground(Vector3 p) { return world.Tiles.GroundHeight(p.x, p.z); }
    }
}
