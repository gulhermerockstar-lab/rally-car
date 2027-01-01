using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>Mostra o traçado ideal na frente do carro: verde acelera, amarelo alivia, vermelho freia.</summary>
    public class RacingGuide : MonoBehaviour
    {
        static readonly int Carro = Shader.PropertyToID("_TracadoCarro"), Ajuste = Shader.PropertyToID("_TracadoAjuste");
        MeshFilter filter;
        MeshRenderer ribbon;
        TrackLayout track;
        CarController car;
        int mode;

        public void Setup(Material material)
        {
            GameObject o = new GameObject("Tracado ideal");
            filter = o.AddComponent<MeshFilter>();
            ribbon = o.AddComponent<MeshRenderer>();
            ribbon.sharedMaterial = material;
            ribbon.shadowCastingMode = ShadowCastingMode.Off;
            ribbon.receiveShadows = false;
            ribbon.lightProbeUsage = LightProbeUsage.Off;
            ribbon.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ribbon.enabled = false;
        }

        public void Build(TrackLayout layout)
        {
            track = layout;
            if (filter.sharedMesh != null) Destroy(filter.sharedMesh);
            filter.sharedMesh = new RacingLine(layout).Ribbon(layout).ToSealed("Tracado");
        }

        /// <param name="target">Carro que está na pista, ou null para esconder.</param>
        /// <param name="kind">0 = desligado, 1 = só nas freadas, 2 = completo.</param>
        public void Show(CarController target, int kind)
        {
            car = target;
            mode = kind;
            ribbon.enabled = car != null && kind > 0;
            Send();
        }

        void LateUpdate() { if (ribbon != null && ribbon.enabled) Send(); }

        void Send()
        {
            if (car == null || track == null) return;
            Shader.SetGlobalVector(Carro, new Vector4(car.RoadDistance, Mathf.Max(0f, car.ForwardSpeed), track.Length, mode));
            // Pneu melhor passa mais rápido na mesma curva.
            Shader.SetGlobalVector(Ajuste, new Vector4(RacingLine.TopSpeed * Mathf.Sqrt(car.Spec.Grip), 0f, 0f, 0f));
        }
    }
}
