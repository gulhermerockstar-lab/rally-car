using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Sons do contato com o chão e das batidas. Cada piso tem o seu timbre: o asfalto ronca e canta, a terra joga pedra,
    /// a neve range, a lama e a areia chiam grave e o gelo raspa.
    /// </summary>
    public static class RoadSounds
    {
        const int Rate = SoundFactory.Rate;

        /// <summary>Grupos de piso solto com som próprio.</summary>
        public enum Loose { Gravel, Snow, Soft, Ice }
        public static readonly int LooseKinds = 4;

        public static Loose KindOf(Surface s)
        {
            switch (s)
            {
                case Surface.Ice: return Loose.Ice;
                case Surface.PackedSnow: case Surface.DeepSnow: return Loose.Snow;
                case Surface.Mud: case Surface.Sand: case Surface.Grass: return Loose.Soft;
                default: return Loose.Gravel;
            }
        }

        /// <summary>Material de uma batida.</summary>
        public enum Hit { Light, Metal, Heavy, Wood, Ground }
        public static readonly int Hits = 5;

        /// <summary>Filtro ressonante de dois polos usado amostra a amostra.</summary>
        struct Ring
        {
            float a1, a2, g, y1, y2;
            public Ring(float hertz, float decay)
            {
                // "decay": segundos até cair a um terço.
                float r = Mathf.Exp(-1f / (decay * Rate)), w = 6.2831853f * hertz / Rate;
                a1 = 2f * r * Mathf.Cos(w);
                a2 = -r * r;
                g = (1f - r) * 2f * Mathf.Sin(w) * 4f; // mesma força em qualquer frequência
                y1 = y2 = 0f;
            }
            public float Step(float x)
            {
                float y = x * g + a1 * y1 + a2 * y2;
                y2 = y1;
                y1 = y;
                return y;
            }
        }

        static float[] Finish(float[] a, int n, int fade, float level) { return EngineSynth.Even(SoundFactory.Loop(a, n, fade), level); }

        // ------------------------------------------------------------ rodando
        /// <summary>Borracha no asfalto seco: ronco grave e largo, com o batido dos gomos do pneu.</summary>
        public static float[] Asphalt()
        {
            int n = Rate * 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(21);
            Ring body = new Ring(165f, 0.006f), tread = new Ring(620f, 0.0022f);
            float low = 0f, drift = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                low += (w - low) * 0.16f;
                drift += (dice.Both() - drift) * 0.0006f;
                a[i] = body.Step(low) * 2.2f + tread.Step(w) * 1.1f * (1f + drift * 14f) + low * 0.25f;
            }
            return Finish(a, n, fade, 0.16f);
        }

        /// <summary>Asfalto molhado: a água arrancada pelo pneu chia agudo atrás do carro.</summary>
        public static float[] WetRoad()
        {
            int n = Rate * 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(22);
            float l1 = 0f, l2 = 0f, swell = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                l1 += (w - l1) * 0.62f;
                l2 += (l1 - l2) * 0.20f;
                swell += (dice.Both() - swell) * 0.002f;
                a[i] = (l1 - l2) * (1f + swell * 7f) + l2 * 0.35f;
            }
            return Finish(a, n, fade, 0.16f);
        }

        /// <summary>Rodando em piso solto.</summary>
        public static float[] Rolling(Loose kind) { return Ground(kind, false); }
        /// <summary>Derrapando em piso solto: mais grãos, mais agudo e mais cheio.</summary>
        public static float[] Sliding(Loose kind) { return Ground(kind, true); }

        static float[] Ground(Loose kind, bool slide)
        {
            int n = Rate * 5 / 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(40 + (int)kind * 2 + (slide ? 1 : 0));
            float low = 0f, deep = 0f, hit = 0f, swell = 0f;
            Ring r1, r2, r3;
            float chance, grain, hiss, rumble, soft;
            switch (kind)
            {
                case Loose.Gravel: // pedras batendo no assoalho e na caixa de roda
                    r1 = new Ring(980f, 0.0035f); r2 = new Ring(2350f, 0.0022f); r3 = new Ring(310f, 0.006f);
                    chance = slide ? 0.030f : 0.010f; grain = slide ? 1.5f : 1.7f; hiss = slide ? 0.42f : 0.20f; rumble = 0.95f; soft = 0.34f;
                    break;
                case Loose.Snow: // neve apertada range em grãos finos
                    r1 = new Ring(740f, 0.0030f); r2 = new Ring(1500f, 0.0016f); r3 = new Ring(240f, 0.005f);
                    chance = slide ? 0.045f : 0.020f; grain = slide ? 0.55f : 0.70f; hiss = slide ? 0.60f : 0.34f; rumble = 0.55f; soft = slide ? 0.30f : 0.20f;
                    break;
                case Loose.Soft: // lama, areia e mato: chiado grave e tapas molhados
                    r1 = new Ring(420f, 0.0060f); r2 = new Ring(900f, 0.0030f); r3 = new Ring(150f, 0.010f);
                    chance = slide ? 0.006f : 0.0025f; grain = slide ? 1.7f : 1.5f; hiss = slide ? 0.60f : 0.40f; rumble = 0.95f; soft = slide ? 0.22f : 0.14f;
                    break;
                default: // gelo: raspado fino, quase sem grave
                    r1 = new Ring(1900f, 0.0060f); r2 = new Ring(3250f, 0.0045f); r3 = new Ring(880f, 0.0040f);
                    chance = slide ? 0.020f : 0.006f; grain = slide ? 1.0f : 0.6f; hiss = slide ? 0.50f : 0.26f; rumble = 0.16f; soft = 0.48f;
                    break;
            }
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                low += (w - low) * soft;
                deep += (low - deep) * 0.035f;
                swell += (dice.Both() - swell) * 0.0016f;
                hit = dice.Next() < chance ? (0.25f + dice.Next() * dice.Next()) * (w < 0f ? -3f : 3f) : 0f;
                a[i] = (r1.Step(hit + w * 0.05f) + r2.Step(hit) * 0.8f + r3.Step(hit)) * grain * 2.4f + (low - deep) * hiss * (1f + swell * 7f) + deep * rumble;
            }
            return Finish(a, n, fade, 0.17f);
        }

        /// <summary>
        /// Pneu cantando no asfalto: a borracha gruda e solta centenas de vezes por segundo. Duas rodas um pouco desafinadas,
        /// com o tom tremendo sozinho; sem isso pareceria um apito.
        /// </summary>
        public static float[] Squeal()
        {
            int n = Rate * 5 / 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(77);
            float p1 = 0f, p2 = 0f, slow = 0f, fast = 0f, grip = 0f, air = 0f, air2 = 0f;
            Ring body = new Ring(1180f, 0.0016f), edge = new Ring(2500f, 0.0009f);
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                slow += (dice.Both() - slow) * 0.0007f;
                fast += (dice.Both() - fast) * 0.010f;
                grip += (dice.Both() - grip) * 0.0035f;
                float bend = 1f + slow * 2.6f + fast * 0.22f;
                p1 += 705f * bend / Rate; p1 -= (int)p1;
                p2 += 838f * (1f + slow * 1.7f - fast * 0.28f) / Rate; p2 -= (int)p2;
                // Dente arredondado: prende devagar, solta de repente.
                float s1 = p1 < 0.82f ? p1 * 2.44f - 1f : 1f - (p1 - 0.82f) * 11.1f, s2 = p2 < 0.78f ? p2 * 2.56f - 1f : 1f - (p2 - 0.78f) * 9.1f;
                air += (w - air) * 0.5f;
                air2 += (air - air2) * 0.15f;
                float x = s1 * (0.60f + grip * 5f) + s2 * (0.42f - grip * 5f) + (air - air2) * 0.55f;
                a[i] = body.Step(x) * 3.2f + edge.Step(x) * 1.3f + x * 0.10f;
            }
            return Finish(a, n, fade, 0.19f);
        }

        /// <summary>Metal arrastando: cubo de roda no chão ou lataria na mureta.</summary>
        public static float[] Scrape()
        {
            int n = Rate * 2, fade = Rate / 4;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(91);
            Ring r1 = new Ring(640f, 0.010f), r2 = new Ring(1710f, 0.008f), r3 = new Ring(3120f, 0.006f), r4 = new Ring(4470f, 0.004f);
            float rough = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both();
                rough += (dice.Both() - rough) * 0.012f;
                float x = w * Mathf.Abs(rough) * 9f + (dice.Next() < 0.004f ? w * 5f : 0f);
                a[i] = r1.Step(x) + r2.Step(x) * 1.2f + r3.Step(x) + r4.Step(x) * 0.7f + x * 0.05f;
            }
            return Finish(a, n, fade, 0.18f);
        }

        // ------------------------------------------------------------ chuva na lataria
        /// <summary>Gotas no teto: cada uma é uma batidinha seca na chapa, e a chapa inteira responde grave.</summary>
        public static float[] Roof()
        {
            int n = Rate * 3, fade = Rate / 3;
            float[] a = new float[n + fade];
            EngineSynth.Dice dice = new EngineSynth.Dice(133);
            Ring r1 = new Ring(540f, 0.0070f), r2 = new Ring(1240f, 0.0045f), r3 = new Ring(2680f, 0.0020f), sheet = new Ring(185f, 0.014f);
            float low = 0f;
            for (int i = 0; i < a.Length; i++)
            {
                float w = dice.Both(), luck = dice.Next(), x = 0f;
                if (luck < 0.011f) { float size = dice.Next(); x = (0.15f + size * size * size * 1.6f) * (w < 0f ? -4f : 4f); }
                low += (w - low) * 0.30f;
                a[i] = r1.Step(x) + r2.Step(x) * 1.1f + r3.Step(x) * 0.9f + sheet.Step(x * 1.2f + low * 0.06f) + low * 0.030f;
            }
            return Finish(a, n, fade, 0.14f);
        }

        // ------------------------------------------------------------ pancadas
        /// <summary>Suspensão no fim do curso: soco grave no assoalho e o chocalho das peças.</summary>
        public static float[] Thump()
        {
            int n = Rate * 32 / 100;
            float[] a = new float[n];
            EngineSynth.Dice dice = new EngineSynth.Dice(150);
            Ring r1 = new Ring(310f, 0.020f), r2 = new Ring(1420f, 0.006f);
            float low = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = dice.Both();
                low += (w - low) * 0.10f;
                float blow = Mathf.Sin(6.2832f * (72f * t + 2.1f * (1f - Mathf.Exp(-t * 40f)))) * Mathf.Exp(-t * 19f) * Mathf.Clamp01(t * 500f);
                float rattle = (t > 0.018f && t < 0.12f && dice.Next() < 0.012f ? w * 4f : 0f) + (i < 30 ? w * 1.4f : 0f);
                a[i] = (blow * 1.2f + low * Mathf.Exp(-t * 26f) * 1.1f + r1.Step(rattle) * 1.4f + r2.Step(rattle) * 0.5f) * Mathf.Clamp01((n - i) / 400f);
            }
            return SoundFactory.Normalize(a, 0.9f);
        }

        /// <summary>Batida por material e tamanho. "take" muda os detalhes, para duas pancadas seguidas não soarem iguais.</summary>
        public static float[] Crash(Hit kind, int take)
        {
            float seconds = kind == Hit.Light ? 0.28f : kind == Hit.Metal ? 0.75f : kind == Hit.Heavy ? 1.35f : kind == Hit.Wood ? 0.5f : 0.42f;
            int n = (int)(Rate * seconds);
            float[] a = new float[n];
            EngineSynth.Dice dice = new EngineSynth.Dice(200 + (int)kind * 10 + take);
            float tune = 0.9f + 0.2f * dice.Next();
            // Modos da chapa: nenhum é múltiplo do outro, e é isso que soa como lata, e não como sino.
            Ring m1 = new Ring(212f * tune, 0.030f), m2 = new Ring(487f * tune, 0.024f), m3 = new Ring(933f * tune, 0.020f), m4 = new Ring(1718f * tune, 0.014f), m5 = new Ring(2890f * tune, 0.010f);
            Ring g1 = new Ring(4300f * tune, 0.016f), g2 = new Ring(6150f * tune, 0.012f), w1 = new Ring(410f * tune, 0.007f), w2 = new Ring(1080f * tune, 0.004f);
            float low = 0f, deep = 0f, crush = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate, w = dice.Both(), x = 0f, o = 0f;
                low += (w - low) * 0.22f;
                deep += (w - deep) * 0.04f;
                // A lata dobrando: muitos estalos que vão rareando.
                float busy = kind == Hit.Heavy ? 0.16f * Mathf.Exp(-t * 6.5f) : kind == Hit.Metal ? 0.13f * Mathf.Exp(-t * 11f) : kind == Hit.Wood ? 0.16f * Mathf.Exp(-t * 20f) : 0.10f * Mathf.Exp(-t * 30f);
                if (dice.Next() < busy) crush = (0.3f + dice.Next()) * (w < 0f ? -1f : 1f);
                x = crush * 3f + (t < 0.004f ? w * 4f : 0f);
                crush *= 0.55f;
                switch (kind)
                {
                    case Hit.Light:
                        o = m2.Step(x) * 0.9f + m3.Step(x) + w2.Step(x) * 1.2f + low * Mathf.Exp(-t * 45f) * 0.9f;
                        break;
                    case Hit.Metal:
                        o = m1.Step(x) * 1.3f + m2.Step(x) + m3.Step(x) + m4.Step(x) * 0.8f + m5.Step(x) * 0.6f
                            + Mathf.Sin(6.2832f * (78f * t + 1.6f * (1f - Mathf.Exp(-t * 30f)))) * Mathf.Exp(-t * 17f) * 1.3f + low * Mathf.Exp(-t * 15f) * 0.9f;
                        break;
                    case Hit.Heavy:
                        // Vidro estoura logo depois do choque e cai em cacos.
                        float glass = t > 0.05f && dice.Next() < 0.05f * Mathf.Exp(-(t - 0.05f) * 3.6f) ? w * 3.4f : 0f;
                        o = m1.Step(x) * 1.5f + m2.Step(x) * 1.2f + m3.Step(x) + m4.Step(x) * 0.7f + m5.Step(x) * 0.5f + g1.Step(glass) * 0.8f + g2.Step(glass) * 0.9f
                            + Mathf.Sin(6.2832f * (47f * t + 2.2f * (1f - Mathf.Exp(-t * 22f)))) * Mathf.Exp(-t * 8f) * 2.0f + deep * Mathf.Exp(-t * 6f) * 3.2f + low * Mathf.Exp(-t * 10f) * 1.2f;
                        break;
                    case Hit.Wood:
                        o = w1.Step(x) * 2.4f + w2.Step(x) * 2f + low * Mathf.Exp(-t * 24f) * 1.1f + Mathf.Sin(6.2832f * 96f * t) * Mathf.Exp(-t * 26f) * 0.9f;
                        break;
                    default:
                        o = Mathf.Sin(6.2832f * (56f * t + 1.8f * (1f - Mathf.Exp(-t * 26f)))) * Mathf.Exp(-t * 13f) * 1.5f + low * Mathf.Exp(-t * 13f) * 1.3f + deep * Mathf.Exp(-t * 9f) * 2f;
                        break;
                }
                a[i] = SoundFactory.Shape(o * 1.3f) * Mathf.Clamp01((n - i) / 500f);
            }
            return SoundFactory.Normalize(a, 0.95f);
        }
    }
}
