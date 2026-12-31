using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RallyCar
{
    public enum QualityTier { Low, Medium, High }

    /// <summary>
    /// Qualidade Baixa, Média e Alta, escolhida pelo aparelho. Se o jogo ficar abaixo da meta, reduz nesta ordem:
    /// efeitos pesados, resolução e, por último, o nível. Quando sobra folga, devolve na ordem contrária.
    /// Metas: 60 FPS no computador e em celulares bons; no mínimo 30 nos fracos.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string Key = "rally.qualidade"; // -1 = automática

        public Volume Volume;
        public VolumeProfile[] Profiles = new VolumeProfile[3];
        public LakeReflection Reflection;
        public Snowfall Snow;
        public Camera Main;
        public World Scenery;

        public QualityTier Tier { get; private set; }
        public bool Automatic { get; private set; }
        public float Fps { get; private set; }
        /// <summary>Tempo médio de um quadro e o dos 1% piores, em milissegundos.</summary>
        public float FrameMs { get; private set; }
        public float WorstMs { get; private set; }
        /// <summary>Resolução interna atual, de 0 a 1.</summary>
        public float Scale { get { return scale; } }
        /// <summary>0 = todos os efeitos do nível; cada degrau desliga os mais pesados que restam.</summary>
        public int Relief { get; private set; }
        public event Action Changed;

        const int MaxRelief = 3;
        CarEffects[] cars = new CarEffects[0];
        float scale = 1f, baseScale = 1f, baseShadow, window, settle;
        int frames, slow, fast, lifts;
        UniversalRenderPipelineAsset asset;
        ScriptableRendererFeature occlusion;
        readonly float[] recent = new float[240], sorted = new float[240];
        int head, filled;

        static int mobile = -1;
        public static bool IsMobile { get { if (mobile < 0) mobile = Application.isMobilePlatform || WebBridge.IsTouch ? 1 : 0; return mobile == 1; } }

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
            lifts = 0;
            Apply(Automatic ? Detect() : (QualityTier)next);
        }

        /// <summary>Depois de carregar um mapa os primeiros quadros são lentos e não valem como medida.</summary>
        public void Settle()
        {
            settle = 4f;
            slow = fast = 0;
            head = filled = 0;
        }

        void Apply(QualityTier tier)
        {
            Restore();
            Tier = tier;
            QualitySettings.SetQualityLevel((int)tier, true);
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            scale = baseScale = asset != null ? asset.renderScale : 1f;
            baseShadow = asset != null ? asset.shadowDistance : 0f;
            occlusion = null;
            if (asset != null && asset.rendererDataList.Length > 0 && asset.rendererDataList[0] != null && asset.rendererDataList[0].rendererFeatures.Count > 0)
                occlusion = asset.rendererDataList[0].rendererFeatures[0];

            // Baixa: sem brilho interno da neve por pixel, sem reflexo planar, sem fachos e sem motion blur.
            Keyword("RALLY_LEVE", tier == QualityTier.Low);
            Keyword("RALLY_PROFUNDIDADE", tier == QualityTier.High);
            if (Volume != null)
            {
                // Volume.profile faz uma cópia na primeira leitura: os efeitos podem ser desligados sem mudar o arquivo.
                if (Volume.HasInstantiatedProfile()) Destroy(Volume.profile);
                Volume.profile = null;
                Volume.sharedProfile = Profiles[(int)tier];
            }
            if (Scenery != null) Scenery.SetQuality(tier);
            if (Main != null)
            {
                Main.farClipPlane = 2600f;
                UniversalAdditionalCameraData data = Main.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.requiresDepthTexture = tier == QualityTier.High;
            }
            Relieve(0);
            Settle();
            if (Changed != null) Changed();
        }

        static void Keyword(string name, bool on) { if (on) Shader.EnableKeyword(name); else Shader.DisableKeyword(name); }

        /// <summary>Desliga efeitos pesados em degraus, do que menos se nota para o que mais se nota.</summary>
        void Relieve(int level)
        {
            Relief = level;
            bool low = Tier == QualityTier.Low, high = Tier == QualityTier.High;
            // 1: motion blur, oclusão em tela e metade das partículas. 2: reflexo do lago e sombra mais curta. 3: bloom.
            Enable<MotionBlur>(level < 1);
            Enable<Bloom>(level < 3);
            if (occlusion != null) occlusion.SetActive(level < 1);
            if (Reflection != null) Reflection.Configure(low || level >= 2 ? 0 : high ? 720 : 400, high && level < 1 ? 1 : 2);
            if (asset != null) asset.shadowDistance = baseShadow * (level >= 2 ? 0.7f : 1f);
            float particles = (low ? 0.45f : high ? 1f : 0.75f) * (level >= 1 ? 0.6f : 1f);
            if (Snow != null) Snow.SetAmount(particles);
            for (int i = 0; i < cars.Length; i++) cars[i].SetQuality(particles, !low, !low && level < 2);
            if (Main != null)
            {
                // Baixa não tem MSAA: o FXAA suaviza os serrilhados por quase nada, até faltar folga.
                UniversalAdditionalCameraData data = Main.GetUniversalAdditionalCameraData();
                data.antialiasing = low && level < 2 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            }
        }

        void Enable<T>(bool on) where T : VolumeComponent
        {
            T c;
            if (Volume != null && Volume.profile.TryGet(out c)) c.active = on;
        }

        void OnDisable() { Restore(); }

        /// <summary>No Editor o URP Asset é um arquivo: devolve os valores originais para não gravar a redução.</summary>
        void Restore()
        {
            if (asset == null) return;
            asset.renderScale = baseScale;
            asset.shadowDistance = baseShadow;
            if (occlusion != null) occlusion.SetActive(true);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            recent[head] = dt * 1000f;
            head = (head + 1) % recent.Length;
            filled = Mathf.Min(filled + 1, recent.Length);
            window += dt;
            frames++;
            if (window < 1f) return;
            Fps = frames / window;
            FrameMs = window * 1000f / frames;
            window = 0f;
            frames = 0;
            Array.Copy(recent, sorted, recent.Length);
            Array.Sort(sorted, 0, filled);
            WorstMs = sorted[Mathf.Clamp(Mathf.CeilToInt(filled * 0.99f) - 1, 0, filled - 1)];
            if (settle > 0f) { settle -= 1f; return; }
            if (asset == null || Time.timeScale == 0f) return;

            // Celular fraco (Baixa) aceita 30 constantes; os outros buscam 60. Telas de 60 Hz marcam 59 a 60.
            float goal = IsMobile && Tier == QualityTier.Low ? 40f : 60f, floor = goal * (goal > 50f ? 0.88f : 0.8f);
            slow = Fps < floor ? slow + 1 : 0;
            fast = Fps > goal * 0.965f && WorstMs < 1500f / goal ? fast + 1 : 0;
            if (slow >= 3) { slow = 0; settle = 1f; Reduce(); }
            else if (fast >= 12 && lifts < 6) { fast = 0; settle = 1f; Raise(); }
        }

        void Reduce()
        {
            if (Relief < 1) Relieve(1);
            else if (scale > baseScale * 0.86f) SetScale(scale - baseScale * 0.08f);
            else if (Relief < MaxRelief) Relieve(Relief + 1);
            else if (scale > baseScale * 0.70f) SetScale(scale - baseScale * 0.08f);
            else if (Automatic && Tier > QualityTier.Low) Apply(Tier - 1);
            else if (scale > baseScale * 0.55f) SetScale(scale - baseScale * 0.08f);
        }

        /// <summary>Poucas tentativas por corrida, para a imagem não ficar oscilando.</summary>
        void Raise()
        {
            if (scale < baseScale - 0.01f) SetScale(Mathf.Min(baseScale, scale + baseScale * 0.08f));
            else if (Relief > 0) Relieve(Relief - 1);
            else return;
            lifts++;
        }

        void SetScale(float value)
        {
            scale = value;
            asset.renderScale = value;
        }
    }
}
