using UnityEngine;

namespace RallyCar
{
    /// <summary>Desenho da frente de um carro de rua: boca de cima, boca de baixo e o que vai dentro delas.</summary>
    public class Front
    {
        public enum Fill { Mesh, Slats, Bars, Slots, Twin, Block }

        public Fill Style;
        /// <summary>Altura de baixo e de cima (0 a 1 na frente do carro) e meia largura embaixo e em cima (1 = de farol a farol).</summary>
        public float Low = 0.66f, High = 0.90f, WideLow = 0.92f, WideHigh = 1f;
        /// <summary>Entrada do para-choque: alturas e meias larguras (1 = largura toda). Alta igual à baixa = sem entrada.</summary>
        public float MouthLow = 0.08f, MouthHigh = 0.56f, MouthWideLow = 0.74f, MouthWideHigh = 0.58f;
        /// <summary>Contorno da boca de cima: 0 nenhum, 1 cromado, 2 vermelho, 3 preto.</summary>
        public int Frame;
        /// <summary>Nichos dos cantos do para-choque.</summary>
        public bool Corners = true;
        /// <summary>Altura da placa com o nome.</summary>
        public float Plate = 0.36f;
        /// <summary>Filete vermelho no lábio de baixo.</summary>
        public bool RedLip;
    }

    /// <summary>
    /// Carros de rua, SUVs e picapes com as proporções dos modelos que a gente vê na rua. Cada ficha é pequena: comprimento,
    /// largura, altura e entre-eixos geram a carroceria inteira. Marcas e emblemas não existem; o nome é sorteado (Nicknames).
    /// </summary>
    public static class Fleet
    {
        enum Form { Sedan, Hatch, Coupe, Wedge, Suv, Truck, Jeep, Old }

