using UnityEngine;

namespace RallyCar
{
    /// <summary>Medidas do desenho de uma moto, em metros: +Z é a frente, origem no chão, no meio dos eixos.</summary>
    public class BikeShape
    {
        public enum Kind { Rally, Motard, Trail, Sport, Grand }

        public Kind Style;
        /// <summary>Raio visível das rodas e grossura dos pneus; a física usa o raio da ficha.</summary>
        public float FrontRadius = 0.30f, RearRadius = 0.32f, FrontTyre = 0.12f, RearTyre = 0.18f;
        /// <summary>Inclinação do garfo, em graus, e altura da mesa.</summary>
        public float Rake = 24f, HeadY = 0.90f;
        /// <summary>Quadril, pedaleira (lado direito), mão direita e cabeça do piloto.</summary>
        public Vector3 Hip, Peg, Hand, Head;
        /// <summary>Até onde a moto empina, em graus.</summary>
        public float Lift = 50f;
        public Vector3 FrontEye;
        /// <summary>Câmera do capacete: atrás e acima das mãos, para o guidão e os braços aparecerem.</summary>
        public Vector3 Eye { get { return new Vector3(0f, Hand.y + 0.43f, Hand.z - 0.56f); } }
        /// <summary>Onde fica o farol.</summary>
        public Vector3 Lamp
        {
            get
            {
                return Style == Kind.Rally ? new Vector3(0f, 1.08f, 0.70f) : Style == Kind.Motard ? new Vector3(0f, 0.955f, 0.64f) : Style == Kind.Trail ? new Vector3(0f, 1.025f, 0.70f) : new Vector3(0f, 0.843f, 0.80f);
            }
        }
        /// <summary>Ponta do escapamento.</summary>
        public Vector3 Pipe;
        public Vector3 PipeWay = Vector3.back;

        public Vector3[] Pipes(out Vector3 exit) { exit = PipeWay.normalized; return new[] { Pipe }; }
    }

