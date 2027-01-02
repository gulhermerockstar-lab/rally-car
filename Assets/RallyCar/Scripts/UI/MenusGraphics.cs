using UnityEngine;
using UnityEngine.UI;

namespace RallyCar
{
    /// <summary>Opções que dependem do trânsito e dos ajustes finos de qualidade.</summary>
    public partial class Menus
    {
        Text trafficValue, shadowValue, effectValue, sightValue, sampleValue, blurValue, graphicsNote;

        partial void MoreOptions(RectTransform game, RectTransform graphics)
        {
            trafficValue = Stepper(game, -204f, 800f, "TRÂNSITO", delegate (int way) { Traffic.SetWanted((Traffic.Wanted + way + Traffic.Names.Length) % Traffic.Names.Length); RefreshOptions(); });
            shadowValue = Stepper(graphics, 0f, 800f, "SOMBRAS", delegate (int way) { quality.StepShadows(way); RefreshOptions(); });
            effectValue = Stepper(graphics, -102f, 800f, "EFEITOS DE IMAGEM", delegate { quality.SetEffects(!quality.Effects); RefreshOptions(); });
            sightValue = Stepper(graphics, -204f, 800f, "ALCANCE DA VISÃO", delegate (int way) { quality.SetSightScale(Mathf.Clamp(Mathf.Round(quality.SightScale * 10f + way) / 10f, GraphicsQuality.LeastSight, GraphicsQuality.MostSight)); RefreshOptions(); });
            sampleValue = Stepper(graphics, -306f, 800f, "SUPERAMOSTRAGEM", delegate (int way) { quality.StepSample(way); RefreshOptions(); });
            blurValue = Stepper(graphics, -408f, 800f, "DESFOQUE DE MOVIMENTO", delegate { quality.ToggleBlur(); RefreshOptions(); });
            graphicsNote = Note(graphics, -520f, "");
        }

        partial void RefreshMore()
        {
            trafficValue.text = Traffic.Names[Traffic.Wanted];
            bool extreme = quality.Extreme;
            shadowValue.text = !quality.Shadows ? "DESLIGADAS" : !extreme ? "LIGADAS" : quality.Shadows8K ? "8192" : "4096";
            sampleValue.text = extreme ? Mathf.RoundToInt(GraphicsQuality.Samples[quality.Sample] * 100f) + "%" : "SÓ NA EXTREMA";
            blurValue.text = !extreme ? "SÓ NA EXTREMA" : quality.Blur ? "LIGADO" : "DESLIGADO";
            graphicsNote.text = extreme ? "PHOTOREALISTIC EXTREME: luz volumétrica, reflexos em tela e chão em 4K.\nNão reduz nada sozinha: gasta mais bateria e esquenta o aparelho."
                : quality.FellBack ? "O jogo fechou ao abrir na qualidade Extrema e voltou para a Alta.\nEste aparelho pode não ter memória para ela."
                : "A qualidade automática muda sozinha para manter os quadros.\nEXTREMA (Photorealistic Extreme) é para aparelhos de ponta.";
            effectValue.text = quality.Effects ? "LIGADOS" : "DESLIGADOS";
            sightValue.text = Mathf.RoundToInt(quality.SightScale * 100f) + "%";
        }
    }
}
