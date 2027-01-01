using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using RallyCar;
using UnityEngine;

/// <summary>Cada método "Testa..." é um teste: falha ao lançar uma exceção.</summary>
public static partial class Testes
{
    static int checks;

    static void Certo(bool ok, string what)
    {
        checks++;
        if (!ok) throw new Exception(what);
    }

    static void Perto(float value, float want, float margin, string what) { Certo(Mathf.Abs(value - want) <= margin, what + ": " + value + ", esperado " + want); }

    public static int Main(string[] args)
    {
        string filter = args.Length > 0 ? args[0] : "";
        int failed = 0, run = 0;
        string folder = Environment.GetEnvironmentVariable("JOGO");
        ModelFile.Read = n => System.IO.File.ReadAllBytes(System.IO.Path.Combine(folder, "../Resources/" + n + ".bytes"));
        foreach (System.Reflection.MethodInfo m in typeof(Testes).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic))
        {
            if (!m.Name.StartsWith("Testa") || m.Name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
            run++;
            checks = 0;
            TrackLayout.Rain = 0f;
            Stopwatch clock = Stopwatch.StartNew();
            try
            {
                object said = m.Invoke(null, null);
                Console.WriteLine("ok     " + m.Name.Substring(5) + "  (" + checks + " verificações, " + clock.ElapsedMilliseconds + " ms)" + (said == null ? "" : "  " + said));
            }
            catch (System.Reflection.TargetInvocationException e)
            {
                failed++;
                Console.WriteLine("FALHOU " + m.Name.Substring(5) + ": " + (checks > 0 && e.InnerException.GetType() == typeof(Exception) ? e.InnerException.Message : e.InnerException.ToString()));
            }
        }
        Console.WriteLine(run == 0 ? "nenhum teste com esse nome" : failed == 0 ? run + " testes passaram" : failed + " de " + run + " testes falharam");
        return run == 0 ? 2 : failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------ malhas
    static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
    static bool Finite(Vector3 v) { return Finite(v.x) && Finite(v.y) && Finite(v.z); }

    /// <summary>Malha que a placa de vídeo aceita: listas do mesmo tamanho, índices válidos, nada de NaN e tudo dentro da caixa.</summary>
    static void Malha(MeshBuilder m, string name, Vector3 half)
    {
        int n = m.Vertices.Count;
        Certo(n > 0 && m.Triangles.Count > 0, name + ": vazia");
        Certo(m.Normals.Count == n && m.Uvs.Count == n && m.Colors.Count == n, name + ": listas de tamanhos diferentes");
        Certo(m.Ids.Count == 0 || m.Ids.Count == n, name + ": " + m.Ids.Count + " números de peça para " + n + " vértices");
        Certo(m.Triangles.Count % 3 == 0, name + ": triângulo incompleto");
        foreach (int t in m.Triangles) if (t < 0 || t >= n) throw new Exception(name + ": índice " + t + " de " + n);
        for (int i = 0; i < n; i++)
        {
            Vector3 v = m.Vertices[i], o = m.Normals[i];
            Color c = m.Colors[i];
            if (!Finite(v) || !Finite(o) || !Finite(m.Uvs[i].x) || !Finite(m.Uvs[i].y) || !Finite(c.r) || !Finite(c.g) || !Finite(c.b) || !Finite(c.a)) throw new Exception(name + ": número inválido no vértice " + i);
            if (Mathf.Abs(v.x) > half.x || Mathf.Abs(v.y) > half.y || Mathf.Abs(v.z) > half.z) throw new Exception(name + ": vértice " + i + " fora do carro (" + v.x + ", " + v.y + ", " + v.z + ")");
        }
    }

    static string TestaMalhasDosCarros()
    {
        int most = 0, far = 0, built = 0;
        Vector3 box = new Vector3(2.4f, 3.4f, 4.2f);
        for (int car = 0; car < CarSpec.All.Length; car++)
            for (int kit = 0; kit < 2; kit++)
                for (int armor = 0; armor < CarBuild.Armors.Length; armor++)
                    for (int spikes = 0; spikes < CarBuild.Spikes.Length; spikes++)
                    {
                        CarLook look = CarLook.For(CarSpec.All[car]);
                        look.Kit = kit; look.Armor = armor; look.Spikes = spikes;
                        CarSpec spec = CarBuild.Apply(CarSpec.All[car], look);
                        string name = spec.Key + " kit " + kit + " blindagem " + armor + " espinhos " + spikes;
                        Certo(Finite(spec.Mass) && spec.Mass > 300f && Finite(spec.Grip) && spec.Grip > 0.3f && Finite(spec.Torque) && spec.Torque > 0f, name + ": ficha inválida");
                        for (int detail = 0; detail < 2; detail++)
                        {
                            CarMeshes make = new CarMeshes(spec, look, detail == 1);
                            MeshBuilder body = make.Body(), wheel = make.Wheel(1);
                            Malha(body, name + (detail == 1 ? " carroceria" : " carroceria longe"), box);
                            Malha(wheel, name + " roda", box);
                            Malha(make.Wheel(-1), name + " roda esquerda", box);
                            if (detail == 1) { Malha(make.Interior(), name + " interior", box); most = Mathf.Max(most, body.Vertices.Count); }
                            else far = Mathf.Max(far, body.Vertices.Count);
                            built++;
                        }
                    }
        for (int i = 0; i < CarMeshes.Wheels; i++) Malha(CarMeshes.SteeringWheel(i), "volante " + i, box);
        Malha(CarMeshes.Driver(), "piloto", box);
        return built + " montagens; maior carroceria " + most + " vértices de perto e " + far + " de longe";
    }

    static void TestaMalhasDoCriador()
    {
        Vector3 box = new Vector3(2.4f, 3.4f, 4.2f);
        int kits = Kit.All.Length;
        for (int car = 0; car < CarSpec.All.Length; car++)
            for (int donor = 1; donor <= kits; donor++)
            {
                CarLook look = CarLook.For(CarSpec.All[car]);
                // Cada doador passa pelas três peças de cada carro, misturado com outros dois.
                look.Nose = donor; look.Cab = (donor + 7) % (kits + 1); look.Tail = (donor + 13) % (kits + 1);
                CarSpec spec = CarBuild.Apply(CarSpec.All[car], look);
                string name = CarSpec.All[car].Key + " frente " + look.Nose + " cabine " + look.Cab + " traseira " + look.Tail;
                Malha(new CarMeshes(spec, look, false).Body(), name, box);
                if (donor % 5 == car % 5) Malha(new CarMeshes(spec, look, true).Body(), name + " de perto", box);
            }
    }

    /// <summary>A versão do carro para bem longe é bem mais leve e continua do mesmo tamanho.</summary>
    static void TestaMalhaReduzida()
    {
        foreach (CarSpec spec in CarSpec.All)
        {
            MeshBuilder far = new CarMeshes(spec, CarLook.For(spec), false).Body(), small = far.Reduced(0.16f);
            Malha(small, spec.Key + " reduzido", new Vector3(2.4f, 3.4f, 4.2f));
            Certo(small.Triangles.Count < far.Triangles.Count * 0.6f, spec.Key + ": reduziu pouco, " + far.Triangles.Count / 3 + " para " + small.Triangles.Count / 3);
            // A folga cobre a antena, fina demais para aparecer de longe.
            for (int axis = 0; axis < 3; axis++)
                Certo(Mathf.Abs(Size(far, axis) - Size(small, axis)) < 0.45f, spec.Key + ": mudou de tamanho no eixo " + axis + ", " + Size(far, axis) + " para " + Size(small, axis));
        }
    }

    static float Size(MeshBuilder m, int axis)
    {
        IEnumerable<float> all = m.Vertices.Select(v => axis == 0 ? v.x : axis == 1 ? v.y : v.z);
        return all.Max() - all.Min();
    }

    // ------------------------------------------------------------ visual e peças
    static void TestaVisualSalvo()
    {
        System.Random dice = new System.Random(7);
        foreach (CarSpec spec in CarSpec.All)
        {
            string stock = CarLook.For(spec).Save();
            Certo(stock.Split(',').Length == 16, "o visual tem 16 números");
            Certo(CarLook.Load(stock, spec).Save() == stock, spec.Key + ": visual de fábrica muda ao salvar");
            for (int k = 0; k < 40; k++)
            {
                CarLook look = CarLook.For(spec);
                look.Paint = dice.Next(CarLook.Paints.Length); look.Finish = dice.Next(CarLook.Finishes.Length); look.Wheel = dice.Next(CarLook.Wheels.Length); look.Rim = dice.Next(CarLook.Rims.Length);
                look.Wing = dice.Next(CarLook.Wings.Length); look.Decal = dice.Next(CarLook.Decals.Length); look.DecalColor = dice.Next(CarLook.Paints.Length); look.Number = dice.Next(100);
                look.Light = dice.Next(CarLook.Lights.Length); look.Height = dice.Next(CarLook.Heights.Length);
                look.Nose = dice.Next(Kit.All.Length + 1); look.Tail = dice.Next(Kit.All.Length + 1); look.Cab = dice.Next(Kit.All.Length + 1);
                look.Kit = dice.Next(2); look.Armor = dice.Next(CarBuild.Armors.Length); look.Spikes = dice.Next(CarBuild.Spikes.Length);
                string text = look.Save();
                Certo(CarLook.Load(text, spec).Save() == text, "visual muda ao salvar: " + text);
                // Visual gravado antes do criador de carros: 10 números, e o resto de fábrica.
                string old = string.Join(",", text.Split(',').Take(10));
                Certo(CarLook.Load(old, spec).Save() == old + ",0,0,0,0,0,0", "visual antigo: " + old);
            }
            foreach (string bad in new[] { null, "", "1", "1,2,3", "a,b,c,d,e,f,g,h,i,j", "-1,0,0,0,0,0,0,0,0,0", "999,0,0,0,0,0,0,0,0,0", stock + ",1", "1,1,1,1,1,1,1,1,1,1,999,0,0,0,0,0", "0,0,0,0,0,0,0,100,0,0" })
                Certo(CarLook.Load(bad, spec).Save() == stock, "visual estragado devia voltar ao de fábrica: " + bad);
        }
    }

    static void TestaPecas()
    {
        foreach (CarSpec stock in CarSpec.All)
        {
            CarSpec plain = new CarParts().Apply(stock);
            Certo(plain.Torque == stock.Torque && plain.Mass == stock.Mass && plain.Grip == stock.Grip, stock.Key + ": sem peças a ficha não muda");
            for (int part = 0; part < CarParts.Count; part++)
            {
                float force = stock.Torque, grip = stock.Grip, mass = stock.Mass;
                for (int level = 1; level <= CarParts.Top(part); level++)
                {
                    CarParts p = new CarParts();
                    p.Owned[part] = p.Fitted[part] = level;
                    CarSpec s = p.Apply(stock);
                    string name = stock.Key + " " + CarParts.Names[part] + " " + level;
                    Certo(CarParts.Price(stock, part, level) > 0, name + ": de graça");
                    if (level > 1) Certo(CarParts.Price(stock, part, level) > CarParts.Price(stock, part, level - 1), name + ": mais barata que a anterior");
                    if (part == CarParts.Turbo) { Certo(s.Torque > force, name + ": não dá força"); force = s.Torque; }
                    if (part == CarParts.Engine) Certo(s.Torque > stock.Torque, name + ": não dá força");
                    if (part == CarParts.Tyres) { Certo(s.Grip > grip, name + ": não segura mais"); grip = s.Grip; }
                    if (part == CarParts.Weight) { Certo(s.Mass < mass, name + ": não alivia"); mass = s.Mass; }
                    CarParts back = CarParts.Load(p.Save());
                    Certo(back.Save() == p.Save() && back.Owned[part] == level && back.Fitted[part] == level, name + ": muda ao salvar");
                    Certo(CarParts.LevelName(stock, part, level).Length > 0 && CarParts.Effect(stock, part, level).Length > 0, name + ": sem texto");
                }
            }
        }
        foreach (string bad in new[] { null, "", "x", "99999999", "1,2", "-1" }) CarParts.Load(bad);
    }

    // ------------------------------------------------------------ corrida
    static TrackLayout track;
    static TrackLayout Pista { get { return track ?? (track = new TrackLayout(MapInfo.All[0])); } }

    /// <summary>Anda "meters" na pista e devolve quantos checkpoints contaram.</summary>
    static int Anda(RaceProgress p, ref float at, float meters, float speed, float lateral = 0f)
    {
        const float dt = 0.02f;
        int passed = 0;
        for (float gone = 0f; gone < meters; gone += speed * dt)
        {
            at += speed * dt;
            if (p.Step(dt, Mathf.Repeat(at, Pista.Length), lateral, speed)) passed++;
        }
        return passed;
    }

    static void TestaCorrida()
    {
        TrackLayout t = Pista;
        RaceProgress p = new RaceProgress(t, 2);
        float at = RaceProgress.GridOffset;
        int gates = t.Checkpoints.Length;
        Certo(gates > 1, "pista sem checkpoints");
        float before = -99f;
        for (int k = 0; k < 20; k++) { Anda(p, ref at, t.Length / 21f, 30f); Certo(p.Total > before, "distância percorrida andou para trás"); before = p.Total; }
        Anda(p, ref at, t.Length - at + 3f, 30f);
        Certo(p.Lap == 1 && p.NextCheckpoint == 0 && !p.Finished, "a primeira volta não fechou: volta " + p.Lap + ", checkpoint " + p.NextCheckpoint);
        Perto(p.LastLap, (t.Length + 9f) / 30f, 0.5f, "tempo da volta");
        Certo(Anda(p, ref at, t.Length + 2f, 30f) == gates, "a segunda volta não contou todos os checkpoints");
        Certo(p.Finished, "não terminou");
        float finish = p.FinishTime;
        Anda(p, ref at, 300f, 30f);
        p.Wait(5f);
        Certo(p.FinishTime == finish, "o relógio andou depois da chegada");
    }

    static void TestaAtalhoNaoConta()
    {
        TrackLayout t = Pista;
        // Pular um checkpoint (por fora da estrada) impede a volta.
        RaceProgress p = new RaceProgress(t, 1);
        float at = RaceProgress.GridOffset;
        Anda(p, ref at, t.Checkpoints[0] + 9f + 40f, 30f, 12f);
        Certo(p.NextCheckpoint == 0, "contou fora da estrada");
        Anda(p, ref at, t.Length - 30f, 30f);
        Certo(!p.Finished && p.Lap == 0, "fechou a volta sem passar no primeiro checkpoint");
        // De ré não conta volta, e acusa contramão.
        p = new RaceProgress(t, 1);
        at = 0f;
        for (int i = 0; i < 400; i++) { at -= 0.4f; p.Step(0.02f, Mathf.Repeat(at, t.Length), 0f, -20f); }
        Certo(p.Lap == 0 && p.NextCheckpoint == 0 && p.Total < 0f, "de ré contou volta");
        Certo(p.WrongWaySeconds > 7f, "não acusou contramão");
    }

    static void TestaVoltarParaAPista()
    {
        TrackLayout t = Pista;
        RaceProgress p = new RaceProgress(t, 3);
        p.Step(0.02f, Mathf.Repeat(RaceProgress.GridOffset, t.Length), 0f, 0f);
        Certo(p.RespawnDistance() == RaceProgress.GridOffset, "antes da largada volta para o grid");
        float at = RaceProgress.GridOffset;
        Anda(p, ref at, t.Checkpoints[1] + 9f + 20f, 30f);
        Certo(p.NextCheckpoint == 2, "devia esperar o terceiro checkpoint");
        Certo(p.LastGate == t.Checkpoints[1], "último checkpoint errado");
        Certo(p.RespawnDistance() > t.Checkpoints[1] && p.RespawnDistance() < t.Checkpoints[2], "volta para fora do setor");
        Certo(p.Rewind() == t.Checkpoints[0] && p.NextCheckpoint == 1, "a explosão devia voltar ao penúltimo checkpoint");
        p.Rewind(); p.Rewind(); p.Rewind();
        Certo(p.NextCheckpoint == 0 && p.Lap == 0, "voltou para antes da largada");
        // Acerto pela distância de outro aparelho.
        p.Sync(t.Length * 1.5f);
        Certo(p.Lap == 1, "não acertou a volta");
        foreach (float bad in new[] { -5f, 1e9f, float.NaN }) { int lap = p.Lap; p.Sync(bad); Certo(p.Lap == lap, "aceitou a distância " + bad); }
    }

    static string TestaPistasETracados()
    {
        float shortest = 1e9f;
        foreach (MapInfo map in MapInfo.All)
        {
            TrackLayout t = new TrackLayout(map);
            shortest = Mathf.Min(shortest, t.Length);
            Certo(t.Length > 500f && t.Samples.Length > 100, map.Key + ": pista curta");
            Certo(t.Checkpoints[t.Checkpoints.Length - 1] <= t.Length + 0.01f, map.Key + ": checkpoint depois do fim");
            for (int i = 1; i < t.Checkpoints.Length; i++) Certo(t.Checkpoints[i] > t.Checkpoints[i - 1], map.Key + ": checkpoints fora de ordem");
            for (float d = 0f; d < t.Length; d += 37f)
            {
                RoadPath.Sample s = t.At(d);
                float back, side, height;
                t.Project(s.Position.x, s.Position.z, out back, out side, out height);
                // Em cruzamento (pista em oito) o ponto mais perto pode ser o do outro trecho.
                Certo(Finite(s.Position) && Mathf.Abs(side) < 1f, map.Key + ": a pista não se acha em " + d + " (lado " + side + ")");
            }
            RacingLine line = new RacingLine(t);
            for (int i = 0; i < line.Offsets.Length; i++)
                if (!Finite(line.Offsets[i]) || Mathf.Abs(line.Offsets[i]) > TrackLayout.RoadHalfWidth - 1f || !Finite(line.Speeds[i]) || line.Speeds[i] < 4f || line.Speeds[i] > RacingLine.TopSpeed) throw new Exception(map.Key + ": traçado ruim no ponto " + i + ": " + line.Offsets[i] + " m, " + line.Speeds[i] + " m/s");
            Malha(line.Ribbon(t), map.Key + " traçado", new Vector3(5000f, 2000f, 5000f));
        }
        return MapInfo.All.Length + " mapas, o menor com " + Mathf.RoundToInt(shortest) + " m";
    }

    // ------------------------------------------------------------ drift e moedas
    static void TestaDrift()
    {
        const float dt = 0.02f;
        DriftScore d = new DriftScore();
        // Andar reto, devagar ou no ar não pontua.
        for (int i = 0; i < 100; i++) { d.Step(dt, 100f, 5f, 4, true); d.Step(dt, 20f, 40f, 4, true); d.Step(dt, 100f, 40f, 1, true); d.Step(dt, 100f, 40f, 4, false); }
        Certo(d.Points == 0f && d.Total == 0, "pontuou sem derrapar");
        for (int i = 0; i < 100; i++) d.Step(dt, 80f, -40f, 4, true);
        float points = d.Points;
        Perto(points, 80f * 40f * 0.085f * 2f, 3f, "pontos de dois segundos");
        int coins = 0;
        for (int i = 0; i < 100 && coins == 0; i++) coins = d.Step(dt, 80f, 0f, 4, true);
        Certo(coins == Mathf.FloorToInt(Mathf.RoundToInt(points) / 25f) && d.Coins == coins && d.Points == 0f, "moedas do drift: " + coins);
        // Multiplicador cresce até 5 e a batida perde tudo que não foi guardado.
        for (int i = 0; i < 1000; i++) d.Step(dt, 80f, 40f, 4, true);
        Certo(d.Multiplier == 5, "multiplicador " + d.Multiplier);
        int total = d.Total;
        Certo(d.Drop() && d.Points == 0f && d.Multiplier == 1 && d.Total == total, "a batida não perdeu o drift");
        Certo(!d.Drop() && d.Finish() == 0, "perdeu duas vezes");
        for (int i = 0; i < 10; i++) d.Step(dt, 60f, 20f, 4, true);
        Certo(d.Finish() == 0, "drift curto demais valeu moeda");
    }

    static void TestaMoedas()
    {
        foreach (MapInfo map in MapInfo.All)
            for (int level = 0; level < 3; level++)
            {
                int last = int.MaxValue;
                for (int place = 1; place <= 8; place++)
                {
                    int coins = Profile.Reward(place, map, (Difficulty)level, false, map.Laps, 7);
                    Certo(coins > 0 && coins <= last && coins % 10 == 0, map.Key + ": " + place + "º lugar paga " + coins);
                    last = coins;
                }
                Certo(Profile.Reward(1, map, (Difficulty)level, true, map.Laps, 3) > Profile.Reward(1, map, (Difficulty)level, false, map.Laps, 3), map.Key + ": recorde não paga");
                Certo(Profile.Reward(1, map, (Difficulty)level, false, map.Laps, 7) > Profile.Reward(1, map, (Difficulty)level, false, map.Laps, 0), map.Key + ": ganhar de ninguém paga igual");
            }

        PlayerPrefs.DeleteAll();
        Profile.Infinite = false;
        Profile.Load();
        int start = Profile.Coins, dear = Array.FindIndex(CarSpec.All, c => c.Price > start), cheap = Array.FindIndex(CarSpec.All, c => c.Price > 0);
        Certo(start == 500 && Profile.OwnsCar(Profile.Car), "começo do jogo");
        Certo(!Profile.BuyCar(dear) && Profile.Coins == start && !Profile.OwnsCar(dear), "comprou sem moedas");
        Profile.Earn(CarSpec.All[cheap].Price);
        Certo(Profile.BuyCar(cheap) && Profile.Coins == start && Profile.OwnsCar(cheap), "compra do carro");
        Certo(!Profile.BuyCar(cheap) && Profile.Coins == start, "comprou o mesmo carro duas vezes");
        int price = CarParts.Price(CarSpec.All[cheap], CarParts.Exhaust, 1);
        Profile.Earn(price);
        Certo(Profile.BuyPart(cheap, CarParts.Exhaust, 1) && Profile.Coins == start && !Profile.BuyPart(cheap, CarParts.Exhaust, 1), "compra da peça");
        Profile.Load();
        Certo(Profile.Coins == start && Profile.OwnsCar(cheap) && Profile.Parts(cheap).Fitted[CarParts.Exhaust] == 1, "o progresso não voltou ao abrir de novo");
        Profile.Earn(2000000000);
        Certo(Profile.Coins == 99999999, "moedas sem limite");

        // Os controles da tela seguem a conta: salvar, entrar em outro aparelho, e conta antiga que ainda não os tinha.
        const string mine = "0.8|Volante:10.5:-20:1.2|Freio:-30:40:0.9", other = "1|Volante:0:0:1";
        Profile.SaveControls(mine);
        string data = Profile.Export();
        PlayerPrefs.DeleteAll(); Profile.Load(); Profile.SaveControls(other);
        int told = 0; Action heard = () => told++;
        Profile.Replaced += heard;
        Certo(!Profile.EnterAccount("teste", 2, data) && Profile.Controls == mine && told == 1, "os controles não vieram da conta");
        Profile.LeaveAccount();
        Certo(Profile.Controls == other, "os controles do visitante não voltaram");
        Certo(Profile.EnterAccount("antiga", 5, "rally.moedas=700") && Profile.Controls == other && Profile.Export().Contains(other), "conta antiga não recebeu os controles");
        Profile.Replaced -= heard;
    }

    /// <summary>Quem tem tudo: todos os carros, mapas, peças e visuais, e todos os recordes.</summary>
    static void TemTudo()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.SetInt("rally.moedas", 99999999);
        PlayerPrefs.SetString("rally.carros", string.Join(",", CarSpec.All.Select(c => c.Key)));
        PlayerPrefs.SetString("rally.mapas", string.Join(",", MapInfo.All.Select(m => m.Key)));
        PlayerPrefs.SetString("rally.carro", CarSpec.All.OrderByDescending(c => c.Key.Length).First().Key);
        PlayerPrefs.SetString("rally.mapa", MapInfo.All.OrderByDescending(m => m.Key.Length).First().Key);
        foreach (CarSpec c in CarSpec.All)
        {
            CarParts p = new CarParts();
            for (int i = 0; i < CarParts.Count; i++) p.Owned[i] = p.Fitted[i] = CarParts.Top(i);
            PlayerPrefs.SetString("rally.pecas." + c.Key, p.Save());
            CarLook look = CarLook.For(c);
            look.Paint = CarLook.Paints.Length - 1; look.DecalColor = CarLook.Paints.Length - 1; look.Number = 99; look.Wheel = CarLook.Wheels.Length - 1;
            look.Nose = look.Tail = look.Cab = Kit.All.Length; look.Kit = 1; look.Armor = CarBuild.Armors.Length - 1; look.Spikes = CarBuild.Spikes.Length - 1;
            PlayerPrefs.SetString("rally.visual." + c.Key, look.Save());
        }
        foreach (MapInfo m in MapInfo.All)
        {
            string end = m == MapInfo.All[0] ? "" : "." + m.Key;
            PlayerPrefs.SetFloat("rally.melhorVolta" + end, 123.456f);
            foreach (int laps in Profile.LapChoices) PlayerPrefs.SetFloat("rally.melhorCorrida" + end + Profile.LapSuffix(m, laps), 1234.567f);
        }
        PlayerPrefs.SetString(Profile.ControlsKey, new string('9', 700));
        Profile.Load();
    }