    /// <summary>Os carros e as motos que chegaram depois. Marcas e desenhos inventados.</summary>
    public static class Garage
    {
        static float[] K(float z, float low, float top, float half) { return new[] { z, low, top, half }; }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        public static readonly CarSpec[] Cars =
        {
            new CarSpec
            {
                Key = "muscle", Street = true, Brand = "BRAVURA", Name = "TROVÃO 427", Kind = "MUSCLE", Summary = "V8 enorme, traseira sempre de lado", Price = 3800, Look = new[] { 5, 1, 1, 2, 1, 1 },
                Mass = 1640f, Torque = 1.72f, Redline = 6400f, FinalDrive = 3.60f, Front = 0f, Grip = 1.03f, Brakes = 1.15f, SteerSlow = 38f, SteerFast = 13.5f, AntiRoll = 14000f, Spring = 46000f, Damper = 5200f, MassHeight = 0.35f,
                Cylinders = 8, Depth = 1.6f, Rough = 1.0f, Turbo = 0f, Wing = 0, Lamps = 0,
                WheelRadius = 0.355f, TyreWidth = 0.28f, HalfTrack = 0.84f, FrontAxle = 1.45f, RearAxle = -1.42f, Arch = 0.445f,
                Keys = new[]
                {
                    K(-2.38f, 0.46f, 0.90f, 0.78f), K(-2.30f, 0.36f, 0.975f, 0.86f), K(-2.05f, 0.29f, 1.005f, 0.905f), K(-1.42f, 0.235f, 1.005f, 0.948f),
                    K(-0.75f, 0.215f, 0.965f, 0.930f), K(0.20f, 0.215f, 0.945f, 0.920f), K(0.95f, 0.215f, 0.94f, 0.930f), K(1.45f, 0.225f, 0.925f, 0.945f),
                    K(1.90f, 0.24f, 0.885f, 0.920f), K(2.20f, 0.26f, 0.825f, 0.875f), K(2.36f, 0.30f, 0.745f, 0.805f), K(2.43f, 0.38f, 0.64f, 0.74f)
                },
                Cabin = new[] { 0.66f, -1.86f, 0.80f, -0.10f, -0.96f, 0.60f, 0.95f, 1.365f }
            },
            new CarSpec
            {
                Key = "turbinado", Brand = "NORVI", Name = "KISKA WR-X", Kind = "RALLY MUNDIAL", Summary = "O compacto que virou monstro de rally", Price = 7800, Look = new[] { 1, 6, 0, 4, 0, 3 },
                Mass = 1190f, Torque = 1.32f, Redline = 7800f, FinalDrive = 4.95f, Grip = 1.14f, Brakes = 1.3f, SteerSlow = 36f, SteerFast = 13.5f, AntiRoll = 11500f, Spring = 40000f, Damper = 4900f, Travel = 0.28f, MassHeight = 0.33f, OffRoad = 0.4f,
                Cylinders = 4, Depth = 1.05f, Rough = 0.55f, Turbo = 1.5f, Wing = 4, Lamps = 4,
                WheelRadius = 0.335f, TyreWidth = 0.25f, HalfTrack = 0.84f, FrontAxle = 1.27f, RearAxle = -1.25f, Arch = 0.43f, Lift = 0.02f,
                Keys = new[]
                {
                    K(-1.98f, 0.44f, 0.95f, 0.80f), K(-1.91f, 0.34f, 0.985f, 0.865f), K(-1.72f, 0.27f, 1.00f, 0.910f), K(-1.25f, 0.215f, 1.00f, 0.955f),
                    K(-0.68f, 0.20f, 0.975f, 0.885f), K(0.20f, 0.20f, 0.955f, 0.875f), K(0.80f, 0.20f, 0.94f, 0.890f), K(1.27f, 0.21f, 0.90f, 0.955f),
                    K(1.66f, 0.225f, 0.835f, 0.920f), K(1.90f, 0.245f, 0.76f, 0.865f), K(2.03f, 0.275f, 0.675f, 0.79f), K(2.10f, 0.345f, 0.585f, 0.72f)
                },
                Cabin = new[] { 1.04f, -1.90f, 0.765f, 0.26f, -1.50f, 0.58f, 0.955f, 1.425f }
            },
            new CarSpec
            {
                Key = "gt", Street = true, Brand = "TOVARO", Name = "IMPERIAL V12", Kind = "GRÃ-TURISMO", Summary = "Doze cilindros e muito conforto", Price = 9500, Look = new[] { 3, 0, 1, 4, 2, 1 },
                Mass = 1580f, Torque = 1.92f, Redline = 8200f, FinalDrive = 4.05f, Front = 0.22f, Grip = 1.12f, Brakes = 1.4f, SteerSlow = 34f, SteerFast = 12.5f, AntiRoll = 15000f, Spring = 46000f, Damper = 5400f, MassHeight = 0.32f,
                Cylinders = 12, Depth = 1.15f, Rough = 0.12f, Turbo = 0f, Wing = 0, Lamps = 0,
                WheelRadius = 0.36f, TyreWidth = 0.28f, HalfTrack = 0.84f, FrontAxle = 1.42f, RearAxle = -1.36f, Arch = 0.445f,
                Keys = new[]
                {
                    K(-2.28f, 0.44f, 0.86f, 0.77f), K(-2.19f, 0.34f, 0.925f, 0.85f), K(-1.90f, 0.27f, 0.95f, 0.90f), K(-1.36f, 0.22f, 0.95f, 0.945f),
                    K(-0.72f, 0.20f, 0.905f, 0.915f), K(0.25f, 0.20f, 0.875f, 0.905f), K(0.95f, 0.20f, 0.86f, 0.915f), K(1.42f, 0.21f, 0.835f, 0.945f),
                    K(1.88f, 0.225f, 0.765f, 0.91f), K(2.20f, 0.245f, 0.685f, 0.85f), K(2.37f, 0.275f, 0.60f, 0.765f), K(2.45f, 0.335f, 0.525f, 0.69f)
                },
                Cabin = new[] { 0.62f, -1.82f, 0.78f, -0.16f, -0.96f, 0.57f, 0.90f, 1.285f }
            },
            new CarSpec
            {
                Key = "supercarro", Street = true, Brand = "VESTRA", Name = "AZOR RS", Kind = "SUPERCARRO", Summary = "Motor central que grita a 9 mil giros", Price = 17000, Low = true, Look = new[] { 2, 0, 1, 5, 1, 2 },
                Mass = 1340f, Torque = 1.95f, Redline = 9000f, FinalDrive = 4.05f, Front = 0.28f, Grip = 1.20f, Brakes = 1.5f, SteerSlow = 34f, SteerFast = 13f, AntiRoll = 16000f, Spring = 46000f, Damper = 5400f, Travel = 0.20f, MassHeight = 0.28f,
                Cylinders = 10, Depth = 0.95f, Rough = 0.35f, Turbo = 0.2f, Wing = 1, Lamps = 0,
                WheelRadius = 0.35f, TyreWidth = 0.30f, HalfTrack = 0.86f, FrontAxle = 1.38f, RearAxle = -1.32f, Arch = 0.44f,
                Keys = new[]
                {
                    K(-2.18f, 0.40f, 0.86f, 0.85f), K(-2.08f, 0.30f, 0.925f, 0.915f), K(-1.82f, 0.23f, 0.95f, 0.955f), K(-1.32f, 0.19f, 0.94f, 0.985f),
                    K(-0.70f, 0.155f, 0.88f, 0.900f), K(0.20f, 0.155f, 0.82f, 0.885f), K(0.85f, 0.155f, 0.79f, 0.92f), K(1.38f, 0.175f, 0.765f, 0.970f),
                    K(1.78f, 0.185f, 0.67f, 0.945f), K(2.06f, 0.195f, 0.56f, 0.89f), K(2.24f, 0.215f, 0.46f, 0.82f), K(2.33f, 0.255f, 0.38f, 0.755f)
                },
                Cabin = new[] { 1.10f, -1.90f, 0.74f, 0.08f, -0.76f, 0.49f, 0.84f, 1.175f }
            },
            new CarSpec
            {
                Key = "hipercarro", Street = true, Brand = "KAIRÓS", Name = "ÉTER H1", Kind = "HIPERCARRO", Summary = "1300 cavalos: só para quem tem coragem", Price = 30000, Low = true, Look = new[] { 5, 2, 3, 7, 2, 0 },
                Mass = 1420f, Torque = 3.05f, Redline = 8800f, FinalDrive = 3.45f, Front = 0.40f, Grip = 1.28f, Brakes = 1.7f, SteerSlow = 33f, SteerFast = 12f, AntiRoll = 18000f, Spring = 50000f, Damper = 6000f, Travel = 0.20f, MassHeight = 0.26f,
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

        // ------------------------------------------------------------ motos
        // A moto corre sobre quatro rodas escondidas, pouco afastadas: o corpo inclina e empina só no desenho.
        // Por isso a tração e os freios contam para as quatro, e a massa já inclui o piloto.
        static CarSpec Bike(CarSpec s, float front, float rear)
        {
            s.Bike = true;
            s.FrontAxle = front; s.RearAxle = rear;
            s.HalfTrack = 0.42f;
            s.Front = 0.42f;
            s.Spring = 34f * s.Mass; s.Damper = 4.0f * s.Mass; s.AntiRoll = 9f * s.Mass;
            s.Travel = 0.22f;
            s.MassHeight = 0.20f;
            s.Downforce = 0.0011f * s.Mass;
            s.Lamps = 0;
            s.Turbo = 0f;
            s.ShiftTime = 0.10f;
            s.Arch = 0.3f;
            // Só para o tamanho da sombra, da câmera e das caixas de batida.
            s.Keys = new[] { K(rear - 0.34f, 0.3f, 0.8f, 0.2f), K(0f, 0.3f, 0.8f, 0.2f), K(front + 0.32f, 0.3f, 0.8f, 0.2f) };
            s.Cabin = new[] { 0.3f, -0.6f, 0.2f, 0.25f, -0.45f, 0.2f, 0.86f, 1.45f };
            return s;
        }

        public static readonly CarSpec[] Bikes =
        {
            Bike(new CarSpec
            {
                Key = "motorali", Brand = "CALANGO", Name = "SECA 450 RALLY", Kind = "MOTO DE RALLY", Summary = "Leve, alta e feita para empinar", Price = 900, Look = new[] { 2, 2, 0, 4, 4, 2 },
                Mass = 212f, Torque = 0.152f, Redline = 10200f, FinalDrive = 8.1f, Ratios = new[] { 0f, 3.0f, 2.2f, 1.7f, 1.35f, 1.1f, 0.9f }, Grip = 1.10f, Brakes = 1.0f, SteerSlow = 36f, SteerFast = 12f, OffRoad = 0.7f, Drag = 0.34f,
                Cylinders = 1, Depth = 1.0f, Rough = 0.8f, Loud = 0.3f, WheelRadius = 0.34f, TyreWidth = 0.13f, Wing = 0,
                Shape = new BikeShape
                {
                    Style = BikeShape.Kind.Rally, FrontRadius = 0.36f, RearRadius = 0.335f, FrontTyre = 0.095f, RearTyre = 0.135f, Rake = 27f, HeadY = 1.06f, Lift = 54f,
                    Hip = V(0f, 1.00f, -0.20f), Peg = V(0.20f, 0.42f, -0.10f), Hand = V(0.38f, 1.19f, 0.31f), Head = V(0f, 1.63f, 0.06f), FrontEye = V(0f, 1.46f, 0.52f),
                    Pipe = V(0.17f, 0.90f, -0.80f), PipeWay = V(0.05f, 0.15f, -1f)
                }
            }, 0.75f, -0.74f),
            Bike(new CarSpec
            {
                Key = "motard", Brand = "NORVI", Name = "FURIA 700 SM", Kind = "SUPERMOTARD", Summary = "Curta e nervosa: rainha do grau", Price = 2800, Look = new[] { 6, 6, 0, 5, 1, 2 },
                Mass = 235f, Torque = 0.245f, Redline = 9800f, FinalDrive = 6.95f, Ratios = new[] { 0f, 2.8f, 2.05f, 1.6f, 1.3f, 1.08f, 0.9f }, Grip = 1.20f, Brakes = 1.2f, SteerSlow = 36f, SteerFast = 12f, OffRoad = 0.35f, Drag = 0.33f,
                Cylinders = 2, Depth = 1.05f, Rough = 0.85f, Loud = 0.25f, WheelRadius = 0.32f, TyreWidth = 0.16f, Wing = 0,
                Shape = new BikeShape
                {
                    Style = BikeShape.Kind.Motard, FrontRadius = 0.305f, RearRadius = 0.318f, FrontTyre = 0.12f, RearTyre = 0.16f, Rake = 25f, HeadY = 0.99f, Lift = 56f,
                    Hip = V(0f, 0.97f, -0.20f), Peg = V(0.20f, 0.42f, -0.12f), Hand = V(0.38f, 1.13f, 0.31f), Head = V(0f, 1.58f, 0.09f), FrontEye = V(0f, 1.34f, 0.50f),
                    Pipe = V(0.13f, 0.84f, -0.82f), PipeWay = V(0.04f, 0.20f, -1f)
                }
            }, 0.73f, -0.72f),
            Bike(new CarSpec
            {
                Key = "bigtrail", Brand = "ALTIRO", Name = "ANDES 1250", Kind = "BIG TRAIL", Summary = "Atravessa o mundo sem reclamar", Price = 6000, Look = new[] { 4, 3, 0, 0, 4, 0 },
                Mass = 335f, Torque = 0.405f, Redline = 9000f, FinalDrive = 5.85f, Ratios = new[] { 0f, 2.7f, 2.0f, 1.55f, 1.25f, 1.05f, 0.9f }, Grip = 1.14f, Brakes = 1.3f, SteerSlow = 34f, SteerFast = 11f, OffRoad = 0.55f, Drag = 0.36f,
                Cylinders = 2, Depth = 1.35f, Rough = 0.55f, WheelRadius = 0.33f, TyreWidth = 0.17f, Wing = 3,
                Shape = new BikeShape
                {
                    Style = BikeShape.Kind.Trail, FrontRadius = 0.335f, RearRadius = 0.335f, FrontTyre = 0.12f, RearTyre = 0.17f, Rake = 25.5f, HeadY = 1.04f, Lift = 46f,
                    Hip = V(0f, 0.95f, -0.24f), Peg = V(0.22f, 0.40f, -0.12f), Hand = V(0.41f, 1.17f, 0.26f), Head = V(0f, 1.60f, 0.01f), FrontEye = V(0f, 1.50f, 0.50f),
                    Pipe = V(0.21f, 0.66f, -0.88f), PipeWay = V(0.05f, 0.12f, -1f)
                }
            }, 0.77f, -0.76f),
            Bike(new CarSpec
            {
                Key = "superbike", Brand = "VESTRA", Name = "LÂMINA 1000 R", Kind = "SUPERESPORTIVA", Summary = "Trezentos por hora com placa de rua", Price = 13000, Look = new[] { 0, 2, 1, 5, 1, 2 },
                Mass = 272f, Torque = 0.345f, Redline = 14200f, FinalDrive = 6.10f, Ratios = new[] { 0f, 2.35f, 1.85f, 1.5f, 1.25f, 1.05f, 0.9f }, Grip = 1.30f, Brakes = 1.5f, SteerSlow = 32f, SteerFast = 10.5f, Drag = 0.25f,
                Cylinders = 4, Depth = 0.80f, Rough = 0.15f, Loud = 0.25f, WheelRadius = 0.32f, TyreWidth = 0.19f, Wing = 1,
                Shape = new BikeShape
                {
                    Style = BikeShape.Kind.Sport, FrontRadius = 0.30f, RearRadius = 0.32f, FrontTyre = 0.12f, RearTyre = 0.19f, Rake = 24f, HeadY = 0.86f, Lift = 50f,
                    Hip = V(0f, 0.90f, -0.32f), Peg = V(0.20f, 0.42f, -0.36f), Hand = V(0.33f, 0.885f, 0.38f), Head = V(0f, 1.27f, 0.25f), FrontEye = V(0f, 1.20f, 0.52f),
                    Pipe = V(0.20f, 0.52f, -0.78f), PipeWay = V(0.08f, 0.22f, -1f)
                }
            }, 0.71f, -0.70f),
            Bike(new CarSpec
            {
                Key = "motogp", Brand = "KAIRÓS", Name = "RAIO GP-1", Kind = "PROTÓTIPO DE PISTA", Summary = "Moto de Grande Prêmio: 350 por hora", Price = 28000, Look = new[] { 1, 5, 1, 0, 2, 4 },
                Mass = 236f, Torque = 0.385f, Redline = 17800f, FinalDrive = 6.55f, Ratios = new[] { 0f, 2.2f, 1.78f, 1.47f, 1.23f, 1.04f, 0.9f }, Grip = 1.42f, Brakes = 1.8f, SteerSlow = 32f, SteerFast = 10.5f, Drag = 0.21f,
                Cylinders = 4, Depth = 0.72f, Rough = 0.55f, Loud = 0.7f, WheelRadius = 0.32f, TyreWidth = 0.20f, Wing = 2,
                Shape = new BikeShape
                {
                    Style = BikeShape.Kind.Grand, FrontRadius = 0.305f, RearRadius = 0.325f, FrontTyre = 0.125f, RearTyre = 0.20f, Rake = 23f, HeadY = 0.85f, Lift = 50f,
                    Hip = V(0f, 0.93f, -0.36f), Peg = V(0.20f, 0.47f, -0.42f), Hand = V(0.32f, 0.865f, 0.38f), Head = V(0f, 1.235f, 0.235f), FrontEye = V(0f, 1.18f, 0.52f),
                    Pipe = V(0.13f, 0.86f, -0.86f), PipeWay = V(0.02f, 0.18f, -1f)
                }
            }, 0.72f, -0.72f)
        };
    }
}