        /// <param name="horses">Potência de fábrica; no jogo todos saem preparados, com 30% a mais.</param>
        /// <param name="size">Comprimento, meia largura, altura e entre-eixos, em metros.</param>
        /// <param name="nose">Balanço da frente, altura do capô no para-brisa, altura do capô na frente e quanto a frente cai.</param>
        /// <param name="belt">Linha da cintura, altura da tampa de trás e raio das rodas.</param>
        /// <param name="roof">Para-brisa embaixo, vidro de trás embaixo, teto na frente, teto atrás (z) e meia largura do teto.</param>
        static CarSpec Make(string key, Form form, string kind, string summary, int price, int horses, float mass, float top, float redline, float[] size, float[] nose, float[] belt, float[] roof, int[] look, Front front)
        {
            float half = size[1], tyre = form == Form.Wedge ? 0.30f : form == Form.Coupe ? 0.27f : form == Form.Truck || form == Form.Jeep ? 0.27f : form == Form.Old ? 0.19f : 0.235f;
            bool tall = form == Form.Suv || form == Form.Truck || form == Form.Jeep;
            float lift = form == Form.Truck || form == Form.Jeep ? 0.13f : form == Form.Suv ? 0.07f : 0f, r = belt[2];
            CarSpec s = new CarSpec
            {
                Key = key, Brand = "", Name = key.ToUpperInvariant(), Kind = kind, Summary = summary, Price = price, Look = look, Face = front,
                Street = true, Clean = true, Lamps = 0, Wing = 0, Boxy = tall, Low = form == Form.Wedge, Bed = form == Form.Truck, Doors4 = form != Form.Coupe && form != Form.Wedge && form != Form.Old,
                Mass = mass, Redline = redline, Torque = 1.3f * horses / (redline * 0.04443f), FinalDrive = redline * 0.37699f * r / (0.9f * top),
                Spring = 29f * mass, Damper = 3.3f * mass, AntiRoll = (tall ? 9.2f : 8.6f) * mass, MassHeight = tall ? 0.42f : form == Form.Wedge ? 0.29f : 0.34f,
                Travel = form == Form.Truck || form == Form.Jeep ? 0.30f : tall ? 0.27f : 0.23f,
                WheelRadius = r, TyreWidth = tyre, HalfTrack = half - tyre * 0.5f - 0.005f, FrontAxle = size[3] * 0.5f + 0.03f, RearAxle = -size[3] * 0.5f + 0.03f, Arch = r + (tall ? 0.088f : 0.078f), Lift = lift
            };
            float fa = s.FrontAxle, ra = s.RearAxle, z1 = fa + nose[0], z0 = z1 - size[0], ground = tall ? 0.24f : form == Form.Wedge ? 0.165f : 0.205f;
            // Traseira e frente: reta nos utilitários, afilada nos carros.
            float q = form == Form.Truck || form == Form.Jeep ? 1f : tall ? 0.75f : form == Form.Hatch || form == Form.Old ? 0.55f : 0.35f;
            float[] wide = { Mathf.Lerp(0.82f, 0.915f, q), Mathf.Lerp(0.90f, 0.955f, q), Mathf.Lerp(0.955f, 0.985f, q), 1f, 0.990f, 0.985f, 0.992f, 1f, Mathf.Lerp(0.972f, 0.985f, q), Mathf.Lerp(0.915f, 0.950f, q), Mathf.Lerp(0.845f, 0.895f, q), Mathf.Lerp(0.775f, 0.835f, q) };
            float[] under = { 0.235f, 0.135f, 0.065f, 0.015f, 0f, 0f, 0f, 0.01f, 0.022f, 0.040f, 0.070f, 0.135f };
            float ht = belt[1], b = belt[0], hc = nose[1], hn = nose[2], drop = nose[3];
            float[] over = { ht - 0.065f, ht - 0.012f, ht, Mathf.Lerp(ht, b, 0.35f), b + 0.008f, b, hc, Mathf.Lerp(hc, hn, 0.40f), Mathf.Lerp(hc, hn, 0.74f), hn, hn - drop * 0.42f, hn - drop };
            float[] at = { z0, z0 + 0.08f, z0 + 0.30f, ra, ra + 0.60f, 0.20f, fa - 0.50f, fa, Mathf.Lerp(fa, z1, 0.46f), Mathf.Lerp(fa, z1, 0.76f), z1 - 0.075f, z1 };
            if (at[2] > ra - 0.08f) at[2] = (z0 + ra) * 0.5f;
            s.Keys = new float[12][];
            // A lataria fica um pouco para dentro: os para-lamas completam a largura.
            for (int i = 0; i < 12; i++) s.Keys[i] = new[] { at[i], ground + under[i] * (tall ? 0.75f : 1f) - lift * 0.4f, over[i] - lift, (half - 0.03f) * wide[i] };
            s.Cabin = new[] { roof[0], roof[1], half - (form == Form.Jeep ? 0.085f : 0.115f), roof[2], roof[3], roof[4], b - 0.01f - lift, size[2] - 0.045f - lift };
            return s;
        }

        static float[] F(params float[] v) { return v; }
        static int[] L(params int[] v) { return v; }

        /// <summary>Ajustes finos que só alguns carros têm.</summary>
        static CarSpec With(CarSpec s, System.Action<CarSpec> change) { change(s); return s; }

