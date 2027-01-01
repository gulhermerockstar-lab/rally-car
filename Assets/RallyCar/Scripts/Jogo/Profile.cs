using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>
    /// Tudo que fica salvo no aparelho: moedas, carros, mapas, personalização e opções. Com uma conta aberta, o progresso e as
    /// preferências da pessoa (som e regras da corrida) também vão para o banco; ao sair, volta o progresso de visitante.
    /// A qualidade da imagem é de cada aparelho e nunca sai dele. O que não pôde ser enviado é juntado depois (AccountMerge).
    /// </summary>
    public static class Profile
    {
        const string CoinsKey = "rally.moedas", CarsKey = "rally.carros", MapsKey = "rally.mapas", CarKey = "rally.carro", MapKey = "rally.mapa",
                     LookKey = "rally.visual.", LevelKey = "rally.dificuldade", TouchKey = "rally.colisao", VolumeKey = "rally.volume", EngineKey = "rally.volumeMotor", MusicKey = "rally.musica",
                     PartsKey = "rally.pecas.", LapsKey = "rally.voltas", LineKey = "rally.tracado", RivalsKey = "rally.adversarios", NamesKey = "rally.nomes",
                     AccountKey = "rally.conta", GuestKey = "rally.visitante", RevisionKey = "rally.revisao", PendingKey = "rally.pendente",
                     AmbientKey = "rally.volumeAmbiente", // gravado por ControlSettings
                     KnownKey = "rally.conhecido", DeviceKey = "rally.aparelho", CountKey = "rally.envio", SentKey = "rally.enviados", KeptKey = "rally.guardado.";
        const int StartCoins = 500;

        static readonly HashSet<string> cars = new HashSet<string>(), maps = new HashSet<string>();
        static CarLook[] looks;
        static CarParts[] parts;
        static bool unsaved;

        public static int Coins { get; private set; }
        public static int Car { get; private set; }
        public static int Map { get; private set; }
        public static Difficulty Level { get; private set; }
        /// <summary>Se o carro do jogador bate nos adversários.</summary>
        public static bool Contact { get; private set; }
        /// <summary>Voltas escolhidas; 0 usa o número do mapa.</summary>
        public static int Laps { get; private set; }
        public static readonly int[] LapChoices = { 0, 1, 2, 3, 5, 10 };
        /// <summary>Adversários do computador nas corridas fora das salas, de 0 a 7.</summary>
        public static int Rivals { get; private set; }
        /// <summary>Traçado ideal: 0 = desligado, 1 = só nas freadas, 2 = completo.</summary>
        public static int Line { get; private set; }
        public static float Volume { get; private set; }
        public static float EngineVolume { get; private set; }
        public static float MusicVolume { get; private set; }
        /// <summary>Conta de administrador: compra tudo sem gastar. Quem diz isso é o banco, a cada entrada.</summary>
        public static bool Infinite;
        /// <summary>Pode explodir o carro dos outros pelo menu. Também é o banco que diz.</summary>
        public static bool Power;
        /// <summary>Progresso mudou (moedas, compras ou visual).</summary>
        public static event System.Action Changed;

        public static void Load()
        {
            Coins = Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, StartCoins));
            Read(CarsKey, cars);
            Read(MapsKey, maps);
            if (PlayerPrefs.GetInt(NamesKey, 0) == 0) PlayerPrefs.SetInt(NamesKey, Random.Range(1, 1000000));
            Nicknames.Apply(PlayerPrefs.GetInt(NamesKey, 1));
            Refund();
            looks = new CarLook[CarSpec.All.Length];
            parts = new CarParts[looks.Length];
            for (int i = 0; i < looks.Length; i++) parts[i] = CarParts.Load(PlayerPrefs.GetString(PartsKey + CarSpec.All[i].Key, ""));
            for (int i = 0; i < looks.Length; i++) looks[i] = CarLook.Load(PlayerPrefs.GetString(LookKey + CarSpec.All[i].Key, ""), CarSpec.All[i]);
            Car = CarSpec.IndexOf(PlayerPrefs.GetString(CarKey, ""));
            if (!OwnsCar(Car)) Car = 0;
            string map = PlayerPrefs.GetString(MapKey, "");
            Map = 0;
            for (int i = 0; i < MapInfo.All.Length; i++) if (MapInfo.All[i].Key == map && OwnsMap(i)) Map = i;
            Level = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, 1), 0, 2);
            Contact = PlayerPrefs.GetInt(TouchKey, 1) == 1;
            Laps = Mathf.Clamp(PlayerPrefs.GetInt(LapsKey, 0), 0, 10);
            Rivals = Mathf.Clamp(PlayerPrefs.GetInt(RivalsKey, 3), 0, RaceManager.MaxCars - 1);
            Line = Mathf.Clamp(PlayerPrefs.GetInt(LineKey, 2), 0, 2);
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f));
            EngineVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EngineKey, 0.8f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.45f));
            AudioListener.volume = Volume;
        }

        /// <summary>Motos e carros repetidos que saíram do jogo, com o preço que tinham.</summary>
        static readonly Dictionary<string, int> Retired = new Dictionary<string, int>
        {
            { "motorali", 900 }, { "motard", 2800 }, { "bigtrail", 6000 }, { "superbike", 13000 }, { "motogp", 28000 },
            { "seda", 1200 }, { "cupe", 2500 }, { "picape", 3200 }, { "suv", 4200 }, { "muscle", 3800 }, { "turbinado", 7800 }, { "gt", 9500 }, { "supercarro", 17000 },
            { "cavalobravo", 7600 }, { "executivo", 12500 }, { "parrudo", 3500 }, { "sueco", 4700 }, { "esquentadinho", 1100 }
        };

        /// <summary>Quem tinha um deles recebe de volta o que pagou, no carro e nas peças.</summary>
        static void Refund()
        {
            int back = 0;
            foreach (KeyValuePair<string, int> old in Retired)
            {
                if (cars.Remove(old.Key)) back += old.Value;
                string text = PlayerPrefs.GetString(PartsKey + old.Key, "");
                if (text.Length > 0)
                {
                    CarParts p = CarParts.Load(text);
                    CarSpec priced = new CarSpec { Price = old.Value };
                    for (int i = 0; i < CarParts.Count; i++) for (int k = 1; k <= p.Owned[i]; k++) back += CarParts.Price(priced, i, k);
                    PlayerPrefs.DeleteKey(PartsKey + old.Key);
                }
                PlayerPrefs.DeleteKey(LookKey + old.Key);
            }
            if (back == 0) return;
            Coins = Mathf.Min(Coins + back, 99999999);
            PlayerPrefs.SetInt(CoinsKey, Coins);
            PlayerPrefs.SetString(CarsKey, string.Join(",", new List<string>(cars).ToArray()));
            PlayerPrefs.SetInt(PendingKey, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Sorteia outros nomes zoados para todos os veículos. Ficam guardados neste aparelho.</summary>
        public static void DrawNames()
        {
            int seed = Random.Range(1, 1000000);
            PlayerPrefs.SetInt(NamesKey, seed);
            PlayerPrefs.Save();
            Nicknames.Apply(seed);
        }

        static void Commit() { unsaved = false; PlayerPrefs.SetInt(PendingKey, 1); PlayerPrefs.Save(); if (Changed != null) Changed(); }

        static void Read(string key, HashSet<string> into)
        {
            into.Clear();
            foreach (string s in PlayerPrefs.GetString(key, "").Split(',')) if (s.Length > 0) into.Add(s);
        }

        public static bool OwnsCar(int i) { return CarSpec.All[i].Price == 0 || cars.Contains(CarSpec.All[i].Key); }
        public static bool OwnsMap(int i) { return MapInfo.All[i].Price == 0 || maps.Contains(MapInfo.All[i].Key); }
        public static CarLook Look(int car) { return looks[car]; }
        public static CarParts Parts(int car) { return parts[car]; }
        /// <summary>Ficha do carro com as peças e o criador.</summary>
        public static CarSpec Spec(int car) { return CarBuild.Apply(parts[car].Apply(CarSpec.All[car]), looks[car]); }

        /// <summary>Compra uma peça e já monta no carro.</summary>
        public static bool BuyPart(int car, int part, int level)
        {
            int price = CarParts.Price(CarSpec.All[car], part, level);
            if (!OwnsCar(car) || level <= parts[car].Owned[part] || level > CarParts.Top(part) || !CanPay(price)) return false;
            if (!Infinite) Coins -= price;
            PlayerPrefs.SetInt(CoinsKey, Coins);
            parts[car].Owned[part] = level;
            FitPart(car, part, level);
            return true;
        }

        /// <summary>Monta um nível já comprado, ou volta para o original.</summary>
        public static void FitPart(int car, int part, int level)
        {
            parts[car].Fitted[part] = Mathf.Clamp(level, 0, parts[car].Owned[part]);
            PlayerPrefs.SetString(PartsKey + CarSpec.All[car].Key, parts[car].Save());
            Commit();
        }

        public static void SaveLook(int car)
        {
            PlayerPrefs.SetString(LookKey + CarSpec.All[car].Key, looks[car].Save());
            Commit();
        }

        public static void ResetLook(int car)
        {
            // As peças do criador têm o botão delas: aqui só voltam as cores e os acessórios.
            CarLook old = looks[car], look = CarLook.For(CarSpec.All[car]);
            look.Nose = old.Nose; look.Tail = old.Tail; look.Cab = old.Cab; look.Kit = old.Kit; look.Armor = old.Armor; look.Spikes = old.Spikes;
            looks[car] = look;
            SaveLook(car);
        }

        public static void PickCar(int i)
        {
            if (!OwnsCar(i)) return;
            Car = i;
            PlayerPrefs.SetString(CarKey, CarSpec.All[i].Key);
            Commit();
        }

        public static void PickMap(int i)
        {
            if (!OwnsMap(i)) return;
            Map = i;
            PlayerPrefs.SetString(MapKey, MapInfo.All[i].Key);
            Commit();
        }

        public static bool BuyCar(int i) { return !OwnsCar(i) && Buy(CarSpec.All[i].Price, CarSpec.All[i].Key, cars, CarsKey); }
        public static bool BuyMap(int i) { return !OwnsMap(i) && Buy(MapInfo.All[i].Price, MapInfo.All[i].Key, maps, MapsKey); }

        public static bool CanPay(int price) { return Infinite || Coins >= price; }

        static bool Buy(int price, string item, HashSet<string> list, string key)
        {
            if (!CanPay(price)) return false;
            if (!Infinite) Coins -= price;
            list.Add(item);
            PlayerPrefs.SetInt(CoinsKey, Coins);
            PlayerPrefs.SetString(key, string.Join(",", new List<string>(list).ToArray()));
            Commit();
            return true;
        }

        public static void Earn(int coins, bool later = false)
        {
            Coins = Mathf.Min(Coins + coins, 99999999);
            PlayerPrefs.SetInt(CoinsKey, Coins);
            // Gravar no meio da corrida trava o celular por um instante: fica para a pausa ou a chegada.
            if (later) unsaved = true; else Commit();
        }

        /// <summary>Algo do progresso mudou no meio da corrida (um recorde): vai junto na próxima gravação.</summary>
        public static void Later() { unsaved = true; }

        /// <summary>Uma preferência de outra classe mudou e também vai para a conta.</summary>
        public static void Touch() { Commit(); }

        /// <summary>Grava o que ficou para depois.</summary>
        public static void Flush() { if (unsaved) Commit(); }

        // ------------------------------------------------------------ conta
        static List<string> Numbers()
        {
            List<string> keys = new List<string>();
            foreach (MapInfo m in MapInfo.All)
            {
                string end = m == MapInfo.All[0] ? "" : "." + m.Key;
                keys.Add("rally.melhorVolta" + end);
                foreach (int laps in LapChoices) if (laps != m.Laps) keys.Add("rally.melhorCorrida" + end + LapSuffix(m, laps));
            }
            return keys;
        }

        /// <summary>Cada número de voltas tem o seu recorde; o do mapa mantém a chave antiga.</summary>
        public static string LapSuffix(MapInfo map, int laps) { return laps == 0 || laps == map.Laps ? "" : ".v" + laps; }
        public static int LapsOn(MapInfo map) { return Laps == 0 ? map.Laps : Laps; }

        /// <summary>Lugar e tamanho dos controles da tela: vão para a conta junto com o progresso.</summary>
        public const string ControlsKey = "rally.controles";
        /// <summary>Os dados do aparelho foram trocados pelos da conta.</summary>
        public static event System.Action Replaced;
        public static string Controls { get { return PlayerPrefs.GetString(ControlsKey, ""); } }
        public static void SaveControls(string text)
        {
            if (text == Controls || text.Length > 700 || text.IndexOf('\n') >= 0) return;
            PlayerPrefs.SetString(ControlsKey, text);
            Commit();
        }

        static List<string> Texts()
        {
            List<string> keys = new List<string> { CarsKey, MapsKey, CarKey, MapKey, ControlsKey, AccountMerge.Sends };
            foreach (CarSpec c in CarSpec.All) { keys.Add(LookKey + c.Key); keys.Add(PartsKey + c.Key); }
            foreach (string old in Retired.Keys) keys.Add(PartsKey + old); // para devolver o que foi pago
            return keys;
        }

        /// <summary>O banco recusa um progresso maior que 8000 letras.</summary>
        public const int MostText = 7900;
        const string RecordKey = AccountMerge.Record, PackedKey = AccountMerge.Packed, OptionsKey = "rally.opcoes";

        /// <summary>Preferências que seguem a pessoa: volumes (geral, motor, música, ambiente, em centésimos), dificuldade, adversários, voltas, traçado e batida.</summary>
        static string Options()
        {
            return Percent(VolumeKey, 0.8f) + "," + Percent(EngineKey, 0.8f) + "," + Percent(MusicKey, 0.45f) + "," + Percent(AmbientKey, 0.7f) + "," +
                   PlayerPrefs.GetInt(LevelKey, 1) + "," + PlayerPrefs.GetInt(RivalsKey, 3) + "," + PlayerPrefs.GetInt(LapsKey, 0) + "," + PlayerPrefs.GetInt(LineKey, 2) + "," + PlayerPrefs.GetInt(TouchKey, 1);
        }

        static int Percent(string key, float otherwise) { return Mathf.RoundToInt(Mathf.Clamp01(PlayerPrefs.GetFloat(key, otherwise)) * 100f); }

        /// <summary>Texto estragado é ignorado inteiro; números a mais, de uma versão mais nova, também.</summary>
        static bool TakeOptions(string text)
        {
            string[] p = text.Split(',');
            int[] v = new int[9];
            if (p.Length < v.Length) return false;
            for (int i = 0; i < v.Length; i++) if (!int.TryParse(p[i], out v[i]) || v[i] < 0 || v[i] > 100) return false;
            string[] volumes = { VolumeKey, EngineKey, MusicKey, AmbientKey }, rules = { LevelKey, RivalsKey, LapsKey, LineKey, TouchKey };
            // Só o que mudou de verdade: o volume do aparelho pode ter mais casas que o da conta.
            for (int i = 0; i < 4; i++) if (!PlayerPrefs.HasKey(volumes[i]) || Percent(volumes[i], 0f) != v[i]) PlayerPrefs.SetFloat(volumes[i], v[i] / 100f);
            for (int i = 0; i < 5; i++) PlayerPrefs.SetInt(rules[i], v[i + 4]);
            return true;
        }

        /// <summary>
        /// Progresso em linhas chave=valor; recordes em milésimos. Quem tem quase tudo passaria do limite do banco e deixaria
        /// de ser salvo: aí saem os visuais e as peças iguais aos de fábrica e os recordes vão todos em uma linha só.
        /// </summary>
        public static string Export()
        {
            string all = Export(false);
            return all.Length <= MostText ? all : Export(true);
        }

        static string Export(bool tight)
        {
            System.Text.StringBuilder s = new System.Text.StringBuilder();
            s.Append(CoinsKey).Append('=').Append(PlayerPrefs.GetInt(CoinsKey, StartCoins));
            foreach (string k in Texts())
            {
                string v = PlayerPrefs.GetString(k, "");
                if (v.Length > 0 && !(tight && Factory(k, v))) s.Append('\n').Append(k).Append('=').Append(v);
            }
            s.Append('\n').Append(OptionsKey).Append('=').Append(Options());
            bool first = true;
            foreach (string k in Numbers())
            {
                float v = PlayerPrefs.GetFloat(k, 0f);
                if (v <= 0f) continue;
                if (tight)
                {
                    if (first) s.Append('\n').Append(PackedKey).Append('='); else s.Append(',');
                    s.Append(k, RecordKey.Length, k.Length - RecordKey.Length).Append(':');
                }
                else s.Append('\n').Append(k).Append('=');
                s.Append(Mathf.RoundToInt(v * 1000f));
                first = false;
            }
            return s.ToString();
        }

        /// <summary>O valor é o mesmo que o jogo usaria sem ele.</summary>
        static bool Factory(string key, string value)
        {
            foreach (CarSpec c in CarSpec.All)
            {
                if (key == LookKey + c.Key) return value == CarLook.For(c).Save();
                if (key == PartsKey + c.Key) return value == new CarParts().Save();
            }
            return false;
        }

        /// <summary>Troca o progresso do aparelho pelo recebido. Só aceita chaves conhecidas.</summary>
        static void Import(string data)
        {
            List<string> texts = Texts(), numbers = Numbers();
            PlayerPrefs.DeleteKey(CoinsKey);
            // Conta gravada antes de os controles irem para o banco: fica com os deste aparelho, que sobem em seguida.
            bool keep = !data.Contains("\n" + ControlsKey + "=");
            if (keep && Controls.Length > 0) PlayerPrefs.SetInt(PendingKey, 1);
            foreach (string k in texts) if (!(keep && k == ControlsKey)) PlayerPrefs.DeleteKey(k);
            foreach (string k in numbers) PlayerPrefs.DeleteKey(k);
            bool options = false;
            foreach (string line in data.Split('\n'))
            {
                int cut = line.IndexOf('='), n;
                if (cut < 1) continue;
                string key = line.Substring(0, cut), value = line.Substring(cut + 1);
                if (key == PackedKey)
                    foreach (string record in value.Split(','))
                    {
                        int colon = record.IndexOf(':');
                        if (colon > 0 && numbers.Contains(RecordKey + record.Substring(0, colon)) && int.TryParse(record.Substring(colon + 1), out n) && n > 0) PlayerPrefs.SetFloat(RecordKey + record.Substring(0, colon), n * 0.001f);
                    }
                else if (key == CoinsKey) { if (int.TryParse(value, out n)) PlayerPrefs.SetInt(key, Mathf.Clamp(n, 0, 99999999)); }
                else if (key == OptionsKey) options = TakeOptions(value);
                else if (texts.Contains(key)) PlayerPrefs.SetString(key, value);
                else if (numbers.Contains(key) && int.TryParse(value, out n) && n > 0) PlayerPrefs.SetFloat(key, n * 0.001f);
            }
            // Conta de antes das preferências: também fica com as deste aparelho.
            if (!options) PlayerPrefs.SetInt(PendingKey, 1);
            PlayerPrefs.Save();
            Load();
            if (Replaced != null) Replaced();
        }

        public static bool HasAccount { get { return PlayerPrefs.GetString(AccountKey, "").Length > 0; } }

        /// <summary>Texto para enviar agora ao banco. Cada envio tem número: ao voltar, dá para saber se ele chegou.</summary>
        public static string Send()
        {
            string device = Device();
            int n = PlayerPrefs.GetInt(CountKey, 0) + 1;
            PlayerPrefs.SetInt(CountKey, n);
            PlayerPrefs.SetString(SentKey, AccountMerge.Put(PlayerPrefs.GetString(SentKey, ""), n.ToString(), Coins, 12));
            PlayerPrefs.SetString(AccountMerge.Sends, AccountMerge.Put(PlayerPrefs.GetString(AccountMerge.Sends, ""), device, n));
            PlayerPrefs.Save();
            return Export();
        }

        /// <summary>Nome sorteado, só para distinguir os aparelhos da mesma conta.</summary>
        static string Device()
        {
            string d = PlayerPrefs.GetString(DeviceKey, "");
            if (d.Length > 0) return d;
            for (int i = 0; i < 5; i++) d += "abcdefghijkmnpqrstuvwxyz23456789"[Random.Range(0, 32)];
            PlayerPrefs.SetString(DeviceKey, d);
            return d;
        }

        /// <summary>Abre uma conta. Devolve true quando este aparelho tem algo que a conta ainda não tem e deve ser enviado.</summary>
        public static bool EnterAccount(string tag, int revision, string data)
        {
            // Moedas de drift desta corrida ainda sem gravar também são mudança.
            if (unsaved) { unsaved = false; PlayerPrefs.SetInt(PendingKey, 1); }
            string old = PlayerPrefs.GetString(AccountKey, ""), known = PlayerPrefs.GetString(KnownKey, ""), mine = null;
            int seen = PlayerPrefs.GetInt(RevisionKey, -1);
            bool same = old == tag, empty = data.Length == 0;
            if (same) { if (PlayerPrefs.GetInt(PendingKey, 0) == 1) mine = Export(); }
            else
            {
                // De uma conta direto para outra, o progresso de visitante já está guardado.
                if (old.Length == 0) PlayerPrefs.SetString(GuestKey, Export()); else Keep(old);
                // Da última vez, saiu desta conta sem conseguir enviar tudo.
                string[] kept = PlayerPrefs.GetString(KeptKey + tag, "").Split(new[] { "\n\n" }, System.StringSplitOptions.None);
                // Revisão menor que a guardada: outra conta, criada de novo com o mesmo nome.
                if (kept.Length == 3 && int.TryParse(kept[0], out seen) && seen <= revision) { known = kept[1]; mine = kept[2]; }
                PlayerPrefs.DeleteKey(KeptKey + tag);
            }
            PlayerPrefs.SetString(AccountKey, tag);
            PlayerPrefs.SetInt(RevisionKey, revision);
            if (same && (empty || mine != null && seen == revision)) { PlayerPrefs.SetInt(PendingKey, 1); PlayerPrefs.Save(); return true; }
            PlayerPrefs.SetString(KnownKey, data);
            if (mine != null)
            {
                // Mudança feita sem internet. Sobre a mesma versão do banco vale a do aparelho; se outro aparelho gravou
                // no meio do caminho, as duas são juntadas.
                Import(seen == revision || empty ? mine : AccountMerge.Merge(data, known, mine, PlayerPrefs.GetString(SentKey, ""), Device()));
                PlayerPrefs.SetInt(PendingKey, 1);
                PlayerPrefs.Save();
                return true;
            }
            if (empty)
            {
                // Conta nova começa com o que o visitante já ganhou.
                if (old.Length > 0) Import(PlayerPrefs.GetString(GuestKey, ""));
                PlayerPrefs.SetInt(PendingKey, 1);
                PlayerPrefs.Save();
                return true;
            }
            PlayerPrefs.SetInt(PendingKey, 0);
            Import(data);
            return PlayerPrefs.GetInt(PendingKey, 0) == 1; // devolução de moedas também precisa subir
        }

        /// <summary>Guarda à parte o que esta conta ainda não recebeu, para juntar quando ela for aberta de novo aqui.</summary>
        static void Keep(string tag)
        {
            if (PlayerPrefs.GetInt(PendingKey, 0) == 0 && !unsaved) return;
            PlayerPrefs.SetString(KeptKey + tag, PlayerPrefs.GetInt(RevisionKey, 0) + "\n\n" + PlayerPrefs.GetString(KnownKey, "") + "\n\n" + Export());
        }

        public static void MarkSaved(int revision, bool complete)
        {
            PlayerPrefs.SetInt(RevisionKey, revision);
            if (complete && !unsaved) { PlayerPrefs.SetInt(PendingKey, 0); PlayerPrefs.SetString(KnownKey, Export()); }
            PlayerPrefs.Save();
        }

        public static void LeaveAccount()
        {
            string tag = PlayerPrefs.GetString(AccountKey, ""), guest = PlayerPrefs.GetString(GuestKey, "");
            if (tag.Length > 0) Keep(tag);
            unsaved = false;
            PlayerPrefs.DeleteKey(AccountKey);
            PlayerPrefs.DeleteKey(GuestKey);
            PlayerPrefs.DeleteKey(RevisionKey);
            PlayerPrefs.DeleteKey(PendingKey);
            PlayerPrefs.DeleteKey(KnownKey);
            Import(guest);
        }

        /// <summary>Moedas de uma corrida: colocação x mapa x dificuldade x voltas x adversários, mais um bônus por recorde.</summary>
        public static int Reward(int position, MapInfo map, Difficulty level, bool record, int laps, int rivals)
        {
            int[] place = { 600, 420, 300, 200, 160, 130, 100, 80 };
            // Vencer mais gente vale mais; sozinho na pista, vale pouco.
            float[] crowd = { 0.35f, 0.6f, 0.85f, 1f, 1.08f, 1.16f, 1.24f, 1.32f };
            float hard = level == Difficulty.Easy ? 0.75f : level == Difficulty.Medium ? 1f : 1.4f;
            return Mathf.RoundToInt((place[Mathf.Clamp(position, 1, 8) - 1] * crowd[Mathf.Clamp(rivals, 0, 7)] * hard * laps / map.Laps + (record ? 100f : 0f)) * map.Reward / 10f) * 10;
        }

        public static void SetLevel(Difficulty level) { Level = level; PlayerPrefs.SetInt(LevelKey, (int)level); Commit(); }
        public static void SetLine(int line) { Line = (line + 3) % 3; PlayerPrefs.SetInt(LineKey, Line); Commit(); }
        public static void StepRivals(int way)
        {
            Rivals = (Rivals + way + RaceManager.MaxCars) % RaceManager.MaxCars;
            PlayerPrefs.SetInt(RivalsKey, Rivals);
            Commit();
        }

        public static void StepLaps(int way)
        {
            int at = Mathf.Max(0, System.Array.IndexOf(LapChoices, Laps));
            Laps = LapChoices[(at + way + LapChoices.Length) % LapChoices.Length];
            PlayerPrefs.SetInt(LapsKey, Laps);
            Commit();
        }
        public static void SetContact(bool on) { Contact = on; PlayerPrefs.SetInt(TouchKey, on ? 1 : 0); Commit(); }

        /// <summary>Grava só ao soltar o controle ("save"); durante o arrasto apenas aplica.</summary>
        public static void SetVolume(float value, bool save)
        {
            Volume = Mathf.Clamp01(value);
            AudioListener.volume = Volume;
            WebBridge.Music(MusicVolume * Volume);
            if (save) { PlayerPrefs.SetFloat(VolumeKey, Volume); Commit(); }
        }

        public static void SetMusicVolume(float value, bool save)
        {
            MusicVolume = Mathf.Clamp01(value);
            WebBridge.Music(MusicVolume * Volume);
            if (save) { PlayerPrefs.SetFloat(MusicKey, MusicVolume); Commit(); }
        }

        public static void SetEngineVolume(float value, bool save)
        {
            EngineVolume = Mathf.Clamp01(value);
            if (save) { PlayerPrefs.SetFloat(EngineKey, EngineVolume); Commit(); }
        }
    }
}
