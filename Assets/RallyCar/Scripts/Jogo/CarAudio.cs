using UnityEngine;

namespace RallyCar
{
    /// <summary>Sons de um carro: motor (duas camadas), marchas, pneus, derrapagem, vento e batidas.</summary>
    [RequireComponent(typeof(CarController))]
    public class CarAudio : MonoBehaviour
    {
        /// <summary>Clipes gerados uma única vez e divididos entre os carros.</summary>
        public class Bank
        {
            public readonly AudioClip EngineOff = Clip("Motor solto", SoundFactory.Engine(0f));
            public readonly AudioClip EngineOn = Clip("Motor com carga", SoundFactory.Engine(1f));
            public readonly AudioClip Rolling = Clip("Pneu na neve", SoundFactory.Rolling());
            public readonly AudioClip Skid = Clip("Derrapagem", SoundFactory.Skid());
            public readonly AudioClip Wind = Clip("Vento", SoundFactory.Wind());
            public readonly AudioClip Shift = Clip("Marcha", SoundFactory.Shift());
            public readonly AudioClip Crash = Clip("Batida", SoundFactory.Crash());
            public readonly AudioClip Beep = Clip("Bipe", SoundFactory.Beep(620f, 0.16f));
            public readonly AudioClip Go = Clip("Largada", SoundFactory.Beep(1040f, 0.5f));

            static AudioClip Clip(string name, float[] data)
            {
                AudioClip c = AudioClip.Create(name, data.Length, 1, SoundFactory.Rate, false);
                c.SetData(data, 0);
                return c;
            }
        }

        CarController car;
        Bank bank;
        bool player;
        AudioSource off, on, rolling, skid, wind, effects;
        int shifts;
        float load, crashCooldown;

        public void Setup(Bank sounds, bool isPlayer)
        {
            car = GetComponent<CarController>();
            bank = sounds;
            player = isPlayer;
            off = Source(bank.EngineOff, true);
            on = Source(bank.EngineOn, true);
            if (player)
            {
                rolling = Source(bank.Rolling, true);
                skid = Source(bank.Skid, true);
                wind = Source(bank.Wind, true);
            }
            effects = Source(null, false);
            shifts = car.Drivetrain.ShiftCount;
            car.Impact += OnImpact;
        }

        AudioSource Source(AudioClip clip, bool loop)
        {
            AudioSource s = gameObject.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = loop;
            s.playOnAwake = false;
            s.volume = loop ? 0f : 1f;
            s.spatialBlend = player ? 0f : 1f; // adversários têm posição no espaço
            s.minDistance = 7f;
            s.maxDistance = 130f;
            s.dopplerLevel = 0.4f;
            if (loop)
            {
                s.Play();
                s.time = clip.length * Random.value * 0.9f; // evita motores em fase
            }
            return s;
        }

        void OnDestroy() { if (car != null) car.Impact -= OnImpact; }

        void OnImpact(float speed, Vector3 point)
        {
            if (crashCooldown > 0f) return;
            crashCooldown = 0.18f;
            effects.pitch = Random.Range(0.88f, 1.12f);
            effects.PlayOneShot(bank.Crash, Mathf.Clamp01(speed / 12f));
        }

        void Update()
        {
            if (car == null) return;
            float dt = Time.deltaTime;
            crashCooldown -= dt;
            float throttle = car.Engaged ? car.EffectiveThrottle : car.IdleRevs;
            if (car.Drivetrain.IsShifting) throttle = 0f;
            load = Mathf.MoveTowards(load, throttle, dt * 7f);
            float rpm = car.DisplayRpm, pitch = rpm / SoundFactory.EngineRpm;
            // Corte de giro: o motor "engasga" 14 vezes por segundo.
            float cut = car.Drivetrain.OnLimiter && Mathf.Repeat(Time.time * 14f, 1f) < 0.45f ? 0.35f : 1f;
            float strength = (player ? 0.42f : 0.85f) * (0.55f + 0.45f * rpm / Drivetrain.RedlineRpm) * cut;
            off.pitch = on.pitch = pitch;
            off.volume = strength * (1f - 0.75f * load);
            on.volume = strength * load;

            if (car.Drivetrain.ShiftCount != shifts)
            {
                shifts = car.Drivetrain.ShiftCount;
                effects.pitch = Random.Range(0.95f, 1.05f);
                effects.PlayOneShot(bank.Shift, 0.6f);
            }
            if (!player) return;

            float slide = 0f, grounded = car.GroundedWheels * 0.25f;
            for (int i = 0; i < 4; i++) slide = Mathf.Max(slide, car.States[i].Slide);
            float speed = car.SpeedKmh;
            float k = 1f - Mathf.Exp(-dt * 10f);
            rolling.volume = Mathf.Lerp(rolling.volume, grounded * Mathf.Clamp01(speed / 90f) * 0.5f, k);
            rolling.pitch = 0.75f + speed / 260f;
            skid.volume = Mathf.Lerp(skid.volume, grounded * Mathf.Clamp01((slide - 1.8f) / 9f) * 0.55f, k);
            skid.pitch = 0.85f + Mathf.Clamp01(slide / 20f) * 0.4f;
            wind.volume = Mathf.Lerp(wind.volume, 0.08f + Mathf.Clamp01(speed / 170f) * 0.5f, k);
            wind.pitch = 0.8f + speed / 300f;
        }
    }
}