        // Visual: pintura, adesivo, acabamento, cor do adesivo, roda, cor da roda.
        public static readonly CarSpec[] Cars =
        {
            With(Make("sedanovo", Form.Sedan, "SEDÃ", "O carro do tio: nunca quebra", 1300, 215, 1340f, 212f, 6800f, F(4.63f, 0.89f, 1.445f, 2.70f), F(0.93f, 0.985f, 0.82f, 0.13f), F(0.965f, 1.075f, 0.335f), F(1.16f, -1.72f, 0.28f, -0.92f, 0.575f), L(4, 0, 3, 0, 2, 1),
                new Front { Low = 0.72f, High = 0.90f, WideLow = 0.88f, Style = Front.Fill.Slats, MouthLow = 0.06f, MouthHigh = 0.64f, MouthWideLow = 0.86f, MouthWideHigh = 0.60f, Plate = 0.52f }),
                s => { s.Slim = 0.105f; s.Front = 0.62f; s.Grip = 1.02f; s.Cylinders = 4; s.Depth = 1.05f; s.Rough = 0.25f; s.Turbo = 0.3f; }),
            With(Make("hatchveloz", Form.Hatch, "HATCH ESPORTIVO", "Asa gigante e giro lá em cima", 4400, 340, 1390f, 262f, 8000f, F(4.56f, 0.94f, 1.43f, 2.70f), F(0.94f, 0.965f, 0.80f, 0.13f), F(0.955f, 1.08f, 0.345f), F(1.14f, -1.98f, 0.24f, -1.10f, 0.58f), L(5, 0, 0, 0, 1, 2),
                new Front { Low = 0.72f, High = 0.90f, MouthLow = 0.08f, MouthHigh = 0.62f, MouthWideLow = 0.72f, MouthWideHigh = 0.64f, Plate = 0.50f, RedLip = true }),
                s => { s.Slim = 0.1f; s.Front = 0.60f; s.Grip = 1.10f; s.Brakes = 1.3f; s.Cylinders = 4; s.Depth = 0.9f; s.Rough = 0.4f; s.Turbo = 1.2f; s.Wing = 2; s.Scoop = true; }),
            With(Make("amarelao", Form.Coupe, "MUSCLE", "V8 com duas faixas e zero juízo", 7200, 480, 1690f, 285f, 6700f, F(4.78f, 0.95f, 1.35f, 2.81f), F(0.93f, 0.985f, 0.89f, 0.10f), F(0.985f, 1.045f, 0.355f), F(0.92f, -1.78f, 0.00f, -0.86f, 0.555f), L(6, 1, 0, 5, 1, 2),
                new Front { Low = 0.73f, High = 0.92f, WideLow = 0.98f, MouthLow = 0.10f, MouthHigh = 0.64f, MouthWideLow = 0.80f, MouthWideHigh = 0.74f, Frame = 3, Plate = 0.53f }),
                s => { s.Slim = 0.085f; s.Front = 0f; s.Grip = 1.08f; s.Brakes = 1.3f; s.SteerSlow = 37f; s.Cylinders = 8; s.Depth = 1.55f; s.Rough = 0.9f; s.Turbo = 0f; s.Wing = 1; s.Vents = true; }),
            With(Make("cavalobravo", Form.Coupe, "MUSCLE", "Relincha mais do que anda", 7600, 490, 1720f, 285f, 7300f, F(4.79f, 0.955f, 1.38f, 2.72f), F(0.98f, 1.00f, 0.875f, 0.14f), F(0.975f, 1.045f, 0.355f), F(0.86f, -1.96f, -0.06f, -0.94f, 0.56f), L(1, 0, 1, 0, 2, 2),
                new Front { Low = 0.54f, High = 0.90f, WideLow = 0.80f, WideHigh = 0.98f, Frame = 3, MouthLow = 0.08f, MouthHigh = 0.38f, MouthWideLow = 0.74f, MouthWideHigh = 0.62f, Plate = 0.46f }),
                s => { s.Slim = 0.1f; s.Front = 0f; s.Grip = 1.08f; s.Brakes = 1.3f; s.SteerSlow = 38f; s.Cylinders = 8; s.Depth = 1.45f; s.Rough = 0.95f; s.Turbo = 0f; s.Wing = 1; s.Vents = true; }),
            With(Make("vermelhinha", Form.Wedge, "SUPERCARRO", "Motor no meio e boleto no alto", 23500, 720, 1430f, 335f, 8300f, F(4.57f, 0.975f, 1.215f, 2.65f), F(1.02f, 0.83f, 0.61f, 0.17f), F(0.90f, 0.985f, 0.345f), F(1.02f, -1.74f, 0.05f, -0.62f, 0.50f), L(0, 0, 0, 5, 1, 2),
                new Front { Low = 0.1f, High = 0.1f, MouthLow = 0.14f, MouthHigh = 0.66f, MouthWideLow = 0.84f, MouthWideHigh = 0.94f, Corners = false, Plate = 0.42f }),
                s => { s.Front = 0.15f; s.Grip = 1.22f; s.Brakes = 1.6f; s.Cylinders = 8; s.Depth = 0.85f; s.Rough = 0.35f; s.Turbo = 0.5f; s.Downforce = 2.6f; s.RoundTail = 1; }),
            With(Make("touroalto", Form.Suv, "SUPER SUV", "Sobe guia a trezentos por hora", 18000, 680, 2050f, 308f, 6900f, F(5.11f, 1.00f, 1.64f, 3.00f), F(0.95f, 1.16f, 1.00f, 0.13f), F(1.13f, 1.20f, 0.385f), F(1.28f, -2.02f, 0.34f, -1.30f, 0.62f), L(10, 0, 2, 0, 1, 2),
                new Front { Low = 0.66f, High = 0.88f, WideLow = 0.84f, WideHigh = 0.98f, MouthLow = 0.06f, MouthHigh = 0.58f, MouthWideLow = 0.88f, MouthWideHigh = 0.66f, Frame = 3, Plate = 0.50f }),
                s => { s.Slim = 0.1f; s.Grip = 1.18f; s.Brakes = 1.9f; s.OffRoad = 0.2f; s.Cylinders = 8; s.Depth = 1.2f; s.Rough = 0.5f; s.Turbo = 0.8f; s.Painted = true; s.Wing = 3; }),
            With(Make("dentuco", Form.Coupe, "CUPÊ ESPORTIVO", "Narigão que impõe respeito", 11000, 540, 1700f, 295f, 7600f, F(4.79f, 0.945f, 1.395f, 2.86f), F(0.90f, 0.985f, 0.885f, 0.09f), F(0.975f, 1.06f, 0.355f), F(1.02f, -1.84f, 0.10f, -0.94f, 0.565f), L(4, 0, 3, 5, 2, 2),
                new Front { Style = Front.Fill.Twin, Low = 0.14f, High = 0.95f, MouthLow = 0.10f, MouthHigh = 0.46f, MouthWideLow = 0.34f, MouthWideHigh = 0.30f, Corners = true, Plate = 0.05f }),
                s => { s.Slim = 0.085f; s.Front = 0.30f; s.Grip = 1.16f; s.Brakes = 1.4f; s.Cylinders = 6; s.Depth = 1.0f; s.Rough = 0.4f; s.Turbo = 0.9f; s.BlackRoof = true; }),
            With(Make("patraofino", Form.Sedan, "GRÃ-TURISMO", "Chega quatro pessoas antes do relógio", 15000, 640, 1960f, 312f, 7000f, F(5.05f, 0.975f, 1.445f, 2.95f), F(0.93f, 1.01f, 0.865f, 0.14f), F(0.985f, 1.055f, 0.37f), F(1.10f, -2.14f, 0.16f, -1.06f, 0.575f), L(5, 0, 1, 0, 2, 1),
                new Front { Style = Front.Fill.Bars, Low = 0.46f, High = 0.90f, WideLow = 1.02f, WideHigh = 0.86f, Frame = 1, MouthLow = 0.06f, MouthHigh = 0.34f, MouthWideLow = 0.86f, MouthWideHigh = 0.80f, Plate = 0.30f }),
                s => { s.Slim = 0.105f; s.Front = 0.38f; s.Grip = 1.18f; s.Brakes = 1.8f; s.Cylinders = 8; s.Depth = 1.3f; s.Rough = 0.7f; s.Turbo = 0.7f; }),
            With(Make("monstrojapa", Form.Coupe, "ESPORTIVO 4X4", "Larga como se levasse um chute", 14000, 600, 1740f, 315f, 7200f, F(4.71f, 0.95f, 1.37f, 2.78f), F(0.97f, 1.00f, 0.865f, 0.15f), F(0.985f, 1.06f, 0.36f), F(0.98f, -1.92f, 0.06f, -0.90f, 0.57f), L(1, 0, 0, 0, 1, 2),
                new Front { Low = 0.60f, High = 0.91f, WideLow = 0.62f, WideHigh = 0.74f, Frame = 3, MouthLow = 0.06f, MouthHigh = 0.56f, MouthWideLow = 0.84f, MouthWideHigh = 0.40f, Plate = 0.55f }),
                s => { s.Front = 0.40f; s.Grip = 1.20f; s.Brakes = 1.6f; s.Cylinders = 6; s.Depth = 1.1f; s.Rough = 0.45f; s.Turbo = 1.3f; s.Wing = 1; s.RoundTail = 2; s.Vents = true; }),
            With(Make("executivo", Form.Sedan, "SEDÃ ESPORTIVO", "Terno por fora, foguete por dentro", 12500, 610, 1940f, 308f, 6900f, F(5.01f, 0.975f, 1.425f, 2.93f), F(0.94f, 1.00f, 0.86f, 0.10f), F(0.985f, 1.07f, 0.375f), F(1.08f, -2.10f, 0.16f, -1.02f, 0.575f), L(10, 0, 1, 0, 1, 2),
                new Front { Low = 0.16f, High = 0.92f, WideLow = 0.74f, WideHigh = 0.98f, Frame = 3, MouthLow = 0.1f, MouthHigh = 0.1f, Plate = 0.48f }),
                s => { s.Slim = 0.09f; s.Grip = 1.17f; s.Brakes = 1.8f; s.Cylinders = 8; s.Depth = 1.15f; s.Rough = 0.35f; s.Turbo = 0.9f; }),
            With(Make("carregatudo", Form.Truck, "PICAPE MÉDIA", "Leva a mudança e a sogra", 3900, 290, 2010f, 205f, 5200f, F(5.25f, 0.965f, 1.84f, 3.10f), F(0.90f, 1.20f, 1.09f, 0.08f), F(1.20f, 1.20f, 0.395f), F(1.28f, -1.00f, 0.56f, -0.74f, 0.66f), L(4, 0, 0, 0, 2, 1),
                new Front { Style = Front.Fill.Slats, Low = 0.62f, High = 0.92f, WideLow = 0.96f, WideHigh = 1f, MouthLow = 0.14f, MouthHigh = 0.46f, MouthWideLow = 0.70f, MouthWideHigh = 0.76f, Plate = 0.32f }),
                s => { s.Slim = 0.15f; s.Grip = 0.99f; s.Brakes = 1.4f; s.OffRoad = 0.5f; s.SteerFast = 11f; s.Cylinders = 6; s.Depth = 1.35f; s.Rough = 0.7f; s.Turbo = 0.9f; s.Painted = true; }),
            With(Make("bichao", Form.Truck, "PICAPE GRANDE", "Ocupa duas vagas e meia", 6800, 430, 2380f, 225f, 6000f, F(5.72f, 1.035f, 1.95f, 3.50f), F(0.96f, 1.32f, 1.22f, 0.07f), F(1.28f, 1.28f, 0.42f), F(1.40f, -1.06f, 0.64f, -0.78f, 0.70f), L(0, 0, 0, 0, 1, 2),
                new Front { Style = Front.Fill.Block, Low = 0.44f, High = 0.93f, WideLow = 0.98f, WideHigh = 1f, Frame = 3, MouthLow = 0.1f, MouthHigh = 0.30f, MouthWideLow = 0.60f, MouthWideHigh = 0.64f, Plate = 0.20f }),
                s => { s.Slim = 0.13f; s.Grip = 1.0f; s.Brakes = 1.7f; s.OffRoad = 0.55f; s.SteerFast = 10.5f; s.Cylinders = 8; s.Depth = 1.6f; s.Rough = 0.9f; s.Turbo = 0.2f; }),
            With(Make("parrudo", Form.Truck, "PICAPE MÉDIA", "Atravessa rio com o som ligado", 3500, 280, 1980f, 202f, 5200f, F(5.33f, 0.945f, 1.84f, 3.09f), F(0.99f, 1.19f, 1.06f, 0.09f), F(1.19f, 1.20f, 0.395f), F(1.28f, -1.00f, 0.56f, -0.74f, 0.65f), L(11, 0, 1, 0, 0, 2),
                new Front { Style = Front.Fill.Slats, Low = 0.44f, High = 0.91f, WideLow = 0.98f, WideHigh = 0.80f, Frame = 1, MouthLow = 0.10f, MouthHigh = 0.34f, MouthWideLow = 0.66f, MouthWideHigh = 0.58f, Plate = 0.38f }),
                s => { s.Slim = 0.125f; s.Grip = 0.99f; s.Brakes = 1.4f; s.OffRoad = 0.55f; s.SteerFast = 11f; s.Cylinders = 4; s.Depth = 1.4f; s.Rough = 0.75f; s.Turbo = 1f; }),
            With(Make("quadradao", Form.Jeep, "JIPE DE LUXO", "Caixa de sapato com ar-condicionado", 7000, 420, 2210f, 215f, 6200f, F(4.76f, 1.00f, 1.96f, 3.02f), F(0.86f, 1.30f, 1.24f, 0.05f), F(1.27f, 1.31f, 0.41f), F(1.20f, -2.14f, 0.66f, -2.02f, 0.74f), L(5, 0, 2, 0, 1, 2),
                new Front { Style = Front.Fill.Slots, Low = 0.72f, High = 0.84f, WideLow = 0.86f, WideHigh = 0.86f, MouthLow = 0.20f, MouthHigh = 0.54f, MouthWideLow = 0.92f, MouthWideHigh = 0.94f, Corners = false, Plate = 0.34f }),
                s => { s.Grip = 1.01f; s.Brakes = 1.6f; s.OffRoad = 0.65f; s.SteerFast = 11f; s.Cylinders = 6; s.Depth = 1.3f; s.Rough = 0.5f; s.Turbo = 0.8f; s.Round4 = 0.115f; s.Painted = true; s.Spare = true; }),
            With(Make("cabrito", Form.Jeep, "JIPE", "Sobe parede se deixar", 5000, 330, 1960f, 190f, 6400f, F(4.58f, 0.95f, 1.85f, 3.00f), F(0.74f, 1.22f, 1.17f, 0.04f), F(1.20f, 1.22f, 0.42f), F(0.98f, -2.10f, 0.56f, -2.00f, 0.70f), L(4, 0, 0, 0, 0, 2),
                new Front { Style = Front.Fill.Slots, Low = 0.42f, High = 0.90f, WideLow = 0.86f, WideHigh = 0.90f, MouthLow = 0.1f, MouthHigh = 0.1f, Corners = false, Plate = 0.16f }),
                s => { s.Grip = 0.98f; s.Brakes = 1.4f; s.OffRoad = 0.75f; s.SteerFast = 11f; s.Cylinders = 6; s.Depth = 1.3f; s.Rough = 0.8f; s.Turbo = 0.2f; s.Round4 = 0.105f; s.Spare = true; s.Bumper = true; }),
            With(Make("sueco", Form.Suv, "SUV", "Tão seguro que dá sono", 4700, 330, 1870f, 235f, 6300f, F(4.69f, 0.95f, 1.66f, 2.87f), F(0.89f, 1.15f, 1.02f, 0.09f), F(1.12f, 1.19f, 0.375f), F(1.22f, -2.00f, 0.32f, -1.50f, 0.60f), L(1, 0, 1, 0, 2, 1),
                new Front { Style = Front.Fill.Bars, Low = 0.48f, High = 0.89f, WideLow = 0.84f, WideHigh = 0.94f, Frame = 1, MouthLow = 0.08f, MouthHigh = 0.34f, MouthWideLow = 0.72f, MouthWideHigh = 0.64f, Plate = 0.41f }),
                s => { s.Slim = 0.115f; s.Grip = 1.06f; s.Brakes = 1.5f; s.OffRoad = 0.3f; s.Cylinders = 4; s.Depth = 1.1f; s.Rough = 0.2f; s.Turbo = 0.8f; s.Painted = true; s.Rails = true; }),
            With(Make("familia", Form.Suv, "SUV COMPACTO", "Cabe o time de futsal", 1700, 220, 1390f, 205f, 6500f, F(4.30f, 0.895f, 1.64f, 2.61f), F(0.86f, 1.10f, 0.97f, 0.08f), F(1.07f, 1.15f, 0.355f), F(1.14f, -1.92f, 0.28f, -1.42f, 0.575f), L(10, 0, 1, 0, 0, 1),
                new Front { Style = Front.Fill.Slats, Low = 0.52f, High = 0.90f, WideLow = 0.72f, WideHigh = 0.94f, Frame = 1, MouthLow = 0.08f, MouthHigh = 0.38f, MouthWideLow = 0.68f, MouthWideHigh = 0.60f, Plate = 0.45f }),
                s => { s.Slim = 0.125f; s.Front = 0.58f; s.Grip = 1.0f; s.Brakes = 1.15f; s.OffRoad = 0.3f; s.Cylinders = 4; s.Depth = 1.0f; s.Rough = 0.3f; s.Turbo = 0.6f; s.Rails = true; }),
            With(Make("esquentadinho", Form.Suv, "SUV COMPACTO", "Pequeno, invocado e barulhento", 1100, 210, 1260f, 205f, 6400f, F(4.10f, 0.89f, 1.58f, 2.53f), F(0.83f, 1.08f, 0.96f, 0.08f), F(1.05f, 1.13f, 0.35f), F(1.10f, -1.84f, 0.26f, -1.36f, 0.57f), L(0, 0, 0, 0, 1, 2),
                new Front { Low = 0.56f, High = 0.90f, WideLow = 0.74f, WideHigh = 1f, MouthLow = 0.08f, MouthHigh = 0.44f, MouthWideLow = 0.72f, MouthWideHigh = 0.62f, Plate = 0.49f }),
                s => { s.Slim = 0.1f; s.Front = 0.58f; s.Grip = 1.0f; s.Brakes = 1.1f; s.OffRoad = 0.3f; s.Cylinders = 3; s.Depth = 0.9f; s.Rough = 0.55f; s.Turbo = 0.9f; s.Rails = true; }),
            With(Make("madame", Form.Suv, "SUV DE LUXO", "Estaciona sozinho e reclama da vaga", 8200, 420, 1990f, 255f, 6600f, F(4.80f, 0.965f, 1.67f, 2.87f), F(0.89f, 1.17f, 1.03f, 0.10f), F(1.13f, 1.20f, 0.39f), F(1.26f, -2.06f, 0.34f, -1.48f, 0.61f), L(10, 0, 2, 0, 2, 2),
                new Front { Low = 0.64f, High = 0.88f, WideLow = 0.96f, WideHigh = 1f, MouthLow = 0.10f, MouthHigh = 0.46f, MouthWideLow = 0.84f, MouthWideHigh = 0.72f, Plate = 0.54f }),
                s => { s.Slim = 0.085f; s.Grip = 1.09f; s.Brakes = 1.6f; s.OffRoad = 0.45f; s.Cylinders = 6; s.Depth = 1.15f; s.Rough = 0.25f; s.Turbo = 0.7f; s.Painted = true; s.BlackRoof = true; }),
            With(Make("vovozinho", Form.Old, "HATCH CLÁSSICO", "Velhinho, leve e sem educação", 700, 190, 920f, 208f, 7200f, F(3.82f, 0.815f, 1.41f, 2.40f), F(0.74f, 0.955f, 0.885f, 0.05f), F(0.935f, 0.965f, 0.30f), F(0.80f, -1.74f, 0.14f, -1.40f, 0.555f), L(4, 0, 0, 0, 4, 1),
                new Front { Style = Front.Fill.Slats, Low = 0.58f, High = 0.93f, WideLow = 1.55f, WideHigh = 1.55f, Frame = 2, MouthLow = 0.1f, MouthHigh = 0.1f, Corners = false, Plate = 0.36f }),
                s => { s.Front = 0.62f; s.Grip = 1.0f; s.Brakes = 0.95f; s.Spring = 28000f; s.Cylinders = 4; s.Depth = 0.95f; s.Rough = 0.6f; s.Turbo = 0f; s.Round4 = 0.085f; s.Bumper = true; })
        };
    }
}
