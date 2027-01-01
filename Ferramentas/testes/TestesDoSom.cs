using System;
using RallyCar;
using UnityEngine;

/// <summary>Equilíbrio dos sons, medido nas gravações de verdade com os volumes do jogo.</summary>
public static partial class Testes
{
    static float Forca(float[] wave, float volume)
    {
        double sum = 0;
        foreach (float x in wave) { if (!Finite(x)) throw new Exception("som com número inválido"); sum += x * x; }
        return 10f * (float)Math.Log10(sum / wave.Length * volume * volume + 1e-12);
    }

    static string TestaEquilibrioDoSom()
    {
        float quiet = 99f, loud = -99f;
        foreach (CarSpec c in CarSpec.All)
        {
            float on = Forca(SoundFactory.Engine(c, c.Redline * 0.86f, 1f).Data, EngineMix.Strength(0.86f, c.Loud, true) * 0.8f);
            quiet = Mathf.Min(quiet, on);
            loud = Mathf.Max(loud, on);
        }
        Certo(loud - quiet < 6f, "um motor é " + (loud - quiet) + " dB mais alto que outro");
        float wind = Forca(SoundFactory.Wind(), SoundMix.Wind(1f, 0f, 0f)), road = Forca(RoadSounds.Asphalt(), SoundMix.Asphalt(1f, 0f, 0f)), squeal = Forca(RoadSounds.Squeal(), SoundMix.Squeal(1f, 0f, 0f));
        float turbo = Forca(SoundFactory.Turbo(), SoundMix.Turbo(1f) * 0.8f), crash = Forca(RoadSounds.Crash(RoadSounds.Hit.Heavy, 0), SoundMix.Crash(15f)), light = Forca(RoadSounds.Crash(RoadSounds.Hit.Light, 0), SoundMix.Crash(2f));
        Certo(wind < quiet - 2f && wind > quiet - 9f, "vento em alta: " + wind + " dB, motor " + quiet);
        Certo(road < quiet - 2f, "pneu rodando cobre o motor: " + road);
        Certo(squeal > quiet - 5f && squeal < loud + 1f, "pneu cantando: " + squeal);
        Certo(turbo > quiet - 17f && turbo < quiet - 6f, "turbina: " + turbo);
        // A batida ainda abaixa o motor pela metade: sobra de 9 dB ou mais.
        float ducked = loud + 20f * (float)Math.Log10(SoundMix.Under(SoundMix.Duck(15f), 0.5f));
        Certo(crash > ducked + 6f, "a batida forte não aparece: " + crash + " dB, motor " + ducked);
        Certo(light < quiet - 4f, "encostar faz barulho demais: " + light);
        float before = 0f;
        for (float x = 0f; x < 6f; x += 0.05f) { float y = SoundMix.Limit(x); Certo(y >= before && y < 1f && SoundMix.Limit(-x) == -y, "limitador em " + x); before = y; }
        return "motores de " + quiet.ToString("0") + " a " + loud.ToString("0") + " dB, vento " + wind.ToString("0") + ", pneu " + road.ToString("0") + ", canto " + squeal.ToString("0") + ", turbina " + turbo.ToString("0") + ", batida " + crash.ToString("0");
    }
}
