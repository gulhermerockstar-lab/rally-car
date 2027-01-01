using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Reflection Probes que andam com o carro do jogador: a lataria e os vidros refletem a pista, os prédios e as árvores de verdade.
    /// São duas, que se revezam: enquanto uma é desenhada aos poucos, uma face por quadro, a outra aparece; depois o shader passa
    /// de uma para a outra sem salto. Desligadas na qualidade Baixa e nos celulares, onde o carro reflete só o céu.
    /// </summary>
    public class CarProbe : MonoBehaviour
    {
        static readonly int Sonda = Shader.PropertyToID("_Sonda"), SondaA = Shader.PropertyToID("_SondaA"), SondaB = Shader.PropertyToID("_SondaB");
        const int PlayerLayer = 8;

        public Transform Target;
        readonly ReflectionProbe[] probes = new ReflectionProbe[2];
        int size, showing = -1, drawing, ticket = -1;
        float reach, pass, blend = 1f, presence;

        /// <param name="pixels">Lado de cada face; 0 desliga.</param>
        /// <param name="far">Até onde o reflexo enxerga, em metros.</param>
        /// <param name="seconds">Tempo da passagem de uma foto para a outra.</param>
        public void Configure(int pixels, float far, float seconds)
        {
            reach = far;
            pass = seconds;
            if (size == pixels) return;
            size = pixels;
            Forget();
            if (size > 0) QualitySettings.realtimeReflectionProbes = true;
        }

        /// <summary>Joga fora o que foi desenhado: o próximo reflexo começa do zero.</summary>
        void Forget()
        {
            for (int i = 0; i < 2; i++) if (probes[i] != null) { Destroy(probes[i].gameObject); probes[i] = null; }
            showing = ticket = -1;
            drawing = 0;
            blend = 1f;
            presence = 0f;
            Shader.SetGlobalVector(Sonda, Vector4.zero);
        }

        void OnDisable() { Forget(); }

        ReflectionProbe Make(int i)
        {
            ReflectionProbe p = new GameObject("Reflection Probe " + (i + 1)).AddComponent<ReflectionProbe>();
            p.transform.SetParent(transform, false);
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            p.resolution = size;
            p.hdr = true;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.shadowDistance = 0f; // a sombra pronta do cenário já aparece
            p.nearClipPlane = 0.3f;
            p.cullingMask = ~(1 << PlayerLayer); // o carro não reflete a si mesmo
            p.size = Vector3.one * 0.1f;          // quem usa é o shader do carro, por textura global
            return p;
        }

        void LateUpdate()
        {
            if (size == 0 || Target == null || !Target.gameObject.activeInHierarchy) return;
            float dt = Time.unscaledDeltaTime;
            if (ticket >= 0 && probes[drawing] != null && probes[drawing].IsFinishedRendering(ticket))
            {
                ticket = -1;
                Texture fresh = probes[drawing].texture;
                if (fresh != null)
                {
                    Shader.SetGlobalTexture(SondaA, showing >= 0 && probes[showing].texture != null ? probes[showing].texture : fresh);
                    Shader.SetGlobalTexture(SondaB, fresh);
                    showing = drawing;
                    blend = 0f;
                }
                drawing = 1 - drawing;
            }
            if (showing >= 0)
            {
                blend = Mathf.MoveTowards(blend, 1f, dt / pass);
                presence = Mathf.MoveTowards(presence, 1f, dt * 2f);
                Shader.SetGlobalVector(Sonda, new Vector4(presence, blend, 0f, 0f));
            }
            // Só recomeça quando a textura que vai ser redesenhada já saiu de cena.
            if (ticket >= 0 || blend < 1f) return;
            if (probes[drawing] == null) probes[drawing] = Make(drawing);
            probes[drawing].farClipPlane = reach;
            probes[drawing].transform.position = Target.position + Vector3.up * 0.9f;
            ticket = probes[drawing].RenderProbe();
        }
    }
}
