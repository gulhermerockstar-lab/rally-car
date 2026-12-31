using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Item 5: céu HDR de fim de tarde. Ajusta sol, luz ambiente, reflexo do céu e neblina com as cores
    /// calculadas pelo mesmo modelo que gerou o panorama, para tudo combinar.
    /// </summary>
    [ExecuteAlways]
    public class Atmosphere : MonoBehaviour
    {
        public Light Sun;
        public Material Sky;
        public Cubemap Reflection;
        [Range(0f, 0.006f)] public float FogDensity = 0.00125f;
        [ColorUsage(false, true)] public Color Fog = new Color(0.42f, 0.47f, 0.60f);
        [ColorUsage(false, true)] public Color FogNearSun = new Color(1.05f, 0.68f, 0.42f);

        static readonly int NevoaCor = Shader.PropertyToID("_NevoaCor");
        static readonly int NevoaSolCor = Shader.PropertyToID("_NevoaSolCor");
        static readonly int NevoaSolDir = Shader.PropertyToID("_NevoaSolDir");

        static readonly int ChaoBrilho = Shader.PropertyToID("_ChaoBrilho");

        void OnEnable() { Apply(); }

        /// <summary>Usa as cores do mapa.</summary>
        public void Apply(MapInfo map)
        {
            Fog = map.Fog;
            FogNearSun = map.FogSun;
            FogDensity = map.FogDensity;
            bounce = Mathf.Lerp(0.45f, 1f, map.Snow); // terra e grama devolvem menos luz que a neve
            sun = map.SunTint;
            sky = map.SkyTint;
            stars = map.Stars;
            Shader.SetGlobalFloat(ChaoBrilho, map.Snow);
            Apply();
        }

        float bounce = 1f, stars;
        Color sun = Color.white, sky = Color.white;
        static readonly int CeuTinta = Shader.PropertyToID("_CeuTinta");

        public void Apply()
        {
            Shader.SetGlobalVector(NevoaCor, new Vector4(Fog.r, Fog.g, Fog.b, FogDensity));
            Shader.SetGlobalVector(NevoaSolCor, new Vector4(FogNearSun.r, FogNearSun.g, FogNearSun.b, 1f));
            Shader.SetGlobalVector(NevoaSolDir, SkyModel.SunDirection);
            Shader.SetGlobalVector(CeuTinta, new Vector4(sky.r, sky.g, sky.b, stars));

            if (Sun != null)
            {
                Sun.transform.rotation = Quaternion.LookRotation(-SkyModel.SunDirection);
                // Cor até 1 e o resto na intensidade.
                Color light = SkyModel.SunColor * sun;
                float power = Mathf.Max(light.r, Mathf.Max(light.g, light.b));
                Sun.color = (light * (1f / power)).gamma;
                Sun.intensity = SkyModel.SunIntensity * power;
                RenderSettings.sun = Sun;
            }
            RenderSettings.skybox = Sky;
            RenderSettings.fog = false; // a neblina é feita nos shaders do jogo
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = (SkyModel.Ambient(Vector3.up) * sky).gamma;
            RenderSettings.ambientGroundColor = (SkyModel.Ambient(Vector3.down) * sky * bounce).gamma;
            Vector3 side = new Vector3(SkyModel.SunDirection.x, 0f, SkyModel.SunDirection.z).normalized;
            Color horizon = (SkyModel.Ambient(side) + SkyModel.Ambient(-side)) * 0.5f;
            RenderSettings.ambientEquatorColor = (horizon * sky).gamma;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection;
            RenderSettings.reflectionIntensity = Mathf.Clamp((sky.r + sky.g + sky.b) / 3f, 0.1f, 1f);
        }
    }
}
