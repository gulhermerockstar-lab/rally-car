using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Carros do trânsito: poucas vozes que pulam para os mais próximos, com posição, distância e Doppler.</summary>
    public partial class SoundScape
    {
        class Passer
        {
            public Transform Spot, Car;
            public SoundLoop Loop;
            public int Index;
            public float Tune = 1f;
        }

        Passer[] passers;
        AudioClip passing;
        float pick;

        partial void FollowTraffic(float dt)
        {
            Traffic traffic = race.World.Traffic;
            if (traffic == null && passers == null) return;
            if (passers == null)
            {
                passers = new Passer[GraphicsQuality.IsMobile ? 2 : 4];
                for (int i = 0; i < passers.Length; i++)
                {
                    Transform spot = new GameObject("Som do transito").transform;
                    spot.SetParent(transform, false);
                    passers[i] = new Passer { Spot = spot, Loop = new SoundLoop(spot.gameObject, true, 6f, 110f) };
                }
            }
            IReadOnlyList<Transform> cars = traffic != null ? traffic.Cars : null;
            if ((pick -= dt) <= 0f) { pick = 0.35f; Choose(cars); }
            for (int i = 0; i < passers.Length; i++)
            {
                Passer p = passers[i];
                bool alive = p.Car != null && cars != null && p.Index < cars.Count && cars[p.Index] == p.Car && p.Car.gameObject.activeInHierarchy;
                if (!alive) p.Car = null;
                float volume = 0f, speed = 0f, bend = 1f;
                if (alive)
                {
                    speed = Mathf.Abs(traffic.SpeedOf(p.Index));
                    Vector3 at = p.Car.position;
                    p.Spot.position = at;
                    bend = Ear.Doppler(at, p.Car.forward * speed);
                    volume = (0.16f + Mathf.Clamp01(speed / 24f) * 0.42f) * ControlSettings.Ambient * (1f - 0.35f * Ear.Inside);
                }
                if (passing == null) { if (!alive) continue; passing = CarAudio.Bank.Clip("Carro passando", NatureSounds.Passing()); }
                p.Loop.Set(passing, volume, (0.52f + speed / 34f) * p.Tune * (alive && traffic.HeavyAt(p.Index) ? 0.68f : 1f) * bend, dt, alive ? 6f : 14f);
            }
        }

        /// <summary>Cada voz livre fica com o carro mais perto que ainda não tem uma; quem foi longe solta a sua.</summary>
        void Choose(IReadOnlyList<Transform> cars)
        {
            for (int i = 0; i < passers.Length; i++)
            {
                Passer p = passers[i];
                if (p.Car != null && (p.Car.position - Ear.Position).sqrMagnitude > 95f * 95f) p.Car = null;
                if (p.Car != null || cars == null || p.Loop.Volume > 0.02f) continue;
                float best = 80f * 80f;
                for (int k = 0; k < cars.Count; k++)
                {
                    Transform t = cars[k];
                    if (t == null || !t.gameObject.activeInHierarchy || Taken(t)) continue;
                    float d = (t.position - Ear.Position).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    p.Car = t;
                    p.Index = k;
                    p.Tune = 0.88f + 0.26f * Noise.Hash(k, 41);
                }
            }
        }

        bool Taken(Transform t)
        {
            for (int i = 0; i < passers.Length; i++) if (passers[i].Car == t) return true;
            return false;
        }
    }
}
