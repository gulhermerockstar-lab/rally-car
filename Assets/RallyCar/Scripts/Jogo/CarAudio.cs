using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Sons de um carro. O motor do jogador soma três camadas: escapamento (vários giros, com e sem carga), admissão e mecânica;
    /// por cima vêm turbina, estouros, engrenagens, pneus conforme o piso, vento, suspensão e batidas por material.
    /// Os outros carros usam uma gravação só do motor, com posição e Doppler.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        /// <summary>Voz de um motor: laços em alguns giros, sem e com carga, mais admissão e mecânica.</summary>
        public class Voice
        {
            static readonly float[] Few = { 0.20f, 0.50f, 0.86f }, Many = { 0.15f, 0.34f, 0.60f, 0.90f };
            static float[] At { get { return GraphicsQuality.IsMobile ? Few : Many; } }
            public static int Points { get { return At.Length; } }
            /// <summary>Giro médio: o único que os adversários usam.</summary>
            public static int Middle { get { return At.Length - 2; } }

            public readonly AudioClip[] Off = new AudioClip[Points], On = new AudioClip[Points];
            public readonly float[] Rpm = new float[Points];
            public AudioClip Intake, Mechanical;
            public float IntakeRpm = 1f, MechanicalRpm = 1f;
            public string Key;
            public int Users;
            public bool Whole { get; private set; }

            /// <summary>Calcula a próxima gravação que falta; uma por quadro não trava a garagem.</summary>
            public void Next(CarSpec spec)
            {
                if (Make(spec, Middle)) return;
                for (int i = 0; i < Points; i++) if (Make(spec, i)) return;
                if (Intake == null)
                {
                    SoundFactory.EngineLoop l = EngineSynth.Intake(spec, spec.Redline * 0.62f);
                    Intake = Bank.Clip("Admissão", l.Data);
                    IntakeRpm = l.Rpm;
                    return;
                }
                if (Mechanical == null)
                {
                    SoundFactory.EngineLoop l = EngineSynth.Mechanical(spec, spec.Redline * 0.42f);
                    Mechanical = Bank.Clip("Mecânica", l.Data);
                    MechanicalRpm = l.Rpm;
                }
                Whole = true;
            }

            bool Make(CarSpec spec, int i)
            {
                if (On[i] != null && Off[i] != null) return false;
                SoundFactory.EngineLoop l = SoundFactory.Engine(spec, spec.Redline * At[i], On[i] == null ? 1f : 0f);
                Rpm[i] = l.Rpm;
                if (On[i] == null) On[i] = Bank.Clip("Motor com carga", l.Data); else Off[i] = Bank.Clip("Motor solto", l.Data);
                return true;
            }

            /// <summary>O mínimo para o carro já ter som.</summary>
            public void Start(CarSpec spec) { while (On[Middle] == null || Off[Middle] == null) Next(spec); }

            public void Free()
            {
                for (int k = 0; k < On.Length; k++) { Object.Destroy(Off[k]); Object.Destroy(On[k]); }
                Object.Destroy(Intake);
                Object.Destroy(Mechanical);
            }
        }

        /// <summary>Clipes gerados uma única vez e divididos entre os carros. Os que dependem do piso só existem depois do primeiro uso.</summary>
        public class Bank
        {
            public readonly AudioClip Asphalt = Clip("Pneu no asfalto", RoadSounds.Asphalt()), Squeal = Clip("Pneu cantando", RoadSounds.Squeal()), Wind = Clip("Vento", SoundFactory.Wind()),
                                      Shift = Clip("Marcha", SoundFactory.Shift()), Turbo = Clip("Turbina", SoundFactory.Turbo()),
                                      BlowOff = Clip("Alivio", SoundFactory.BlowOff()), Gears = Clip("Engrenagens", SoundFactory.Gears()),
                                      Beep = Clip("Bipe", SoundFactory.Beep(620f, 0.16f)), Go = Clip("Largada", SoundFactory.Beep(1040f, 0.5f)), Coin = Clip("Moeda", SoundFactory.Beep(1560f, 0.12f));
            public readonly AudioClip[] Pops = { Clip("Estouro 1", SoundFactory.Pop(1)), Clip("Estouro 2", SoundFactory.Pop(2)), Clip("Estouro 3", SoundFactory.Pop(3)) };
            const int Spare = 5, Takes = 2;
            readonly AudioClip[] roll = new AudioClip[RoadSounds.LooseKinds], slide = new AudioClip[RoadSounds.LooseKinds], hits = new AudioClip[RoadSounds.Hits * Takes];
            AudioClip wet, scrape, thump, tyre, boom;
            readonly List<Voice> voices = new List<Voice>();
            int warmed;

            public AudioClip Roll(RoadSounds.Loose k) { return roll[(int)k] != null ? roll[(int)k] : roll[(int)k] = Clip("Piso solto", RoadSounds.Rolling(k)); }
            public AudioClip Slide(RoadSounds.Loose k) { return slide[(int)k] != null ? slide[(int)k] : slide[(int)k] = Clip("Derrapagem", RoadSounds.Sliding(k)); }
            public AudioClip Hit(RoadSounds.Hit k) { return Hit((int)k * Takes + Random.Range(0, Takes)); }
            AudioClip Hit(int i) { return hits[i] != null ? hits[i] : hits[i] = Clip("Batida", RoadSounds.Crash((RoadSounds.Hit)(i / Takes), i % Takes)); }
            public AudioClip Wet { get { return wet != null ? wet : wet = Clip("Asfalto molhado", RoadSounds.WetRoad()); } }
            public AudioClip Scrape { get { return scrape != null ? scrape : scrape = Clip("Metal raspando", RoadSounds.Scrape()); } }
            public AudioClip Thump { get { return thump != null ? thump : thump = Clip("Suspensão", RoadSounds.Thump()); } }
            public AudioClip Tyre { get { return tyre != null ? tyre : tyre = Clip("Pneu", SoundFactory.Tyre()); } }
            public AudioClip Boom { get { return boom != null ? boom : boom = Clip("Explosão", SoundFactory.Boom()); } }

            /// <summary>Prepara um som que ainda falta, para nenhum ser calculado no meio da corrida. Falso quando acabou.</summary>
            public bool Warm()
            {
                int k = warmed++, loose = RoadSounds.LooseKinds;
                if (k < loose) Roll((RoadSounds.Loose)k);
                else if (k < loose * 2) Slide((RoadSounds.Loose)(k - loose));
                else if (k < loose * 2 + hits.Length) Hit(k - loose * 2);
                else
                {
                    AudioClip c;
                    switch (k - loose * 2 - hits.Length)
                    {
                        case 0: c = Wet; break;
                        case 1: c = Scrape; break;
                        case 2: c = Thump; break;
                        case 3: c = Tyre; break;
                        case 4: c = Boom; break;
                        default: return false;
                    }
                }
                return true;
            }

            /// <summary>Voz deste motor com este escapamento. As que ninguém usa mais são apagadas, da mais antiga para a mais nova.</summary>
            public Voice Take(CarSpec spec)
            {
                Voice v = null;
                for (int i = 0; i < voices.Count; i++) if (voices[i].Key == spec.Voice) { v = voices[i]; voices.RemoveAt(i); break; }
                if (v == null) v = new Voice { Key = spec.Voice };
                v.Start(spec);
                v.Users++;
                voices.Add(v);
                return v;
            }

            public void Release(Voice v)
            {
                if (v != null) v.Users--;
                int free = 0;
                for (int i = voices.Count - 1; i >= 0; i--)
                {
                    if (voices[i].Users > 0 || ++free <= Spare) continue;
                    voices[i].Free();
                    voices.RemoveAt(i);
                }
            }

            public static AudioClip Clip(string name, float[] data)
            {
                AudioClip c = AudioClip.Create(name, data.Length, 1, SoundFactory.Rate, false);
                c.SetData(data, 0);
                return c;
            }
        }

        /// <summary>Falso para um adversário longe demais: no celular, cada voz conta. Quem decide é o SoundScape.</summary>
        [System.NonSerialized] public bool Heard = true;
        /// <summary>Sons divididos entre os carros.</summary>
        public Bank Sounds { get { return bank; } }

        CarController car;
        Bank bank;
        Voice voice;
        bool player, running, whole;
        AudioSource[] off, on;
        AudioSource intake, mechanical, exhaust;
        readonly AudioSource[] effects = new AudioSource[3];
        SoundLoop turbo, gears, wind, hard, soft, squeal, slide, scrape;
        int shifts, turn;
        float load, lastThrottle, dip, fade, lastFall, thumped, grinding;
        // Batida esperando o material, que pode chegar depois pela colisão.
        float struck, hitCooldown;
        Vector3 struckAt;
        bool struckTree;
        int kind = -1;

        public void Setup(Bank sounds, bool isPlayer)
        {
            car = GetComponent<CarController>();
            bank = sounds;
            player = isPlayer;
            int n = Voice.Points;
            off = new AudioSource[n];
            on = new AudioSource[n];
            for (int i = 0; i < n; i++)
            {
                if (!player && i != Voice.Middle) continue;
                off[i] = Source(true);
                on[i] = Source(true);
            }
            if (player)
            {
                intake = Source(true);
                mechanical = Source(true);
                turbo = new SoundLoop(gameObject, false);
                gears = new SoundLoop(gameObject, false);
                wind = new SoundLoop(gameObject, false);
                hard = new SoundLoop(gameObject, false);
                soft = new SoundLoop(gameObject, false);
                squeal = new SoundLoop(gameObject, false);
                slide = new SoundLoop(gameObject, false);
                scrape = new SoundLoop(gameObject, false);
            }
            for (int i = 0; i < (player ? effects.Length : 1); i++) effects[i] = Source(false);
            exhaust = Source(false);
            car.Impact += OnImpact;
        }

        /// <summary>Troca a voz do motor quando o carro muda.</summary>
        public void Tune(CarSpec spec)
        {
            Voice next = bank.Take(spec), old = voice;
            shifts = car.Drivetrain.ShiftCount;
            voice = next;
            bank.Release(old);
            if (next != old) Silence();
        }

        // ------------------------------------------------------------ pancadas avulsas
        /// <summary>Próxima saída livre: uma pancada não muda o tom da anterior.</summary>
        AudioSource Effect(float pitch)
        {
            AudioSource s = effects[player ? turn = (turn + 1) % effects.Length : 0];
            s.pitch = pitch;
            return s;
        }

        /// <summary>Estouro do escapamento; quem decide a hora é o Backfire, junto com o fogo.</summary>
        public void Pop(float strength)
        {
            if (bank == null || !Heard) return;
            exhaust.pitch = Random.Range(0.75f, 1.05f) + 0.25f * (1f - strength);
            exhaust.PlayOneShot(bank.Pops[Random.Range(0, 3)], (player ? 0.12f + 0.34f * strength : 0.25f + 0.45f * strength) * (0.8f + 0.5f * car.Spec.Loud) * Profile.EngineVolume);
        }

        /// <summary>Pneu que estoura ou roda que é arrancada.</summary>
        public void Burst(bool lost)
        {
            if (bank == null) return;
            AudioSource s = Effect(lost ? 0.8f : 1.1f);
            s.PlayOneShot(bank.Tyre, player ? 0.75f : 1f);
            if (lost) s.PlayOneShot(bank.Hit(RoadSounds.Hit.Metal), 0.6f);
            if (player) ControlSettings.Shake(0.8f, 0.5f, 260);
        }

        public void Boom()
        {
            if (bank == null) return;
            exhaust.pitch = Random.Range(0.92f, 1.06f);
            exhaust.PlayOneShot(bank.Boom, 1f);
            if (player) { Ear.Duck = 1f; ControlSettings.Shake(1f, 1f, 700); }
        }

        /// <summary>
        /// Batida avisada pelo carro. A colisão da física, que diz o material, chega no mesmo passo por OnCollisionEnter, antes
        /// ou depois desta; por isso o som sai no próximo quadro.
        /// </summary>
        void OnImpact(float speed, Vector3 point)
        {
            if (speed <= struck) return;
            struck = speed;
            struckAt = point;
            // Árvore derrubada: o ponto vem sempre 60 cm acima do carro (Wreckage).
            struckTree = Mathf.Abs(point.y - car.Body.position.y - 0.6f) < 0.0005f;
        }

        void OnCollisionEnter(Collision c)
        {
            if (bank == null || c.contactCount == 0) return;
            Collider other = c.collider;
            if (c.rigidbody != null) kind = (int)RoadSounds.Hit.Metal;
            else if (other is CapsuleCollider) kind = (int)RoadSounds.Hit.Wood;
            else if (other is MeshCollider && c.GetContact(0).normal.y > 0.55f) kind = (int)RoadSounds.Hit.Ground;
            else kind = (int)RoadSounds.Hit.Metal;
        }

        void OnCollisionStay(Collision c)
        {
            if (!player || c.contactCount == 0) return;
            float v = c.relativeVelocity.magnitude;
            if (v > 3f && !(c.collider is MeshCollider && c.rigidbody == null && c.GetContact(0).normal.y > 0.8f && v < 8f)) grinding = Mathf.Clamp01(v / 22f);
        }

        void Hit()
        {
            hitCooldown -= Time.deltaTime;
            if (struck <= 0f) { kind = -1; return; }
            float speed = struck;
            struck = 0f;
            int what = kind >= 0 ? kind : struckTree ? (int)RoadSounds.Hit.Wood : (int)RoadSounds.Hit.Metal;
            kind = -1;
            if (hitCooldown > 0f || !player && !Heard) return;
            hitCooldown = 0.14f;
            if (what != (int)RoadSounds.Hit.Ground)
            {
                if (speed > 13f) what = (int)RoadSounds.Hit.Heavy;
                else if (speed < 3.5f) what = (int)RoadSounds.Hit.Light;
            }
            float loud = SoundMix.Crash(speed);
            if (player) Ear.Duck = Mathf.Max(Ear.Duck, SoundMix.Duck(speed));
            Effect(Random.Range(0.88f, 1.12f)).PlayOneShot(bank.Hit((RoadSounds.Hit)what), loud * (player ? 1f : SoundMix.Outside(Ear.Inside)));
            // A forte contra madeira ainda estala a madeira.
            if (struckTree && what == (int)RoadSounds.Hit.Heavy) Effect(0.9f).PlayOneShot(bank.Hit(RoadSounds.Hit.Wood), 0.4f);
            if (player && speed > 2f) ControlSettings.Shake(Mathf.Clamp01(speed / 12f), Mathf.Clamp01(speed / 7f), 90 + (int)(Mathf.Min(speed, 20f) * 14f));
        }

        // ------------------------------------------------------------ fontes
        AudioSource Source(bool loop)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = loop ? 0f : 1f;
            s.spatialBlend = player ? 0f : 1f; // adversários têm posição no espaço
            s.minDistance = 7f;
            s.maxDistance = 130f;
            s.dopplerLevel = 0f; // calculado em Ear
            s.priority = player ? 20 : 128;
            return s;
        }

        /// <summary>
        /// Liga todas as gravações do motor no mesmo instante e no mesmo ponto do ciclo. Elas andam sempre na mesma proporção do
        /// giro, então continuam em fase: passar de uma para outra não faz buraco nem batimento.
        /// </summary>
        void Ignite()
        {
            running = true;
            whole = player && voice.Whole;
            fade = 0f;
            for (int i = 0; i < off.Length; i++)
            {
                if (off[i] == null) continue;
                if (i != Voice.Middle && !whole) continue;
                Begin(off[i], voice.Off[i]);
                Begin(on[i], voice.On[i]);
            }
            if (!whole) return;
            Begin(intake, voice.Intake);
            Begin(mechanical, voice.Mechanical);
        }

        static void Begin(AudioSource s, AudioClip clip)
        {
            s.clip = clip;
            s.volume = 0f;
            s.Play();
        }

        void Silence()
        {
            running = false;
            if (off == null) return;
            for (int i = 0; i < off.Length; i++) if (off[i] != null) { off[i].Stop(); on[i].Stop(); }
            if (player) { intake.Stop(); mechanical.Stop(); }
        }

        /// <summary>Desativar um carro para os laços; ao voltar, eles são ligados de novo.</summary>
        void OnDisable()
        {
            running = false;
            struck = grinding = 0f;
            if (!player || turbo == null) return;
            turbo.Forget(); gears.Forget(); wind.Forget(); hard.Forget(); soft.Forget(); squeal.Forget(); slide.Forget(); scrape.Forget();
        }

        void OnDestroy() { if (car != null) car.Impact -= OnImpact; }

        // ------------------------------------------------------------ a cada quadro
        void Update()
        {
            if (car == null || voice == null) return;
            float dt = Time.deltaTime, master = Profile.EngineVolume;
            Hit();
            if (!player && !Heard) { if (running) Silence(); return; }
            if (player && !voice.Whole) voice.Next(car.Spec);
            if (!running || player && voice.Whole != whole) Ignite();
            fade = Mathf.MoveTowards(fade, 1f, dt * 8f);

            Drivetrain d = car.Drivetrain;
            float throttle = car.Engaged ? car.EffectiveThrottle : car.IdleRevs, rpm = car.DisplayRpm, revs = rpm / d.RedlineRpm;
            if (d.IsShifting) throttle = 0f;
            load = Mathf.MoveTowards(load, throttle, dt * (throttle > load ? 9f : 6f));
            if (d.ShiftCount != shifts)
            {
                shifts = d.ShiftCount;
                dip = 1f;
                AudioSource s = Effect(Random.Range(0.95f, 1.05f));
                s.PlayOneShot(bank.Shift, (player ? 0.26f + 0.12f * Ear.Inside : 0.5f) * master);
                if (player && car.Spec.Turbo > 0.3f && d.Boost > 0.35f) s.PlayOneShot(bank.BlowOff, 0.20f * car.Spec.Turbo * master);
                if (player) ControlSettings.Shake(0f, 0.28f, 50);
            }
            dip = Mathf.MoveTowards(dip, 0f, dt * 6f);

            // Corte de giro: o motor "engasga" 14 vezes por segundo. Na troca o som afunda e volta.
            float cut = (d.OnLimiter && Mathf.Repeat(Time.time * 14f, 1f) < 0.45f ? 0.4f : 1f) * (1f - 0.45f * dip) * fade * (car.Wrecked ? 0f : 1f) * master * (player ? SoundMix.Under(Ear.Duck, 0.5f) : SoundMix.Outside(Ear.Inside));
            float strength = EngineMix.Strength(revs, car.Spec.Loud, player) * cut, bend = player ? 1f : Ear.Doppler(transform.position, car.Body.linearVelocity);
            float open = EngineMix.Open(load), shut = EngineMix.Shut(load);
            for (int i = 0; i < off.Length; i++)
            {
                if (off[i] == null || i != Voice.Middle && !whole) continue;
                float w = whole ? EngineMix.Weight(voice.Rpm, i, rpm) : 1f;
                off[i].pitch = on[i].pitch = Mathf.Clamp(rpm / voice.Rpm[i] * bend, 0.1f, 3f);
                off[i].volume = strength * w * shut;
                on[i].volume = strength * w * open;
            }
            if (!player) return;
            if (whole)
            {
                // Pisando, o ar ronca na entrada; por dentro do carro se ouve mais a mecânica.
                intake.pitch = Mathf.Clamp(rpm / voice.IntakeRpm, 0.1f, 3f);
                intake.volume = EngineMix.Intake(load, revs, Ear.Inside) * cut;
                mechanical.pitch = Mathf.Clamp(rpm / voice.MechanicalRpm, 0.1f, 3f);
                mechanical.volume = EngineMix.Mechanical(load, revs, Ear.Inside) * cut;
            }
            Extras(dt, throttle, revs, master);
            Road(dt);
        }

        void Extras(float dt, float throttle, float revs, float master)
        {
            Drivetrain d = car.Drivetrain;
            float boost = car.Engaged ? d.Boost : 0f, speed = car.SpeedKmh;
            turbo.Set(bank.Turbo, car.Wrecked ? 0f : SoundMix.Turbo(boost) * car.Spec.Turbo * master, 0.45f + 0.85f * boost * (0.6f + 0.4f * revs), dt, 14f);
            gears.Set(bank.Gears, Mathf.Clamp01(speed / 70f) * (0.016f + 0.020f * load) * (1f + 0.8f * Ear.Inside) * master, 0.35f + speed / 95f / Mathf.Max(1, Mathf.Abs(d.Gear)) * 1.6f, dt);
            // Tirou o pé com a turbina cheia: alívio de pressão.
            if (lastThrottle > 0.6f && throttle < 0.25f && !d.IsShifting && boost > 0.45f && car.Spec.Turbo > 0.3f)
                Effect(Random.Range(0.96f, 1.06f)).PlayOneShot(bank.BlowOff, 0.24f * car.Spec.Turbo * master);
            lastThrottle = Mathf.MoveTowards(lastThrottle, throttle, dt * 6f);
            // O ar cresce com o quadrado da velocidade; no vácuo do carro da frente ele fica turbulento.
            float air = Mathf.Clamp01(speed / 210f);
            wind.Set(bank.Wind, SoundMix.Wind(air, car.Draft, Ear.Inside) * SoundMix.Under(Ear.Duck, 0.7f), 0.78f + speed / 300f + car.Draft * 0.25f, dt);
        }

        /// <summary>Pneus: cada roda diz em que piso está e quanto escorrega.</summary>
        void Road(float dt)
        {
            float speed = car.SpeedKmh, hardShare = 0f, softShare = 0f, hardSlide = 0f, softSlide = 0f, limping = 0f;
            RoadSounds.Loose loose = RoadSounds.Loose.Gravel;
            for (int i = 0; i < 4; i++)
            {
                CarController.WheelState s = car.States[i];
                if (!s.Grounded) continue;
                if (car.Tyres[i] == CarController.Tyre.Lost) limping = 1f; else if (car.Tyres[i] == CarController.Tyre.Burst) limping = Mathf.Max(limping, 0.35f);
                if (s.Surface == Surface.Asphalt) { hardShare += 0.25f; hardSlide = Mathf.Max(hardSlide, s.Slide); }
                else { softShare += 0.25f; softSlide = Mathf.Max(softSlide, s.Slide); loose = RoadSounds.KindOf(s.Surface); }
            }
            float wet = Mathf.Clamp01(Weather.Wet), roll = Mathf.Clamp01(speed / 120f), inside = Ear.Inside, under = SoundMix.Under(Ear.Duck, 0.6f);
            hard.Set(bank.Asphalt, hardShare * SoundMix.Asphalt(roll, wet, inside) * under, 0.62f + speed / 230f, dt);
            // A mesma voz serve ao piso solto e à água do asfalto molhado: raramente aparecem juntos.
            bool spray = softShare < 0.3f && hardShare > 0.2f && wet > 0.15f;
            if (spray) soft.Set(bank.Wet, hardShare * wet * Mathf.Clamp01(speed / 130f) * 0.50f, 0.80f + speed / 420f, dt);
            else soft.Set(bank.Roll(loose), softShare * SoundMix.Loose(Mathf.Clamp01(speed / 85f), inside) * under, 0.72f + speed / 260f, dt);
            // No asfalto seco a borracha canta; molhado, quase não canta: só chia.
            float sing = Mathf.Clamp01((hardSlide - 2.4f) / 7f);
            squeal.Set(bank.Squeal, hardShare * SoundMix.Squeal(sing * Mathf.Clamp01(speed / 12f + hardSlide / 14f), wet, inside) * under, 0.84f + Mathf.Clamp01(hardSlide / 22f) * 0.34f, dt, 16f);
            slide.Set(bank.Slide(loose), softShare * Mathf.Clamp01((softSlide - 1.5f) / 8f) * 0.72f, 0.82f + Mathf.Clamp01(softSlide / 20f) * 0.36f, dt, 14f);
            grinding = Mathf.MoveTowards(grinding, 0f, dt * 4f);
            scrape.Set(bank.Scrape, Mathf.Max(grinding * 0.42f, limping * Mathf.Clamp01(speed / 45f) * 0.40f), 0.8f + speed / 300f, dt, 18f);

            // Suspensão: a descida que o chão interrompeu de repente.
            thumped -= dt;
            float fall = car.Body.linearVelocity.y, knock = fall - lastFall;
            // Comparado com a média dos últimos centésimos, e não com o quadro anterior: dá o mesmo a 30 e a 60 quadros.
            lastFall += knock * (1f - Mathf.Exp(-dt * 14f));
            if (knock > 0.9f && knock < 30f && thumped <= 0f && car.GroundedWheels > 0 && dt > 0f)
            {
                thumped = 0.16f;
                Effect(Random.Range(0.86f, 1.12f)).PlayOneShot(bank.Thump, Mathf.Clamp01((knock - 0.5f) / 4f) * (0.55f + 0.25f * Ear.Inside));
                ControlSettings.Shake(Mathf.Clamp01(knock / 5f), 0.2f, 110);
            }
        }
    }
}
