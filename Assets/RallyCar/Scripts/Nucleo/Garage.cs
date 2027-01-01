using UnityEngine;

namespace RallyCar
{
    /// <summary>Carros que chegaram depois. Marcas e desenhos inventados.</summary>
    public static class Garage
    {
        static float[] K(float z, float low, float top, float half) { return new[] { z, low, top, half }; }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        public static readonly CarSpec[] Cars =
        {
            new CarSpec
            {
                Key = "hipercarro", Street = true, Brand = "KAIRÓS", Name = "ÉTER H1", Kind = "HIPERCARRO", Summary = "1300 cavalos: só para quem tem coragem", Price = 30000, Low = true, Look = new[] { 5, 2, 3, 7, 2, 0 },
                RearEngine = true, Mass = 1420f, Torque = 3.05f, Redline = 8800f, FinalDrive = 3.45f, Front = 0.40f, Grip = 1.28f, Brakes = 1.7f, SteerSlow = 33f, SteerFast = 12f, AntiRoll = 18000f, Spring = 50000f, Damper = 6000f, Travel = 0.20f, MassHeight = 0.26f,
                Cylinders = 12, Depth = 1.25f, Rough = 0.3f, Turbo = 1.1f, Wing = 2, Lamps = 0,
                WheelRadius = 0.36f, TyreWidth = 0.32f, HalfTrack = 0.88f, FrontAxle = 1.44f, RearAxle = -1.40f, Arch = 0.45f,
                Keys = new[]
                {
                    K(-2.42f, 0.38f, 0.83f, 0.86f), K(-2.31f, 0.28f, 0.90f, 0.93f), K(-2.00f, 0.21f, 0.935f, 0.97f), K(-1.40f, 0.175f, 0.94f, 1.005f),
                    K(-0.72f, 0.145f, 0.87f, 0.89f), K(0.20f, 0.145f, 0.80f, 0.87f), K(0.88f, 0.145f, 0.775f, 0.92f), K(1.44f, 0.165f, 0.765f, 0.990f),
                    K(1.86f, 0.175f, 0.665f, 0.965f), K(2.14f, 0.185f, 0.545f, 0.91f), K(2.32f, 0.205f, 0.44f, 0.845f), K(2.41f, 0.245f, 0.355f, 0.78f)
                },
                Cabin = new[] { 1.16f, -2.00f, 0.72f, 0.16f, -0.72f, 0.46f, 0.82f, 1.135f }
            }
        };
    }
}
