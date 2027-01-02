using UnityEngine;

namespace RallyCar
{
    /// <summary>Item 9: flocos caindo em volta da câmera, em dois tamanhos na proporção 1:2.</summary>
    public class Snowfall : MonoBehaviour
    {
        const float SmallSize = 0.040f;
        public Material Flake;
        ParticleSystem small, large;
        float amount = 1f;

        public void Setup(Transform cameraTransform)
        {
            if (small != null) return;
            transform.SetParent(cameraTransform, false);
            small = Make("Flocos pequenos", SmallSize, 2000);
            large = Make("Flocos grandes", SmallSize * 2f, 850);
            SetAmount(amount);
        }

        public void SetAmount(float value)
        {
            amount = value;
            if (small == null) return;
            ParticleSystem.EmissionModule a = small.emission, b = large.emission;
            a.rateOverTime = 300f * value;
            b.rateOverTime = 125f * value;
            // O rodopio custa conta por floco: só fora do nível baixo.
            ParticleSystem.NoiseModule s = small.noise, l = large.noise;
            s.enabled = l.enabled = value > 0.55f;
        }

        /// <summary>Rajada de vento, de -1 a 1: empurra todos os flocos juntos.</summary>
        public void Blow(float gust)
        {
            if (small == null) return;
            Push(small, 0.95f + gust * 1.5f, -1.5f, -0.8f);
            Push(large, 0.95f + gust * 1.2f, -2.0f, -1.2f); // os grandes caem mais depressa
        }

        static void Push(ParticleSystem p, float wind, float fast, float slow)
        {
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.x = new ParticleSystem.MinMaxCurve(wind - 0.45f, wind + 0.45f);
            v.y = new ParticleSystem.MinMaxCurve(fast, slow);
        }

        ParticleSystem Make(string label, float size, int max)
        {
            GameObject o = new GameObject(label);
            o.transform.SetParent(transform, false);
            o.transform.localPosition = new Vector3(0f, 1f, 11f); // nasce à frente da câmera
            ParticleSystem p = o.AddComponent<ParticleSystem>();
            p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = p.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startLifetime = 2.6f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.55f, size * 1.35f);
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            main.gravityModifier = 0f;
            main.prewarm = false;
            ParticleSystem.ShapeModule shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 11f, 26f);
            ParticleSystem.VelocityOverLifetimeModule v = p.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0.4f, 1.5f);
            v.y = new ParticleSystem.MinMaxCurve(-1.7f, -0.9f);
            v.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
            ParticleSystem.NoiseModule swirl = p.noise;
            swirl.quality = ParticleSystemNoiseQuality.Low;
            swirl.strength = 0.45f;
            swirl.frequency = 0.35f;
            swirl.scrollSpeed = 0.25f;
            ParticleSystemRenderer r = o.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Flake;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // Em velocidade os flocos viram riscos: ajuda a sentir a rapidez mesmo sem motion blur.
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0f;
            r.lengthScale = 1f;
            r.cameraVelocityScale = 0.016f;
            p.Play();
            return p;
        }
    }
}
