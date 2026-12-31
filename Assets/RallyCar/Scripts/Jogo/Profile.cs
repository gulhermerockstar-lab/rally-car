using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    public enum Difficulty { Easy, Medium, Hard }

    /// <summary>Tudo que fica salvo no aparelho: moedas, carros, mapas, personalização e opções.</summary>
    public static class Profile
    {
        const string CoinsKey = "rally.moedas", CarsKey = "rally.carros", MapsKey = "rally.mapas", CarKey = "rally.carro", MapKey = "rally.mapa",
                     LookKey = "rally.visual.", LevelKey = "rally.dificuldade", TouchKey = "rally.colisao", VolumeKey = "rally.volume", EngineKey = "rally.volumeMotor";
        const int StartCoins = 500;

        static readonly HashSet<string> cars = new HashSet<string>(), maps = new HashSet<string>();
        static CarLook[] looks;

        public static int Coins { get; private set; }
        public static int Car { get; private set; }
        public static int Map { get; private set; }
        public static Difficulty Level { get; private set; }
        /// <summary>Se o carro do jogador bate nos adversários.</summary>
        public static bool Contact { get; private set; }
        public static float Volume { get; private set; }
        public static float EngineVolume { get; private set; }

        public static void Load()
        {
            Coins = Mathf.Max(0, PlayerPrefs.GetInt(CoinsKey, StartCoins));
            Read(CarsKey, cars);
            Read(MapsKey, maps);
            looks = new CarLook[CarSpec.All.Length];
            for (int i = 0; i < looks.Length; i++) looks[i] = CarLook.Load(PlayerPrefs.GetString(LookKey + CarSpec.All[i].Key, ""), CarSpec.All[i]);
            Car = CarSpec.IndexOf(PlayerPrefs.GetString(CarKey, ""));
            if (!OwnsCar(Car)) Car = 0;
            string map = PlayerPrefs.GetString(MapKey, "");
            Map = 0;
            for (int i = 0; i < MapInfo.All.Length; i++) if (MapInfo.All[i].Key == map && OwnsMap(i)) Map = i;
            Level = (Difficulty)Mathf.Clamp(PlayerPrefs.GetInt(LevelKey, 1), 0, 2);
            Contact = PlayerPrefs.GetInt(TouchKey, 1) == 1;
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.8f));
            EngineVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(EngineKey, 0.8f));
            AudioListener.volume = Volume;
        }

        static void Read(string key, HashSet<string> into)
        {
            into.Clear();
            foreach (string s in PlayerPrefs.GetString(key, "").Split(',')) if (s.Length > 0) into.Add(s);
        }

        public static bool OwnsCar(int i) { return CarSpec.All[i].Price == 0 || cars.Contains(CarSpec.All[i].Key); }
        public static bool OwnsMap(int i) { return MapInfo.All[i].Price == 0 || maps.Contains(MapInfo.All[i].Key); }
        public static CarLook Look(int car) { return looks[car]; }

        public static void SaveLook(int car)
        {
            PlayerPrefs.SetString(LookKey + CarSpec.All[car].Key, looks[car].Save());
            PlayerPrefs.Save();
        }

        public static void ResetLook(int car)
        {
            looks[car] = CarLook.For(CarSpec.All[car]);
            SaveLook(car);
        }

        public static void PickCar(int i)
        {
            if (!OwnsCar(i)) return;
            Car = i;
            PlayerPrefs.SetString(CarKey, CarSpec.All[i].Key);
            PlayerPrefs.Save();
        }

        public static void PickMap(int i)
        {
            if (!OwnsMap(i)) return;
            Map = i;
            PlayerPrefs.SetString(MapKey, MapInfo.All[i].Key);
            PlayerPrefs.Save();
        }

        public static bool BuyCar(int i) { return !OwnsCar(i) && Buy(CarSpec.All[i].Price, CarSpec.All[i].Key, cars, CarsKey); }
        public static bool BuyMap(int i) { return !OwnsMap(i) && Buy(MapInfo.All[i].Price, MapInfo.All[i].Key, maps, MapsKey); }

        static bool Buy(int price, string item, HashSet<string> list, string key)
        {
            if (Coins < price) return false;
            Coins -= price;
            list.Add(item);
            PlayerPrefs.SetInt(CoinsKey, Coins);
            PlayerPrefs.SetString(key, string.Join(",", new List<string>(list).ToArray()));
            PlayerPrefs.Save();
            return true;
        }

        public static void Earn(int coins)
        {
            Coins += coins;
            PlayerPrefs.SetInt(CoinsKey, Coins);
            PlayerPrefs.Save();
        }

        /// <summary>Moedas de uma corrida: colocação x mapa x dificuldade, mais um bônus por recorde.</summary>
        public static int Reward(int position, MapInfo map, Difficulty level, bool record)
        {
            int[] place = { 600, 420, 300, 200 };
            float hard = level == Difficulty.Easy ? 0.75f : level == Difficulty.Medium ? 1f : 1.4f;
            return Mathf.RoundToInt((place[Mathf.Clamp(position, 1, 4) - 1] * hard + (record ? 100f : 0f)) * map.Reward / 10f) * 10;
        }

        public static void SetLevel(Difficulty level) { Level = level; PlayerPrefs.SetInt(LevelKey, (int)level); PlayerPrefs.Save(); }
        public static void SetContact(bool on) { Contact = on; PlayerPrefs.SetInt(TouchKey, on ? 1 : 0); PlayerPrefs.Save(); }

        /// <summary>Grava só ao soltar o controle ("save"); durante o arrasto apenas aplica.</summary>
        public static void SetVolume(float value, bool save)
        {
            Volume = Mathf.Clamp01(value);
            AudioListener.volume = Volume;
            if (save) { PlayerPrefs.SetFloat(VolumeKey, Volume); PlayerPrefs.Save(); }
        }

        public static void SetEngineVolume(float value, bool save)
        {
            EngineVolume = Mathf.Clamp01(value);
            if (save) { PlayerPrefs.SetFloat(EngineKey, EngineVolume); PlayerPrefs.Save(); }
        }
    }
}
