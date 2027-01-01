using UnityEngine;

namespace RallyCar
{
    /// <summary>Previsão do tempo do automático: um clima a cada cinco minutos, sorteado pelo relógio do mundo, com o céu fechando antes da chuva.</summary>
    public static class Forecast
    {
        /// <param name="slot">Número do período de cinco minutos.</param>
        /// <param name="into">Quanto do período já passou, de 0 a 1.</param>
        public static Weather.Kind At(int slot, float into, bool snowing)
        {
            Weather.Kind now = Of(slot, snowing), next = Of(slot + 1, snowing);
            // O último minuto antes da chuva ou da neve já é nublado.
            if (into > 0.78f && now == Weather.Kind.Clear && (next == Weather.Kind.Rain || next == Weather.Kind.Storm || next == Weather.Kind.Snow)) return Weather.Kind.Cloudy;
            // E depois dela o céu ainda fica fechado um pouco.
            Weather.Kind before = Of(slot - 1, snowing);
            if (into < 0.2f && now == Weather.Kind.Clear && (before == Weather.Kind.Rain || before == Weather.Kind.Storm || before == Weather.Kind.Snow)) return Weather.Kind.Cloudy;
            return now;
        }

        static Weather.Kind Of(int slot, bool snowing)
        {
            float luck = Noise.Hash(slot, 77);
            return luck < 0.58f ? Weather.Kind.Clear : luck < 0.72f ? Weather.Kind.Cloudy : luck < 0.91f ? snowing ? Weather.Kind.Snow : luck < 0.86f ? Weather.Kind.Rain : Weather.Kind.Storm : Weather.Kind.Fog;
        }
    }
}
