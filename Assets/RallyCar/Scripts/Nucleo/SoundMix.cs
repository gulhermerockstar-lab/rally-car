using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Volumes do que não é motor, em um lugar só. Regra da mesa: acelerando, o motor está na frente; com o pé fora, em alta, o
    /// vento chega perto dele; pneu cantando se ouve sempre; e uma batida passa por cima de tudo.
    /// </summary>
    public static class SoundMix
    {
        /// <param name="air">Velocidade, de 0 a 1 (210 km/h).</param>
        public static float Wind(float air, float draft, float inside) { return (0.010f + air * air * 0.33f) * (1f - 0.35f * inside) + draft * 0.12f; }
        public static float Turbo(float boost) { return boost * boost * 0.13f; }
        /// <summary>Rodando no asfalto; "roll" é a velocidade de 0 a 1 (120 km/h).</summary>
        public static float Asphalt(float roll, float wet, float inside) { return roll * (0.32f - 0.10f * wet) * (1f + 0.30f * inside); }
        public static float Loose(float roll, float inside) { return roll * 0.50f * (1f + 0.25f * inside); }
        public static float Squeal(float amount, float wet, float inside) { return amount * 0.50f * (1f - 0.72f * wet) * (1f - 0.15f * inside); }
        /// <summary>Batida pela velocidade do choque, em m/s.</summary>
        public static float Crash(float speed) { return Mathf.Clamp01(0.10f + speed / 14f) * 0.88f; }
        /// <summary>Quanto a batida abaixa o resto por um instante: é o que lhe dá peso sem precisar de mais volume.</summary>
        public static float Duck(float speed) { return Mathf.Clamp01((speed - 3f) / 12f); }
        public static float Under(float duck, float most) { return 1f - most * duck; }
        /// <summary>Motor dos outros ouvido com os vidros fechados.</summary>
        public static float Outside(float inside) { return 1f - 0.40f * inside; }

        /// <summary>Limitador: até "knee" nada muda; daí para cima a onda se curva e nunca passa de 1.</summary>
        public static float Limit(float x)
        {
            const float knee = 0.7f, room = 1f - knee;
            float a = x < 0f ? -x : x;
            if (a <= knee) return x;
            float over = (a - knee) / room;
            a = knee + room * over / (1f + over);
            return x < 0f ? -a : a;
        }
    }
}
