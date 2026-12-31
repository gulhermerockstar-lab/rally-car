using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RallyCar
{
    public enum QualityTier { Low, Medium, High }

    /// <summary>
    /// Qualidade Baixa, Média e Alta. Escolhe sozinha pelo aparelho e, se o jogo ficar abaixo da meta,
    /// reduz a resolução e depois o nível. Cada nível usa um URP Asset e um perfil de Volume próprios.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string Key = "rally.qualidade"; // -1 = automática

        public Volume Volume;
        public VolumeProfile[] Profiles = new VolumeProfile[3];
        public LakeReflection Reflection;
        public Snowfall Snow;
        public Camera Main;

        public QualityTier Tier { get; private set; }
        public bool Automatic { get; private set; }
        public float Fps { get; private set; }
        public event Action Changed;

        CarEffects[] cars = new CarEffects[0];
        float scale, baseScale, window;
        int frames, slow, fast;
        UniversalRenderPipelineAsset asset;

        public static bool IsMobile { get { return Application.isMobilePlatform || WebBridge.IsTouch; } }

        /// <summary>Palpite inicial. No navegador só dá para conhecer o tipo de aparelho, a placa e os núcleos.</summary>
        public static QualityTier Detect()
        {
            int size = SystemInfo.maxTextureSize, cores = SystemInfo.processorCount;
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            if (gpu.Contains("swiftshader") || gpu.Contains("llvmpipe") || gpu.Contains("software") || size < 4096) return QualityTier.Low;
            if (IsMobile)
            {
                bool strong = gpu.Contains("apple") || gpu.Contains("adreno (tm) 7") || gpu.Contains("adreno (tm) 8") || gpu.Contains("immortalis");
                return strong ? QualityTier.Medium : QualityTier.Low;
            }
            if (gpu.Contains("nvidia") || gpu.Contains("geforce") || gpu.Contains("radeon rx") || gpu.Contains("apple m") || (gpu.Contains("apple") && cores >= 8)) return QualityTier.High;
            return QualityTier.Medium;
        }

        public void Setup(CarEffects[] effects)
        {
            cars = effects;
            // Web: -1 deixa o navegador marcar o ritmo (requestAnimationFrame), sem quadros duplicados.
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            int saved = PlayerPrefs.GetInt(Key, -1);
            Automatic = saved < 0;
            Apply(Automatic ? Detect() : (QualityTier)Mathf.Clamp(saved, 0, 2));
        }

        /// <summary>Ordem do botão no menu: Automática, Baixa, Média, Alta.</summary>
        public void Next()
        {
            int next = Automatic ? 0 : (int)Tier + 1;
            Automatic = next > 2;
            PlayerPrefs.SetInt(Key, Automatic ? -1 : next);
            PlayerPrefs.Save();
            Apply(Automatic ? Detect() : (QualityTier)next);
        }

        void Apply(QualityTier tier)
        {
            RestoreScale();
            Tier = tier;
            QualitySettings.SetQualityLevel((int)tier, true);
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            scale = baseScale = asset != null ? asset.renderScale : 1f;

            bool low = tier == QualityTier.Low, high = tier == QualityTier.High;
            // Baixa: sem brilho interno da neve por pixel, sem reflexo planar, sem fachos e sem motion blur.
            CoreUtils.SetKeyword("RALLY_LEVE", low);
            CoreUtils.SetKeyword("RALLY_PROFUNDIDADE", high);
            if (Volume != null) Volume.sharedProfile = Profiles[(int)tier];
            if (Reflection != null) Reflection.Configure(low ? 0 : high ? 720 : 400, high ? 1 : 2);
            if (Snow != null) Snow.SetAmount(low ? 0.4f : high ? 1f : 0.7f);
            for (int i = 0; i < cars.Length; i++) cars[i].SetQuality(low ? 0.45f : high ? 1f : 0.75f, !low, !low && i == 0);
            if (Main != null)
            {
                Main.farClipPlane = 2600f;
                UniversalAdditionalCameraData data = Main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.requiresDepthTexture = high;
                data.antialiasing = AntialiasingMode.None; // o MSAA do URP Asset cuida das bordas
            }
            slow = fast = 0;
            if (Changed != null) Changed();
        }

        static class CoreUtils
        {
            public static void SetKeyword(string name, bool on) { if (on) Shader.EnableKeyword(name); else Shader.DisableKeyword(name); }
        }

        void OnDisable() { RestoreScale(); }
        /// <summary>No Editor o URP Asset é um arquivo: devolve o valor original para não gravar a redução.</summary>
        void RestoreScale() { if (asset != null) asset.renderScale = baseScale; }

        void Update()
        {
            window += Time.unscaledDeltaTime;
            frames++;
            if (window < 1f) return;
            Fps = frames / window;
            window = 0f;
            frames = 0;
            if (asset == null || Time.timeScale == 0f || Time.timeSinceLevelLoad < 6f) return;

            float goal = IsMobile ? 30f : 45f;
            slow = Fps < goal * 0.9f ? slow + 1 : 0;
            fast = Fps > goal * 1.6f ? fast + 1 : 0;
            if (slow >= 3)
            {
                slow = 0;
                if (scale > baseScale * 0.72f) SetScale(scale - baseScale * 0.1f);
                else if (Automatic && Tier > QualityTier.Low) Apply(Tier - 1);
                else if (scale > baseScale * 0.55f) SetScale(scale - baseScale * 0.1f);
            }
            else if (fast >= 12 && scale < baseScale - 0.01f)
            {
                fast = 0;
                SetScale(Mathf.Min(baseScale, scale + baseScale * 0.05f));
            }
        }

        void SetScale(float value)
        {
            scale = value;
            asset.renderScale = value;
        }
    }
}
