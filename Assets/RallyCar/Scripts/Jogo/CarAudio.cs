using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Sons de um carro. O motor do jogador mistura seis laços (três giros, com e sem carga), mais turbina, escapamento,
    /// engrenagens, trocas de marcha, pneus, vento e batidas. Os volumes foram somados para nunca passar do limite.
    /// </summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        /// <summary>Voz de um motor: laços em três giros, sem e com carga.</summary>
        public class Voice
        {
            public readonly AudioClip[] Off = new AudioClip[3], On = new AudioClip[3];
            public readonly float[] Rpm = new float[3];
            public string Key;
            public int Users;

            /// <summary>Gera os laços que faltam. Adversários só usam o do meio: um terço do trabalho.</summary>
            public void Fill(CarSpec spec, bool all)
            {
                float[] at = { 0.24f, 0.50f, 0.86f };
                for (int i = 0; i < 3; i++)
                {
                    if (On[i] != null || !all && i != 1) continue;
                    SoundFactory.EngineLoop off = SoundFactory.Engine(spec, spec.Redline * at[i], 0f), on = SoundFactory.Engine(spec, spec.Redline * at[i], 1f);
                    Rpm[i] = on.Rpm;
                    Off[i] = Bank.Clip("Motor solto", off.Data);
                    On[i] = Bank.Clip("Motor com carga", on.Data);
                }
            }
        }

        /// <summary>Clipes gerados uma única vez e divididos entre os carros.</summary>
        public class Bank
        {
            public readonly AudioClip Rolling = Clip("Pneu na terra", SoundFactory.Rolling()), Skid = Clip("Derrapagem", SoundFactory.Skid()), Wind = Clip("Vento", SoundFactory.Wind()),
                                      Shift = Clip("Marcha", SoundFactory.Shift()), Crash = Clip("Batida", SoundFactory.Crash()), Turbo = Clip("Turbina", SoundFactory.Turbo()),
                                      BlowOff = Clip("Alivio", SoundFactory.BlowOff()), Gears = Clip("Engrenagens", SoundFactory.Gears()),
                                      Beep = Clip("Bipe", SoundFactory.Beep(620f, 0.16f)), Go = Clip("Largada", SoundFactory.Beep(1040f, 0.5f)), Coin = Clip("Moeda", SoundFactory.Beep(1560f, 0.12f));
            public readonly AudioClip[] Pops = { Clip("Estouro 1", SoundFactory.Pop(1)), Clip("Estouro 2", SoundFactory.Pop(2)), Clip("Estouro 3", SoundFactory.Pop(3)) };
            public readonly AudioClip Tyre = Clip("Pneu", SoundFactory.Tyre()), Boom = Clip("Explosão", SoundFactory.Boom());
            const int Spare = 5;
            readonly List<Voice> voices = new List<Voice>();

            /// <summary>Voz deste motor com este escapamento. As que ninguém usa mais são apagadas, da mais antiga para a mais nova.</summary>
            public Voice Take(CarSpec spec, bool all)
            {
                Voice v = null;
                for (int i = 0; i < voices.Count; i++) if (voices[i].Key == spec.Voice) { v = voices[i]; voices.RemoveAt(i); break; }
                if (v == null) v = new Voice { Key = spec.Voice };
                v.Fill(spec, all);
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
                    for (int k = 0; k < 3; k++) { Object.Destroy(voices[i].Off[k]); Object.Destroy(voices[i].On[k]); }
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

        CarController car;
        Bank bank;
        Voice voice;
        bool player;
        readonly AudioSource[] off = new AudioSource[3], on = new AudioSource[3];
        AudioSource rolling, skid, wind, turbo, gears, effects, exhaust;
        int shifts;
        float load, crashCooldown, lastThrottle, dip;

        public void Setup(Bank sounds, bool isPlayer)
        {
            car = GetComponent<CarController>();
            bank = sounds;
            player = isPlayer;
            for (int i = 0; i < 3; i++)
            {
                // Adversários usam só o laço do meio: três carros com seis laços pesariam no celular.
                if (!player && i != 1) continue;
                off[i] = Source(null, true);
                on[i] = Source(null, true);
            }
            if (player)
            {
                rolling = Source(bank.Rolling, true);
                skid = Source(bank.Skid, true);
                wind = Source(bank.Wind, true);
                turbo = Source(bank.Turbo, true);
                gears = Source(bank.Gears, true);
            }
            effects = Source(null, false);
            exhaust = Source(null, false);
            car.Impact += OnImpact;
        }

        /// <summary>Troca a voz do motor quando o carro muda.</summary>
        public void Tune(CarSpec spec)
        {
            Voice next = bank.Take(spec, player), old = voice;
            shifts = car.Drivetrain.ShiftCount;
            if (next == old) { bank.Release(old); return; }
            voice = next;
            for (int i = 0; i < 3; i++)
            {
                if (off[i] == null) continue;
                Play(off[i], voice.Off[i]);
                Play(on[i], voice.On[i]);
            }
            bank.Release(old);
        }

        /// <summary>Estouro do escapamento; quem decide a hora é o Backfire, junto com o fogo.</summary>
        public void Pop(float strength)
        {
            if (bank == null) return;
            exhaust.pitch = Random.Range(0.75f, 1.05f) + 0.25f * (1f - strength);
            exhaust.PlayOneShot(bank.Pops[Random.Range(0, 3)], (player ? 0.12f + 0.34f * strength : 0.25f + 0.45f * strength) * (0.8f + 0.5f * car.Spec.Loud) * Profile.EngineVolume);
        }

        /// <summary>Pneu que estoura ou roda que é arrancada.</summary>
        public void Burst(bool lost)
        {
            if (bank == null) return;
            effects.pitch = lost ? 0.8f : 1.1f;
            effects.PlayOneShot(bank.Tyre, player ? 0.75f : 1f);
            if (lost) effects.PlayOneShot(bank.Crash, 0.6f);
        }

        public void Boom()
        {
            if (bank == null) return;
            exhaust.pitch = Random.Range(0.92f, 1.06f);
            exhaust.PlayOneShot(bank.Boom, 1f);
        }

        static void Play(AudioSource s, AudioClip clip)
        {
            s.clip = clip;
            s.volume = 0f;
            if (!s.isActiveAndEnabled) return; // OnEnable liga quando o carro aparecer
            s.Play();
            s.time = clip.length * Random.value * 0.9f; // evita motores em fase
        }

        /// <summary>Desativar um carro para os laços; ao voltar, eles precisam ser ligados de novo.</summary>
        void OnEnable()
        {
            if (car == null) return;
            for (int i = 0; i < 3; i++)
            {
                Resume(off[i]);
                Resume(on[i]);
            }
            Resume(rolling); Resume(skid); Resume(wind); Resume(turbo); Resume(gears);
        }

        static void Resume(AudioSource s) { if (s != null && s.clip != null) Play(s, s.clip); }

        AudioSource Source(AudioClip clip, bool loop)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = loop ? 0f : 1f;
            s.spatialBlend = player ? 0f : 1f; // adversários têm posição no espaço
            s.minDistance = 7f;
            s.maxDistance = 130f;
            s.dopplerLevel = 0.4f;
            if (clip != null) Play(s, clip);
            return s;
        }

        void OnDestroy() { if (car != null) car.Impact -= OnImpact; }

        void OnImpact(float speed, Vector3 point)
        {
            if (crashCooldown > 0f) return;
            crashCooldown = 0.18f;
            effects.pitch = Random.Range(0.88f, 1.12f);
            effects.PlayOneShot(bank.Crash, Mathf.Clamp01(speed / 12f) * 0.55f);
        }

        void Update()
        {
            if (car == null || voice == null) return;
            float dt = Time.deltaTime, master = Profile.EngineVolume;
            crashCooldown -= dt;
            Drivetrain d = car.Drivetrain;
            float throttle = car.Engaged ? car.EffectiveThrottle : car.IdleRevs, rpm = car.DisplayRpm, revs = rpm / d.RedlineRpm;
            if (d.IsShifting) throttle = 0f;
            load = Mathf.MoveTowards(load, throttle, dt * (throttle > load ? 9f : 6f));

            if (d.ShiftCount != shifts)
            {
                shifts = d.ShiftCount;
                dip = 1f;
                effects.pitch = Random.Range(0.95f, 1.05f);
                effects.PlayOneShot(bank.Shift, (player ? 0.32f : 0.5f) * master);
                if (player && car.Spec.Turbo > 0.3f && d.Boost > 0.35f) effects.PlayOneShot(bank.BlowOff, 0.20f * car.Spec.Turbo * master);
            }
            dip = Mathf.MoveTowards(dip, 0f, dt * 6f);

            // Corte de giro: o motor "engasga" 14 vezes por segundo. Na troca o som afunda e volta.
            float cut = (d.OnLimiter && Mathf.Repeat(Time.time * 14f, 1f) < 0.45f ? 0.4f : 1f) * (1f - 0.45f * dip);
            float strength = (player ? 0.76f : 0.80f) * (0.50f + 0.50f * revs) * (1f + 0.18f * car.Spec.Loud) * cut * master * (car.Wrecked ? 0f : 1f);
            for (int i = 0; i < 3; i++)
            {
                if (off[i] == null) continue;
                float w = player ? Weight(i, rpm) : 1f, pitch = rpm / voice.Rpm[i];
                off[i].pitch = on[i].pitch = Mathf.Clamp(pitch, 0.2f, 3f);
                // Potência constante na passagem entre solto e com carga.
                off[i].volume = strength * w * Mathf.Sqrt(1f - load) * 0.62f;
                on[i].volume = strength * w * Mathf.Sqrt(load);
            }
            if (player) Extras(dt, throttle, revs, master);
        }

        /// <summary>Peso de cada laço conforme o giro, com passagem de potência constante entre vizinhos.</summary>
        float Weight(int i, float rpm)
        {
            float w = 1f;
            if (i > 0) w = Mathf.Clamp01((rpm - voice.Rpm[i - 1]) / (voice.Rpm[i] - voice.Rpm[i - 1]));
            if (i < 2 && rpm > voice.Rpm[i]) w = 1f - Mathf.Clamp01((rpm - voice.Rpm[i]) / (voice.Rpm[i + 1] - voice.Rpm[i]));
            return Mathf.Sqrt(w);
        }

        void Extras(float dt, float throttle, float revs, float master)
        {
            Drivetrain d = car.Drivetrain;
            float boost = car.Engaged ? d.Boost : 0f, k = 1f - Mathf.Exp(-dt * 10f), speed = car.SpeedKmh;
            turbo.volume = boost * boost * 0.055f * car.Spec.Turbo * master;
            turbo.pitch = 0.45f + 0.85f * boost * (0.6f + 0.4f * revs);
            gears.volume = Mathf.Lerp(gears.volume, Mathf.Clamp01(speed / 70f) * (0.018f + 0.022f * load) * master, k);
            gears.pitch = Mathf.Clamp(0.35f + speed / 95f / Mathf.Max(1, Mathf.Abs(d.Gear)) * 1.6f, 0.2f, 3f);

            // Tirou o pé com a turbina cheia: alívio de pressão.
            if (lastThrottle > 0.6f && throttle < 0.25f && !d.IsShifting && boost > 0.45f && car.Spec.Turbo > 0.3f)
                effects.PlayOneShot(bank.BlowOff, 0.24f * car.Spec.Turbo * master);
            lastThrottle = Mathf.MoveTowards(lastThrottle, throttle, dt * 6f);
            float slide = 0f, grounded = car.GroundedWheels * 0.25f, hard = 0f;
            for (int i = 0; i < 4; i++)
            {
                slide = Mathf.Max(slide, car.States[i].Slide);
                if (car.States[i].Surface == Surface.Asphalt || car.States[i].Surface == Surface.Ice) hard += 0.25f;
            }
            rolling.volume = Mathf.Lerp(rolling.volume, grounded * Mathf.Clamp01(speed / 90f) * (0.22f - 0.13f * hard), k);
            rolling.pitch = 0.75f + speed / 260f;
            skid.volume = Mathf.Lerp(skid.volume, grounded * Mathf.Clamp01((slide - 1.8f) / 9f) * 0.24f, k);
            skid.pitch = 0.85f + Mathf.Clamp01(slide / 20f) * 0.4f + hard * 0.35f;
            wind.volume = Mathf.Lerp(wind.volume, 0.03f + Mathf.Clamp01(speed / 170f) * 0.20f + car.Draft * 0.16f, k);
            wind.pitch = 0.8f + speed / 300f + car.Draft * 0.25f;
        }
    }
}
