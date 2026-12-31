using UnityEngine;

namespace RallyCar
{
    /// <summary>Item 9: flocos caindo em volta da câmera, em dois tamanhos na proporção 1:2.</summary>
    public class Snowfall : MonoBehaviour
    {
        const float SmallSize = 0.035f;
        public Material Flake;
        ParticleSystem small, large;
        float amount = 1f;

        public void Setup(Transform cameraTransform)
        {
            if (small != null) return;
            transform.SetParent(cameraTransform, false);
            small = Make("Flocos pequenos", SmallSize, 900);
            large = Make("Flocos grandes", SmallSize * 2f, 380);
            SetAmount(amount);
        }

        public void SetAmount(float value)
        {
            amount = value;
            if (small == null) return;
            ParticleSystem.EmissionModule a = small.emission, b = large.emission;
            a.rateOverTime = 300f * value;
            b.rateOverTime = 125f * value;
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
            main.startSize = size;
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
