using UnityEngine;

namespace RallyCar
{
    /// <summary>All sound is synthesised at start-up, so the project needs no audio files.</summary>
    public class RallyAudio : MonoBehaviour
    {
        const int Rate = 44100;
        const float EngineClipRpm = 3000f;

        CarController car;
        AudioSource engineSoft, engineHard, snow, wind, effects;
        AudioClip click, beepLow, beepHigh, checkpoint, win, lose, thud, shift;
        int lastShift;

        public void Setup(CarController target)
        {
            car = target;
            engineSoft = Loop("Engine Soft", Engine(new[] { 0.25f, 0.5f, 0.12f, 1f, 0.08f, 0.2f, 0f, 0.35f }, 1.1f));
            engineHard = Loop("Engine Hard", Engine(new[] { 0.3f, 0.55f, 0.3f, 1f, 0.35f, 0.5f, 0.3f, 0.8f, 0.2f, 0.35f, 0.15f, 0.55f, 0.1f, 0.2f, 0.1f, 0.35f }, 2.2f));
            snow = Loop("Snow", NoiseLoop(0.35f));
            wind = Loop("Wind", NoiseLoop(0.04f));

            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.ignoreListenerPause = true;

            click = Tone("Click", 0.05f, 900f, 700f, 0.25f);
            beepLow = Tone("Beep", 0.22f, 440f, 440f, 0.4f);
            beepHigh = Tone("Go", 0.55f, 880f, 880f, 0.4f);
            checkpoint = Notes("Checkpoint", 0.09f, 659f, 880f);
            win = Notes("Win", 0.15f, 523f, 659f, 784f, 1047f);
            lose = Notes("Lose", 0.22f, 392f, 330f, 262f);
            thud = Burst("Thud", 0.28f, 0.09f);
            shift = Burst("Shift", 0.09f, 0.5f);

            car.Impact += force => effects.PlayOneShot(thud, Mathf.Clamp01(force / 12f));
            lastShift = car.Model.Drivetrain.ShiftCount;
        }

        public void PlayClick() { effects.PlayOneShot(click); }
        public void PlayCountdown(bool go) { effects.PlayOneShot(go ? beepHigh : beepLow); }
        public void PlayCheckpoint() { effects.PlayOneShot(checkpoint, 0.8f); }
        public void PlayEnd(bool won) { effects.PlayOneShot(won ? win : lose, 0.9f); }

        void Update()
        {
            if (car == null) return;
            Drivetrain box = car.Model.Drivetrain;
            float pitch = Mathf.Clamp(box.Rpm / EngineClipRpm, 0.3f, 2.6f);
            float k = 1f - Mathf.Exp(-12f * Time.deltaTime);
            engineSoft.pitch = engineHard.pitch = pitch;
            float load = box.IsShifting ? 0.1f : car.ThrottleApplied;
            engineSoft.volume = Mathf.Lerp(engineSoft.volume, 0.30f - 0.12f * load, k);
            engineHard.volume = Mathf.Lerp(engineHard.volume, 0.04f + 0.34f * load, k);

            float speed = car.Velocity.magnitude, slide = 0f;
            foreach (WheelState w in car.Model.Wheels) slide = Mathf.Max(slide, w.SlideSpeed);
            float ground = car.GroundedWheels > 0 ? 1f : 0f;
            snow.volume = Mathf.Lerp(snow.volume, ground * (Mathf.Clamp01(speed / 40f) * 0.12f + Mathf.Clamp01((slide - 1.5f) / 10f) * 0.4f), k);
            snow.pitch = 0.75f + Mathf.Clamp01(slide / 14f) * 0.5f;
            wind.volume = 0.12f + Mathf.Clamp01(speed / 55f) * 0.4f;
            wind.pitch = 0.8f + Mathf.Clamp01(speed / 55f) * 0.7f;

            if (box.ShiftCount != lastShift)
            {
                lastShift = box.ShiftCount;
                effects.PlayOneShot(shift, 0.35f);
            }
        }

        AudioSource Loop(string label, AudioClip clip)
        {
            GameObject go = new GameObject(label);
            go.transform.SetParent(transform, false);
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.volume = 0f;
            s.Play();
            return s;
        }

        static AudioClip Clip(string label, float[] data)
        {
            AudioClip clip = AudioClip.Create(label, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Harmonics of the half-order (25 Hz at 3000 rpm), so a one-second loop is seamless.
        static AudioClip Engine(float[] harmonics, float drive)
        {
            float[] data = new float[Rate];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, v = 0f;
                for (int h = 0; h < harmonics.Length; h++) v += harmonics[h] * Mathf.Sin(2f * Mathf.PI * 25f * (h + 1) * t + h * h * 0.9f);
                v *= 0.45f * drive;
                data[i] = v / (1f + Mathf.Abs(v)) * 0.8f;
            }
            return Clip("Engine", data);
        }

        // Low-passed noise. The tail is blended into the head to hide the loop point.
        static AudioClip NoiseLoop(float brightness)
        {
            const int fade = Rate / 4;
            float[] raw = FilteredNoise(Rate * 3 + fade, brightness);
            float[] data = new float[Rate * 3];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)fade;
                data[i] = i < fade ? raw[i] * Mathf.Sqrt(t) + raw[data.Length + i] * Mathf.Sqrt(1f - t) : raw[i];
            }
            return Clip("Noise", data);
        }

        static AudioClip Burst(string label, float seconds, float brightness)
        {
            float[] data = FilteredNoise((int)(seconds * Rate), brightness);
            for (int i = 0; i < data.Length; i++) data[i] *= Envelope(i, data.Length) * Mathf.Exp(-5f * i / data.Length);
            return Clip(label, data);
        }

        static float[] FilteredNoise(int count, float brightness)
        {
            System.Random random = new System.Random(7);
            float[] data = new float[count];
            float low = 0f, peak = 0.001f;
            for (int i = 0; i < count; i++)
            {
                low += ((float)random.NextDouble() * 2f - 1f - low) * brightness;
                data[i] = low;
                peak = Mathf.Max(peak, Mathf.Abs(low));
            }
            for (int i = 0; i < count; i++) data[i] *= 0.8f / peak;
            return data;
        }

        static AudioClip Tone(string label, float seconds, float from, float to, float volume)
        {
            float[] data = new float[(int)(seconds * Rate)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, t) / Rate;
                data[i] = Mathf.Sin(phase) * volume * Envelope(i, data.Length) * (1f - t * 0.6f);
            }
            return Clip(label, data);
        }

        static AudioClip Notes(string label, float each, params float[] pitches)
        {
            int length = (int)(each * Rate), tail = (int)(0.25f * Rate);
            float[] data = new float[length * pitches.Length + tail];
            for (int n = 0; n < pitches.Length; n++)
            {
                int span = length + tail;
                for (int i = 0; i < span; i++)
                {
                    float t = i / (float)Rate;
                    float v = Mathf.Sin(2f * Mathf.PI * pitches[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * pitches[n] * t);
                    data[n * length + i] += v * 0.28f * Envelope(i, span) * Mathf.Exp(-6f * i / span);
                }
            }
            return Clip(label, data);
        }

        // 5 ms fades keep clips from clicking.
        static float Envelope(int i, int count)
        {
            const float edge = 0.005f * Rate;
            return Mathf.Clamp01(Mathf.Min(i, count - 1 - i) / edge);
        }
    }
}