    static string TestaContaCabeNoBanco()
    {
        TemTudo();
        string text = Profile.Export();
        // O banco (Servidor/banco.sql, rally_salvar) recusa mais de 8000 letras.
        Certo(text.Length <= 8000, "a conta de quem tem tudo tem " + text.Length + " letras e o banco recusa");
        Certo(System.Text.RegularExpressions.Regex.IsMatch(text, "^rally\\.moedas=[0-9]{1,8}(\n|$)"), "começo que o banco recusa");
        // Entra em outro aparelho e confere que nada se perdeu.
        PlayerPrefs.DeleteAll();
        Profile.Load();
        Profile.EnterAccount("teste", 3, text);
        Certo(Profile.Coins == 99999999, "moedas");
        for (int i = 0; i < CarSpec.All.Length; i++)
        {
            Certo(Profile.OwnsCar(i) && Profile.Look(i).Number == 99 && Profile.Look(i).Armor == CarBuild.Armors.Length - 1, CarSpec.All[i].Key + ": visual perdido");
            for (int k = 0; k < CarParts.Count; k++) Certo(Profile.Parts(i).Fitted[k] == CarParts.Top(k), CarSpec.All[i].Key + ": peça perdida");
        }
        foreach (MapInfo m in MapInfo.All)
        {
            string end = m == MapInfo.All[0] ? "" : "." + m.Key;
            Perto(PlayerPrefs.GetFloat("rally.melhorVolta" + end), 123.456f, 0.01f, m.Key + ": recorde da volta");
            foreach (int laps in Profile.LapChoices) Perto(PlayerPrefs.GetFloat("rally.melhorCorrida" + end + Profile.LapSuffix(m, laps)), 1234.567f, 0.01f, m.Key + ": recorde de " + laps + " voltas");
        }
        Certo(Profile.Export() == text, "a conta muda ao passar de um aparelho para outro");
        Profile.LeaveAccount();
        Certo(Profile.Coins == 500 && !Profile.OwnsCar(CarSpec.All.Length - 1), "sair da conta não devolveu o progresso de visitante");
        return text.Length + " letras";
    }

