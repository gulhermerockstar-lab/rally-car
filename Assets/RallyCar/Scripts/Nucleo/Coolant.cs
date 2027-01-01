using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Temperatura da água do motor, estimada pelo que o carro está fazendo: acelerar em giro alto esquenta, o ar da velocidade
    /// esfria, e motor batido ou radiador furado esquenta mais. Só informa: quem tira força do motor é o carro.
    /// </summary>
    public class Coolant
    {
        public const float Cold = 50f, Normal = 88f, Hot = 108f, Top = 130f;
        public float Degrees { get; private set; }

        public Coolant() { Reset(); }
        /// <summary>Largada: motor já aquecido.</summary>
        public void Reset() { Degrees = 78f; }

        public void Step(float dt, float load, float revs, float speedKmh, float health)
        {
            float heat = 84f + 34f * load * revs + 9f * revs + (1f - health) * 44f, air = 20f * Mathf.Clamp01(speedKmh / 130f) * (0.35f + 0.65f * health);
            // A válvula termostática não deixa a água esfriar demais.
            float target = Mathf.Clamp(Mathf.Max(heat - air, 84f), Cold, Top);
            Degrees += (target - Degrees) * (1f - Mathf.Exp(-dt / (target > Degrees ? 16f : 11f)));
        }
    }
}
