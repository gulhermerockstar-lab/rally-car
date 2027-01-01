using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Faróis de verdade para todos os carros e motos: junta os mais próximos da câmera e entrega aos shaders, que iluminam
    /// estrada, árvores, prédios e outros carros. Funciona em todas as qualidades, sem as luzes extras do URP.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class HeadLights : MonoBehaviour
    {
        const int Max = 8;
        static readonly int Pos = Shader.PropertyToID("_FarolPos"), Dir = Shader.PropertyToID("_FarolDir"), Tint = Shader.PropertyToID("_FarolCor"), Count = Shader.PropertyToID("_FarolQtd");

        readonly Vector4[] pos = new Vector4[Max], dir = new Vector4[Max], tint = new Vector4[Max];
        readonly float[] far = new float[Max];
        RaceManager race;
        CarEffects[] cars;

        public void Setup(RaceManager manager, CarEffects[] effects) { race = manager; cars = effects; }

        void OnDisable() { Shader.SetGlobalFloat(Count, 0f); }

        void LateUpdate()
        {
            if (race == null || race.Cars == null || race.World.Eye == null) return;
            Vector3 eye = race.World.Eye.transform.position;
            int n = 0, limit = Mathf.Min(race.Quality.Beams, Max);
            for (int i = 0; i < race.Cars.Length; i++)
            {
                if (!race.Running(i) || cars[i] == null || cars[i].Beam <= 0.01f) continue;
                float d = i == 0 ? -1f : (race.Cars[i].transform.position - eye).sqrMagnitude;
                if (d > 160f * 160f) continue;
                // Lista curta em ordem de distância.
                int at = n;
                while (at > 0 && far[at - 1] > d) at--;
                if (at >= limit) continue;
                for (int k = Mathf.Min(n, limit - 1); k > at; k--) { far[k] = far[k - 1]; pos[k] = pos[k - 1]; dir[k] = dir[k - 1]; tint[k] = tint[k - 1]; }
                far[at] = d;
                Vector3 p, f;
                cars[i].Lamp(out p, out f);
                // Um pouco para baixo, como farol regulado.
                f = (f + Vector3.down * 0.045f).normalized;
                pos[at] = new Vector4(p.x, p.y, p.z, cars[i].Beam);
                dir[at] = new Vector4(f.x, f.y, f.z, cars[i].BrakeGlow);
                Color c = cars[i].LampColor.linear;
                tint[at] = new Vector4(c.r, c.g, c.b, 0.80f);
                n = Mathf.Min(n + 1, limit);
            }
            Shader.SetGlobalVectorArray(Pos, pos);
            Shader.SetGlobalVectorArray(Dir, dir);
            Shader.SetGlobalVectorArray(Tint, tint);
            Shader.SetGlobalFloat(Count, n);
        }
    }
}
