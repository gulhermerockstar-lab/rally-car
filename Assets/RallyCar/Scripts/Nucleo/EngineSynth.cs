using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Motor em três camadas separadas, como se ouve em um carro de verdade: o escapamento (pulsos de gás que atravessam coletor,
    /// tubo e abafador), a admissão (o ar sugado pela borboleta, que ronca quando se pisa) e a mecânica (válvulas, correia e
    /// injetores, que quase não mudam com a carga). Tudo é calculado em círculo: o fim do laço continua exatamente no começo.
    /// Todos os laços começam no mesmo ponto do ciclo, então tocados juntos eles somam em fase.
    /// </summary>
    public static class EngineSynth
    {
        const int Rate = SoundFactory.Rate;

        /// <summary>Sorteio rápido e sempre igual para a mesma semente.</summary>
        public struct Dice
        {
            uint s;
            public Dice(int seed) { s = (uint)(seed * 747796405 + 1) | 1u; Next(); Next(); }
            /// <summary>De 0 a 1.</summary>
            public float Next()
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return (s & 0xFFFFFF) / 16777216f;
            }
            /// <summary>De -1 a 1.</summary>
            public float Both() { return Next() * 2f - 1f; }
        }

        /// <summary>Número inteiro de ciclos de duas voltas, para o laço fechar sem estalo.</summary>
        static int Cycles(float rpm, float seconds) { return Mathf.Max(8, Mathf.RoundToInt(rpm / 120f * seconds)); }

        static SoundFactory.EngineLoop Wrap(float[] data, int cycles) { return new SoundFactory.EngineLoop { Data = data, Rpm = cycles * 120f * Rate / data.Length, Cycles = cycles }; }

        // ------------------------------------------------------------ escapamento
        /// <param name="load">0 = sem acelerador (surdo, borbulhando); 1 = carga total (aberto e rasgado).</param>
        public static SoundFactory.EngineLoop Exhaust(CarSpec spec, float rpm, float load)
        {
            int cycles = Cycles(rpm, 1.25f), n = Mathf.RoundToInt(cycles * 120f / rpm * Rate), fires = cycles * spec.Cylinders;
            float perDegree = n / (cycles * 720f), revs = rpm / spec.Redline;
            float[] left = new float[n], right = new float[n], a = new float[n], b = new float[n];
            Dice dice = new Dice(611);
            float rise = Mathf.Lerp(15f, 6.5f, load), fall = Mathf.Lerp(30f, 42f, load), hiss = Mathf.Lerp(0.10f, 0.42f, load) * (1f + spec.Loud * 0.7f);
            float hissLow = 0f;
            for (int f = 0; f < fires; f++)
            {
                int c = f % spec.Cylinders;
                // V8 de virabrequim cruzado: as queimas não se alternam entre os lados, e é daí que vem o borbulhar.
                bool second = spec.Cylinders == 8 ? c == 1 || c == 2 || c == 4 || c == 7 : spec.Cylinders >= 6 && c % 2 == 1;
                float[] bank = second ? right : left;
                float force = (1f + (Noise.Hash(c, 61) - 0.5f) * 0.75f * spec.Rough) * (1f + dice.Both() * Mathf.Lerp(0.16f, 0.07f, load));
                float at = ((f + 0.5f) / spec.Cylinders * 720f + (Noise.Hash(c, 63) - 0.5f) * 26f * spec.Rough + dice.Both() * 1.6f) * perDegree;
                int from = Mathf.CeilToInt(at), length = Mathf.Min(n, (int)(230f * perDegree));
                for (int k = 0; k < length; k++)
                {
                    float deg = (from + k - at) / perDegree;
                    // A válvula abre e o gás sai com a pressão da queima; depois o pistão empurra o resto.
                    float puff = (1f - Mathf.Exp(-deg / rise)) * Mathf.Exp(-deg / fall), push = deg < 180f ? Mathf.Sin(deg * 0.0174533f) * 0.16f : 0f;
                    float w = dice.Both();
                    hissLow += (w - hissLow) * 0.48f;
                    int i = from + k;
                    while (i >= n) i -= n;
                    bank[i] += force * (puff * (1f + hissLow * hiss) + push);
                }
            }
            // Coletor: tubo curto que devolve parte da onda. Cada lado tem um comprimento um pouco diferente.
            float size = spec.Depth;
            Pipe(left, a, 0.0031f * size, -0.46f, 0.50f);
            Pipe(right, b, 0.0036f * size, -0.46f, 0.50f);
            for (int i = 0; i < n; i++) a[i] += b[i == 0 ? n - 1 : i - 1] * 0.86f;
            // Tubo até a traseira: longo, com as ressonâncias que dão corpo ao ronco.
            Pipe(a, b, 0.0104f * size, -0.52f, Mathf.Lerp(0.26f, 0.46f, load) + 0.08f * spec.Loud);
            // Na ponta do cano só a variação da pressão vira som; um pouco do sopro passa direto.
            float last = b[n - 1], open = Mathf.Lerp(0.30f, 1f, load);
            for (int i = 0; i < n; i++) { float x = b[i]; a[i] = (x - last) * (2.6f + 1.7f * open) + x * 0.40f; last = x; }
            // Abafador: some com o agudo; um escapamento de corrida quase não abafa.
            for (int i = 0; i < n; i++) b[i] = a[i] * Mathf.Lerp(0.55f, 0.85f, load);
            SoundFactory.Resonate(a, b, 118f / size, 1.6f, 0.34f);
            SoundFactory.Resonate(a, b, 290f / size, 1.9f, 0.30f);
            SoundFactory.Resonate(a, b, 640f / size, 2.0f, 0.17f * open);
            SoundFactory.Resonate(a, b, 1450f, 2.0f, 0.16f * open * (1f + spec.Loud));
            SoundFactory.Resonate(a, b, 2900f, 1.6f, 0.10f * open * (0.4f + 1.4f * spec.Loud));
            Low(b, Mathf.Lerp(900f, 2900f, load) * (1f + 0.9f * spec.Loud) * (0.75f + 0.45f * revs));
            High(b, 34f);
            // Saturação leve: o rasgado de quem está com o pé embaixo, sem achatar a onda.
            float scale = SoundFactory.Drive(b, Mathf.Lerp(0.20f, 0.42f, load) * (1f + 0.5f * spec.Loud));
            for (int i = 0; i < n; i++) { float x = b[i] * scale; b[i] = x / Mathf.Sqrt(1f + x * x); }
            return Wrap(Even(b, 0.24f), cycles);
        }

        // ------------------------------------------------------------ admissão
        /// <summary>Ar entrando: cada cilindro puxa um gole, e a caixa do filtro ronca por volta de 200 Hz.</summary>
        public static SoundFactory.EngineLoop Intake(CarSpec spec, float rpm)
        {
            int cycles = Cycles(rpm, 1.0f), n = Mathf.RoundToInt(cycles * 120f / rpm * Rate), gulps = cycles * spec.Cylinders;
            float perDegree = n / (cycles * 720f);
            float[] a = new float[n], o = new float[n];
            Dice dice = new Dice(907);
            float low = 0f;
            for (int f = 0; f < gulps; f++)
            {
                int c = f % spec.Cylinders, from = Mathf.RoundToInt(((f + 0.25f) / spec.Cylinders * 720f + (Noise.Hash(c, 65) - 0.5f) * 14f * spec.Rough) * perDegree), length = (int)(225f * perDegree);
                float force = 1f + (Noise.Hash(c, 66) - 0.5f) * 0.4f * spec.Rough;
                for (int k = 0; k < length; k++)
                {
                    float t = (float)k / length, pull = Mathf.Sin(t * Mathf.PI);
                    low += (dice.Both() - low) * 0.6f;
                    a[(from + k) % n] -= force * pull * pull * (1f + low * 0.85f);
                }
            }
            High(a, 90f);
            for (int i = 0; i < n; i++) o[i] = a[i] * 0.12f;
            float size = spec.Depth;
            SoundFactory.Resonate(a, o, 205f / size, 2.4f, 0.55f);
            SoundFactory.Resonate(a, o, 430f / size, 3.0f, 0.60f);
            SoundFactory.Resonate(a, o, 890f / size, 3.0f, 0.70f);
            SoundFactory.Resonate(a, o, 1900f, 2.2f, 0.55f);
            return Wrap(Even(o, 0.22f), cycles);
        }

        // ------------------------------------------------------------ mecânica
        /// <summary>Tique das válvulas, injetores e o zunido da correia: o que se ouve com o capô aberto ou dentro do carro.</summary>
        public static SoundFactory.EngineLoop Mechanical(CarSpec spec, float rpm)
        {
            int cycles = Cycles(rpm, 1.1f), n = Mathf.RoundToInt(cycles * 120f / rpm * Rate), ticks = cycles * spec.Cylinders * 2;
            float[] a = new float[n], o = new float[n];
            Dice dice = new Dice(313);
            for (int f = 0; f < ticks; f++)
            {
                int c = f % (spec.Cylinders * 2), at = Mathf.RoundToInt((f + 0.3f + (Noise.Hash(c, 67) - 0.5f) * 0.3f) * n / ticks);
                float force = (c % 2 == 0 ? 1f : 0.62f) * (0.7f + 0.6f * Noise.Hash(c, 68)) * (0.85f + 0.3f * dice.Next());
                for (int k = 0; k < 90; k++) a[(at + k) % n] += force * dice.Both() * Mathf.Exp(-k * 0.075f);
            }
            for (int i = 0; i < n; i++) o[i] = a[i] * 0.10f;
            SoundFactory.Resonate(a, o, 760f, 3.5f, 0.40f);
            SoundFactory.Resonate(a, o, 1850f, 4.5f, 0.45f);
            SoundFactory.Resonate(a, o, 3300f, 4.5f, 0.35f);
            SoundFactory.Resonate(a, o, 5200f, 3.0f, 0.20f);
            // Correia e engrenagem do comando: múltiplos inteiros do ciclo, para o laço fechar.
            float turn = 6.2831853f * cycles / n, hum = SoundFactory.Drive(o, 1f) > 0f ? 0.55f / SoundFactory.Drive(o, 1f) : 0f;
            for (int i = 0; i < n; i++)
                o[i] += hum * (0.50f * Mathf.Sin(turn * 2f * i) + 0.35f * Mathf.Sin(turn * 46f * i) + 0.24f * Mathf.Sin(turn * 69f * i + 0.6f * Mathf.Sin(turn * i)) + 0.16f * Mathf.Sin(turn * 92f * i));
            return Wrap(Even(o, 0.20f), cycles);
        }

        // ------------------------------------------------------------ ferramentas em círculo
        /// <summary>Tubo: o som vai até a ponta e volta invertido e mais surdo, várias vezes. "delay" é o tempo de ida e volta.</summary>
        static void Pipe(float[] x, float[] y, float delay, float back, float soft)
        {
            int n = x.Length, d = Mathf.Clamp(Mathf.RoundToInt(delay * Rate), 1, n - 1);
            float low = 0f;
            System.Array.Copy(x, y, n);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < n; i++)
                {
                    low += (y[i >= d ? i - d : i - d + n] - low) * soft;
                    y[i] = x[i] + back * low;
                }
        }

        /// <summary>Passa-baixas de dois polos, em círculo.</summary>
        public static void Low(float[] a, float hertz)
        {
            float k = 1f - Mathf.Exp(-6.2831853f * hertz / Rate), l1 = 0f, l2 = 0f;
            int n = a.Length, warm = Mathf.Min(n, (int)(Rate * 4f / hertz) + 8);
            for (int i = n - warm; i < n; i++) { l1 += (a[i] - l1) * k; l2 += (l1 - l2) * k; }
            for (int i = 0; i < n; i++) { l1 += (a[i] - l1) * k; l2 += (l1 - l2) * k; a[i] = l2; }
        }

        /// <summary>Passa-altas de um polo, em círculo.</summary>
        public static void High(float[] a, float hertz)
        {
            float k = 1f - Mathf.Exp(-6.2831853f * hertz / Rate), l = 0f;
            int n = a.Length, warm = Mathf.Min(n, (int)(Rate * 4f / hertz) + 8);
            for (int i = n - warm; i < n; i++) l += (a[i] - l) * k;
            for (int i = 0; i < n; i++) { l += (a[i] - l) * k; a[i] -= l; }
        }

        /// <summary>
        /// Iguala o volume que se ouve, e não o da onda: o grave pesa menos, como no ouvido e no alto-falante do celular.
        /// O pico nunca passa de 0,92.
        /// </summary>
        public static float[] Even(float[] a, float level)
        {
            int n = a.Length;
            float mean = 0f, peak = 1e-6f, sum = 0f, l = 0f, k = 1f - Mathf.Exp(-6.2831853f * 160f / Rate);
            for (int i = 0; i < n; i++) mean += a[i];
            mean /= n;
            for (int i = 0; i < n; i++)
            {
                a[i] -= mean;
                peak = Mathf.Max(peak, Mathf.Abs(a[i]));
                l += (a[i] - l) * k;
                float heard = a[i] - 0.72f * l;
                sum += heard * heard;
            }
            float gain = Mathf.Min(level / Mathf.Sqrt(Mathf.Max(sum / n, 1e-9f)), 0.92f / peak);
            for (int i = 0; i < n; i++) a[i] *= gain;
            return a;
        }
    }
}
