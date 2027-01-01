using System;
using System.Collections.Generic;
using System.Linq;
using RallyCar;
using UnityEngine;

/// <summary>O caminho dos carros dos outros jogadores, com atraso, perda e pacotes fora de ordem.</summary>
public static partial class Testes
{
    /// <summary>Carro de verdade: curva de 60 m de raio, acelerando e freando.</summary>
    static NetTrack.State Real(float t)
    {
        float way = 35f * t + 30f * Mathf.Sin(t * 0.5f), pace = 35f + 15f * Mathf.Cos(t * 0.5f), a = way / 60f;
        return new NetTrack.State
        {
            Position = new Vector3(Mathf.Cos(a) * 60f, 0f, Mathf.Sin(a) * 60f), Velocity = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * pace,
            Rotation = Quaternion.AngleAxis(-a * Mathf.Rad2Deg, Vector3.up), Spin = new Vector3(0f, -pace / 60f, 0f)
        };
    }

    struct Packet { public int Number; public float At; public NetTrack.State State; }

    static List<Packet> Viagem(System.Random dice, float every, float seconds, float trip, float shake, double loss, int skip = 1)
    {
        List<Packet> all = new List<Packet>();
        int n = 0;
        for (float t = 0f; t < seconds; t += every, n++)
            if (n % skip == 0 && dice.NextDouble() >= loss) all.Add(new Packet { Number = n, At = t + trip + (float)Math.Pow(dice.NextDouble(), 3.0) * shake, State = Real(t) });
        return all.OrderBy(p => p.At).ToList();
    }

    static string TestaInterpolacaoOnline()
    {
        const float dt = 1f / 60f;
        string said = "";
        // Nome, intervalo, viagem, variação, perda, pulo (canal reserva manda um a cada três).
        foreach ((string name, float every, float trip, float shake, double loss, int skip, float most) in new[] { ("direta", 0.1f, 0.03f, 0.02f, 0.01, 1, 0.12f), ("celular", 0.1f, 0.07f, 0.09f, 0.05, 1, 0.25f), ("reserva", 0.1f, 0.10f, 0.05f, 0.02, 3, 0.62f) })
        {
            List<Packet> packets = Viagem(new System.Random(5), every, 30f, trip, shake, loss, skip);
            NetTrack track = new NetTrack();
            int next = 0, lost = 0, frames = 0;
            float off = 0f, turn = 0f, rough = 0f, behind = 0f;
            Vector3 before = Vector3.zero;
            for (float now = 0f; now < 30f; now += dt)
            {
                while (next < packets.Count && packets[next].At <= now) { track.Add(packets[next].Number, packets[next].At, packets[next].State); next++; }
                NetTrack.State s = track.Lead(now, dt, 0.15f);
                if (now < 2f) { before = s.Position; continue; }
                frames++;
                if (track.Lost) { lost++; before = s.Position; continue; }
                // Distância até o caminho verdadeiro, no instante mais parecido, e quanto isso é no passado.
                float best = 1e9f, at = 0f;
                for (float d = 0f; d < 0.7f; d += 0.004f) { float far = (Real(now - d).Position - s.Position).magnitude; if (far < best) { best = far; at = d; } }
                off = Mathf.Max(off, best);
                turn = Mathf.Max(turn, 1f - Vector3.Dot(s.Rotation * Vector3.forward, Real(now - at).Rotation * Vector3.forward));
                behind = Mathf.Max(behind, at);
                // Cada quadro anda o que a velocidade manda: sem pulo nem parada.
                float step = (s.Position - before).magnitude / dt, real = Real(now - at).Velocity.magnitude;
                rough = Mathf.Max(rough, Mathf.Abs(step - real) / real);
                before = s.Position;
            }
            Certo(lost < frames / 100, name + ": " + lost + " quadros sem notícia");
            Certo(off < 1.0f, name + ": saiu do caminho em " + off + " m");
            Certo(turn < 0.02f, name + ": apontando para o lado errado");
            Certo(behind < most, name + ": atraso de " + behind + " s");
            Certo(rough < 0.5f, name + ": velocidade irregular, " + rough);
            said += name + ": " + Mathf.RoundToInt(behind * 1000f) + " ms, desvio " + off.ToString("0.00") + " m, variação " + Mathf.RoundToInt(rough * 100f) + "%  ";
        }
        return said;
    }

    static void TestaRedeSemNoticia()
    {
        const float dt = 0.02f;
        NetTrack track = new NetTrack();
        Certo(track.Sample(0f, dt).Rotation.w == 1f && track.Lost, "sem pacote nenhum");
        float now = 0f;
        for (int n = 0; n < 20; n++) { track.Add(n, now, Real(n * 0.1f)); for (int k = 0; k < 5; k++) { now += dt; track.Sample(now, dt); } }
        NetTrack.State last = Real(1.9f), s = track.Sample(now, dt);
        // Parou de chegar: segue reto por pouco tempo e avisa.
        for (int k = 0; k < 60; k++) { now += dt; s = track.Sample(now, dt); }
        Certo(track.Lost, "não avisou que perdeu o sinal");
        Certo((s.Position - last.Position).magnitude <= last.Velocity.magnitude * NetTrack.MostAhead + 0.1f, "adivinhou longe demais");
        // Pacote velho ou repetido não vale.
        track.Add(19, now, Real(0f)); track.Add(3, now, Real(0f));
        Certo((track.Sample(now, dt).Position - s.Position).magnitude < 0.01f, "aceitou pacote velho");
        // Voltou para a pista em outro lugar: aparece lá, sem atravessar o mapa.
        NetTrack.State there = new NetTrack.State { Position = new Vector3(500f, 0f, 0f), Rotation = Quaternion.identity };
        for (int n = 40; n < 46; n++) { track.Add(n, now, there); now += 0.1f; s = track.Sample(now, dt); Certo((s.Position - there.Position).magnitude < 0.01f && !track.Lost, "no meio do caminho: " + s.Position.x); }
        // Aba parada: tudo chega de uma vez. O relógio recomeça sem ficar preso no passado.
        now += 20f;
        for (int n = 46; n < 76; n++) track.Add(n, now, Real(n * 0.1f));
        for (int n = 76; n < 96; n++) { track.Add(n, now, Real(n * 0.1f)); for (int k = 0; k < 5; k++) { now += dt; s = track.Sample(now, dt); } }
        Certo((s.Position - Real(9.5f).Position).magnitude < 20f && !track.Lost, "não se acertou depois da parada");
    }
}