    static void TestaContaAntiga()
    {
        PlayerPrefs.DeleteAll();
        Profile.Load();
        string car = CarSpec.All[5].Key;
        // Formato das versões anteriores: uma linha por recorde, visual de 10 números, chaves desconhecidas ignoradas.
        Profile.EnterAccount("antiga", 1, "rally.moedas=77\nrally.carros=" + car + "\nrally.visual." + car + "=3,1,2,1,0,2,4,55,1,1\nrally.melhorVolta=61234\nrally.volume=0\nchave.falsa=1\nrally.recordes=Volta.nada:5,Volta:x,:");
        Certo(Profile.Coins == 77 && Profile.OwnsCar(5) && Profile.Look(5).Number == 55 && Profile.Look(5).Nose == 0, "conta antiga");
        Perto(PlayerPrefs.GetFloat("rally.melhorVolta"), 61.234f, 0.001f, "recorde antigo");
        Certo(!PlayerPrefs.HasKey("chave.falsa") && !PlayerPrefs.HasKey("rally.volume"), "aceitou chave que não é do progresso");
        // Conta pequena continua no formato que as versões antigas entendem.
        Certo(Profile.Export().Contains("\nrally.melhorVolta=61234") && !Profile.Export().Contains("rally.recordes"), "formato antigo");
    }
}
