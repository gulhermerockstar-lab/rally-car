using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Hora do dia e céu. Cada hora é uma foto do céu de verdade (StreamingAssets/Ceus), baixada só quando é usada; o sol, a luz
    /// ambiente, os reflexos e a neblina usam cores medidas na mesma foto (SkyModel.Looks), para tudo combinar.
    /// </summary>
    [ExecuteAlways]
    public class Atmosphere : MonoBehaviour
    {
        public Light Sun;
        public Material Sky;
        public Cubemap Reflection;

        static readonly int NevoaCor = Shader.PropertyToID("_NevoaCor"), NevoaSolCor = Shader.PropertyToID("_NevoaSolCor"), NevoaSolDir = Shader.PropertyToID("_NevoaSolDir"),
                            ChaoBrilho = Shader.PropertyToID("_ChaoBrilho"), Noite = Shader.PropertyToID("_Noite"), CeuTinta = Shader.PropertyToID("_CeuTinta"),
                            CeuMapa = Shader.PropertyToID("_CeuMapa"), CeuMapa2 = Shader.PropertyToID("_CeuMapa2"), CeuMistura = Shader.PropertyToID("_CeuMistura"), CeuPronto = Shader.PropertyToID("_CeuPronto"), CeuSol = Shader.PropertyToID("_CeuSol"), NevoaJeito = Shader.PropertyToID("_NevoaJeito"), CeuDisco = Shader.PropertyToID("_CeuDisco");

        /// <summary>Quanto é noite agora, de 0 a 1.</summary>
        public float Night { get; private set; }
        /// <summary>Hora escolhida nas opções: 0 = a do mapa (no mundo aberto o tempo passa), 1 manhã, 2 dia, 3 entardecer, 4 noite, 5 = o dia passa sozinho.</summary>
        public int Clock;
        /// <summary>Opção em que o tempo passa em qualquer mapa: um dia a cada 20 minutos.</summary>
        public const int Running = 5;
        /// <summary>Segundos que o céu leva para mudar com o clima: depressa no menu, aos poucos no automático.</summary>
        public float Fade = 2.5f;
        /// <summary>O céu já fechou (ou já abriu) para o clima de agora.</summary>
        public bool Arrived { get { return sky.Mix > 0.55f || sky.From == sky.To; } }
        /// <summary>Clima de agora, que escolhe entre o céu da hora e um fechado. Quem decide é Weather.</summary>
        public Weather.Kind Kind;
        /// <summary>Clarão de um raio, de 0 a 1.</summary>
        public float Flash;
        /// <summary>A direção do sol mudou: as sombras prontas do cenário precisam ser refeitas.</summary>
        public event System.Action SunMoved;

        MapInfo map;
        readonly Texture2D[] photos = new Texture2D[6];
        readonly bool[] asked = new bool[6];
        readonly bool[] have = new bool[6];
        readonly SkyClock sky = new SkyClock();
        float own = -1f, next, white = 1f, dense = 0.00125f, level;
        float[] share;
        Color dust = Color.white;
        bool ready;

        void OnEnable() { if (!Application.isPlaying) { sky.Jump(0f, 3, 4); ready = true; Push(); } }

        void OnDestroy() { if (Application.isPlaying) foreach (Texture2D t in photos) if (t != null) Destroy(t); }

        /// <summary>Dia de 16 minutos. Vem do relógio mundial: quem está na mesma sala vê a mesma hora.</summary>
        const double Day = 960.0;

        /// <summary>Hora parada; 0 quando o tempo passa.</summary>
        int Hour { get { return Clock == Running || Clock == 0 && map.Cycle ? 0 : Clock > 0 ? Clock : map.Hour; } }

        /// <summary>Momento do dia, de 0 a 1.</summary>
        float Moment { get { return Clock == Running ? own : (float)((System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalSeconds % Day / Day); } }

        /// <summary>Céu que o clima pede: 0 aberto, 4 nublado, 5 fechado.</summary>
        int Cover
        {
            get
            {
                switch (Kind)
                {
                    case Weather.Kind.Rain: case Weather.Kind.Storm: return 5;
                    case Weather.Kind.Cloudy: case Weather.Kind.Fog: case Weather.Kind.Snow: return 4;
                    default: return 0;
                }
            }
        }

        /// <summary>Antes de construir o mapa: a sombra pronta usa a direção do sol da hora escolhida.</summary>
        public void Prepare(MapInfo info, Weather.Kind kind)
        {
            map = info;
            Kind = kind;
            own = SkyClock.At(info.Hour); // o dia começa pela hora do mapa
            sky.Jump(Moment, Hour, Cover);
            ready = true;
            SkyModel.SunDirection = sky.Now.Direction;
        }

        /// <summary>Usa as cores do mapa, já com o cenário pronto.</summary>
        public void Apply(MapInfo info)
        {
            map = info;
            white = info.Snow;
            dense = info.FogDensity;
            dust = Tint(info.Fog);
            next = 0f;
            Push();
        }

        /// <summary>A neblina tem a cor do céu, com um pouco da poeira do lugar.</summary>
        static Color Tint(Color fog)
        {
            float l = Mathf.Max(0.02f, (fog.r + fog.g + fog.b) / 3f);
            return Color.Lerp(Color.white, fog * (1f / l), 0.30f);
        }

        /// <summary>A cada quadro: troca de céu, raio e, no mundo aberto, a região onde está a câmera.</summary>
        public void Follow(Biomes regions, Vector3 eye, float cityLevel)
        {
            if (map == null || !ready) return;
            level = cityLevel;
            float dt = Time.unscaledDeltaTime;
            if (own < 0f) own = SkyClock.At(map.Hour);
            if (Clock == Running) own = Mathf.Repeat(own + Time.deltaTime / SkyClock.Day, 1f);
            for (int i = 0; i < have.Length; i++) have[i] = photos[i] != null || failed[i];
            bool was = sky.Fading, moving = Flash > 0f;
            Vector3 before = sky.Now.Direction;
            float mix = sky.Mix;
            sky.Step(Moment, Hour, Cover, have, Clock == 0 && map.Cycle ? Mathf.Max(Fade, 9f) : Fade, dt);
            if (sky.Missing >= 0) Ask(sky.Missing); else { Ask(sky.To); if (sky.From != sky.To) Ask(sky.From); }
            moving |= was || sky.Fading || sky.Mix != mix && Mathf.Abs(sky.Mix - mix) > dt * 0.02f;
            Forget(dt);
            // As sombras prontas do cenário acompanham o sol em passos; cada passo é refeito aos poucos, sem travar.
            float off = Vector3.Angle(sky.Now.Direction, SkyModel.SunDirection);
            if (off > (GraphicsQuality.IsMobile ? 12f : 6f) && !was || off > 1.5f && !sky.Fading && before == sky.Now.Direction)
            {
                SkyModel.SunDirection = sky.Now.Direction;
                if (SunMoved != null) SunMoved();
            }
            if (!moving && Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.2f;
            if (regions != null && map.Cycle)
            {
                if (share == null || share.Length != regions.Sheets.Length) share = new float[regions.Sheets.Length];
                regions.Weigh(eye.x, eye.z, share);
                Color fog = Color.clear;
                white = dense = 0f;
                for (int k = 0; k < share.Length; k++)
                {
                    MapInfo s = regions.Sheets[k];
                    fog += s.Fog * share[k];
                    dense += s.FogDensity * 0.72f * share[k]; // de longe se vê mais: o mapa é bem maior
                    white += s.Snow * share[k];
                }
                dust = Tint(fog);
            }
            Push();
        }

        /// <summary>Fotos que não vieram depois de três tentativas.</summary>
        readonly bool[] failed = new bool[6];
        float idle;

        /// <summary>No celular só ficam na memória as fotos em uso; no computador, todas as que já apareceram.</summary>
        void Forget(float dt)
        {
            idle = sky.From == sky.To && !sky.Fading ? idle + dt : 0f;
            if (idle < 12f || !GraphicsQuality.IsMobile) return;
            idle = 0f;
            for (int i = 0; i < photos.Length; i++)
                if (i != sky.To && photos[i] != null) { Destroy(photos[i]); photos[i] = null; asked[i] = false; }
        }

        /// <summary>Baixa a foto de um céu na primeira vez em que ela é precisa.</summary>
        void Ask(int i)
        {
            if (asked[i] || !Application.isPlaying) return;
            asked[i] = true;
            StartCoroutine(Fetch(i));
        }

        IEnumerator Fetch(int i)
        {
            string file = Application.streamingAssetsPath + "/Ceus/" + SkyModel.Files[i] + ".jpg";
            if (!file.Contains("://")) file = "file://" + file;
            for (int tries = 0; tries < 3; tries++)
            {
                using (UnityWebRequest r = UnityWebRequestTexture.GetTexture(file, true))
                {
                    yield return r.SendWebRequest();
                    if (r.result == UnityWebRequest.Result.Success)
                    {
                        Texture2D t = DownloadHandlerTexture.GetContent(r);
                        t.wrapModeU = TextureWrapMode.Repeat;
                        t.wrapModeV = TextureWrapMode.Clamp;
                        photos[i] = t;
                        Push();
                        yield break;
                    }
                }
                yield return new WaitForSecondsRealtime(1.5f);
            }
            failed[i] = true; // sem a foto fica o céu desenhado por fórmula, com as luzes certas
        }

        /// <summary>Espera a foto do céu atual por alguns segundos, atrás da tela de carregamento.</summary>
        public IEnumerator Wait()
        {
            int to = sky.To, from = sky.From;
            Ask(to);
            if (from != to) Ask(from);
            for (float t = 0f; t < 6f && photos[to] == null && !failed[to]; t += Time.unscaledDeltaTime) yield return null;
            // Só duas fotos ficam na memória.
            for (int i = 0; i < photos.Length; i++)
                if (i != to && i != from && photos[i] != null) { Destroy(photos[i]); photos[i] = null; asked[i] = false; }
        }

        int reflected = -1;

        /// <summary>Entrega tudo para a cena e para os shaders.</summary>
        void Push()
        {
            if (!ready) return;
            SkyModel.Look l = sky.Now;
            int from = sky.From, to = sky.To;
            float mix = sky.Mix;
            float bolt = Flash;
            Night = l.Night;
            float extra = Kind == Weather.Kind.Fog ? 5.5f : Kind == Weather.Kind.Storm ? 2.1f : Kind == Weather.Kind.Rain ? 1.8f : Kind == Weather.Kind.Snow ? 1.9f : Kind == Weather.Kind.Cloudy ? 1.15f : 1f;
            // Neblina de madrugada: aparece antes de o sol nascer e some com ele, quando o tempo passa sozinho.
            if (Application.isPlaying && map != null && Hour == 0 && (Kind == Weather.Kind.Clear || Kind == Weather.Kind.Cloudy)) { float m = Mathf.Repeat(Moment + 0.12f, 1f); extra *= 1f + 1.1f * Noise.SmoothStep(0.02f, 0.10f, m) * (1f - Noise.SmoothStep(0.15f, 0.25f, m)); }
            float passed = Mathf.Min(Time.unscaledTime - pushed, 0.5f);
            pushed = Time.unscaledTime;
            thick = Application.isPlaying ? Mathf.Lerp(thick, extra, 1f - Mathf.Exp(-passed / (Fade > 5f ? 9f : 1.7f))) : extra;
            Color fog = l.Fog * dust + new Color(0.30f, 0.33f, 0.42f) * (bolt * 0.5f), near = l.Near * dust;
            Shader.SetGlobalVector(NevoaCor, new Vector4(fog.r, fog.g, fog.b, dense * thick));
            Shader.SetGlobalVector(NevoaSolCor, new Vector4(near.r, near.g, near.b, 1f));
            // A cor da neblina depende do rumo do sol no chão; w desfaz o encurtamento de quando ele está alto.
            Shader.SetGlobalVector(NevoaSolDir, new Vector4(l.Direction.x, l.Direction.y, l.Direction.z, 1f / Mathf.Max(0.15f, Mathf.Sqrt(l.Direction.x * l.Direction.x + l.Direction.z * l.Direction.z))));
            // O disco fica onde o sol está na foto; sem isto apareciam dois sóis, um em cima do outro.
            float tall = Mathf.Asin(Mathf.Clamp(l.Direction.y, -1f, 1f)) * l.Low;
            Vector3 flat = new Vector3(l.Direction.x, 0f, l.Direction.z).normalized;
            Shader.SetGlobalVector(CeuDisco, flat * Mathf.Cos(tall) + Vector3.up * Mathf.Sin(tall));
            // Com tempo fechado a neblina fica rente ao chão e apaga também o pé do céu, na mesma cor.
            float heavy = Mathf.Clamp01((thick - 1f) / 4.5f);
            Shader.SetGlobalVector(NevoaJeito, new Vector4(Mathf.Lerp(0.0035f, 0.0120f, heavy), Mathf.Clamp01(heavy * 3f) * 0.9f, 0f, 0f));
            Shader.SetGlobalVector(CeuTinta, new Vector4(l.Sky.r + bolt * 1.6f, l.Sky.g + bolt * 1.7f, l.Sky.b + bolt * 2.1f, l.Stars));
            Shader.SetGlobalFloat(ChaoBrilho, white);
            Shader.SetGlobalVector(Noite, new Vector4(Noise.SmoothStep(0.15f, 0.85f, l.Night), level, 0f, 0f));
            if (Sky != null && Application.isPlaying)
            {
                Texture2D a = from >= 0 ? photos[from] : null, b = to >= 0 ? photos[to] : null;
                if (b != null)
                {
                    Shader.SetGlobalTexture(CeuMapa, a != null ? a : b);
                    Shader.SetGlobalTexture(CeuMapa2, b);
                }
                Shader.SetGlobalFloat(CeuPronto, b != null ? 1f : 0f);
                float k = Noise.SmoothStep(0f, 1f, mix);
                Shader.SetGlobalFloat(CeuSol, Mathf.Lerp(from < 4 ? 1f : 0f, to < 4 ? 1f : 0f, k));
                Shader.SetGlobalFloat(CeuMistura, Noise.SmoothStep(0f, 1f, mix));
                int cube = mix > 0.5f ? to : from;
                if (cube != reflected && cube >= 0)
                {
                    Cubemap c = Resources.Load<Cubemap>("Reflexo " + SkyModel.Files[cube]);
                    if (c != null) Reflection = c;
                    reflected = cube;
                }
            }
            if (Sun != null)
            {
                // O sol anda em passos de um terço de grau: girando a cada quadro, a beira das sombras ficava fervendo.
                if ((lit - l.Direction).sqrMagnitude > 3.3e-5f || sky.Fading) { lit = l.Direction; Sun.transform.rotation = Quaternion.LookRotation(-lit); }
                // Cor até 1 e o resto na intensidade.
                float power = Mathf.Max(0.001f, Mathf.Max(l.Sun.r, Mathf.Max(l.Sun.g, l.Sun.b)));
                Color light = l.Sun * (1f / power);
                light.a = 1f;
                Sun.color = light.gamma;
                Sun.intensity = power;
                RenderSettings.sun = Sun;
            }
            Color lift = new Color(0.55f, 0.60f, 0.75f) * (bolt * 1.4f);
            RenderSettings.skybox = Sky;
            RenderSettings.fog = false; // a neblina é feita nos shaders do jogo
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = (l.Up + lift).gamma;
            RenderSettings.ambientEquatorColor = (l.Side + lift * 0.7f).gamma;
            // Neve devolve quase toda a luz; terra e grama, bem menos.
            RenderSettings.ambientGroundColor = (l.Side * Mathf.Lerp(0.32f, 0.85f, white)).gamma;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = Reflection;
            RenderSettings.reflectionIntensity = Mathf.Clamp((l.Sky.r + l.Sky.g + l.Sky.b) / 3f, 0.05f, 1f);
        }

        float thick = 1f, pushed;
        Vector3 lit;
    }
}
