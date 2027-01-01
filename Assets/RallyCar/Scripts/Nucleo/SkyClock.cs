using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// A passagem do tempo no céu. O dia anda sem saltos: a manhã vira dia aos poucos, o sol se põe e a lua aparece depois. Diz quais são as
    /// duas fotos do céu de agora, quanto de cada uma, e a luz que combina com elas.
    /// </summary>
    public class SkyClock
    {
        /// <summary>Um dia inteiro na opção em que o tempo passa sozinho, em segundos.</summary>
        public const float Day = 1200f;

        // Fração do dia em que cada troca começa e termina: manhã > dia > entardecer > noite > manhã.
        static readonly float[] Begin = { 0.08f, 0.44f, 0.615f, 0.89f }, End = { 0.20f, 0.56f, 0.705f, 0.985f };
        /// <summary>Meio de cada hora, para começar por ela.</summary>
        static readonly float[] Middle = { 0.03f, 0.30f, 0.585f, 0.78f };

        /// <summary>Em que momento do dia fica uma hora fixa (1 manhã, 2 dia, 3 entardecer, 4 noite).</summary>
        public static float At(int hour) { return Middle[Mathf.Clamp(hour, 1, 4) - 1]; }

        /// <summary>As duas horas entre as quais o dia está, e quanto já passou de uma para a outra.</summary>
        public static void Hours(float time, out int first, out int second, out float blend)
        {
            time = Mathf.Repeat(time, 1f);
            for (int i = 0; i < 4; i++)
            {
                if (time < Begin[i]) { first = second = i + 1; blend = 0f; return; }
                if (time < End[i]) { first = i + 1; second = i == 3 ? 1 : i + 2; blend = (time - Begin[i]) / (End[i] - Begin[i]); return; }
            }
            first = second = 1;
            blend = 0f;
        }

        /// <summary>Luz entre duas horas. Entre o sol e a lua um some no horizonte antes de o outro aparecer: nunca atravessa o céu aceso.</summary>
        public static SkyModel.Look Between(int sky1, int hour1, int sky2, int hour2, float t)
        {
            SkyModel.Look a = SkyModel.Of(sky1, hour1);
            if (hour1 == hour2 && sky1 == sky2 || t <= 0f) return a;
            SkyModel.Look b = SkyModel.Of(sky2, hour2);
            if (t >= 1f) return b;
            SkyModel.Look l = SkyModel.Mix(a, b, Noise.SmoothStep(0f, 1f, t));
            if (a.Night == b.Night) return l;
            bool first = t < 0.5f;
            SkyModel.Look lit = first ? a : b;
            l.Low = lit.Low;
            float there = first ? 1f - t * 2f : t * 2f - 1f;
            Vector3 flat = new Vector3(lit.Direction.x, 0f, lit.Direction.z).normalized;
            // O sol desce até quase o horizonte; a lua só acende onde já está.
            l.Direction = lit.Night > 0.5f ? lit.Direction : Vector3.Slerp(flat * 0.999f + Vector3.up * 0.045f, lit.Direction, Noise.SmoothStep(0f, 1f, there)).normalized;
            l.Sun = lit.Sun * Noise.SmoothStep(0f, 1f, there);
            if (lit.Night < 0.5f) { l.Sun.g *= 0.72f + 0.28f * there; l.Sun.b *= 0.5f + 0.5f * there; }
            return l;
        }

        /// <summary>Fotos de agora (posições em SkyModel.Files) e quanto da segunda aparece.</summary>
        public int From { get; private set; }
        public int To { get; private set; }
        public float Mix { get; private set; }
        public SkyModel.Look Now { get; private set; }
        /// <summary>Céu que ainda precisa chegar para a troca começar; -1 = nenhum.</summary>
        public int Missing { get; private set; }
        /// <summary>Trocando de céu por causa do clima ou de uma escolha no menu.</summary>
        public bool Fading { get { return ease < 1f; } }

        float ease = 1f, pace = 2.5f;
        SkyModel.Look last;
        int goal1 = -1, goal2, tone1, tone2;

        /// <summary>Céu de uma hora com um clima: o da hora, nublado (4) ou de tempestade (5).</summary>
        public static int SkyOf(int hour, int cover) { return cover > 0 ? cover : hour - 1; }

        /// <summary>Vai direto para um céu, sem transição.</summary>
        public void Jump(float time, int fixedHour, int cover)
        {
            float k;
            Aim(time, fixedHour, cover, out k);
            goal1 = SkyOf(tone1, cover);
            goal2 = SkyOf(tone2, cover);
            From = goal1;
            To = goal2;
            Mix = goal1 == goal2 ? 1f : k;
            ease = 1f;
            Missing = -1;
            Now = Between(goal1, tone1, goal2, tone2, k);
        }

        void Aim(float time, int fixedHour, int cover, out float k)
        {
            if (fixedHour > 0) { tone1 = tone2 = fixedHour; k = 0f; }
            else Hours(time, out tone1, out tone2, out k);
        }

        /// <param name="time">Momento do dia, de 0 a 1; só vale com fixedHour igual a zero.</param>
        /// <param name="cover">0 = céu aberto, 4 = nublado, 5 = tempestade.</param>
        /// <param name="have">Fotos que já chegaram (ou que não vão chegar).</param>
        /// <param name="fade">Segundos de uma troca de céu por causa do clima.</param>
        public void Step(float time, int fixedHour, int cover, bool[] have, float fade, float dt)
        {
            float k;
            int was1 = tone1, was2 = tone2;
            float before = ease;
            Aim(time, fixedHour, cover, out k);
            int g1 = SkyOf(tone1, cover), g2 = SkyOf(tone2, cover);
            Missing = -1;

            // Saltou: outro clima, ou outra hora escolhida no menu. A passagem do tempo não conta, porque um trecho emenda no outro.
            bool follows = g1 == goal1 && g2 == goal2 || g1 == goal1 && goal1 == goal2 || g2 == goal2 && g1 == g2 || g1 == goal2 && (goal1 == goal2 || g1 == g2);
            if (tone1 != was1 && tone1 != was2) follows = false;
            if (!follows)
            {
                // Só começa quando a foto do novo céu já está aqui.
                int need = k < 0.5f ? g1 : g2;
                if (!have[need]) { Missing = need; tone1 = was1; tone2 = was2; return; }
                last = Now;
                ease = 0f;
                pace = fade;
            }
            goal1 = g1;
            goal2 = g2;
            ease = Mathf.Min(1f, ease + dt / Mathf.Max(0.1f, pace));
            SkyModel.Look look = Between(g1, tone1, g2, tone2, k);
            Now = ease < 1f ? SkyModel.Mix(last, look, Noise.SmoothStep(0f, 1f, ease)) : look;

            // As fotos: só duas de cada vez. Quem está no meio de uma troca e precisa de uma terceira termina esta primeiro.
            float rate = dt / Mathf.Max(0.1f, ease < 1f || before < 1f ? pace : 4f);
            int want = g1 == g2 || k < 0.5f ? g1 : g2;
            if (g1 != g2 && (From == g1 && To == g2))
            {
                if (!have[g2]) { Missing = g2; return; }
                Mix = Mathf.MoveTowards(Mix, k, rate);
                return;
            }
            if (Mix >= 1f || From == To) Settle(To); else if (Mix <= 0f && To != want) Settle(From);
            if (From == To)
            {
                if (g1 != g2 && To == g1) { if (have[g2]) { To = g2; Mix = 0f; } else Missing = g2; }
                else if (g1 != g2 && To == g2) { From = g1; Mix = 1f; }
                else if (To != want) { if (have[want]) { To = want; Mix = 0f; } else Missing = want; }
                return;
            }
            // Meio do caminho: segue para o lado que serve, ou para o mais perto.
            bool up = To == want || From != want && Mix >= 0.5f;
            float quick = From == want || To == want ? rate : dt / 1.6f;
            Mix = Mathf.MoveTowards(Mix, up ? 1f : 0f, quick);
        }

        void Settle(int sky) { From = To = sky; Mix = 1f; }
    }
}
