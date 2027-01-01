using UnityEngine;
using UnityEngine.Rendering;

namespace RallyCar
{
    /// <summary>
    /// Terceiro nível de detalhe do carro, para quando ele está bem longe: uma malha só, com um terço dos triângulos da versão
    /// leve, um desenho em vez de cinco e sem sombra projetada. Entra no fim dos níveis que o carro já tem.
    /// </summary>
    [RequireComponent(typeof(CarEffects))]
    public class CarDistance : MonoBehaviour
    {
        /// <summary>Altura na tela abaixo da qual ele aparece: cerca de 100 m de distância com a câmera de perseguição.</summary>
        const float Height = 0.035f;

        CarEffects effects;
        MeshFilter shape;

        public void Setup()
        {
            effects = GetComponent<CarEffects>();
            LODGroup group = effects.Levels;
            LOD[] old = group.GetLODs();
            int last = old.Length - 1;
            if (last < 0 || old[last].screenRelativeTransitionHeight >= Height) return;
            GameObject o = new GameObject("Carro ao longe");
            o.layer = gameObject.layer;
            o.transform.SetParent(effects.BodyFar.transform.parent, false);
            o.transform.localPosition = effects.BodyFar.transform.localPosition;
            shape = o.AddComponent<MeshFilter>();
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            MeshRenderer like = effects.BodyFar.GetComponent<MeshRenderer>();
            r.sharedMaterial = like.sharedMaterial; // a mesma cópia da pintura: cor, sujeira e queimado vêm juntos
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = like.lightProbeUsage;
            r.reflectionProbeUsage = like.reflectionProbeUsage;
            LOD[] levels = new LOD[old.Length + 1];
            old.CopyTo(levels, 0);
            levels[last + 1] = new LOD(old[last].screenRelativeTransitionHeight, new Renderer[] { r });
            levels[last].screenRelativeTransitionHeight = Height;
            group.SetLODs(levels);
        }

        /// <summary>Depois de o carro ser vestido: troca para a malha do carro novo.</summary>
        public void Dress()
        {
            if (shape == null) return;
            shape.sharedMesh = CarModels.DistantOf(effects.BodyFar.sharedMesh);
            effects.Levels.RecalculateBounds();
        }
    }
}
