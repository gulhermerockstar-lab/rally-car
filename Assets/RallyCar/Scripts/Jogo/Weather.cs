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
        static readonly int Chuva = Shader.PropertyToID("_Chuva"), Pocas = Shader.PropertyToID("_Pocas");

        /// <summary>Opção do menu: 0 = automático, depois um Kind.</summary>
        public int Mode { get; private set; }
        public Kind Now { get; private set; }
        /// <summary>Quanto o chão está molhado, de 0 a 1.</summary>
        public static float Wet { get; private set; }

        /// <summary>Água acumulada no chão, de 0 a 1: as poças crescem enquanto chove e demoram a secar.</summary>
        public static float Puddles { get; private set; }
        /// <summary>Força da chuva para quem não tem o clima à mão: pássaros, folhas.</summary>
        public static float Rain { get; private set; }
        /// <summary>Força da chuva agora, de 0 a 1.</summary>
        public float Falling { get { return falling; } }

        Snowfall snow;
        Atmosphere air;
        ParticleSystem drops, splashes, streaks, curtain, drips;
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
            curtain = Curtain();
            drips = Drips();
            streaks = Streaks();
            rain = gameObject.AddComponent<AudioSource>();
            rain.loop = true;
            rain.volume = 0f;
            rain.playOnAwake = false;
            thunder = gameObject.AddComponent<AudioSource>();
            thunder.playOnAwake = false;
            Wet = Rain = 0f;
        }

        public void Step(int way)
        {
            Mode = (Mode + way + Names.Length) % Names.Length;
            PlayerPrefs.SetInt(Key, Mode);
        }

        public void SetAmount(float value) { amount = value; }
        /// <summary>Média e Alta com folga: cortina de chuva ao longe e gotinhas que saltam do chão.</summary>
        bool Rich { get { return amount > 0.55f; } }

        /// <summary>Clima pedido para este mapa agora.</summary>
        public Kind Wanted(MapInfo map, bool snowing)
        {
            if (Mode > 0) return (Kind)(Mode - 1);
            // Nos circuitos, com o céu e a neve do próprio mapa; quando o dia passa sozinho, o clima também muda.
            if (!map.Cycle && air.Clock != Atmosphere.Running) return Kind.Clear;
            // A cada 5 minutos o tempo pode mudar; antes da chuva, o céu fecha.
            double minutes = (System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalMinutes / 5.0;
            return Forecast.At((int)(minutes % 100003), (float)(minutes - System.Math.Floor(minutes)), snowing || map.Snow > 0.5f);
        }

        /// <summary>Mapa novo: o clima já começa como está, sem transição.</summary>
        public void Begin(MapInfo map, bool snowing)
        {
            Now = Wanted(map, snowing);
            falling = Strength();
            Puddles = falling > 0f ? 0.55f : 0f;
            air.Fade = 2.5f;
            lastMode = Mode;
            Wet = Mathf.Max(falling > 0f ? 1f : 0f, map.Wet);
            bolt = 0f;
            nextBolt = 3f;
        }

        public void Follow(MapInfo map, bool snowing, float dt)
        {
            Kind wanted = Wanted(map, snowing);
            // Escolhido no menu, muda em segundos; no automático, aos poucos: o céu fecha, a chuva começa fina e engrossa.
            bool chosen = Mode != lastMode;
            if (chosen) { lastMode = Mode; hurry = 6f; }
            hurry -= dt;
            bool slow = Mode == 0 && hurry <= 0f;
            air.Fade = slow ? 24f : 2.5f;
            // Parou de chover no automático: o céu só abre depois da última gota.
            if (!(slow && falling > 0.12f && Dry(wanted) && !Dry(Now))) Now = wanted; else ending = true;
            if (Now == wanted) ending = false;
            air.Kind = Now;
            float target = ending || slow && falling <= 0f && !air.Arrived ? 0f : Strength();
            falling = Mathf.MoveTowards(falling, target, dt * (slow ? 0.035f : 0.35f));
            Rain = falling;
            // Molha em segundos e seca devagar.
            float wet = Mathf.Max(falling > 0.02f ? Mathf.Clamp01(0.35f + falling * 1.4f) : 0f, map.Wet);
            Wet = Mathf.MoveTowards(Wet, wet, dt * (wet > Wet ? slow ? 0.06f : 0.25f : 0.05f));
            Shader.SetGlobalFloat(Chuva, Mathf.Max(0f, Wet - (falling > 0f ? 0f : map.Wet)));
            // A água junta conforme a força da chuva e vai embora em uns três minutos; com sol, mais depressa.
            Puddles = Mathf.Clamp01(Puddles + dt * (falling > 0.05f ? falling / (slow ? 55f : 22f) : Now == Kind.Clear ? -1f / 130f : -1f / 210f));
            Shader.SetGlobalFloat(Pocas, Puddles);

            bool flakes = Now == Kind.Snow || Mode == 0 && snowing && falling <= 0f;
            if (snow.gameObject.activeSelf != flakes) snow.gameObject.SetActive(flakes);
            // Rajadas: o vento entorta a chuva e empurra a neve, e depois afrouxa.
            float gust = Noise.Smooth(Time.time / 5.5f, 8.1f) * 0.6f + Noise.Smooth(Time.time / 1.9f, 2.7f) * 0.25f;
            if (flakes) snow.Blow(gust);

            ParticleSystem.EmissionModule e = drops.emission;
            e.rateOverTime = 2300f * falling * amount;
            if (falling > 0.01f)
            {
                Splash(dt);
                float push = (Now == Kind.Storm ? 3.6f : 1.8f) * (1f + gust);
                Blow(drops, push, 0.6f, -19f, -15f);
                if (Rich) Blow(curtain, push, 0.3f, -17f, -14f);
            }
            ParticleSystem.EmissionModule far = curtain.emission;
            far.rateOverTime = Rich ? 250f * falling * amount : 0f;
            ParticleSystem.EmissionModule flow = streaks.emission;
            flow.rateOverTime = Rush > 0.08f ? 70f * Rush : 0f;
            bool on = falling > 0.01f;
            if (drops.gameObject.activeSelf != on) { drops.gameObject.SetActive(on); splashes.gameObject.SetActive(on); curtain.gameObject.SetActive(on); drips.gameObject.SetActive(on); }

            if (on && rain.clip == null) rain.clip = CarAudio.Bank.Clip("Chuva", SoundFactory.Rain());
            if (on && !rain.isPlaying) rain.Play(); else if (!on && rain.isPlaying) rain.Stop();
            rain.volume = falling * 0.34f;

            Lightning(dt);
        }

        int lastMode;
        float hurry, owed;
        bool ending;

        static bool Dry(Kind k) { return k != Kind.Rain && k != Kind.Storm; }

        /// <summary>Força que a chuva quer ter: nunca é constante, vem em ondas de um ou dois minutos.</summary>
        float Strength()
        {
            if (Dry(Now)) return 0f;
            float wave = 0.5f + 0.5f * Noise.Smooth(Time.unscaledTime / 38f, 3.3f);
            return Now == Kind.Storm ? 0.82f + 0.18f * wave : Mathf.Lerp(0.42f, 0.80f, wave);
        }

        /// <summary>
        /// Pingos que batem em coisas de verdade: no chão, no teto e no capô do carro, nos prédios. Cada um é um raio de cima para baixo em
        /// volta da câmera; debaixo de um telhado não respinga.
        /// </summary>
        void Splash(float dt)
        {
            owed = Mathf.Min(owed + 440f * falling * amount * dt, 12f);
            Transform eye = transform.parent;
            Vector3 ahead = eye.forward;
            ahead.y = 0f;
            Vector3 center = eye.position + ahead.normalized * 7f;
            for (; owed >= 1f; owed--)
            {
                // Metade bem perto, onde dá para ver.
                float a = Random.value * 6.2832f, r = Random.value;
                r = (owed % 2f < 1f ? 6f : 15f) * Mathf.Sqrt(r);
                RaycastHit hit;
                if (!Physics.Raycast(new Vector3(center.x + Mathf.Sin(a) * r, eye.position.y + 9f, center.z + Mathf.Cos(a) * r), Vector3.down, out hit, 24f, ~0, QueryTriggerInteraction.Ignore)) continue;
                drop.position = hit.point + hit.normal * 0.025f;
                Vector3 ride = hit.rigidbody != null ? hit.rigidbody.linearVelocity : Vector3.zero;
                // A argola é deitada: só no que é plano. Em rampa, telhado e vidro ficam as gotinhas.
                if (hit.normal.y > 0.93f)
                {
                    drop.velocity = ride;
                    drop.startSize = Random.Range(0.10f, 0.24f);
                    splashes.Emit(drop, 1);
                }
                if (!Rich && hit.normal.y > 0.93f) continue;
                for (int k = r < 6f ? 3 : 1; k > 0; k--)
                {
                    drop.velocity = ride + hit.normal * Random.Range(0.9f, 1.9f) + new Vector3(Random.Range(-0.7f, 0.7f), 0f, Random.Range(-0.7f, 0.7f));
                    drop.startSize = Random.Range(0.010f, 0.020f);
                    drips.Emit(drop, 1);
                }
            }
        }

        ParticleSystem.EmitParams drop;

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
            ParticleSystem p = Make("Gotas", new Vector3(0f, 7f, 9f), 4200, 0.85f, 0.021f, new Color(0.84f, 0.88f, 0.95f, 0.55f));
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

        static void Blow(ParticleSystem p, float push, float spread, float fast, float slow)
        {
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.x = new ParticleSystem.MinMaxCurve(push - spread, push + spread);
            v.y = new ParticleSystem.MinMaxCurve(fast, slow);
            v.z = new ParticleSystem.MinMaxCurve(push * 0.3f - spread, push * 0.3f + spread);
        }

        /// <summary>Chuva de longe: riscos compridos e fracos, que juntos viram um véu na frente da paisagem.</summary>
        ParticleSystem Curtain()
        {
            ParticleSystem p = Make("Cortina de chuva", new Vector3(0f, 9f, 32f), 760, 1.25f, 0.06f, new Color(0.80f, 0.85f, 0.92f, 0.17f));
            ParticleSystem.ShapeModule shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(64f, 7f, 26f);
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            Blow(p, 1.8f, 0.3f, -17f, -14f);
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0.13f;
            r.cameraVelocityScale = 0.006f;
            p.Play();
            return p;
        }

        /// <summary>Gotinhas que saltam de onde a chuva bate e caem de volta.</summary>
        ParticleSystem Drips()
        {
            ParticleSystem p = Make("Gotinhas", Vector3.zero, 600, 0.26f, 0.015f, new Color(0.88f, 0.92f, 0.98f, 0.55f));
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            ParticleSystem.MainModule main = p.main;
            main.gravityModifier = 1f;
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 1f;
            r.velocityScale = 0.018f;
            p.Play();
            return p;
        }

        Material ring;

        /// <summary>Argola que abre na água onde a gota bateu, desenhada na hora: borda clara, miolo quase vazio.</summary>
        Material Ring()
        {
            const int size = 64;
            Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color32[] map = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float edge = Mathf.Max(0f, 1f - Mathf.Abs(r - 0.78f) / 0.16f), dot = Mathf.Max(0f, 1f - r / 0.22f);
                    map[y * size + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(edge * edge + dot * 0.5f + (r < 0.78f ? 0.10f : 0f))));
                }
            t.SetPixels32(map);
            t.wrapMode = TextureWrapMode.Clamp;
            t.Apply(true, true);
            ring = new Material(snow.Flake) { name = "Argola de chuva" };
            ring.SetTexture("_BaseMap", t);
            ring.SetFloat("_Suave", 0.01f); // encostada no chão: não pode sumir perto dele
            return ring;
        }

        void OnDestroy() { if (ring != null) { Destroy(ring.GetTexture("_BaseMap")); Destroy(ring); } }

        /// <summary>Argola de cada gota que bate; quem escolhe o lugar é Splash.</summary>
        ParticleSystem Splashes()
        {
            ParticleSystem p = Make("Respingos", Vector3.zero, 500, 0.30f, 0.16f, new Color(0.90f, 0.93f, 0.98f, 0.40f));
            ParticleSystemRenderer flat = p.GetComponent<ParticleSystemRenderer>();
            flat.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            flat.sharedMaterial = Ring();
            ParticleSystem.EmissionModule emission = p.emission;
            emission.enabled = false; // emitidos à mão, onde a gota bate
            ParticleSystem.ShapeModule shape = p.shape;
            shape.enabled = false;
            // Abre e some.
            ParticleSystem.SizeOverLifetimeModule size = p.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.4f, 0.8f), new Keyframe(1f, 1.15f)));
            ParticleSystem.ColorOverLifetimeModule color = p.colorOverLifetime;
            color.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0f, 1f) });
            color.color = g;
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
