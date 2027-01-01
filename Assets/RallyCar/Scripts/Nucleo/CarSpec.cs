using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Ficha de um carro: preço, física, som e medidas da carroceria. Marcas e desenhos são inventados.
    /// Para criar um carro novo basta mais uma ficha em All.
    /// </summary>
    public class CarSpec
    {
        public string Key, Brand, Name, Kind, Summary;
        public int Price;

        // Física.
        public float Mass = 1250f, Torque = 1f, Redline = 7200f, FinalDrive = 4.7f;
        public float[] Ratios = { 0f, 3.2f, 2.25f, 1.7f, 1.33f, 1.08f, 0.9f };
        /// <summary>Parte do torque que vai para as rodas da frente: 0 = tração traseira, 0,46 = 4x4, 1 = dianteira.</summary>
        public float Front = 0.46f;
        public float Grip = 1f, Brakes = 1f, SteerSlow = 34f, SteerFast = 13f;
        public float Spring = 38000f, Damper = 4200f, Travel = 0.24f, AntiRoll = 9000f, MassHeight = 0.36f;
        /// <summary>Quanto sofre menos na neve funda, na lama e na grama: 1 = nada.</summary>
        public float OffRoad;
        /// <summary>Motor a diesel, e motor atrás da cabine (a batida que o machuca vem de trás).</summary>
        public bool Diesel, RearEngine;

        /// <summary>Tipo de motor, pela ficha e pelas peças montadas.</summary>
        public EngineKind Engine { get { return Diesel ? EngineKind.Diesel : Turbo >= 0.6f ? EngineKind.Turbo : Cylinders >= 8 ? EngineKind.V8 : EngineKind.Aspirated; } }

        /// <summary>
        /// Diferenciais. Lock: quanto o do eixo consegue mandar para a roda que gira menos (0 = aberto, 1 = bloqueado).
        /// Center: quanto o central passa de um eixo para o outro; só existe na tração integral.
        /// </summary>
        public float Lock { get { return OffRoad >= 0.5f ? 0.70f : Front <= 0f || Grip >= 1.08f ? 0.32f : 0.28f; } }
        public float Center { get { return Front <= 0f || Front >= 1f ? 0f : OffRoad >= 0.5f ? 0.30f : 0.18f; } }

        // Som.
        public int Cylinders = 4;
        public float Depth = 1f, Rough = 0.5f, Turbo = 1f;
        /// <summary>Escapamento aberto: 0 = de fábrica, 1 = sem abafador.</summary>
        public float Loud;
        /// <summary>Carros com a mesma voz dividem os sons do motor.</summary>
        public string Voice;

        // Peças: quem preenche é CarParts.Apply.
        /// <summary>Quanto fogo sai do escapamento, de 0 a 1.</summary>
        public float Flames = 0.25f;
        public bool AntiLag;
        /// <summary>Tempo da troca de marcha e rapidez com que a turbina enche.</summary>
        public float ShiftTime = 0.16f, Spool = 1.6f;
        /// <summary>Grossura da ponteira do escapamento.</summary>
        public float PipeSize = 1f;

        // Criador de carros: quem preenche é CarBuild.Apply.
        /// <summary>Carros que doaram a frente e a traseira (null = as próprias).</summary>
        public CarSpec NoseOf, TailOf;
        /// <summary>Peças de kit no desenho: para-lamas largos, compressor no capô, escape lateral e por aí vai.</summary>
        public float Wide;
        public bool Blower, SidePipes, Snorkel, Splitter, Rack, Louvers, Fin;
        public int Armor, Spikes;
        /// <summary>Parte da pancada que a blindagem segura, de 0 a 1.</summary>
        public float Tough;

        public CarSpec Copy() { return (CarSpec)MemberwiseClone(); }

        /// <summary>Ponteira direita do modelo pronto (a esquerda é o espelho); zero = calculada pelas medidas.</summary>
        public Vector3 Exhaust;

        /// <summary>Saídas do escapamento, no espaço do carro; "exit" é para onde o fogo sai.</summary>
        public Vector3[] Pipes(out Vector3 exit)
        {
            if (Open)
            {
                exit = new Vector3(0f, 0.86f, -0.5f);
                return new[] { new Vector3(-0.20f, Cabin[6] + Lift + 0.32f, Cabin[1] - 0.50f), new Vector3(0.20f, Cabin[6] + Lift + 0.32f, Cabin[1] - 0.50f) };
            }
            exit = Vector3.back;
            if (Exhaust != Vector3.zero) return new[] { Exhaust, new Vector3(-Exhaust.x, Exhaust.y, Exhaust.z) };
            float x = Keys[0][3] * 0.56f, y = Keys[0][1] + Lift - 0.10f, z = Keys[0][0] - (Round ? 0.035f : 0.09f);
            return Cylinders >= 6 ? new[] { new Vector3(x, y, z), new Vector3(-x, y, z) } : new[] { new Vector3(x, y, z) };
        }

        /// <summary>Potência e torque aproximados, para a ficha.</summary>
        public int Horsepower { get { return Mathf.RoundToInt(380f * Torque * Redline * 0.8333f / 7127f); } }

        // Medidas (metros). Origem no chão, +Z é a frente.
        public float WheelRadius = 0.33f, TyreWidth = 0.23f, HalfTrack = 0.79f, FrontAxle = 1.28f, RearAxle = -1.27f, Arch = 0.415f;
        /// <summary>Altura extra da carroceria.</summary>
        public float Lift;
        // z, assoalho, topo (capô ou linha da cintura), meia largura
        public float[][] Keys;
        // Cabine: base (frente, trás, meia largura), teto (frente, trás, meia largura), alturas da cintura e do teto.
        public float[] Cabin;
        /// <summary>Arquivo com a carroceria e as rodas modeladas à mão (ModelFile); null = o desenho sai das medidas abaixo, que aqui só servem para batidas e acessórios.</summary>
        public string Model;
        /// <summary>Não troca a frente, a traseira nem a cabine no criador, e também não doa as suas.</summary>
        public bool Fixed { get { return Open || Model != null; } }
        public bool Bed, Open, Spare, Boxy, Round;
        /// <summary>Motor central e frente em cunha: para-choques baixos.</summary>
        public bool Low;
        /// <summary>Carro de rua: sem para-barro, antena nem tomada de ar de rally.</summary>
        public bool Street;
        /// <summary>Carro de loja: sem número na porta, sem barra nem saídas de ar; usa Face e placa com o nome.</summary>
        public bool Clean;
        public Front Face;
        /// <summary>Quatro portas; para-lamas de utilitário na cor do carro; teto preto; barras no teto; saídas de ar e tomada no capô; para-choque preto saliente.</summary>
        public bool Doors4, Painted, BlackRoof, Rails, Vents, Scoop, Bumper;
        /// <summary>Raio dos faróis redondos (0 = farol comum) e lanternas redondas por lado.</summary>
        public float Round4;
        public int RoundTail;
        /// <summary>Altura do farol; 0 = a de sempre.</summary>
        public float Slim;
        public float LampTall { get { return Slim > 0f ? Slim : Boxy ? 0.17f : 0.125f; } }
        /// <summary>Resistência do ar e pressão sobre as rodas.</summary>
        public float Drag = 0.42f, Downforce = 1.6f;
        /// <summary>Visual de fábrica: pintura, adesivo, acabamento, cor do adesivo, roda e cor da roda.</summary>
        public int[] Look = { 0, 2, 0, 4, 0, 0 };
        /// <summary>Quantas luzes auxiliares na frente e onde ficam.</summary>
        public int Lamps = 4;
        public bool RoofLamps;
        /// <summary>Asa que vem de fábrica (índice em CarLook.Wings).</summary>
        public int Wing = 1;

        public Vector3 DriverEye { get { return new Vector3(-0.36f, Cabin[7] - 0.255f + Lift, Cabin[3] - 0.44f); } }

        public Vector3 BonnetEye { get { return new Vector3(0f, Cabin[6] + 0.175f + Lift, Cabin[0] - 0.30f); } }
        public Vector3 SteeringPivot { get { return DriverEye + new Vector3(0f, -0.20f, 0.58f); } }

        /// <summary>Notas de 0 a 1 para a loja.</summary>
        public float SpeedScore { get { return Mathf.Clamp01((TopSpeedKmh - 150f) / 220f); } }
        public float PowerScore { get { return Mathf.Clamp01((Torque * 1250f / Mass * (Front > 0.2f && Front < 0.8f ? 1.06f : 0.96f) - 0.45f) / 2.9f); } }
        public float GripScore { get { return Mathf.Clamp01((Grip - 0.82f) / 0.56f); } }
        public float OffRoadScore { get { return Mathf.Clamp01(0.2f + OffRoad * 1.2f); } }

        public float TopSpeedKmh { get { return Redline / (FinalDrive * Ratios[6]) * 2f * Mathf.PI / 60f * WheelRadius * 3.6f; } }

        static float[] K(float z, float low, float top, float half) { return new[] { z, low, top, half }; }

        /// <summary>Carroceria original do jogo; as outras partem de tabelas próprias.</summary>
        static readonly float[][] Hatch =
        {
            K(-2.08f, 0.46f, 0.93f, 0.755f), K(-2.00f, 0.36f, 0.965f, 0.815f), K(-1.80f, 0.29f, 0.985f, 0.85f), K(-1.27f, 0.235f, 0.985f, 0.885f),
            K(-0.70f, 0.215f, 0.965f, 0.878f), K(0.20f, 0.215f, 0.945f, 0.875f), K(0.85f, 0.215f, 0.93f, 0.88f), K(1.28f, 0.225f, 0.875f, 0.885f),
            K(1.66f, 0.24f, 0.80f, 0.862f), K(1.90f, 0.26f, 0.725f, 0.81f), K(2.05f, 0.29f, 0.645f, 0.735f), K(2.12f, 0.36f, 0.56f, 0.665f)
        };

        static readonly CarSpec[] Cars =
        {
            new CarSpec
            {
                Key = "compacto", Look = new[] { 0, 2, 0, 4, 0, 0 }, Brand = "NORVI", Name = "KISKA R", Kind = "COMPACTO", Summary = "Leve e fácil de controlar", Price = 0,
                Keys = Hatch, Cabin = new[] { 1.02f, -2.03f, 0.765f, 0.22f, -1.62f, 0.575f, 0.945f, 1.425f }
            },
            new CarSpec
            {
                Key = "buggy", Look = new[] { 2, 6, 0, 4, 4, 2 }, Brand = "CALANGO", Name = "DUNA 2", Kind = "BUGGY", Summary = "Só tubos e motor: salta como ninguém", Price = 5200,
                RearEngine = true, Mass = 860f, Torque = 0.98f, Redline = 8200f, FinalDrive = 5.8f, Front = 0.35f, Grip = 0.98f, Brakes = 0.8f, SteerSlow = 38f, SteerFast = 14.5f,
                Spring = 27000f, Damper = 3300f, Travel = 0.36f, AntiRoll = 6500f, MassHeight = 0.40f, OffRoad = 0.6f,
                Cylinders = 4, Depth = 0.85f, Rough = 0.7f, Turbo = 0.2f, Wing = 0, Open = true, Lamps = 2, RoofLamps = true, Spare = true,
                WheelRadius = 0.38f, TyreWidth = 0.28f, HalfTrack = 0.88f, FrontAxle = 1.32f, RearAxle = -1.22f, Arch = 0.45f, Lift = 0.10f,
                Keys = new[]
                {
                    K(-1.60f, 0.46f, 0.72f, 0.42f), K(-1.50f, 0.36f, 0.80f, 0.50f), K(-1.20f, 0.30f, 0.84f, 0.55f), K(-0.80f, 0.26f, 0.80f, 0.62f),
                    K(-0.40f, 0.25f, 0.74f, 0.66f), K(0.20f, 0.25f, 0.74f, 0.66f), K(0.60f, 0.25f, 0.78f, 0.62f), K(1.00f, 0.27f, 0.78f, 0.52f),
                    K(1.30f, 0.29f, 0.72f, 0.45f), K(1.55f, 0.32f, 0.65f, 0.38f), K(1.72f, 0.35f, 0.57f, 0.32f), K(1.80f, 0.40f, 0.50f, 0.27f)
                },
                Cabin = new[] { 0.66f, -1.10f, 0.66f, 0.18f, -0.72f, 0.52f, 0.76f, 1.52f }
            },
            new CarSpec
            {
                Key = "classico", Look = new[] { 7, 1, 0, 4, 1, 1 }, Brand = "SOLARE", Name = "1968 CORSÁRIO", Kind = "CLÁSSICO", Summary = "Charme antigo e traseira solta", Price = 6500,
                RearEngine = true, Mass = 980f, Torque = 0.90f, Redline = 7600f, FinalDrive = 4.9f, Front = 0f, Grip = 1.02f, Brakes = 0.92f, SteerSlow = 37f, SteerFast = 14f,
                Spring = 30000f, Damper = 3400f, Travel = 0.25f, AntiRoll = 7000f, MassHeight = 0.34f,
                Cylinders = 6, Depth = 1.05f, Rough = 0.6f, Turbo = 0f, Wing = 0, Round = true, Lamps = 2,
                WheelRadius = 0.32f, TyreWidth = 0.20f, HalfTrack = 0.74f, FrontAxle = 1.20f, RearAxle = -1.16f, Arch = 0.395f,
                Keys = new[]
                {
                    K(-2.05f, 0.46f, 0.72f, 0.60f), K(-1.96f, 0.37f, 0.80f, 0.71f), K(-1.72f, 0.29f, 0.865f, 0.79f), K(-1.16f, 0.235f, 0.90f, 0.838f),
                    K(-0.70f, 0.215f, 0.885f, 0.815f), K(0.20f, 0.215f, 0.875f, 0.800f), K(0.75f, 0.215f, 0.865f, 0.812f), K(1.20f, 0.225f, 0.845f, 0.835f),
                    K(1.60f, 0.25f, 0.80f, 0.79f), K(1.85f, 0.28f, 0.735f, 0.71f), K(1.99f, 0.32f, 0.655f, 0.61f), K(2.05f, 0.39f, 0.57f, 0.53f)
                },
                Cabin = new[] { 0.64f, -1.52f, 0.70f, 0.06f, -0.82f, 0.53f, 0.875f, 1.29f }
            },
            new CarSpec
            {
                Key = "prototipo", Look = new[] { 4, 5, 3, 0, 2, 4 }, Low = true, Brand = "KAIRÓS", Name = "K1 PROTO", Kind = "PROTÓTIPO", Summary = "O mais rápido de todos", Price = 12000,
                RearEngine = true, Mass = 1080f, Torque = 1.38f, Redline = 8400f, FinalDrive = 4.75f, Grip = 1.12f, Brakes = 1.25f, SteerSlow = 34f, SteerFast = 13f,
                Spring = 42000f, Damper = 5000f, Travel = 0.22f, AntiRoll = 13000f, MassHeight = 0.29f,
                Cylinders = 5, Depth = 1f, Rough = 0.45f, Turbo = 1.3f, Wing = 4, Lamps = 0,
                WheelRadius = 0.34f, TyreWidth = 0.27f, HalfTrack = 0.84f, FrontAxle = 1.34f, RearAxle = -1.30f, Arch = 0.43f,
                Keys = new[]
                {
                    K(-2.20f, 0.42f, 0.88f, 0.84f), K(-2.10f, 0.32f, 0.935f, 0.90f), K(-1.85f, 0.25f, 0.955f, 0.93f), K(-1.30f, 0.20f, 0.945f, 0.955f),
                    K(-0.70f, 0.17f, 0.885f, 0.88f), K(0.20f, 0.17f, 0.845f, 0.86f), K(0.80f, 0.17f, 0.815f, 0.90f), K(1.34f, 0.19f, 0.78f, 0.950f),
                    K(1.76f, 0.20f, 0.695f, 0.93f), K(2.05f, 0.21f, 0.585f, 0.88f), K(2.22f, 0.23f, 0.475f, 0.82f), K(2.30f, 0.27f, 0.39f, 0.76f)
                },
                Cabin = new[] { 1.00f, -1.92f, 0.72f, 0.02f, -0.78f, 0.47f, 0.855f, 1.245f }
            }
        };

        /// <summary>Carros à venda em ordem de preço, que é também a de desempenho.</summary>
        public static readonly CarSpec[] All = Line(Cars, Garage.Cars, Fleet.Cars);

        static CarSpec[] Line(params CarSpec[][] lists)
        {
            System.Collections.Generic.List<CarSpec> all = new System.Collections.Generic.List<CarSpec>();
            foreach (CarSpec[] l in lists) all.AddRange(l);
            all.Sort((a, b) => a.Price.CompareTo(b.Price));
            return all.ToArray();
        }

        static CarSpec() { foreach (CarSpec s in All) s.Refine(); Nicknames.Apply(1); }

        /// <summary>Para-choques cheios e verticais, como nos carros de verdade: as tabelas terminam em cunha.</summary>
        void Refine()
        {
            Voice = Key + ".0.0";
            if (Fixed) return;
            float k = Clean ? 0.35f : Low ? 0.45f : Round ? 0.6f : Boxy ? 0.8f : 1f;
            Keys = (float[][])Keys.Clone();
            int n = Keys.Length;
            float[][] change = { K(0f, -0.09f, 0f, 0.035f), K(0f, -0.05f, 0.005f, 0.012f), K(0f, -0.02f, 0.035f, 0.022f), K(0f, -0.05f, 0.060f, 0.045f), K(0f, -0.075f, 0.062f, 0.045f) };
            int[] at = { 0, 1, n - 3, n - 2, n - 1 };
            for (int i = 0; i < at.Length; i++)
            {
                float[] o = Keys[at[i]];
                Keys[at[i]] = K(o[0], o[1] + change[i][1] * k, o[2] + change[i][2] * k, o[3] + change[i][3] * k);
            }
        }

        // ------------------------------------------------------------ desenho feito no shader do carro
        /// <summary>Onde a janela de trás termina e onde ficam as colunas, no espaço do carro.</summary>
        public Vector4 Pillars
        {
            get
            {
                float f1 = Cabin[3], r1 = Cabin[4];
                return new Vector4(Mathf.Min(0.36f, 0.13f * (Cabin[0] - Cabin[1])), Mathf.Lerp(f1, r1, Bed ? (FourDoors ? 0.44f : 0.9f) : FourDoors ? 0.36f : 0.42f), Boxy && !Bed ? Mathf.Lerp(f1, r1, 0.72f) : -99f, Round ? 0.06f : 0.035f);
            }
        }
        public bool FourDoors { get { return Doors4 || Key == "compacto"; } }
        public Vector4 CabinBase { get { return new Vector4(Cabin[0], Cabin[1], Cabin[2], Cabin[6] + Lift - 0.03f); } }
        public Vector4 CabinTop { get { return new Vector4(Cabin[3], Cabin[4], Cabin[5], Cabin[7] + Lift); } }
        /// <summary>Vãos das portas: começo, coluna, fim da porta de trás e altura da soleira.</summary>
        public Vector4 Doors
        {
            get
            {
                if (Fixed) return new Vector4(-99f, -99f, -99f, 0f); // os vãos do modelo já são de verdade
                float front = Mathf.Min(Cabin[0] - 0.16f, FrontAxle - Arch - 0.10f), pillar = Pillars.y - 0.02f;
                return new Vector4(front, pillar, Bed ? Cabin[1] - 0.02f : FourDoors ? RearAxle + Arch + 0.02f : -99f, 0.34f + Lift * 1.4f);
            }
        }
        /// <summary>Vãos do capô (frente e trás) e da tampa do porta-malas; o último é a meia largura.</summary>
        public Vector4 Lids
        {
            get
            {
                if (Fixed) return new Vector4(99f, 99f, -99f, 0.5f);
                return new Vector4(Keys[Keys.Length - 1][0] - 0.17f, Cabin[0] + 0.05f, Cabin[1] - Keys[0][0] > 0.35f && !Bed ? Cabin[1] - 0.04f : -99f, Keys[Keys.Length - 4][3] * 0.80f);
            }
        }

        public static int IndexOf(string key)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Key == key) return i;
            return 0;
        }
    }

    /// <summary>Escolhas de personalização de um carro. Cada número é uma posição nas listas abaixo.</summary>
    public class CarLook
    {
        public int Paint, Finish, Wheel, Rim, Wing, Decal, DecalColor, Number = 7, Light, Height = 1;
        /// <summary>Criador: carro que doa a frente, a traseira e a cabine (0 = original, senão a posição em Kit.All mais um), kit próprio, blindagem e espinhos.</summary>
        public int Nose, Tail, Cab, Kit, Armor, Spikes;
        public bool Modified { get { return Nose + Tail + Cab + Kit + Armor + Spikes > 0; } }
        /// <summary>O que muda a malha, para carros iguais dividirem a mesma.</summary>
        public string Shape { get { return Nose + "." + Tail + "." + Cab + "." + Kit + "." + Armor + "." + Spikes; } }

        public static readonly string[] Finishes = { "BRILHANTE", "METÁLICA", "FOSCA", "PEROLADA", "CROMADA" };
        public static readonly string[] Wheels = { "SEIS RAIOS", "CINCO RAIOS", "MULTIRRAIOS", "FECHADA", "AÇO" };
        public static readonly string[] Wings = { "SEM ASA", "DUPLA", "ALTA", "NO TETO", "GIGANTE" };
        public static readonly string[] Decals = { "NENHUM", "DUAS FAIXAS", "RAIO", "SAIA E BLUSA", "BANDEIRADA", "CHAMAS", "BLOCOS" };
        public static readonly string[] Heights = { "BAIXA", "NORMAL", "ALTA" };
        public static readonly string[] Lights = { "BRANCO", "AMARELO", "AZULADO", "VERDE", "ROSA" };

        public static readonly Color[] Paints =
        {
            C(0.72f, 0.03f, 0.02f), C(0.03f, 0.12f, 0.50f), C(0.85f, 0.45f, 0.03f), C(0.04f, 0.30f, 0.14f), C(0.88f, 0.88f, 0.86f), C(0.03f, 0.03f, 0.035f),
            C(0.90f, 0.72f, 0.05f), C(0.02f, 0.45f, 0.52f), C(0.36f, 0.05f, 0.42f), C(0.80f, 0.12f, 0.35f), C(0.42f, 0.44f, 0.47f), C(0.34f, 0.20f, 0.10f)
        };
        public static readonly Color[] LightColors = { C(1f, 0.97f, 0.90f), C(1f, 0.76f, 0.24f), C(0.62f, 0.82f, 1f), C(0.45f, 1f, 0.55f), C(1f, 0.50f, 0.80f) };
        public static readonly Color[] Rims =
        {
            C(0.55f, 0.40f, 0.14f), C(0.60f, 0.61f, 0.63f), C(0.05f, 0.05f, 0.055f), C(0.86f, 0.86f, 0.85f), C(0.62f, 0.05f, 0.03f), C(0.05f, 0.20f, 0.55f)
        };

        static Color C(float r, float g, float b) { return new Color(r, g, b, 1f); }

        /// <summary>Visual de fábrica.</summary>
        public static CarLook For(CarSpec spec)
        {
            int[] l = spec.Look;
            return new CarLook { Paint = l[0], Decal = l[1], Finish = l[2], DecalColor = l[3], Wheel = l[4], Rim = l[5], Wing = spec.Wing };
        }

        /// <summary>Muda uma parte e dá a volta no fim da lista.</summary>
        public void Step(int part, int way, CarSpec own = null)
        {
            switch (part)
            {
                case 0: Paint = Turn(Paint, way, Paints.Length); break;
                case 1: Finish = Turn(Finish, way, Finishes.Length); break;
                case 2: Wheel = Turn(Wheel, way, Wheels.Length); break;
                case 3: Rim = Turn(Rim, way, Rims.Length); break;
                case 4: Wing = Turn(Wing, way, Wings.Length); break;
                case 5: Decal = Turn(Decal, way, Decals.Length); break;
                case 6: DecalColor = Turn(DecalColor, way, Paints.Length); break;
                case 7: Number = Turn(Number, way, 100); break;
                case 8: Light = Turn(Light, way, Lights.Length); break;
                case 9: Height = Turn(Height, way, Heights.Length); break;
                case 10: Nose = Donate(Nose, way, own); break;
                case 11: Tail = Donate(Tail, way, own); break;
                case 12: Cab = Donate(Cab, way, own); break;
                case 13: Kit = 1 - Kit; break;
                case 14: Armor = Turn(Armor, way, CarBuild.Armors.Length); break;
                case 15: Spikes = Turn(Spikes, way, CarBuild.Spikes.Length); break;
            }
        }

        /// <summary>Próximo doador: pula o próprio carro e os de tubo, que não têm lataria para doar. Carro de tubo também não recebe.</summary>
        static int Donate(int v, int way, CarSpec own)
        {
            if (own == null || own.Fixed) return 0;
            CarSpec d;
            do { v = Turn(v, way, RallyCar.Kit.All.Length + 1); d = RallyCar.Kit.Donor(v); } while (d != null && (d.Fixed || d.Key == own.Key));
            return v;
        }

        static int Turn(int v, int way, int count) { return ((v + way) % count + count) % count; }

        /// <summary>Quanto a suspensão levanta ou abaixa a carroceria.</summary>
        public float Raise { get { return (Height - 1) * 0.045f; } }

        public string Save()
        {
            return Paint + "," + Finish + "," + Wheel + "," + Rim + "," + Wing + "," + Decal + "," + DecalColor + "," + Number + "," + Light + "," + Height + "," + Nose + "," + Tail + "," + Cab + "," + Kit + "," + Armor + "," + Spikes;
        }

        /// <summary>Lê o texto salvo; valores fora da lista (versão antiga ou arquivo estragado) voltam ao padrão.</summary>
        public static CarLook Load(string text, CarSpec spec)
        {
            CarLook look = For(spec);
            string[] p = (text ?? "").Split(',');
            if (p.Length != 10 && p.Length != 16) return look; // 10: visual gravado antes do criador de carros
            int[] v = new int[16], count = { Paints.Length, Finishes.Length, Wheels.Length, Rims.Length, Wings.Length, Decals.Length, Paints.Length, 100, Lights.Length, Heights.Length, RallyCar.Kit.All.Length + 1, RallyCar.Kit.All.Length + 1, RallyCar.Kit.All.Length + 1, 2, CarBuild.Armors.Length, CarBuild.Spikes.Length };
            for (int i = 0; i < p.Length; i++) if (!int.TryParse(p[i], out v[i]) || v[i] < 0 || v[i] >= count[i]) return look;
            look.Paint = v[0]; look.Finish = v[1]; look.Wheel = v[2]; look.Rim = v[3]; look.Wing = v[4];
            look.Decal = v[5]; look.DecalColor = v[6]; look.Number = v[7]; look.Light = v[8]; look.Height = v[9];
            look.Nose = v[10]; look.Tail = v[11]; look.Cab = v[12]; look.Kit = v[13]; look.Armor = v[14]; look.Spikes = v[15];
            return look;
        }
    }
}
