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

        static readonly int Noite = Shader.PropertyToID("_Noite");

        void OnEnable() { Apply(); }

        /// <summary>Quanto é noite agora, de 0 a 1. Quem liga os faróis sozinho olha para cá.</summary>
        public float Night { get; private set; }
        /// <summary>Hora escolhida nas opções: 0 = o tempo passa, 1 = sempre dia, 2 = sempre noite.</summary>
        public int Clock;

        MapInfo map;
        Biomes biomes;
        float[] mix;
        float level, next, shown = -1f;
        Vector3 last;

        /// <summary>Dia de 16 minutos. Vem do relógio mundial: quem está na mesma sala vê a mesma hora.</summary>
        const double Day = 960.0;

        float Hour()
        {
            if (Clock == 1) return 0f;
            if (Clock == 2) return 1f;
            float t = (float)((System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalSeconds % Day / Day);
            // 55% dia, anoitecer, 33% noite, amanhecer.
            return Noise.SmoothStep(0.52f, 0.60f, t) * (1f - Noise.SmoothStep(0.92f, 1f, t));
        }

        /// <summary>Mundo aberto: a hora do dia e o clima da região onde está a câmera.</summary>
        public void Follow(Biomes regions, Vector3 eye, float cityLevel)
        {
            if (map == null || !map.Cycle) return;
            if (regions != biomes) { biomes = regions; mix = new float[regions.Sheets.Length]; shown = -1f; }
            if (Time.unscaledTime < next && shown >= 0f) return;
            next = Time.unscaledTime + 0.12f;
            float night = Hour();
            if (Mathf.Abs(night - shown) < 0.0004f && (eye - last).sqrMagnitude < 4f) return;
            shown = night;
            last = eye;
            Night = night;
            Color fog = Color.clear, near = Color.clear, light = Color.clear, dome = Color.clear;
            float dense = 0f, white = 0f;
            regions.Weigh(eye.x, eye.z, mix);
            for (int k = 0; k < mix.Length; k++)
            {
                MapInfo s = regions.Sheets[k];
                float w = mix[k];
                fog += s.Fog * w; near += s.FogSun * w; light += s.SunTint * w; dome += s.SkyTint * w;
                dense += s.FogDensity * w; white += s.Snow * w;
            }
            Fog = Color.Lerp(fog, new Color(0.030f, 0.042f, 0.085f), night);
            FogNearSun = Color.Lerp(near, new Color(0.10f, 0.13f, 0.22f, 0.6f), night);
            // De longe se vê mais do que nos circuitos: o mapa é bem maior.
            FogDensity = Mathf.Lerp(dense * 0.72f, 0.00105f, night);
            sun = Color.Lerp(light, new Color(0.070f, 0.125f, 0.27f, 0.75f), night);
            sky = Color.Lerp(dome, new Color(0.062f, 0.085f, 0.185f, 1f), night);
            stars = Noise.SmoothStep(0.35f, 1f, night);
            bounce = Mathf.Lerp(0.45f, 1f, white);
            level = cityLevel;
            Shader.SetGlobalFloat(ChaoBrilho, white);
            Shader.SetGlobalVector(Noite, new Vector4(Noise.SmoothStep(0.15f, 0.85f, night), level, 0f, 0f));
            Apply();
        }

        /// <summary>Usa as cores do mapa.</summary>
        public void Apply(MapInfo map)
        {
            this.map = map;
            Night = map.Cycle ? 0f : map.Night;
            shown = -1f;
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
