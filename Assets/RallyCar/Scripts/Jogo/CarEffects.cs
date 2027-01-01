using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Aparência e efeitos de um carro: malhas e pintura escolhidas, neve, poeira ou lama levantada por cada roda,
    /// fachos dos faróis, sombra de contato, rastros, luz de freio e sujeira grudada na lataria.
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
        public GameObject LightCones;
        public Light HeadLight;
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
        Material paint, cone;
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

        /// <summary>Força do farol agora (0 = apagado), da luz de freio e cor da lâmpada, para HeadLights.</summary>
        public float Beam { get; private set; }
        public float BrakeGlow { get { return Mathf.Clamp01(brake * 0.2f) * 0.9f + 0.12f; } }
        public Color LampColor { get; private set; }
        /// <summary>Ligado por quem dirige ou pela noite.</summary>
        public bool LightsOn;
        /// <summary>Brilho da lâmpada apagada: luz de dia, ou nada quando quem dirige desligou.</summary>
        public float Idle = 0.5f;
        Vector3 lampAt;
        float shownBeam = -1f, coneForce;
        bool cones = true;
        static readonly int Forca = Shader.PropertyToID("_Forca");

        public void Lamp(out Vector3 position, out Vector3 forward)
        {
            position = pose.TransformPoint(lampAt);
            // Empinada, o farol mira o céu; só metade disso chega à luz no chão, para a estrada não sumir.
            forward = bike ? Vector3.Slerp(transform.forward, pose.forward, 0.5f) : transform.forward;
        }

        /// <summary>Carrega a carroceria, as rodas, o interior e os fachos: a moto inclina e empina tudo de uma vez.</summary>
        Transform pose;
        bool bike;
        Material cabin;

        void Carry()
        {
            pose = new GameObject("Corpo").transform;
            pose.SetParent(transform, false);
            Body.transform.SetParent(pose, false);
            BodyFar.transform.SetParent(pose, false);
            foreach (Transform t in car.WheelVisuals) t.SetParent(pose, false);
            Interior.transform.SetParent(pose, false);
            LightCones.transform.SetParent(pose, false);
            car.Pose = pose;
            cabin = Cabin.GetComponent<Renderer>().sharedMaterial;
        }

        public void Setup(World scenery, bool isPlayer)
        {
            car = GetComponent<CarController>();
            Carry();
            world = scenery;
            player = isPlayer;
            // Cada carro tem a sua cópia do material, com as cores escolhidas.
            paint = new Material(Body.GetComponent<Renderer>().sharedMaterial);
            paint.SetFloat(Farol, 2.6f);
            Body.GetComponent<Renderer>().sharedMaterial = paint;
            BodyFar.GetComponent<Renderer>().sharedMaterial = paint;
            for (int i = 0; i < 4; i++)
            {
                Wheels[i].GetComponent<Renderer>().sharedMaterial = paint;
                WheelsFar[i].GetComponent<Renderer>().sharedMaterial = paint;
            }
            Renderer[] cones = LightCones.GetComponentsInChildren<Renderer>(true);
            cone = new Material(cones[0].sharedMaterial);
            foreach (Renderer r in cones) r.sharedMaterial = cone;
            coneForce = cone.GetFloat(Forca);
            HeadLight.gameObject.SetActive(false);
            spray = MakeSpray(player ? 420 : 130);
            fire = MakeFire(player ? 160 : 60);
            sound = GetComponent<CarAudio>();
            backfire = new Backfire(GetInstanceID());
            tracks = new GameObject("Rastros").AddComponent<TireTracks>();
            tracks.Setup(car, TrackMaterial, player ? 11 : 3);
            car.Impact += OnImpact;
            car.Crash += OnCrash;
        }

        void OnDestroy()
        {
            if (car != null) { car.Impact -= OnImpact; car.Crash -= OnCrash; }
            Mend();
            if (paint != null) Destroy(paint);
            if (cone != null) Destroy(cone);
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
            Body.sharedMesh = model.Body;
            BodyFar.sharedMesh = model.BodyFar;
            for (int i = 0; i < 4; i++)
            {
                Wheels[i].sharedMesh = model.Near[i];
                WheelsFar[i].sharedMesh = model.Far[i];
            }
            bike = spec.Bike;
            car.Riding = true;
            hidden = false;
            Wheels[3].gameObject.SetActive(true);
            WheelsFar[3].gameObject.SetActive(true);
            Cabin.sharedMesh = model.Interior;
            // Os braços do piloto têm a cor do macacão.
            Cabin.GetComponent<Renderer>().sharedMaterial = bike ? paint : cabin;
            Steering.sharedMesh = model.Steering;
            Steering.transform.localPosition = spec.SteeringPivot;
            Levels.RecalculateBounds();

            Color light = CarLook.LightColors[look.Light];
            paint.SetColor(Cor, CarLook.Paints[look.Paint]);
            paint.SetColor(Cor2, CarLook.Paints[look.DecalColor]);
            paint.SetColor(CorRoda, CarLook.Rims[look.Rim]);
            paint.SetColor(CorFarol, light);
            paint.SetFloat(Adesivo, look.Decal);
            paint.SetFloat(Acabamento, look.Finish);
            paint.SetVector(Cabine0, spec.CabinBase);
            paint.SetVector(Cabine1, spec.CabinTop);
            paint.SetVector(Colunas, spec.Pillars);
            paint.SetVector(Portas, spec.Doors);
            paint.SetVector(Tampas, spec.Lids);
            pipes = spec.Pipes(out exit);
            cone.SetColor(Cor, light);
            LampColor = light;
            float nose = spec.Keys[spec.Keys.Length - 1][0], height = spec.Cabin[6] + spec.Lift - 0.27f;
            lampAt = bike ? spec.Shape.Lamp : new Vector3(0f, height + 0.1f, nose + 0.05f);
            for (int i = 0; i < LightCones.transform.childCount; i++)
                LightCones.transform.GetChild(i).localPosition = bike ? new Vector3((i == 0 ? -0.05f : 0.05f), lampAt.y, lampAt.z - 0.05f) : new Vector3((i == 0 ? -1f : 1f) * (spec.Open ? 0.30f : 0.55f), height, nose - 0.12f);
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
        public void SetQuality(float particles, bool cones, bool realLight)
        {
            amount = particles;
            this.cones = cones;
            shownBeam = -1f;
        }

        bool hidden;

        public void ShowInterior(bool visible)
        {
            if (Interior.activeSelf != visible) Interior.SetActive(visible);
            // De dentro do capacete o piloto some e ficam só os braços.
            bool hide = visible && bike;
            if (hide == hidden) return;
            hidden = hide;
            Wheels[3].gameObject.SetActive(!hide);
            WheelsFar[3].gameObject.SetActive(!hide);
        }

        /// <summary>Na garagem o carro aparece lavado.</summary>
        public void Wash()
        {
            dirt = 0f;
            if (!bike) return;
            // E a moto, no cavalete.
            car.Riding = false;
            Wheels[3].sharedMesh = WheelsFar[3].sharedMesh = model.Stand;
        }

        public void OnPlaced()
        {
            Mend();
            tracks.Break();
            spray.Clear();
            fire.Clear();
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
            Vector3 way = pose.TransformDirection(exit), drift = car.Body.linearVelocity;
            int tongue = Mathf.RoundToInt(Mathf.Lerp(5f, 11f, strength) * Mathf.Lerp(0.6f, 1f, amount));
            float reach = 0.25f + 0.75f * strength;
            for (int k = 0; k < pipes.Length; k++)
            {
                Vector3 from = pose.TransformPoint(pipes[k]);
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
        }

        // ------------------------------------------------------------ lataria
        /// <summary>Uma das duas malhas do carro (perto e longe) com os amassados dele.</summary>
        class Dented
        {
            public Crumple Shape;
            public Mesh Mesh;
            public readonly List<Vector4> Rest = new List<Vector4>();
        }
        struct Hit { public Vector3 At, Into; public float Depth; }

        Dented dentNear, dentFar;
        readonly List<Hit> hits = new List<Hit>();
        int pending;
        float nose, smoke;
        static int busy = -1;

        void OnCrash(Vector3 point, Vector3 into, float change)
        {
            Hit h = new Hit { At = pose.InverseTransformPoint(point), Into = pose.InverseTransformDirection(into), Depth = Crumple.DepthOf(change) };
            if (!bike && h.Into.z < -0.5f) nose += change;
            if (change > 3f && world.Wreck != null) world.Wreck.Shards(point, car.Body.linearVelocity, Mathf.RoundToInt(Mathf.Clamp(change * 0.9f, 2f, 12f) * amount), -1);
            if (h.Depth < 0.006f || model == null) return;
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
            if (fine) dentNear = Press(dentNear, model.Body, Body); else dentFar = Press(dentFar, model.BodyFar, BodyFar);
            pending--;
            if (pending == 0) hits.Clear();
        }

        Dented Press(Dented d, Mesh original, MeshFilter filter)
        {
            if (d == null)
            {
                d = new Dented { Shape = new Crumple(original.vertices, original.normals, car.Spec), Mesh = Instantiate(original) };
                d.Mesh.MarkDynamic();
                foreach (Vector3 p in d.Shape.Rest) d.Rest.Add(new Vector4(p.x, p.y, p.z, 2f));
            }
            bool moved = false;
            foreach (Hit h in hits) moved |= d.Shape.Hit(h.At, h.Into, h.Depth);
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
            pending = 0;
            nose = 0f;
            if (car != null) car.Mend();
            if (dentNear != null) { Destroy(dentNear.Mesh); dentNear = null; if (model != null) Body.sharedMesh = model.Body; }
            if (dentFar != null) { Destroy(dentFar.Mesh); dentFar = null; if (model != null) BodyFar.sharedMesh = model.BodyFar; }
        }

        /// <summary>Motor batido solta fumaça: clara no começo, preta quando o estrago é grande.</summary>
        void Fume(float dt)
        {
            smoke += dt * Mathf.Lerp(6f, 22f, Mathf.InverseLerp(0.55f, 0.1f, car.Health)) * amount;
            if (smoke < 1f) return;
            smoke = Mathf.Min(smoke - 1f, 1f);
            float dark = Mathf.InverseLerp(0.5f, 0.1f, car.Health);
            Vector3 hood = bike ? new Vector3(0f, 0.6f, 0.2f) : new Vector3(Random.Range(-0.4f, 0.4f), car.Spec.Cabin[6] + car.Spec.Lift, car.Spec.Cabin[0] + 0.55f);
            Puff(pose.TransformPoint(hood), car.Body.linearVelocity * 0.55f + Vector3.up * Random.Range(1.2f, 2.4f), Random.Range(0.5f, 1.1f), Color.Lerp(new Color(0.75f, 0.75f, 0.76f, 1f), new Color(0.05f, 0.05f, 0.05f, 1f), dark), 0.4f, 1.7f);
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
            bool close = player || world.Eye == null || (world.Eye.transform.position - transform.position).sqrMagnitude < EffectRange * EffectRange;
            tracks.Paused = !close;
            bool muddy = false;
            for (int i = 0; i < 4; i++)
            {
                if (close && !(bike && i % 2 == 1)) Spray(i, dt);
                muddy |= car.States[i].Grounded && car.States[i].Surface == Surface.Mud;
            }

            Bend();
            if (close && car.Health < 0.55f) Fume(dt);
            Drivetrain engine = car.Drivetrain;
            float pop = backfire.Step(dt, car.Spec, car.Engaged ? car.EffectiveThrottle : car.Input.Throttle, car.DisplayRpm / engine.RedlineRpm, engine.OnLimiter, engine.ShiftCount);
            if (pop > 0f && close) { Burst(pop); sound.Pop(pop); }

            float target = car.EffectiveBrake > 0.05f && car.Drivetrain.Gear >= 0 ? 5f : 0.4f;
            brake = Mathf.MoveTowards(brake, target, dt * 40f);
            dirt = Mathf.MoveTowards(dirt, 0.9f, dt * (muddy ? 0.03f : 0.004f) * Mathf.Clamp01(car.SpeedKmh / 60f));
            // O farol acende e apaga em um instante, mas não de um quadro para o outro.
            Beam = Mathf.MoveTowards(Beam, LightsOn ? nose > 9f ? 0.5f : 1f : 0f, dt * 6f);
            if (Mathf.Abs(Beam - shownBeam) > 0.01f)
            {
                shownBeam = Beam;
                paint.SetFloat(Farol, Mathf.Lerp(Idle, 2.8f, Beam));
                cone.SetFloat(Forca, coneForce * Beam);
                LightCones.SetActive(cones && Beam > 0.02f);
            }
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
            float rate = (Mathf.Clamp01((speed - 5f) / 30f) * 20f * soft + Mathf.Clamp01((s.Slide - (s.Surface == Surface.Asphalt ? 3.5f : 1f)) / 10f) * 55f * Mathf.Max(soft, 0.5f)) * amount;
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
            ContactShadow.localScale = new Vector3((bike ? 0.30f : car.Spec.HalfTrack) * 2.98f * grow, 1f, length * 1.12f * grow);
        }

        float Ground(Vector3 p) { return world.Tiles.GroundHeight(p.x, p.z); }
    }
}
