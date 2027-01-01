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
                            CeuMapa = Shader.PropertyToID("_CeuMapa"), CeuMapa2 = Shader.PropertyToID("_CeuMapa2"), CeuMistura = Shader.PropertyToID("_CeuMistura"), CeuPronto = Shader.PropertyToID("_CeuPronto"), CeuSol = Shader.PropertyToID("_CeuSol");

        /// <summary>Quanto é noite agora, de 0 a 1.</summary>
        public float Night { get; private set; }
        /// <summary>Hora escolhida nas opções: 0 = a do mapa (no mundo aberto o tempo passa), 1 manhã, 2 dia, 3 entardecer, 4 noite.</summary>
        public int Clock;
        /// <summary>Clima de agora, que escolhe entre o céu da hora e um fechado. Quem decide é Weather.</summary>
        public Weather.Kind Kind;
        /// <summary>Clarão de um raio, de 0 a 1.</summary>
        public float Flash;
        /// <summary>A direção do sol mudou: as sombras prontas do cenário precisam ser refeitas.</summary>
        public event System.Action SunMoved;

        MapInfo map;
        readonly Texture2D[] photos = new Texture2D[6];
        readonly bool[] asked = new bool[6];
        int from = -1, to = -1, tintHour;
        float mix = 1f, fade = 2.5f, next, white = 1f, dense = 0.00125f, level;
        float[] share;
        Color dust = Color.white;
        SkyModel.Look now;
        bool ready;

        void OnEnable() { if (!Application.isPlaying) { Jump(3, 3); Push(); } }

        void OnDestroy() { if (Application.isPlaying) foreach (Texture2D t in photos) if (t != null) Destroy(t); }

        /// <summary>Dia de 16 minutos. Vem do relógio mundial: quem está na mesma sala vê a mesma hora.</summary>
        const double Day = 960.0;

        int Hour()
        {
            if (Clock > 0) return Clock;
            if (!map.Cycle) return map.Hour;
            float t = (float)((System.DateTime.UtcNow - new System.DateTime(2024, 1, 1)).TotalSeconds % Day / Day);
            return t < 0.14f ? 1 : t < 0.50f ? 2 : t < 0.66f ? 3 : t < 0.94f ? 4 : 1;
        }

        /// <summary>Céu da hora com o clima de agora.</summary>
        int Wanted(int hour)
        {
            switch (Kind)
            {
                case Weather.Kind.Rain: case Weather.Kind.Storm: return 5;
                case Weather.Kind.Cloudy: case Weather.Kind.Fog: case Weather.Kind.Snow: return 4;
                default: return hour - 1;
            }
        }

        /// <summary>Antes de construir o mapa: a sombra pronta usa a direção do sol da hora escolhida.</summary>
        public void Prepare(MapInfo info, Weather.Kind kind)
        {
            map = info;
            Kind = kind;
            int hour = Hour();
            Jump(Wanted(hour), hour);
            SkyModel.SunDirection = now.Direction;
        }

        void Jump(int sky, int hour) { from = to = sky; tintHour = hour; mix = 1f; ready = true; now = SkyModel.Of(sky, hour); }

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
            int hour = Hour(), want = Wanted(hour);
            bool moving = mix < 1f || Flash > 0f;
            if (mix >= 1f && (want != to || hour != tintHour))
            {
                Ask(want);
                if (photos[want] != null || asked[want] && failed)
                {
                    from = to;
                    to = want;
                    last = now;
                    tintHour = hour;
                    mix = 0f;
                    fade = Clock == 0 && map.Cycle ? 9f : 2.5f;
                }
            }
            else Ask(to);
            if (mix < 1f)
            {
                mix = Mathf.Min(1f, mix + Time.unscaledDeltaTime / fade);
                float k = Noise.SmoothStep(0f, 1f, mix);
                now = SkyModel.Mix(last, SkyModel.Of(to, tintHour), k);
                if (mix >= 1f && Vector3.Angle(now.Direction, SkyModel.SunDirection) > 2f)
                {
                    SkyModel.SunDirection = now.Direction;
                    if (SunMoved != null) SunMoved();
                }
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

        SkyModel.Look last;
        bool failed;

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
            failed = true; // sem a foto fica o céu desenhado por fórmula, com as luzes certas
        }

        /// <summary>Espera a foto do céu atual por alguns segundos, atrás da tela de carregamento.</summary>
        public IEnumerator Wait()
        {
            Ask(to);
            for (float t = 0f; t < 6f && photos[to] == null && !failed; t += Time.unscaledDeltaTime) yield return null;
            // Só duas fotos ficam na memória.
            for (int i = 0; i < photos.Length; i++)
                if (i != to && i != from && photos[i] != null) { Destroy(photos[i]); photos[i] = null; asked[i] = false; }
        }

        int reflected = -1;

        /// <summary>Entrega tudo para a cena e para os shaders.</summary>
        void Push()
        {
            if (!ready) return;
            SkyModel.Look l = now;
            float bolt = Flash;
            Night = l.Night;
            float extra = Kind == Weather.Kind.Fog ? 5.5f : Kind == Weather.Kind.Storm ? 2.1f : Kind == Weather.Kind.Rain ? 1.8f : Kind == Weather.Kind.Snow ? 1.9f : Kind == Weather.Kind.Cloudy ? 1.15f : 1f;
            thick = Application.isPlaying ? Mathf.Lerp(thick, extra, 1f - Mathf.Exp(-(mix < 1f ? 0.02f : 0.12f) * 5f)) : extra;
            Color fog = l.Fog * dust + new Color(0.30f, 0.33f, 0.42f) * (bolt * 0.5f), near = l.Near * dust;
            Shader.SetGlobalVector(NevoaCor, new Vector4(fog.r, fog.g, fog.b, dense * thick));
            Shader.SetGlobalVector(NevoaSolCor, new Vector4(near.r, near.g, near.b, 1f));
            Shader.SetGlobalVector(NevoaSolDir, l.Direction);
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
                Sun.transform.rotation = Quaternion.LookRotation(-l.Direction);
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

        float thick = 1f;
    }
}
