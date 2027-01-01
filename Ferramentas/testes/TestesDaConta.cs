using System;
using System.Collections.Generic;
using System.Linq;
using RallyCar;
using UnityEngine;

/// <summary>A conta entre aparelhos: nada pode se perder nem valer duas vezes.</summary>
public static partial class Testes
{
    /// <summary>O banco: as mesmas regras de rally_salvar (Servidor/banco.sql).</summary>
    class Banco
    {
        public string Data = "";
        public int Revision;
        public bool Salvar(string data, int known)
        {
            Certo(data.Length <= 8000 && System.Text.RegularExpressions.Regex.IsMatch(data, "^rally\\.moedas=[0-9]{1,8}(\n|$)"), "o banco recusou");
            if (known != Revision) return false;
            Data = data;
            Revision++;
            return true;
        }
    }

    /// <summary>Um aparelho com os seus dados e o que a página dele faz (online.js).</summary>
    class Aparelho
    {
        readonly Banco bank;
        Dictionary<string, object> own = new Dictionary<string, object>();
        int known;
        public Aparelho(Banco b) { bank = b; Com(() => { }); }
        public void Com(Action what)
        {
            Dictionary<string, object> before = PlayerPrefs.Swap(own);
            Profile.Load();
            try { what(); } finally { own = PlayerPrefs.Swap(before); }
        }
        /// <summary>Abre o jogo com internet: entra, junta e grava se for preciso.</summary>
        public void Entra() { Com(() => { known = bank.Revision; if (Profile.EnterAccount("ana", bank.Revision, bank.Data)) Grava(true); }); }
        /// <param name="answer">Falso: o banco gravou, mas a página fechou antes da resposta.</param>
        void Grava(bool answer)
        {
            for (int i = 0; i < 3; i++)
            {
                if (bank.Salvar(Profile.Send(), known)) { if (answer) { known = bank.Revision; Profile.MarkSaved(known, true); } return; }
                known = bank.Revision;
                Certo(Profile.EnterAccount("ana", bank.Revision, bank.Data), "conflito sem nada para gravar");
            }
            Certo(false, "o conflito não acabou");
        }
        public void Faz(Action what, bool online = true, bool answer = true) { Com(() => { what(); if (online) Grava(answer); }); }
        public void Sai() { Com(Profile.LeaveAccount); }
    }

    static int Barato(int nth) { return Enumerable.Range(0, CarSpec.All.Length).Where(i => CarSpec.All[i].Price > 0).OrderBy(i => CarSpec.All[i].Price).ElementAt(nth); }

