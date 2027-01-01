using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Volumes das camadas do motor. As gravações tocam em fase, então a soma de duas vizinhas é quase a soma das ondas: a
    /// passagem entre elas usa um expoente medido para o volume não subir nem afundar no meio.
    /// </summary>
    public static class EngineMix
    {
        /// <summary>0,5 seria a passagem para sons sem relação; 1, para ondas iguais.</summary>
        const float Blend = 0.80f;

        /// <summary>Peso da gravação "i", feita em rpms[i], quando o motor está em "rpm".</summary>
        public static float Weight(float[] rpms, int i, float rpm)
        {
            float w = 1f;
            if (i > 0 && rpm < rpms[i]) w = Mathf.Clamp01((rpm - rpms[i - 1]) / (rpms[i] - rpms[i - 1]));
            else if (i < rpms.Length - 1 && rpm > rpms[i]) w = 1f - Mathf.Clamp01((rpm - rpms[i]) / (rpms[i + 1] - rpms[i]));
            return w >= 1f ? 1f : Mathf.Pow(w, Blend);
        }

        /// <summary>Com carga e sem carga, conforme o acelerador.</summary>
        public static float Open(float load) { return Mathf.Pow(load, 0.75f); }
        public static float Shut(float load) { return Mathf.Pow(1f - load, 0.75f) * 0.52f; }

        public static float Strength(float revs, float loud, bool player) { return (player ? 0.66f : 0.78f) * (0.50f + 0.50f * Mathf.Clamp01(revs)) * (1f + 0.18f * loud); }

        public static float Intake(float load, float revs, float inside) { return load * load * (0.10f + 0.34f * Mathf.Clamp01(revs)) * (1f + 0.35f * inside); }
        public static float Mechanical(float load, float revs, float inside) { return (0.085f + 0.10f * Mathf.Clamp01(revs)) * (1f - 0.25f * load) * (1f + 1.6f * inside); }
    }
}
