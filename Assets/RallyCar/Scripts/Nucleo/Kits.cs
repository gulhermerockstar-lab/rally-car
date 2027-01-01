using System;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// O que é só de cada carro: jeito de andar, kit visual exclusivo e como ele responde às peças da oficina.
    /// Uma linha por carro em All. A ordem vai gravada no visual e viaja nas salas: carro novo entra sempre no fim.
    /// </summary>
    public class Kit
    {
        public string Key, Name, Effect;

        // Jeito de andar.
        /// <summary>Peso para a frente (+) ou para trás (-) do meio do entre-eixos, em metros: atrás, a traseira escapa.</summary>
        public float Balance = 0.06f;
        /// <summary>Inércia: menor = muda de direção rápido; maior = pesadão.</summary>
        public float Inertia = 1f;
        /// <summary>Escorregamento em que o pneu mais agarra: pequeno = preciso e arisco; grande = avisa antes de sair.</summary>
        public float Bite = 0.24f;
        /// <summary>Quanto sobra de aderência depois que o pneu escapa.</summary>
        public float Slide = 0.80f;
        /// <summary>Parte do freio que vai para a frente.</summary>
        public float BrakeFront = 0.605f;
        /// <summary>Mola da frente em relação à de trás: menor que 1 mergulha mais na freada; maior, senta mais na arrancada.</summary>
        public float Nose = 1f;

        // Peças: quanto cada família rende neste carro.
        public float Engine = 1f, Turbo = 1f, Tyres = 1f, Weight = 1f;
        /// <summary>As duas trocas de motor, com nome, cilindros e força.</summary>
        public string Swap1 = "TROCA: 6 CIL.", Swap2 = "TROCA: V8";
        public int Cyl1 = 6, Cyl2 = 8;
        public float Force1 = 1.36f, Force2 = 1.50f;

        Action<CarSpec> wear;
        public void Wear(CarSpec s) { wear(s); }

        static Kit K(string key, string name, string effect, float balance, float inertia, float bite, float slide, float brake, float nose, Action<CarSpec> wear)
        {
            return new Kit { Key = key, Name = name, Effect = effect, Balance = balance, Inertia = inertia, Bite = bite, Slide = slide, BrakeFront = brake, Nose = nose, wear = wear };
        }

        Kit Tune(float engine, float turbo, float tyres, float weight) { Engine = engine; Turbo = turbo; Tyres = tyres; Weight = weight; return this; }
        Kit Motors(string one, int cyl1, float force1, string two, int cyl2, float force2) { Swap1 = one; Cyl1 = cyl1; Force1 = force1; Swap2 = two; Cyl2 = cyl2; Force2 = force2; return this; }

        public static readonly Kit[] All =
        {
            K("compacto", "GRUPO DE RALI", "Para-lamas largos, faróis no teto: +5% de aderência", 0.07f, 0.94f, 0.25f, 0.84f, 0.61f, 0.98f,
                s => { s.Wide = 1f; s.RoofLamps = true; s.Splitter = true; s.Grip *= 1.05f; }).Tune(1.05f, 1.15f, 1f, 1f).Motors("5 CIL. DE RALI", 5, 1.34f, "MOTOR DO GRUPO B", 5, 1.52f),
            K("buggy", "DUNAS", "Rodas largas e mais mola: melhor na areia", -0.07f, 0.86f, 0.30f, 0.88f, 0.54f, 0.92f,
                s => { s.Rack = true; s.Lift += 0.05f; s.TyreWidth += 0.05f; s.HalfTrack += 0.03f; s.Travel += 0.05f; s.OffRoad = Mathf.Min(0.85f, s.OffRoad + 0.15f); }).Tune(1.1f, 0.9f, 1.1f, 0.8f).Motors("BOXER 6", 6, 1.36f, "V8 DE DUNA", 8, 1.55f),
            K("classico", "CORRIDA DE 1968", "Persiana traseira e escape lateral: 5% mais leve", -0.04f, 0.90f, 0.29f, 0.87f, 0.57f, 0.94f,
                s => { s.Louvers = true; s.SidePipes = true; s.Mass *= 0.95f; }).Tune(1.15f, 0.8f, 1f, 1.15f).Motors("6 EM LINHA BRAVO", 6, 1.32f, "V12 CLÁSSICO", 12, 1.50f),
            K("prototipo", "SUBIDA DE MONTANHA", "Barbatana e lâmina: muito mais pressão no chão", -0.05f, 0.86f, 0.18f, 0.74f, 0.58f, 1.06f,
                s => { s.Fin = true; s.Splitter = true; s.Downforce += 1.2f; }).Tune(1f, 1.15f, 1.05f, 1.05f).Motors("5 CIL. DE PROVA", 5, 1.34f, "V6 BITURBO", 6, 1.52f),
            K("hipercarro", "PISTA TOTAL", "Barbatana e lâmina: cola no chão em alta", -0.06f, 0.96f, 0.17f, 0.72f, 0.57f, 1.08f,
                s => { s.Fin = true; s.Splitter = true; s.Downforce += 1.6f; }).Tune(0.85f, 0.9f, 1f, 1f).Motors("W12", 12, 1.26f, "W16", 16, 1.40f),
            K("sedanovo", "TIO DE TUNING", "Escape lateral e lâmina: +4% de força", 0.13f, 1.05f, 0.27f, 0.85f, 0.64f, 0.92f,
                s => { s.SidePipes = true; s.Splitter = true; s.Louvers = true; s.Torque *= 1.04f; }).Tune(1f, 1.2f, 1f, 0.9f).Motors("V6 DE TÁXI", 6, 1.34f, "6 EM LINHA LENDÁRIO", 6, 1.54f),
            K("hatchveloz", "RUA E PISTA", "Largo e baixo: +4% de aderência", 0.12f, 0.92f, 0.21f, 0.79f, 0.63f, 0.98f,
                s => { s.Wide = 1f; s.Splitter = true; s.Fin = true; s.Grip *= 1.04f; }).Tune(1.12f, 1.2f, 1.05f, 1f).Motors("4 CIL. GIRADOR", 4, 1.34f, "V6 GIRADOR", 6, 1.48f),
            K("amarelao", "ARRANCADA", "Compressor saindo do capô: +8% de força", 0.05f, 1.10f, 0.28f, 0.85f, 0.62f, 1.12f,
                s => { s.Blower = true; s.SidePipes = true; s.Torque *= 1.08f; }).Tune(1.2f, 0.85f, 0.95f, 0.9f).Motors("V8 PREPARADO", 8, 1.34f, "V8 COM COMPRESSOR", 8, 1.58f),
            K("vermelhinha", "COPA", "Barbatana e para-lamas largos: +5% de aderência", -0.08f, 0.88f, 0.17f, 0.72f, 0.56f, 1.06f,
                s => { s.Fin = true; s.Wide = 0.7f; s.Splitter = true; s.Grip *= 1.05f; }).Tune(1.1f, 0.9f, 1.05f, 1.05f).Motors("V8 DE PISTA", 8, 1.32f, "V12 CANTOR", 12, 1.50f),
            K("touroalto", "TOURO BRAVO", "Largo e com barras no teto: +5% de força", 0.06f, 1.12f, 0.23f, 0.79f, 0.60f, 1.02f,
                s => { s.Wide = 0.8f; s.Splitter = true; s.Rails = true; s.Torque *= 1.05f; }).Tune(1f, 1.1f, 1f, 1.1f).Motors("V8 BITURBO", 8, 1.34f, "V10", 10, 1.50f),
            K("dentuco", "DRIFT", "Largo, com persiana: a traseira solta fácil", 0.01f, 0.96f, 0.27f, 0.90f, 0.58f, 1.04f,
                s => { s.Wide = 1.2f; s.Louvers = true; s.Front *= 0.5f; s.SteerSlow += 5f; }).Tune(1.1f, 1.15f, 0.95f, 1f).Motors("6 EM LINHA DE RUA", 6, 1.34f, "V8 DE DRIFT", 8, 1.52f),
            K("patraofino", "EXECUTIVO BLINDADO", "Mais pesado, aguenta mais pancada", 0.05f, 1.15f, 0.24f, 0.82f, 0.60f, 0.94f,
                s => { s.SidePipes = true; s.Splitter = true; s.Mass += 120f; s.Tough = 0.25f; }).Tune(1f, 1.1f, 0.95f, 1.2f).Motors("V8 SILENCIOSO", 8, 1.32f, "V12 DE PRESIDENTE", 12, 1.52f),
            K("monstrojapa", "MONSTRO DA NOITE", "Largo e com lâmina: turbo enche mais rápido", 0.04f, 1.00f, 0.20f, 0.77f, 0.59f, 1.00f,
                s => { s.Wide = 1f; s.Splitter = true; s.Louvers = true; s.Spool *= 1.4f; }).Tune(1f, 1.35f, 1f, 1.05f).Motors("6 CIL. DE 1000 CV", 6, 1.40f, "6 CIL. DE 1500 CV", 6, 1.60f),
            K("carregatudo", "EXPEDIÇÃO", "Snorkel e bagageiro: melhor na lama", 0.12f, 1.18f, 0.31f, 0.87f, 0.64f, 0.96f,
                s => { s.Snorkel = true; s.Rack = true; s.Lift += 0.04f; s.OffRoad = Mathf.Min(0.85f, s.OffRoad + 0.15f); }).Tune(1.1f, 1.25f, 1.1f, 0.85f).Motors("DIESEL V6", 6, 1.36f, "DIESEL V8", 8, 1.55f),
            K("bichao", "CAMINHONEIRO", "Compressor e escape lateral: +8% de força", 0.14f, 1.25f, 0.32f, 0.88f, 0.65f, 0.98f,
                s => { s.Blower = true; s.SidePipes = true; s.Torque *= 1.08f; }).Tune(1.2f, 1f, 1f, 0.8f).Motors("V8 BLOCO GRANDE", 8, 1.36f, "V10 DE CAMINHÃO", 10, 1.58f),
            K("quadradao", "SAFÁRI", "Snorkel e bagageiro: mais alto, melhor na terra", 0.07f, 1.20f, 0.29f, 0.84f, 0.61f, 0.96f,
                s => { s.Snorkel = true; s.Rack = true; s.Lift += 0.05f; s.OffRoad = Mathf.Min(0.85f, s.OffRoad + 0.12f); }).Tune(1f, 1.1f, 1.05f, 1.1f).Motors("6 EM LINHA DIESEL", 6, 1.34f, "V8 DE LUXO", 8, 1.54f),
            K("cabrito", "ESCALADOR", "Snorkel, faróis no teto e suspensão longa", 0.05f, 1.10f, 0.33f, 0.90f, 0.60f, 0.92f,
                s => { s.Snorkel = true; s.RoofLamps = true; s.Lift += 0.06f; s.Travel += 0.05f; s.OffRoad = Mathf.Min(0.9f, s.OffRoad + 0.12f); }).Tune(1.1f, 1f, 1.2f, 0.9f).Motors("V6 TRILHEIRO", 6, 1.34f, "V8 TRILHEIRO", 8, 1.56f),
            K("familia", "FÉRIAS NA PRAIA", "Bagageiro cheio e faróis extras", 0.13f, 1.08f, 0.28f, 0.85f, 0.64f, 0.92f,
                s => { s.Rack = true; s.Lamps = 2; s.OffRoad = Mathf.Min(0.85f, s.OffRoad + 0.18f); }).Tune(1.05f, 1.2f, 1f, 1.05f).Motors("2.0 TURBO", 4, 1.34f, "V6 ESCONDIDO", 6, 1.52f),
            K("madame", "SEM PACIÊNCIA", "Larga e com escape lateral: +5% de força", 0.07f, 1.10f, 0.25f, 0.82f, 0.61f, 0.95f,
                s => { s.Wide = 0.8f; s.SidePipes = true; s.Splitter = true; s.Torque *= 1.05f; }).Tune(1f, 1.1f, 1f, 1.15f).Motors("6 CIL. BITURBO", 6, 1.35f, "V8 DE LUXO", 8, 1.52f),
            K("vovozinho", "VOVÔ NERVOSO", "Largo, com persiana: 6% mais leve", 0.11f, 0.84f, 0.26f, 0.86f, 0.62f, 1.00f,
                s => { s.Wide = 1.3f; s.Louvers = true; s.RoofLamps = true; s.Mass *= 0.94f; }).Tune(1.25f, 1.1f, 1f, 1.1f).Motors("MOTOR DE MOTO", 4, 1.40f, "V6 NO BANCO DE TRÁS", 6, 1.62f),
            K("noturno", "NOITE NO CAIS", "Lâmina e escape lateral: turbo enche mais rápido", 0.03f, 1.02f, 0.23f, 0.84f, 0.60f, 1.00f,
                s => { s.Splitter = true; s.SidePipes = true; s.Spool *= 1.35f; }).Tune(1.05f, 1.3f, 1f, 1.05f).Motors("V6 BITURBO", 6, 1.36f, "6 EM LINHA LENDÁRIO", 6, 1.56f)
        };

        static readonly Kit Plain = K("", "", "", 0.06f, 1f, 0.24f, 0.80f, 0.605f, 1f, s => { });

        public static Kit Of(CarSpec car)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].Key == car.Key) return All[i];
            return Plain;
        }

        /// <summary>Carro que doa a peça: 0 = nenhum (a original), depois a posição em All mais um.</summary>
        public static CarSpec Donor(int i) { return i < 1 || i > All.Length ? null : CarSpec.All[CarSpec.IndexOf(All[i - 1].Key)]; }
    }

    /// <summary>Criador de carros: junta peças de carros diferentes, veste o kit, a blindagem e os espinhos.</summary>
    public static class CarBuild
    {
        public static readonly string[] Armors = { "NENHUMA", "GRADES", "CHAPAS", "APOCALIPSE" };
        public static readonly string[] ArmorEffects =
        {
            "", "Grades e quebra-mato: -18% de pancada, +60 kg", "Chapas soldadas: -36% de pancada, +160 kg", "Limpa-trilhos: -54% de pancada, +280 kg"
        };
        public static readonly string[] Spikes = { "NENHUM", "ESPINHOS", "LÂMINAS GIGANTES" };
        public static readonly string[] SpikeEffects = { "", "Fura o pneu de quem encostar do lado", "Alcança mais longe, mas pesa nas rodas" };
        static readonly float[] ArmorMass = { 0f, 60f, 160f, 280f };

        /// <summary>Quanto os espinhos passam do pneu, em metros.</summary>
        public static float Reach(int spikes) { return spikes == 0 ? 0f : spikes == 1 ? 0.17f : 0.30f; }

        /// <summary>Ficha do carro com tudo que foi escolhido no criador.</summary>
        public static CarSpec Apply(CarSpec stock, CarLook look)
        {
            if (!look.Modified) return stock;
            CarSpec s = stock.Copy();
            s.Keys = new float[stock.Keys.Length][];
            for (int i = 0; i < s.Keys.Length; i++) s.Keys[i] = (float[])stock.Keys[i].Clone();
            s.Cabin = (float[])stock.Cabin.Clone();
            if (!s.Fixed)
            {
                CarSpec n = Kit.Donor(look.Nose), t = Kit.Donor(look.Tail), c = Kit.Donor(look.Cab);
                if (t != null && !t.Fixed) Tail(s, t);
                if (c != null && !c.Fixed) Cab(s, c);
                if (n != null && !n.Fixed) Nose(s, n);
            }
            if (look.Kit > 0) Kit.Of(stock).Wear(s);
            s.Armor = look.Armor;
            s.Spikes = look.Spikes;
            s.Mass += ArmorMass[look.Armor] + 14f * look.Spikes;
            s.Tough += 0.18f * look.Armor;
            // O limpa-trilhos empurra a neve, a lama e a areia para o lado.
            if (look.Armor > 0) s.OffRoad = Mathf.Min(0.9f, s.OffRoad + 0.07f * look.Armor);
            if (look.Spikes == 2) s.Grip *= 0.985f;
            return s;
        }

        /// <summary>Uma seção do doador, encaixada no eixo e na altura do carro que recebe.</summary>
        static void Graft(CarSpec s, CarSpec d, int from, int to, int joint, float axle, float other)
        {
            float[] mine = s.Keys[joint], his = d.Keys[joint];
            float lift = d.Lift - s.Lift, rise = (mine[2] - his[2] - lift) * 0.45f, wide = Mathf.Lerp(1f, mine[3] / his[3], 0.85f);
            for (int i = from; i <= to; i++)
            {
                float[] q = d.Keys[i];
                s.Keys[i] = new[] { axle + q[0] - other, q[1] + lift * 0.6f, q[2] + lift + rise, q[3] * wide };
            }
            // A emenda fica no meio do caminho entre os dois.
            mine[2] = Mathf.Lerp(mine[2], his[2] + lift + rise, 0.5f);
        }

        static void Nose(CarSpec s, CarSpec d)
        {
            Graft(s, d, 8, 11, 7, s.FrontAxle, d.FrontAxle);
            s.NoseOf = d;
            s.Scoop = d.Scoop; s.Vents = d.Vents; s.Lamps = d.Lamps;
            s.Mass += (d.Mass - s.Mass) * 0.18f;
        }

        static void Tail(CarSpec s, CarSpec d)
        {
            Graft(s, d, 0, 2, 3, s.RearAxle, d.RearAxle);
            s.TailOf = d;
            s.Bed = d.Bed; s.Spare = d.Spare;
            float shift = s.RearAxle - d.RearAxle;
            s.Cabin[1] = Mathf.Max(d.Cabin[1] + shift, s.Keys[0][0] + 0.06f);
            s.Cabin[4] = Mathf.Max(s.Cabin[1] + 0.02f, Mathf.Min(d.Cabin[4] + shift, s.Cabin[3] - 0.55f));
            s.Mass += (d.Mass - s.Mass) * 0.14f;
        }

        static void Cab(CarSpec s, CarSpec d)
        {
            float old = s.Cabin[7], k = s.Cabin[2] / d.Cabin[2];
            s.Cabin[3] = Mathf.Max(s.Cabin[4] + 0.55f, s.Cabin[0] + d.Cabin[3] - d.Cabin[0]);
            s.Cabin[5] = d.Cabin[5] * k;
            s.Cabin[7] = s.Cabin[6] + d.Cabin[7] - d.Cabin[6];
            s.BlackRoof = d.BlackRoof; s.Rails = d.Rails; s.RoofLamps = d.RoofLamps;
            s.Drag *= 1f + (s.Cabin[7] - old) * 0.3f;
            s.MassHeight += (s.Cabin[7] - old) * 0.08f;
            s.Mass += (d.Mass - s.Mass) * 0.08f;
        }
    }
}