    static void TestaDoisAparelhos()
    {
        PlayerPrefs.DeleteAll();
        Profile.Infinite = false;
        Banco bank = new Banco();
        Aparelho phone = new Aparelho(bank), pc = new Aparelho(bank);
        phone.Entra();
        Certo(bank.Revision == 1, "a conta nova não recebeu o progresso do visitante");
        phone.Faz(() => Profile.Earn(20000));
        pc.Entra();
        pc.Com(() => Certo(Profile.Coins == 20500, "moedas no segundo aparelho: " + Profile.Coins));

        // Os dois jogam sem internet e compram coisas diferentes.
        int a = Barato(0), b = Barato(1);
        int left = 20500 - CarSpec.All[a].Price - CarSpec.All[b].Price + 300 + 700;
        phone.Faz(() => { Certo(Profile.BuyCar(a), "compra no celular"); Profile.Earn(300); Profile.Look(a).Number = 42; Profile.SaveLook(a); PlayerPrefs.SetFloat("rally.melhorVolta", 70f); Profile.Later(); Profile.Flush(); }, false);
        pc.Faz(() => { Certo(Profile.BuyCar(b), "compra no computador"); Profile.Earn(700); Profile.SetLevel(Difficulty.Hard); PlayerPrefs.SetFloat("rally.melhorVolta", 65f); Profile.Touch(); });
        phone.Entra();
        phone.Com(() =>
        {
            Certo(Profile.OwnsCar(a) && Profile.OwnsCar(b), "um dos carros se perdeu");
            Certo(Profile.Coins == left, "moedas depois de juntar: " + Profile.Coins + ", esperado " + left);
            Certo(Profile.Look(a).Number == 42 && Profile.Level == Difficulty.Hard, "visual ou dificuldade");
            Perto(PlayerPrefs.GetFloat("rally.melhorVolta"), 65f, 0.001f, "o recorde melhor devia ficar");
        });
        // Os dois abertos ao mesmo tempo: o computador grava por cima de uma versão velha.
        phone.Faz(() => Profile.Earn(1000));
        pc.Faz(() => Profile.Earn(50));
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == left + 1050, "gravação por cima: " + Profile.Coins + ", esperado " + (left + 1050)));
        pc.Com(() => Certo(Profile.Coins == left + 1050 && Profile.OwnsCar(a), "o computador não recebeu o que o celular fez"));
    }

    static void TestaRespostaPerdida()
    {
        Profile.Infinite = false;
        Banco bank = new Banco();
        Aparelho phone = new Aparelho(bank), pc = new Aparelho(bank);
        phone.Entra();
        phone.Faz(() => Profile.Earn(1000), true, false);   // gravou, mas a página fechou antes de saber
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == 1500, "moedas contadas duas vezes: " + Profile.Coins));
        phone.Faz(() => Profile.Earn(1000), true, false);
        pc.Entra();
        pc.Faz(() => Profile.Earn(10));                     // outro aparelho continua de lá
        phone.Faz(() => Profile.Earn(5), false);
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == 2515, "resposta perdida e outro aparelho no meio: " + Profile.Coins));
    }

    static void TestaSairSemInternet()
    {
        Profile.Infinite = false;
        Banco bank = new Banco();
        Aparelho phone = new Aparelho(bank);
        phone.Entra();
        phone.Faz(() => Profile.Earn(4000, true), false);   // moedas de drift, ainda sem gravar
        phone.Com(() => { Profile.Earn(0, true); Profile.LeaveAccount(); Certo(Profile.Coins == 500 && !Profile.HasAccount, "visitante: " + Profile.Coins); });
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == 4500, "o que foi ganho antes de sair se perdeu: " + Profile.Coins));
        phone.Sai();
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == 4500, "sair e entrar mudou as moedas: " + Profile.Coins));
        // Conta apagada e criada de novo com o mesmo nome não herda nada.
        phone.Com(() => { Profile.Earn(100); Profile.LeaveAccount(); });
        bank.Data = ""; bank.Revision = 0;
        phone.Entra();
        phone.Com(() => Certo(Profile.Coins == 500, "conta recriada herdou " + Profile.Coins));
    }

    static void TestaPreferenciasNaConta()
    {
        PlayerPrefs.DeleteAll();
        Profile.Load();
        PlayerPrefs.SetInt("rally.qualidade", 2); PlayerPrefs.SetInt("rally.sombras", 0);
        Profile.SetVolume(0.5f, true); Profile.SetEngineVolume(0f, true); Profile.SetMusicVolume(1f, true); PlayerPrefs.SetFloat("rally.volumeAmbiente", 0.25f);
        Profile.SetLevel(Difficulty.Hard); Profile.StepRivals(2); Profile.StepLaps(1); Profile.SetLine(1); Profile.SetContact(false);
        int rivals = Profile.Rivals, laps = Profile.Laps;
        string data = Profile.Export();
        Certo(data.Contains("\nrally.opcoes=50,0,100,25,2," + rivals + "," + laps + ",1,0"), "linha das preferências: " + data);
        Certo(!data.Contains("qualidade") && !data.Contains("sombras"), "a qualidade da imagem é do aparelho");
        PlayerPrefs.DeleteAll();
        Profile.Load();
        PlayerPrefs.SetInt("rally.qualidade", 0);
        Certo(!Profile.EnterAccount("ana", 4, data), "nada novo para enviar");
        Certo(Profile.Volume == 0.5f && Profile.EngineVolume == 0f && Profile.MusicVolume == 1f && PlayerPrefs.GetFloat("rally.volumeAmbiente") == 0.25f, "volumes");
        Certo(Profile.Level == Difficulty.Hard && Profile.Rivals == rivals && Profile.Laps == laps && Profile.Line == 1 && !Profile.Contact, "regras da corrida");
        Certo(PlayerPrefs.GetInt("rally.qualidade") == 0, "a conta mexeu na qualidade");
        Certo(Profile.Export() == data, "as preferências mudam ao passar de um aparelho para outro");
        Profile.LeaveAccount();
        Certo(Profile.Volume == 0.8f && Profile.Level == Difficulty.Medium && Profile.Contact, "o visitante não recuperou as dele");
        // Conta antiga (sem a linha) fica com as do aparelho e pede para enviar; linha estragada é ignorada inteira.
        Profile.SetVolume(0.3f, true);
        foreach (string bad in new[] { "", "\nrally.opcoes=", "\nrally.opcoes=1,2,3", "\nrally.opcoes=50,50,50,50,x,1,1,1,1", "\nrally.opcoes=500,0,0,0,0,0,0,0,0" })
        {
            Certo(Profile.EnterAccount("velha", 9, "rally.moedas=700" + bad) && Profile.Coins == 700, "conta antiga não pediu para enviar");
            Certo(Profile.Volume == 0.3f, "volume trocado por " + bad);
            Profile.LeaveAccount();
            PlayerPrefs.DeleteKey("rally.guardado.velha");
        }
        // Limites fora do lugar não quebram o jogo.
        Profile.EnterAccount("nova", 1, "rally.moedas=5\nrally.opcoes=100,100,100,100,99,99,99,99,7,1,2");
        Certo((int)Profile.Level <= 2 && Profile.Rivals < 8 && Profile.Laps <= 10 && Profile.Line <= 2, "limites");
    }

    static void TestaJuntarProgresso()
    {
        string car = CarSpec.All[3].Key;
        // Carro aposentado: já foi devolvido aqui, e não pode voltar para ser devolvido outra vez.
        string m = AccountMerge.Merge("rally.moedas=100\nrally.carros=a,velho", "rally.moedas=100\nrally.carros=a,velho", "rally.moedas=900\nrally.carros=a,b", "", "eu");
        Dictionary<string, string> d = AccountMerge.Parse(m);
        Certo(d["rally.moedas"] == "900" && d["rally.carros"] == "a,b", "carro aposentado: " + m);
        // Peças: a melhor de cada lado; recordes em linhas ou empacotados.
        string none = new CarParts().Save();
        CarParts x = new CarParts(), y = new CarParts();
        x.Owned[0] = x.Fitted[0] = 2; y.Owned[1] = y.Fitted[1] = 1;
        d = AccountMerge.Parse(AccountMerge.Merge("rally.moedas=10\nrally.pecas." + car + "=" + x.Save() + "\nrally.recordes=Volta:5000,Corrida:9000", "rally.moedas=10\nrally.pecas." + car + "=" + none, "rally.moedas=0\nrally.pecas." + car + "=" + y.Save() + "\nrally.melhorVolta=4000\nrally.melhorCorrida=9500", "", "eu"));
        CarParts z = CarParts.Load(d["rally.pecas." + car]);
        Certo(z.Owned[0] == 2 && z.Owned[1] == 1 && z.Fitted[1] == 1, "peças");
        Certo(d["rally.melhorVolta"] == "4000" && d["rally.melhorCorrida"] == "9000" && d["rally.moedas"] == "0", "recordes ou moedas");
        // Os dois gastaram as mesmas moedas: nunca fica negativo.
        Certo(AccountMerge.Parse(AccountMerge.Merge("rally.moedas=0", "rally.moedas=500", "rally.moedas=100", "", "eu"))["rally.moedas"] == "0", "moedas negativas");
        Certo(AccountMerge.Put("a:1,b:2,c:3", "a", 9, 3) == "b:2,c:3,a:9" && AccountMerge.Put("a:1,b:2,c:3", "d", 4, 3) == "b:2,c:3,d:4" && AccountMerge.Find("ab:1,a:2", "a") == "2", "lista de envios");
    }
}
