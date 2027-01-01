using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Conta os pontos de drift: quanto mais rápido e mais de lado, mais pontos. Drifts emendados aumentam o multiplicador;
    /// uma batida perde o que ainda não foi guardado. É lógica pura, testada fora da Unity.
    /// </summary>
    public class DriftScore
    {
        public const float MinSpeed = 38f, MinAngle = 15f, MaxAngle = 110f;
        const float Grace = 1.1f, Step1 = 2.5f, PointsPerCoin = 25f, Least = 200f;
        const int MaxMultiplier = 5, MostCoins = 300; // um drift sem fim (em círculos) não paga sem fim

        /// <summary>Pontos do drift em andamento, já multiplicados.</summary>
        public float Points { get; private set; }
        public int Multiplier { get; private set; }
        /// <summary>Verdadeiro enquanto o carro está de lado.</summary>
        public bool Sliding { get; private set; }
        /// <summary>Pontos guardados na corrida e moedas que eles renderam.</summary>
        public int Total { get; private set; }
        public int Coins { get; private set; }
        public int Best { get; private set; }

        float held, idle;

        public DriftScore() { Clear(); }

        public void Clear()
        {
            Total = Coins = Best = 0;
            Drop();
        }

        /// <summary>Perde o drift em andamento. Devolve true se havia pontos que valiam moedas.</summary>
        public bool Drop()
        {
            bool lost = Points >= Least;
            Points = held = idle = 0f;
            Multiplier = 1;
            Sliding = false;
            return lost;
        }

        /// <summary>Um passo da física. Devolve as moedas ganhas quando um drift termina; 0 no resto do tempo.</summary>
        public int Step(float dt, float speedKmh, float slip, int grounded, bool forward)
        {
            float angle = Mathf.Abs(slip);
            Sliding = forward && grounded >= 2 && speedKmh > MinSpeed && angle > MinAngle && angle < MaxAngle;
            if (Sliding)
            {
                idle = 0f;
                held += dt;
                Multiplier = Mathf.Min(MaxMultiplier, 1 + (int)(held / Step1));
                Points += speedKmh * Mathf.Min(angle, 60f) * 0.085f * Multiplier * dt;
                return 0;
            }
            if (Points <= 0f) return 0;
            idle += dt;
            return idle < Grace ? 0 : Finish();
        }

        /// <summary>Guarda agora o drift em andamento e devolve as moedas.</summary>
        public int Finish()
        {
            int points = Mathf.RoundToInt(Points), coins = 0;
            if (Points >= Least)
            {
                coins = Mathf.Min(MostCoins, Mathf.FloorToInt(points / PointsPerCoin));
                Total += points;
                Coins += coins;
                Best = Mathf.Max(Best, points);
            }
            Drop();
            return coins;
        }
    }
}
