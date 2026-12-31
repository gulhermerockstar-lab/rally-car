using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Efeitos de um carro: neve levantada por cada roda (item 9), fachos dos faróis (item 10),
    /// sombra de contato (item 4), rastros (item 2), luz de freio e neve grudada na lataria.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarEffects : MonoBehaviour
    {
        public Renderer[] Painted = new Renderer[0];
        public GameObject Interior;
        public Transform ContactShadow;
        public GameObject LightCones;
        public Light HeadLight;
        public Material SnowParticle;
        public Material TrackMaterial;
        public Color TeamColor = new Color(0.72f, 0.03f, 0.02f);

        static readonly int Cor = Shader.PropertyToID("_Cor");
        static readonly int Farol = Shader.PropertyToID("_Farol");
        static readonly int Freio = Shader.PropertyToID("_Freio");
        static readonly int Sujeira = Shader.PropertyToID("_Sujeira");

        CarController car;
        World world;
        Material paint;
        ParticleSystem spray;
        TireTracks tracks;
        float amount = 1f, brake, dirt = 0.25f;
        readonly float[] debt = new float[4];

        public void Setup(World scenery, bool player)
        {
            car = GetComponent<CarController>();
            world = scenery;
            // Cada carro tem a sua cópia do material, com a cor da equipe.
            foreach (Renderer r in Painted)
            {
                if (r == null) continue;
                if (paint == null) paint = new Material(r.sharedMaterial);
                r.sharedMaterial = paint;
            }
            if (paint != null)
            {
                paint.SetColor(Cor, TeamColor);
                paint.SetFloat(Farol, 2.6f);
            }
            if (HeadLight != null) HeadLight.gameObject.SetActive(false);
            spray = MakeSpray(player ? 420 : 160);
            GameObject t = new GameObject("Rastros " + name);
            tracks = t.AddComponent<TireTracks>();
            tracks.Setup(car, TrackMaterial, player ? 260 : 90);
            car.Impact += OnImpact;
        }

        void OnDestroy()
        {
            if (car != null) car.Impact -= OnImpact;
            if (paint != null) Destroy(paint);
            if (tracks != null) Destroy(tracks.gameObject);
        }

        /// <param name="particles">Fator de quantidade de neve: 0,4 no Baixo, 1 no Alto.</param>
        public void SetQuality(float particles, bool cones, bool realLight)
        {
            amount = particles;
            if (LightCones != null) LightCones.SetActive(cones);
            if (HeadLight != null) HeadLight.gameObject.SetActive(realLight);
        }

        public void ShowInterior(bool visible) { if (Interior != null) Interior.SetActive(visible); }

        public void OnPlaced()
        {
            tracks.Break();
            spray.Clear();
        }

        ParticleSystem MakeSpray(int max)
        {
            GameObject o = new GameObject("Neve das rodas");
            o.transform.SetParent(transform, false);
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.gravityModifier = 0.42f;
            main.playOnAwake = false;
            main.startSpeed = 0f;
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

        void OnImpact(float speed, Vector3 point)
        {
            int n = Mathf.RoundToInt(Mathf.Clamp(speed * 1.6f, 4f, 24f) * amount);
            for (int i = 0; i < n; i++) Puff(point, Random.onUnitSphere * speed * 0.35f + Vector3.up * 2f, Random.Range(0.4f, 1.1f), 0.7f);
        }

        void Puff(Vector3 position, Vector3 velocity, float size, float alpha)
        {
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            e.position = position;
            e.velocity = velocity;
            e.startSize = size;
            e.startLifetime = Random.Range(0.45f, 1.0f);
            e.rotation = Random.value * 360f;
            e.startColor = new Color(0.95f, 0.97f, 1f, alpha);
            spray.Emit(e, 1);
        }

        void Update()
        {
            if (car == null) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < 4; i++) Spray(i, dt);

            float target = car.EffectiveBrake > 0.05f && car.Drivetrain.Gear >= 0 ? 5f : 0.4f;
            brake = Mathf.MoveTowards(brake, target, dt * 40f);
            dirt = Mathf.MoveTowards(dirt, 0.9f, dt * 0.004f * Mathf.Clamp01(car.SpeedKmh / 60f));
            if (paint != null)
            {
                paint.SetFloat(Freio, brake);
                paint.SetFloat(Sujeira, dirt);
            }
            Contact();
        }

        /// <summary>Quantidade de neve proporcional ao que cada pneu escorrega e à velocidade.</summary>
        void Spray(int i, float dt)
        {
            CarController.WheelState s = car.States[i];
            if (!s.Grounded) { debt[i] = 0f; return; }
            float speed = Mathf.Abs(car.ForwardSpeed), soft = s.Surface == Surface.Ice ? 0.15f : s.Surface == Surface.DeepSnow ? 1.7f : 1f;
            float rate = (Mathf.Clamp01((speed - 5f) / 30f) * 20f + Mathf.Clamp01((s.Slide - 1f) / 10f) * 55f) * soft * amount;
            debt[i] = Mathf.Min(debt[i] + rate * dt, 6f);
            Vector3 back = car.Body.GetPointVelocity(s.Point);
            Vector3 thrown = -transform.forward * Mathf.Clamp(car.Wheels[i].rpm * 0.0346f - car.ForwardSpeed, -6f, 9f) * 0.5f;
            while (debt[i] >= 1f)
            {
                debt[i] -= 1f;
                Vector3 v = back * Random.Range(0.25f, 0.55f) + thrown + Vector3.up * Random.Range(0.8f, 2.6f) + Random.insideUnitSphere * 0.9f;
                // Dois tamanhos na proporção 1:2: grãos e nuvens.
                bool cloud = Random.value < 0.4f;
                Puff(s.Point + Random.insideUnitSphere * 0.12f, v, cloud ? 0.9f : 0.45f, cloud ? 0.34f : 0.62f);
            }
        }

        /// <summary>Sombra de contato: fica no chão sob o carro e some quando ele salta.</summary>
        void Contact()
        {
            if (ContactShadow == null) return;
            Vector3 p = transform.position;
            Vector3 f = transform.forward, r = transform.right;
            float front = Ground(p + f * 1.5f), rear = Ground(p - f * 1.5f), left = Ground(p - r * 0.8f), right = Ground(p + r * 0.8f);
            Vector3 along = new Vector3(f.x * 3f, front - rear, f.z * 3f), across = new Vector3(r.x * 1.6f, right - left, r.z * 1.6f);
            Vector3 up = Vector3.Cross(along, across).normalized;
            float ground = (front + rear + left + right) * 0.25f, height = p.y - ground;
            bool visible = height < 0.9f && transform.up.y > 0.4f;
            ContactShadow.gameObject.SetActive(visible);
            if (!visible) return;
            ContactShadow.SetPositionAndRotation(new Vector3(p.x, ground, p.z) + up * 0.035f, Quaternion.LookRotation(along, up));
            float grow = 1f + Mathf.Max(0f, height) * 0.5f;
            ContactShadow.localScale = new Vector3(2.35f * grow, 1f, 4.7f * grow);
        }

        float Ground(Vector3 p) { return world.Meshes.GroundHeight(p.x, p.z); }
    }
}
