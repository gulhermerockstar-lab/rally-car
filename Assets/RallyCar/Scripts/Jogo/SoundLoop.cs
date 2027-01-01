using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Onde estão os ouvidos do jogador e para onde andam. O Doppler é calculado aqui, e não pelo AudioSource: assim ele é
    /// igual no navegador e no editor, e não dá um guincho quando a câmera ou um carro muda de lugar de repente.
    /// </summary>
    public static class Ear
    {
        const float Sound = 343f;
        public static Vector3 Position, Velocity;
        /// <summary>1 com a câmera dentro do carro, 0 fora.</summary>
        public static float Inside;
        /// <summary>Logo depois de uma batida, de 1 a 0: o motor e o ambiente dão lugar a ela.</summary>
        public static float Duck;
        static bool known;

        public static void Follow(Vector3 at, float dt, float inside)
        {
            if (dt > 0.0001f)
            {
                Vector3 v = (at - Position) / dt;
                // Troca de câmera ou volta à pista: não é movimento.
                if (!known || v.sqrMagnitude > 160f * 160f) v = known ? Velocity : Vector3.zero;
                Velocity = Vector3.Lerp(Velocity, v, 1f - Mathf.Exp(-dt * 8f));
            }
            known = true;
            Duck = Mathf.MoveTowards(Duck, 0f, dt * 1.8f);
            Position = at;
            Inside = Mathf.MoveTowards(Inside, inside, dt * 5f);
        }

        /// <summary>Quanto o tom muda para uma fonte neste lugar e velocidade.</summary>
        public static float Doppler(Vector3 at, Vector3 velocity)
        {
            Vector3 to = Position - at;
            float far = to.magnitude;
            if (far < 1f) return 1f;
            to /= far;
            float source = Mathf.Clamp(Vector3.Dot(velocity, to), -120f, 120f), ear = Mathf.Clamp(Vector3.Dot(Velocity, to), -120f, 120f);
            return Mathf.Clamp((Sound - ear) / (Sound - source), 0.70f, 1.45f);
        }
    }

    /// <summary>
    /// Som contínuo que só ocupa uma voz enquanto se ouve: some devagar, para quando fica mudo e volta sozinho.
    /// Trocar de gravação também passa pelo silêncio, sem estalo.
    /// </summary>
    public class SoundLoop
    {
        public readonly AudioSource Source;
        bool on;
        float volume;

        public SoundLoop(GameObject owner, bool spatial, float near = 7f, float far = 130f)
        {
            AudioSource s = Source = owner.AddComponent<AudioSource>();
            s.loop = true;
            s.playOnAwake = false;
            s.volume = 0f;
            s.spatialBlend = spatial ? 1f : 0f;
            s.minDistance = near;
            s.maxDistance = far;
            s.dopplerLevel = 0f;
        }

        public float Volume { get { return volume; } }

        /// <param name="quick">Velocidade da mudança de volume; 10 chega em um quarto de segundo.</param>
        public void Set(AudioClip clip, float target, float pitch, float dt, float quick = 10f)
        {
            if (clip != Source.clip)
            {
                if (volume > 0.01f) target = 0f;
                else
                {
                    if (on) { Source.Stop(); on = false; }
                    Source.clip = clip;
                }
            }
            volume += (target - volume) * (1f - Mathf.Exp(-dt * quick));
            if (!on && target > 0.006f && Source.clip != null && Source.isActiveAndEnabled)
            {
                on = true;
                volume = 0f;
                Source.Play();
                Source.time = Source.clip.length * Random.value * 0.9f;
            }
            if (!on) return;
            if (target < 0.003f && volume < 0.004f) { Source.Stop(); on = false; volume = 0f; return; }
            Source.volume = volume;
            Source.pitch = Mathf.Clamp(pitch, 0.2f, 3f);
        }

        /// <summary>O objeto foi desligado: a Unity já parou o som.</summary>
        public void Forget() { on = false; volume = 0f; }
    }
}
