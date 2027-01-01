#if RALLY_INTEGRADO
using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Opções que dependem do trânsito e dos ajustes finos de qualidade.</summary>
    public partial class Menus
    {
        Text trafficValue, shadowValue, effectValue, sightValue;

        partial void MoreOptions(RectTransform game, RectTransform graphics)
        {
            trafficValue = Stepper(game, -156f, 800f, "TRÂNSITO", delegate (int way) { Traffic.SetWanted((Traffic.Wanted + way + Traffic.Names.Length) % Traffic.Names.Length); RefreshOptions(); });
            shadowValue = Stepper(graphics, 0f, 800f, "SOMBRAS", delegate { quality.SetShadows(!quality.Shadows); RefreshOptions(); });
            effectValue = Stepper(graphics, -78f, 800f, "EFEITOS DE IMAGEM", delegate { quality.SetEffects(!quality.Effects); RefreshOptions(); });
            sightValue = Stepper(graphics, -156f, 800f, "ALCANCE DA VISÃO", delegate (int way) { quality.SetSightScale(Mathf.Clamp(Mathf.Round(quality.SightScale * 10f + way) / 10f, 0.6f, 1.3f)); RefreshOptions(); });
            Note(graphics, -250f, "A qualidade automática muda sozinha para manter os quadros.\nSombras, efeitos e alcance valem em qualquer qualidade.");
        }

        partial void RefreshMore()
        {
            trafficValue.text = Traffic.Names[Traffic.Wanted];
            shadowValue.text = quality.Shadows ? "LIGADAS" : "DESLIGADAS";
            effectValue.text = quality.Effects ? "LIGADOS" : "DESLIGADOS";
            sightValue.text = Mathf.RoundToInt(quality.SightScale * 100f) + "%";
        }
    }
}
#endif
