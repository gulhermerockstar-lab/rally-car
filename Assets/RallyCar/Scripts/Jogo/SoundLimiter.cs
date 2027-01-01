using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// No navegador, um limitador da página segura a soma de motor, batida e trovão. No aplicativo é este: fica no ouvido da
    /// câmera, depois do filtro dos vidros. Roda na linha de execução do som, sem alocar nada.
    /// </summary>
    public class SoundLimiter : MonoBehaviour
    {
#if !UNITY_WEBGL
        void OnAudioFilterRead(float[] data, int channels)
        {
            for (int i = 0; i < data.Length; i++) { float x = data[i]; if (x > 0.7f || x < -0.7f) data[i] = SoundMix.Limit(x); }
        }
#endif
    }
}
