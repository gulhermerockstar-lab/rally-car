using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RallyCar
{
    public enum QualityTier { Low, Medium, High, Extreme }

    /// <summary>
    /// Qualidade Baixa, Média e Alta, escolhida pelo aparelho. Se o jogo ficar abaixo da meta, reduz nesta ordem:
    /// efeitos pesados, resolução e, por último, o nível. Quando sobra folga, devolve na ordem contrária.
    /// Metas: 60 FPS no computador e em celulares bons; no mínimo 30 nos fracos.
    /// Se tirar qualidade não der ganho nenhum (tela de 30 ou 50 Hz, economia de energia), ela volta.
    /// O modo Extremo (Photorealistic Extreme) fica fora disso tudo: só entra por escolha do jogador e nunca reduz nada sozinho.
    /// Sombras, efeitos e distância de visão escolhidos nas opções valem por cima de tudo isso.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string Key = "rally.qualidade", StepKey = "rally.ajuste", RateKey = "rally.fps", SlowKey = "rally.trinta", // qualidade -1 = automática
                     ShadowKey = "rally.sombras", EffectKey = "rally.efeitos", SightKey = "rally.visao", RhythmKey = "rally.ritmo",
                     SampleKey = "rally.superamostra", Shadow8Key = "rally.sombra8k", BlurKey = "rally.borrao", OpeningKey = "rally.extremo.abrindo";

        public Volume Volume;
        public VolumeProfile[] Profiles = new VolumeProfile[4];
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
        float scale = 1f, baseScale = 1f, original = 1f, baseShadow, window, settle;
        int frames, slow, fast, lifts, cascades = 1;
        // Celular: a economia aprendida em uma corrida vale para as próximas. Mudar a imagem no meio dela trava.
        static readonly int[] StepRelief = { 0, 1, 1, 2, 3, 3 };
        static readonly float[] StepScale = { 1f, 0.96f, 0.92f, 0.88f, 0.82f, 0.76f };
        int step, seconds, heavy, good, learns, firstStep, ceiling;
        float total, firstMean;
        // Medida do que a economia rendeu, para não trocar qualidade por nada.
        int cuts, failures;
        float before, cap, slowSum, sinceRaise = 999f;
        bool single, even;
        QualityTier firstTier;
        int steady;
        bool racing;
        int rescues, minute;
        double minuteFps;
        UniversalRenderPipelineAsset asset;
        ScriptableRendererFeature occlusion;
        readonly float[] recent = new float[240], sorted = new float[240];
        int head, filled;

        static int mobile = -1;
        public static bool IsMobile { get { if (mobile < 0) mobile = Application.isMobilePlatform || WebBridge.IsTouch ? 1 : 0; return mobile == 1; } }

        static int tight = -1;
        /// <summary>Celular com 3 GB ou menos: o navegador fecha a aba, e o Android fecha o jogo, antes de faltar velocidade.</summary>
        public static bool IsTight { get { if (tight < 0) { float gb = IsMobile ? WebBridge.Memory : 0f; tight = gb > 0f && gb < 3.3f ? 1 : 0; } return tight == 1; } }

        static bool Any(string gpu, params string[] names) { foreach (string n in names) if (gpu.Contains(n)) return true; return false; }

        /// <summary>Palpite inicial. No navegador só dá para conhecer o tipo de aparelho, a placa e os núcleos.</summary>
        public static QualityTier Detect()
        {
            int size = SystemInfo.maxTextureSize, cores = SystemInfo.processorCount;
            string gpu = (SystemInfo.graphicsDeviceName ?? "").ToLowerInvariant();
            if (gpu.Contains("swiftshader") || gpu.Contains("llvmpipe") || gpu.Contains("software") || size < 4096) return QualityTier.Low;
            if (IsMobile)
            {
                bool strong = Any(gpu, "apple", "adreno (tm) 7", "adreno (tm) 8", "immortalis", "xclipse", "mali-g710", "mali-g715", "mali-g720", "mali-g78");
                // Adreno 702 e 710 são de aparelho de entrada, apesar do número.
                if (Any(gpu, "adreno (tm) 702", "adreno (tm) 710") || IsTight) strong = false;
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
            Shadows = PlayerPrefs.GetInt(ShadowKey, 1) == 1;
            Effects = PlayerPrefs.GetInt(EffectKey, 1) == 1;
            SightScale = Mathf.Clamp(PlayerPrefs.GetFloat(SightKey, 1f), LeastSight, MostSight);
            // Esta tela já mostrou que não passa deste ritmo: não tira qualidade à toa outra vez.
            cap = PlayerPrefs.GetFloat(RhythmKey, 0f);
            int saved = PlayerPrefs.GetInt(Key, -1);
            Automatic = saved < 0;
            if (saved == (int)QualityTier.Extreme && !Survived()) saved = (int)QualityTier.High;
            Apply(Automatic ? Opening() : (QualityTier)Mathf.Clamp(saved, 0, 3));
            Pace();
        }

        /// <summary>Nível com que o jogo abre: no celular, o que ele aprendeu na última vez.</summary>
        QualityTier Opening()
        {
            QualityTier best = Detect();
            int learned = IsMobile ? PlayerPrefs.GetInt(StepKey, -1) : -1;
            return learned >= 0 && learned / 10 < (int)best ? (QualityTier)(learned / 10) : best;
        }

        // ------------------------------------------------------------ escolhas do jogador
        public const float LeastSight = 0.6f, MostSight = 2f;
        /// <summary>Sombras em tempo real. Sem elas ficam a sombra de contato do carro e a sombra pronta do cenário.</summary>
        public bool Shadows { get; private set; } = true;
        /// <summary>Brilho da luz, oclusão em tela, reflexos do lago e do cenário no carro, e todas as partículas.</summary>
        public bool Effects { get; private set; } = true;
        /// <summary>Distância de visão do cenário, de 0,6 a 2.</summary>
        public float SightScale { get; private set; } = 1f;

        public void SetShadows(bool on)
        {
            Shadows = on;
            PlayerPrefs.SetInt(ShadowKey, on ? 1 : 0);
            Chosen();
        }

        public void SetEffects(bool on)
        {
            Effects = on;
            PlayerPrefs.SetInt(EffectKey, on ? 1 : 0);
            Chosen();
        }

        public void SetSightScale(float scale)
        {
            SightScale = Mathf.Clamp(scale, LeastSight, MostSight);
            PlayerPrefs.SetFloat(SightKey, SightScale);
            Chosen();
        }

        // ------------------------------------------------------------ Photorealistic Extreme
        public static readonly float[] Samples = { 1f, 1.25f, 1.5f, 2f };
        /// <summary>Este aparelho consegue abrir o modo Extremo? Falta de memória fecharia o jogo.</summary>
        public static bool CanExtreme { get { return !IsTight && SystemInfo.maxTextureSize >= 4096 && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf) && SystemInfo.supports3DTextures; } }
        /// <summary>Sombras de 8192 ocupam uns 250 MB: só com placa que aceita e memória de sobra.</summary>
        public static bool Can8K { get { return SystemInfo.maxTextureSize >= 8192 && (!IsMobile || WebBridge.Memory >= 5.5f); } }
        /// <summary>O jogo fechou nas últimas vezes em que abriu no Extremo: voltou para a Alta, e o menu avisa.</summary>
        public bool FellBack { get; private set; }
        public bool Extreme { get { return Tier == QualityTier.Extreme; } }
        public bool Shadows8K { get { return Can8K && PlayerPrefs.GetInt(Shadow8Key, 0) == 1; } }
        public bool Blur { get { return PlayerPrefs.GetInt(BlurKey, 1) == 1; } }
        /// <summary>Superamostragem: 3D desenhado com mais pontos que a tela e reduzido depois. Só no Extremo.</summary>
        public int Sample { get { return Mathf.Clamp(PlayerPrefs.GetInt(SampleKey, 0), 0, Samples.Length - 1); } }

        public void StepSample(int way)
        {
            PlayerPrefs.SetInt(SampleKey, (Sample + way + Samples.Length) % Samples.Length);
            PlayerPrefs.Save();
            if (Extreme && asset != null) SetScale(baseScale = Samples[Sample]);
            if (Changed != null) Changed();
        }

        public void ToggleBlur()
        {
            PlayerPrefs.SetInt(BlurKey, Blur ? 0 : 1);
            Chosen();
        }

        /// <summary>No Extremo a opção de sombras tem três passos: desligadas, 4096 e, onde couber, 8192.</summary>
        public void StepShadows(int way)
        {
            if (!Extreme || !Can8K) { SetShadows(!Shadows); return; }
            int now = !Shadows ? 0 : Shadows8K ? 2 : 1, next = (now + way + 3) % 3;
            Shadows = next > 0;
            PlayerPrefs.SetInt(ShadowKey, Shadows ? 1 : 0);
            bool sharp = next == 2;
            if (sharp != Shadows8K) { PlayerPrefs.SetInt(Shadow8Key, sharp ? 1 : 0); PlayerPrefs.Save(); Apply(Tier); return; }
            Chosen();
        }

        /// <summary>Duas aberturas seguidas que não chegaram a 20 segundos: o aparelho não aguentou o Extremo.</summary>
        bool Survived()
        {
            if (!CanExtreme) return false;
            if (PlayerPrefs.GetInt(OpeningKey, 0) < 2) return true;
            PlayerPrefs.DeleteKey(OpeningKey);
            PlayerPrefs.SetInt(Key, (int)QualityTier.High);
            PlayerPrefs.Save();
            FellBack = true;
            return false;
        }

        float proof = -1f;
        void Prove(float dt)
        {
            if (proof < 0f) return;
            proof += Mathf.Min(dt, 0.25f);
            if (proof < 20f) return;
            Proven();
        }

        void Proven()
        {
            if (proof < 0f) return;
            proof = -1f;
            PlayerPrefs.DeleteKey(OpeningKey);
            PlayerPrefs.Save();
        }

        // Sair do jogo ou trocar de aplicativo não é o aparelho caindo.
        void OnApplicationPause(bool away) { if (away) Proven(); }
        void OnApplicationQuit() { Proven(); }

        static readonly string[] Floors = { "GramaCor", "TerraCor", "AsfaltoCor", "GramaRelevo", "TerraRelevo", "AsfaltoRelevo" };
        readonly System.Collections.Generic.List<Texture2D> ultra = new System.Collections.Generic.List<Texture2D>();

        /// <summary>Fotos 4K do chão: entram na memória com o Extremo e saem com ele. Na Web, que não as leva, valem as de 1K.</summary>
        void Floor(bool on)
        {
            if (!on)
            {
                if (ultra.Count == 0) return;
                foreach (Texture2D t in ultra) Resources.UnloadAsset(t);
                ultra.Clear();
                return;
            }
            if (ultra.Count > 0 || Scenery == null || Scenery.Snow == null) return;
            foreach (string n in Floors) Lay(n + "4K", "_" + n + "4K", "_" + n);
            Lay("RochaRelevo4K", "_RochaMapa4K", "_RochaMapa");
        }

        void Lay(string file, string global, string plain)
        {
            Texture2D t = Resources.Load<Texture2D>("Extremo/" + file);
            if (t != null && t.width >= 2048) { ultra.Add(t); Shader.SetGlobalTexture(global, t); return; }
            if (t != null) Resources.UnloadAsset(t);
            Shader.SetGlobalTexture(global, Scenery.Snow.GetTexture(plain));
        }

        /// <summary>Distância de foco da lente; 0 = tudo nítido. Chamado por quem comanda a câmera.</summary>
        public void Lens(float focus)
        {
            DepthOfField lens;
            if (!Extreme || Volume == null || !Volume.profile.TryGet(out lens)) return;
            bool on = focus > 0f && Effects;
            if (lens.active != on) lens.active = on;
            if (on) lens.focusDistance.value = focus;
        }

        float drift;
        /// <summary>Ar e nuvens deste quadro, conforme o clima e a hora.</summary>
        void Sky(float dt)
        {
            Weather.Kind kind = Weather != null ? Weather.Now : Weather.Kind.Clear;
            bool wet = kind == Weather.Kind.Rain || kind == Weather.Kind.Storm;
            float cover = wet ? 0.86f : kind == Weather.Kind.Cloudy ? 0.66f : kind == Weather.Kind.Snow ? 0.80f : kind == Weather.Kind.Fog ? 0.55f : 0.42f, heavy = kind == Weather.Kind.Storm ? 1f : wet ? 0.8f : kind == Weather.Kind.Clear ? 0f : 0.45f;
            float haze = kind == Weather.Kind.Fog ? 0.010f : wet ? 0.0042f : kind == Weather.Kind.Snow ? 0.0032f : 0.0020f;
            float k = sky ? 1f - Mathf.Exp(-dt * 0.35f) : 1f;
            sky = true;
            drift += dt * (kind == Weather.Kind.Storm ? 26f : 11f);
            Vector4 c = ExtremeRendererFeature.Clouds, a = ExtremeRendererFeature.Air;
            ExtremeRendererFeature.Clouds = new Vector4(Mathf.Lerp(c.x, cover, k), Mathf.Lerp(c.y, heavy, k), drift, Effects ? 1f : 0f);
            float ground = Probe != null && Probe.Target != null ? Probe.Target.position.y : a.w;
            ExtremeRendererFeature.Air = new Vector4(Effects ? Mathf.Lerp(a.x, haze, k) : 0f, 0.045f, Effects ? 1.5f : 0f, Mathf.Lerp(a.w, ground, k < 1f ? 1f - Mathf.Exp(-dt * 2f) : 1f));
            ExtremeRendererFeature.Shutter = Blur && Effects ? 1f / 100f : 0f;
        }
        bool sky;

        void Chosen()
        {
            PlayerPrefs.Save();
            Relieve(Relief);
            Forget();
            Settle();
            if (Changed != null) Changed();
        }

        /// <summary>A carga do aparelho mudou: o que foi medido antes não vale mais.</summary>
        void Forget()
        {
            cuts = failures = lifts = slow = 0;
            cap = slowSum = 0f;
            PlayerPrefs.DeleteKey(RhythmKey);
            good = learns = ceiling = 0;
        }

        // ------------------------------------------------------------ ritmo
        /// <summary>0 = automático, 1 = 30 por segundo, 2 = 60 por segundo, 3 = livre: o que a tela e a placa derem.</summary>
        public int Rate { get { return Mathf.Clamp(PlayerPrefs.GetInt(RateKey, 0), 0, 3); } }

        public void StepRate(int way)
        {
            PlayerPrefs.SetInt(RateKey, (Rate + way + 4) % 4);
            PlayerPrefs.DeleteKey(SlowKey);
            PlayerPrefs.Save();
            single = false;
            Forget();
            Pace();
        }

        /// <summary>30 quadros sempre iguais parecem mais lisos que 45 irregulares.</summary>
        public bool Halved { get { return Rate == 1 || Rate == 0 && PlayerPrefs.GetInt(SlowKey, 0) == 1; } }
        void Pace()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // No aplicativo, -1 quer dizer 30 por segundo: o ritmo é pedido pelo número.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Halved && !single ? 30 : Rate == 3 ? Fastest() : 60;
#else
            QualitySettings.vSyncCount = Halved && !single ? 2 : 0;
#endif
        }

        /// <summary>Maior ritmo que a tela oferece: 90, 120, 144 Hz…</summary>
        static int Fastest()
        {
            double best = Screen.currentResolution.refreshRateRatio.value;
            foreach (Resolution r in Screen.resolutions) best = System.Math.Max(best, r.refreshRateRatio.value);
            return Mathf.Max(60, Mathf.RoundToInt((float)best));
        }

        /// <summary>Em uma tela que já anda a 30 (economia de energia), "um quadro sim, outro não" daria 15: aí usa todos.</summary>
        void WatchPace()
        {
            if (!Halved || single) { crawl = 0; return; }
            crawl = Fps < 18f ? crawl + 1 : 0;
            if (crawl < 4) return;
            single = true;
            crawl = 0;
            Pace();
            Settle();
        }
        int crawl;

        // ------------------------------------------------------------ aprendizado do celular
        public void StartRace()
        {
            Settle();
            racing = true;
            rescues = 0;
            minute = 0;
            minuteFps = 0.0;
            seconds = heavy = steady = 0;
            total = 0f;
            if (failures < 2) lifts = 0;
        }

        /// <summary>Entre uma corrida e outra dá para trocar a imagem sem ninguém ver.</summary>
        public void EndRace()
        {
            if (!racing) return;
            racing = false;
            if (Extreme) return;
            if (!IsMobile) { Return(); return; }
            if (seconds < 12) return;
            float mean = total / seconds, goal = Halved ? 27f : 50f;
            // Aparelho preso neste ritmo: só volta a mexer se ele mudar.
            if (cap > 0f && mean > cap * 0.85f && mean < cap * 1.2f) return;
            if (cap > 0f) { cap = 0f; PlayerPrefs.DeleteKey(RhythmKey); }
            if (mean >= goal && heavy < seconds / 4)
            {
                learns = 0;
                good = heavy == 0 && mean >= goal * 1.08f ? good + 1 : 0;
                Recover();
                PlayerPrefs.Save();
                return;
            }
            good = 0;
            if (learns == 0) { firstMean = mean; firstStep = step; }
            else if (learns >= 3 && steady > seconds / 2 && mean < firstMean * 1.05f)
            {
                // Três reduções e nada mudou: a imagem não era o problema.
                step = firstStep;
                learns = 0;
                cap = mean;
                PlayerPrefs.SetFloat(RhythmKey, cap);
                Remember((int)Tier);
                Step();
                PlayerPrefs.Save();
                return;
            }
            ceiling = Mathf.Max(ceiling, (2 - (int)Tier) * 10 + step + 1);
            learns++;
            Learn(mean < goal * 0.7f ? 2 : 1);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Computador: um aperto passageiro (outro programa, sombras sendo preparadas) pode ter baixado o nível. Se a corrida
        /// inteira correu lisa, com todos os efeitos do nível de baixo, o de cima volta entre uma corrida e outra, uma vez só.
        /// </summary>
        void Return()
        {
            if (!Automatic || returned || cap > 0f || Tier >= Detect() || Relief > 0 || scale < baseScale - 0.01f || minute < 30 || minuteFps / minute < (Halved ? 29.0 : 58.0)) return;
            returned = true;
            lifts = 0;
            Apply(Tier + 1);
        }
        bool returned;

        /// <summary>Depois de algumas corridas com folga devolve um degrau: um dia quente não pode deixar o jogo feio para sempre.</summary>
        void Recover()
        {
            if (step > 0)
            {
                // O degrau que já falhou nesta visita não é tentado de novo.
                if (good < 2 || (2 - (int)Tier) * 10 + step - 1 < ceiling) return;
                good = 0;
                step--;
                Remember((int)Tier);
                Step();
                return;
            }
            if (good < 4) return;
            good = 0;
            if (Rate == 0 && PlayerPrefs.GetInt(SlowKey, 0) == 1 && !paceTried) { paceTried = true; PlayerPrefs.DeleteKey(SlowKey); Pace(); return; }
            if (!Automatic || Tier >= Detect() || (2 - (int)Tier - 1) * 10 + StepScale.Length - 1 < ceiling) return;
            step = StepScale.Length - 1;
            Remember((int)Tier + 1);
            Apply(Tier + 1);
        }
        bool paceTried;

        void Learn(int more)
        {
            if (step >= StepScale.Length - 1)
            {
                if (Automatic && Tier > QualityTier.Low) { step = learns = 0; Remember((int)Tier - 1); Apply(Tier - 1); return; }
                if (Rate == 0) { PlayerPrefs.SetInt(SlowKey, 1); Pace(); }
                return;
            }
            step = Mathf.Min(step + more, StepScale.Length - 1);
            Remember((int)Tier);
            Step();
        }

        void Remember(int tier) { PlayerPrefs.SetInt(StepKey, tier * 10 + step); }

        void Step()
        {
            Relieve(StepRelief[step]);
            SetScale(baseScale * StepScale[step]);
        }

        /// <summary>Ordem do botão no menu: Automática, Baixa, Média, Alta e, onde couber, Extrema.</summary>
        public void Next()
        {
            int next = Automatic ? 0 : (int)Tier + 1;
            Automatic = next > (CanExtreme ? 3 : 2);
            PlayerPrefs.SetInt(Key, Automatic ? -1 : next);
            PlayerPrefs.Save();
            Forget();
            PlayerPrefs.DeleteKey(StepKey);
            PlayerPrefs.DeleteKey(SlowKey);
            Pace();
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
            bool extreme = tier == QualityTier.Extreme, was = Extreme;
            Tier = tier;
            if (extreme && !was)
            {
                FellBack = false;
                proof = 0f;
                PlayerPrefs.SetInt(OpeningKey, PlayerPrefs.GetInt(OpeningKey, 0) + 1);
                PlayerPrefs.Save();
            }
            else if (!extreme) Proven();
            Floor(extreme);
            QualitySettings.SetQualityLevel(extreme && Shadows8K ? 4 : (int)tier, true);
            QualitySettings.globalTextureMipmapLimit = IsTight ? 1 : 0; // metade das texturas: é o que mais devolve memória
            Pace(); // o nível traz o ritmo dele
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            original = asset != null ? asset.renderScale : 1f;
            // No celular o 3D usa menos pontos que a tela; os textos e botões continuam nítidos.
            scale = baseScale = extreme ? Samples[Sample] : original * (IsMobile ? 0.86f : 1f); // no Extremo, a tela inteira ou mais
            if (asset != null) asset.renderScale = scale;
            baseShadow = asset != null ? asset.shadowDistance : 0f;
            cascades = asset != null ? asset.shadowCascadeCount : 1;
            occlusion = null;
            if (asset != null && asset.rendererDataList.Length > 0 && asset.rendererDataList[0] != null && asset.rendererDataList[0].rendererFeatures.Count > 0)
                occlusion = asset.rendererDataList[0].rendererFeatures[0];

            // Baixa: sem brilho interno da neve por pixel, sem reflexo planar, sem fachos.
            Keyword("RALLY_LEVE", tier == QualityTier.Low);
            Keyword("RALLY_PROFUNDIDADE", tier >= QualityTier.High);
            Keyword("RALLY_EXTREMO", extreme);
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
                data.requiresDepthTexture = tier >= QualityTier.High;
            }
            int learned = IsMobile && !extreme ? PlayerPrefs.GetInt(StepKey, -1) : -1;
            step = learned >= 0 && learned / 10 == (int)tier ? Mathf.Clamp(learned % 10, 0, StepScale.Length - 1) : 0;
            if (step > 0 && asset != null) Step(); else Relieve(0);
            Settle();
            if (Changed != null) Changed();
        }

        static void Keyword(string name, bool on) { if (on) Shader.EnableKeyword(name); else Shader.DisableKeyword(name); }

        [System.NonSerialized] public Weather Weather;
        [System.NonSerialized] public CarProbe Probe;
        float dust = 1f;

        /// <summary>Ajusta os efeitos de um carro ao nível atual; também para os que são criados depois.</summary>
        public void Dress(CarEffects car) { if (car != null) car.SetQuality(dust); }

        /// <summary>Desliga efeitos pesados em degraus, do que menos se nota para o que mais se nota.</summary>
        void Relieve(int level)
        {
            Relief = level;
            bool low = Tier == QualityTier.Low, high = Tier >= QualityTier.High, extreme = Extreme;
            int picked = level;
            if (!Effects) level = MaxRelief; // efeitos desligados nas opções; a sombra segue a economia de verdade
            // 1: oclusão em tela e metade das partículas. 2: reflexo do lago, reflexo do cenário no carro e sombra mais curta. 3: bloom.
            Enable<Bloom>(level < 3);
            if (occlusion != null) occlusion.SetActive(level < 1);
            if (Reflection != null) Reflection.Configure(low || level >= 2 ? 0 : extreme ? 1440 : high ? 720 : 400, high && level < 1 ? 1 : 2);
            // Reflexo do cenário no carro: computador na Média ou na Alta, enquanto houver folga.
            if (Probe != null) Probe.Configure(low || IsMobile && !extreme || level >= 2 ? 0 : extreme ? 512 : high ? 128 : 64, extreme ? 600f : high ? 260f : 160f, extreme ? 0.08f : high ? 0.22f : 0.4f);
            if (asset != null) asset.shadowDistance = baseShadow * (picked >= 2 ? 0.7f : 1f);
            if (asset != null) asset.shadowCascadeCount = picked >= 1 ? Mathf.Min(cascades, 2) : cascades;
            float particles = (low ? 0.45f : extreme ? 2.2f : high ? 1f : 0.75f) * (level >= 1 ? 0.6f : 1f);
            if (Snow != null) Snow.SetAmount(particles);
            if (Weather != null) Weather.SetAmount(particles);
            dust = particles;
            // Só os carros têm níveis de detalhe da Unity. O de perto tem 38 mil triângulos e vai até 24 m; no aparelho fraco, até 14 m.
            QualitySettings.lodBias = low ? 0.6f : (extreme ? 3f : high ? 1f : 0.8f) * (picked >= 2 ? 0.8f : 1f);
            // Mapa grande pesa no processador e na memória da placa tanto quanto os efeitos: a visão encurta junto.
            float sight = SightScale * (picked >= MaxRelief ? 0.82f : picked == 2 ? 0.92f : 1f) * (IsTight ? 0.85f : 1f);
            if (Scenery != null && Scenery.Sight != sight) { Scenery.Sight = sight; Scenery.SetQuality(Tier); }
            for (int i = 0; i < cars.Length; i++) Dress(cars[i]);
            if (Main != null)
            {
                Main.GetUniversalAdditionalCameraData().renderShadows = Shadows;
                // Sem FXAA: no WebGL ele guarda a imagem em textura sem filtro, e a ampliação vira blocos. Quem suaviza é o MSAA.
                Main.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.None;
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
            asset.renderScale = original;
            asset.shadowDistance = baseShadow;
            asset.shadowCascadeCount = cascades;
            if (occlusion != null) occlusion.SetActive(true);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            Prove(dt);
            if (Extreme) Sky(dt);
            // Aba que ficou parada ou um mapa montado neste quadro: não é medida de velocidade.
            if (dt > 0.6f) { window = 0f; frames = 0; slow = 0; settle = Mathf.Max(settle, 1f); return; }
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
            // Ritmo de relógio: quase todos os quadros duram o mesmo.
            even = sorted[Mathf.Clamp((int)(filled * 0.9f), 0, filled - 1)] < FrameMs * 1.2f;
            if (settle > 0f) { settle -= 1f; return; }
            if (asset == null || Time.timeScale == 0f) return;
            if (Extreme) return; // fidelidade escolhida pelo jogador: nada é reduzido sem ele pedir
            WatchPace();

            if (IsMobile)
            {
                if (!racing) return;
                seconds++;
                total += Fps;
                if (even) steady++;
                if (Fps < (Halved ? 25f : 45f)) heavy++;
                // Só mexe no meio da corrida se estiver mesmo sem condição de jogar: mudar a imagem também trava um instante.
                slow = Fps < 24f ? slow + 1 : 0;
                if (slow < 4 || rescues >= 3) return;
                rescues++;
                slow = 0;
                Learn(2);
                seconds = heavy = steady = 0;
                total = 0f;
                settle = 6f;
                return;
            }
            if (racing) { minute++; minuteFps += Fps; }

            // Telas de 60 Hz marcam 59 a 60.
            float goal = Halved ? 30f : 60f, floor = goal * 0.88f;
            sinceRaise += 1f;
            if (cap > 0f)
            {
                // Preso em um ritmo que não depende da imagem: espera ele mudar de verdade.
                slow = Fps < cap * 0.8f || Fps > cap * 1.15f ? slow + 1 : 0;
                if (slow >= 4) Forget();
                return;
            }
            if (Fps < floor) { slow++; slowSum += Fps; } else slow = 0;
            if (slow == 0) slowSum = 0f;
            fast = Fps > goal * 0.965f && WorstMs < 1500f / goal ? fast + 1 : 0;
            if (slow >= 3)
            {
                float mean = slowSum / slow;
                slow = 0;
                slowSum = 0f;
                settle = 1f;
                if (cuts == 0) { before = mean; firstTier = Tier; }
                // Subiu e logo caiu: aquele degrau não cabe neste aparelho.
                if (sinceRaise < 25f) { failures++; lifts = MostLifts; sinceRaise = 999f; }
                if (Reduce()) { cuts++; return; }
                // Nada mais a tirar. Se nem assim melhorou, e o ritmo é de relógio, o limite é outro: a imagem boa não custa nada.
                if (cuts < 3 || !even || mean > before * 1.05f) return;
                cap = mean;
                PlayerPrefs.SetFloat(RhythmKey, cap);
                PlayerPrefs.Save();
                Apply(firstTier);
            }
            else if (fast >= 12 && lifts < MostLifts) { fast = 0; settle = 1f; Raise(); }
        }

        const int MostLifts = 6;

        /// <summary>Tira um degrau. Devolve false quando não há mais o que tirar.</summary>
        bool Reduce()
        {
            // Primeiro saem os efeitos; a nitidez é a última a cair, e pouco: imagem embaçada incomoda mais.
            if (Relief < 2) Relieve(Relief + 1);
            else if (scale > baseScale * 0.94f) SetScale(baseScale * 0.92f);
            else if (Relief < MaxRelief) Relieve(Relief + 1);
            else if (Automatic && Tier > QualityTier.Low) Apply(Tier - 1);
            else if (scale > baseScale * 0.82f) SetScale(scale - baseScale * 0.08f);
            else return false;
            return true;
        }

        /// <summary>Poucas tentativas por corrida, para a imagem não ficar oscilando.</summary>
        void Raise()
        {
            if (scale < baseScale - 0.01f) SetScale(Mathf.Min(baseScale, scale + baseScale * 0.08f));
            else if (Relief > 0) Relieve(Relief - 1);
            else return;
            lifts++;
            cuts = 0;
            sinceRaise = 0f;
        }

        void SetScale(float value)
        {
            scale = value;
            asset.renderScale = value;
        }
    }
}
