using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Progresso de um carro na corrida: volta, checkpoint e distância percorrida.
    /// É lógica pura, para poder ser testada sem abrir a Unity.
    /// </summary>
    public class RaceProgress
    {
        public const float GridOffset = -9f;

        readonly TrackLayout track;
        readonly int laps;

        public int Lap { get; private set; }            // 0 = primeira volta
        public int NextCheckpoint { get; private set; } // índice em TrackLayout.Checkpoints
        public float LapTime { get; private set; }
        public float LastLap { get; private set; }
        public float BestLap { get; private set; }
        public float FinishTime { get; private set; }
        public bool Finished { get; private set; }
        public float Distance { get; private set; }     // na estrada, 0..Length
        public float Lateral { get; private set; }
        public float WrongWaySeconds { get; private set; }

        public RaceProgress(TrackLayout track, int laps) { this.track = track; this.laps = laps; }

        /// <summary>Metros percorridos desde a largada; define a posição P1 a P4.</summary>
        public float Total
        {
            get
            {
                float from = NextCheckpoint == 0 ? 0f : track.Checkpoints[NextCheckpoint - 1];
                float ahead = Mathf.Repeat(Distance - from + track.Length * 0.5f, track.Length) - track.Length * 0.5f;
                return Lap * track.Length + from + Mathf.Min(ahead, track.Checkpoints[NextCheckpoint] - from);
            }
        }

        /// <summary>Acerta a volta e o checkpoint pela distância que outro aparelho contou, quando a daqui ficou para trás.</summary>
        public void Sync(float total)
        {
            if (Finished || !(total >= 0f) || Mathf.Abs(total - Total) < 40f) return; // "!" também recusa NaN
            int lap = Mathf.FloorToInt(total / track.Length), next = 0;
            if (lap >= laps) return;
            float rest = total - lap * track.Length;
            while (next < track.Checkpoints.Length - 1 && track.Checkpoints[next] <= rest) next++;
            Lap = lap;
            NextCheckpoint = next;
        }

        /// <summary>Tempo que passou sem o jogo rodar.</summary>
        public void Wait(float seconds) { if (!Finished) { FinishTime += seconds; LapTime += seconds; } }

        /// <summary>Atualiza com a posição do carro. Devolve true quando cruza um checkpoint.</summary>
        public bool Step(float dt, float distance, float lateral, float forwardSpeed)
        {
            Distance = distance;
            Lateral = lateral;
            if (Finished) return false;
            FinishTime += dt;
            LapTime += dt;
            WrongWaySeconds = forwardSpeed < -3f ? WrongWaySeconds + dt : 0f;

            // Conta ao passar pelo pórtico, em uma janela de 10 m depois dele e dentro da estrada.
            float gate = track.Checkpoints[NextCheckpoint];
            float offset = Mathf.Repeat(distance - gate + track.Length * 0.5f, track.Length) - track.Length * 0.5f;
            if (offset < 0f || offset > 10f || Mathf.Abs(lateral) > 9f) return false;

            NextCheckpoint++;
            if (NextCheckpoint < track.Checkpoints.Length) return true;
            NextCheckpoint = 0;
            LastLap = LapTime;
            if (BestLap <= 0f || LapTime < BestLap) BestLap = LapTime;
            LapTime = 0f;
            Lap++;
            if (Lap >= laps) { Finished = true; Lap = laps - 1; NextCheckpoint = track.Checkpoints.Length - 1; }
            return true;
        }

        /// <summary>Distância do último checkpoint que este carro passou.</summary>
        public float LastGate { get { return NextCheckpoint > 0 ? track.Checkpoints[NextCheckpoint - 1] : Lap > 0 ? 0f : GridOffset; } }

        /// <summary>Perde o último checkpoint e volta para o penúltimo, que terá de passar outra vez. Devolve a distância dele.</summary>
        public float Rewind()
        {
            if (Finished) return LastGate;
            if (NextCheckpoint > 0) NextCheckpoint--;
            else if (Lap > 0) { Lap--; NextCheckpoint = track.Checkpoints.Length - 1; }
            return LastGate;
        }

        /// <summary>Onde recolocar o carro: no ponto da estrada mais perto, sem pular o próximo checkpoint.</summary>
        public float RespawnDistance()
        {
            float from = NextCheckpoint == 0 ? 0f : track.Checkpoints[NextCheckpoint - 1];
            if (NextCheckpoint == 0 && Lap == 0 && Distance > track.Length * 0.5f) return GridOffset;
            float sector = track.Checkpoints[NextCheckpoint] - from, ahead = Mathf.Repeat(Distance - from, track.Length);
            return ahead < sector ? from + Mathf.Min(ahead, sector - 15f) : from;
        }
    }
}
