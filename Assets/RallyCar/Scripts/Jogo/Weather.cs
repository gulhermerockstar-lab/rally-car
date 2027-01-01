using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Clima: chuva e neve caindo em volta da câmera, chão molhado, raios, trovões e o som da chuva. Escolhido nas opções ou
    /// automático; no mundo aberto o automático muda com o tempo, pelo relógio mundial, igual para todos da sala.
    /// </summary>
    public class Weather : MonoBehaviour
    {
        public enum Kind { Clear, Cloudy, Rain, Storm, Fog, Snow }

        const string Key = "rally.clima";
        public static readonly string[] Names = { "AUTOMÁTICO", "LIMPO", "NUBLADO", "CHUVA", "TEMPESTADE", "NEBLINA", "NEVE" };
        static readonly int Chuva = Shader.PropertyToID("_Chuva");

        /// <summary>Opção do menu: 0 = automático, depois um Kind.</summary>
        public int Mode { get; private set; }
        public Kind Now { get; private set; }
        /// <summary>Quanto o chão está molhado, de 0 a 1.</summary>
        public static float Wet { get; private set; }

        Snowfall snow;
        Atmosphere air;
        ParticleSystem drops, splashes, streaks;
        /// <summary>Força do vácuo do jogador: desenha riscos de ar passando pelo carro.</summary>
        public float Rush;
        AudioSource rain, thunder;
        AudioClip crack;
        float amount = 1f, falling, bolt, nextBolt, roll;

        public void Setup(Snowfall flakes, Atmosphere atmosphere, Transform eye)
        {
            snow = flakes;
            air = atmosphere;
            Mode = Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, Names.Length - 1);
            transform.SetParent(eye, false);
            drops = Drops();
            splashes = Splashes();
            streaks = Streaks();
            rain = gameObject.AddComponent<AudioSource>();
            rain.loop = true;
            rain.volume = 0f;
            rain.playOnAwake = false;
            thunder = gameObject.AddComponent<AudioSource>();
            thunder.playOnAwake = false;
            Wet = 0f;
        }

        public void Step(int way)
        {
            Mode = (Mode + way + Names.Length) % Names.Length;
            PlayerPrefs.SetInt(Key, Mode);
        }

        public void SetAmount(float value) { amount = value; }

        /// <summary>Clima pedido para este mapa agora.</summary>
        public Kind Wanted(MapInfo map, bool snowing)
        {
            if (Mode > 0) return (Kind)(Mode - 1);
            if (!map.Cycle) return Kind.Clear; // com o céu e a neve do próprio mapa
            // A cada 5 minutos o tempo pode mudar.
            int slot = (int)((System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalMinutes / 5.0);
            float luck = Noise.Hash(slot % 100003, 77);
            return luck < 0.60f ? Kind.Clear : luck < 0.75f ? Kind.Cloudy : luck < 0.90f ? snowing ? Kind.Snow : Kind.Rain : Kind.Fog;
        }

        /// <summary>Mapa novo: o clima já começa como está, sem transição.</summary>
        public void Begin(MapInfo map, bool snowing)
        {
            Now = Wanted(map, snowing);
            falling = Now == Kind.Rain ? 0.65f : Now == Kind.Storm ? 1f : 0f;
            Wet = Mathf.Max(falling > 0f ? 1f : 0f, map.Wet);
            bolt = 0f;
            nextBolt = 3f;
        }

        public void Follow(MapInfo map, bool snowing, float dt)
        {
            Now = Wanted(map, snowing);
            air.Kind = Now;
            float target = Now == Kind.Rain ? 0.65f : Now == Kind.Storm ? 1f : 0f;
            falling = Mathf.MoveTowards(falling, target, dt * 0.35f);
            // Molha em segundos e seca devagar.
            float wet = Mathf.Max(target > 0f ? 1f : 0f, map.Wet);
            Wet = Mathf.MoveTowards(Wet, wet, dt * (wet > Wet ? 0.25f : 0.05f));
            Shader.SetGlobalFloat(Chuva, Mathf.Max(0f, Wet - (falling > 0f ? 0f : map.Wet)));

            bool flakes = Now == Kind.Snow || Mode == 0 && snowing && falling <= 0f;
            if (snow.gameObject.activeSelf != flakes) snow.gameObject.SetActive(flakes);

            ParticleSystem.EmissionModule e = drops.emission, s = splashes.emission;
            e.rateOverTime = 2300f * falling * amount;
            s.rateOverTime = 420f * falling * amount;
            ParticleSystem.EmissionModule flow = streaks.emission;
            flow.rateOverTime = Rush > 0.08f ? 70f * Rush : 0f;
            bool on = falling > 0.01f;
            if (drops.gameObject.activeSelf != on) { drops.gameObject.SetActive(on); splashes.gameObject.SetActive(on); }

            if (on && rain.clip == null) rain.clip = CarAudio.Bank.Clip("Chuva", SoundFactory.Rain());
            if (on && !rain.isPlaying) rain.Play(); else if (!on && rain.isPlaying) rain.Stop();
            rain.volume = falling * 0.34f;

            Lightning(dt);
        }

        void Lightning(float dt)
        {
            if (Now == Kind.Storm && falling > 0.6f && (nextBolt -= dt) <= 0f)
            {
                nextBolt = Random.Range(6f, 17f);
                bolt = 1f;
                roll = Random.Range(0.5f, 2.6f); // a luz chega antes do som
            }
            if (roll > 0f && (roll -= dt) <= 0f)
            {
                if (crack == null) crack = CarAudio.Bank.Clip("Trovão", SoundFactory.Thunder());
                thunder.pitch = Random.Range(0.8f, 1.1f);
                thunder.PlayOneShot(crack, Random.Range(0.55f, 0.95f));
            }
            // Dois ou três clarões seguidos.
            bolt = Mathf.Max(0f, bolt - dt * 1.9f);
            air.Flash = bolt <= 0f ? 0f : bolt * bolt * (Noise.Hash((int)(Time.unscaledTime * 18f), 5) > 0.35f ? 1f : 0.15f);
        }

        ParticleSystem Drops()
        {
            ParticleSystem p = Make("Gotas", new Vector3(0f, 7f, 9f), 1700, 0.85f, 0.021f, new Color(0.84f, 0.88f, 0.95f, 0.55f));
            ParticleSystem.ShapeModule shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 5f, 26f);
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            v.y = new ParticleSystem.MinMaxCurve(-19f, -15f);
            v.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0.036f;
            r.cameraVelocityScale = 0.010f;
            p.Play();
            return p;
        }

        /// <summary>Riscos de ar do vácuo: pontos parados no mundo, esticados pela velocidade da câmera.</summary>
        ParticleSystem Streaks()
        {
            ParticleSystem p = Make("Riscos de ar", new Vector3(0f, -0.6f, 17f), 70, 0.7f, 0.022f, new Color(0.92f, 0.96f, 1f, 0.42f));
            ParticleSystem.ShapeModule shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(6.5f, 2.6f, 6f);
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0f;
            r.cameraVelocityScale = 0.06f;
            p.Play();
            return p;
        }

        /// <summary>Respingos baixos perto da câmera: dão a impressão da gota batendo no chão.</summary>
        ParticleSystem Splashes()
        {
            ParticleSystem p = Make("Respingos", new Vector3(0f, -1.9f, 9f), 220, 0.22f, 0.10f, new Color(0.88f, 0.91f, 0.96f, 0.32f));
            ParticleSystem.ShapeModule shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 0.25f, 20f);
            p.Play();
            return p;
        }

        ParticleSystem Make(string label, Vector3 at, int max, float life, float size, Color color)
        {
            GameObject o = new GameObject(label);
            o.transform.SetParent(transform, false);
            o.transform.localPosition = at;
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = size;
            main.startColor = color;
            main.gravityModifier = 0f;
            ParticleSystemRenderer r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = snow.Flake;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return p;
        }
    }
}
