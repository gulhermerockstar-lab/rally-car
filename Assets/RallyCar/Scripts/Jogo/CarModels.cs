using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Malhas dos carros, geradas na hora em que são usadas e divididas entre carros iguais:
    /// não ocupam espaço no download. As que ninguém usa mais são apagadas aos poucos.
    /// </summary>
    public static class CarModels
    {
        public class Set
        {
            public string Key;
            public Mesh Body, BodyFar, WheelRight, WheelLeft, WheelRightFar, WheelLeftFar, Interior, Steering;
            public int Users;
            public IEnumerable<Mesh> All() { yield return Body; yield return BodyFar; yield return WheelRight; yield return WheelLeft; yield return WheelRightFar; yield return WheelLeftFar; yield return Interior; yield return Steering; }
        }

        const int Spare = 6;
        static readonly List<Set> sets = new List<Set>();

        public static Set Take(CarSpec spec, CarLook look)
        {
            string key = spec.Key + "/" + look.Wing + "/" + look.Number + "/" + look.Wheel + "/" + spec.PipeSize.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + (spec.Cylinders >= 6 ? "d" : "");
            for (int i = 0; i < sets.Count; i++)
                if (sets[i].Key == key && sets[i].Body != null)
                {
                    Set found = sets[i];
                    sets.RemoveAt(i);
                    sets.Add(found); // o mais recente fica no fim
                    found.Users++;
                    return found;
                }
            CarMeshes near = new CarMeshes(spec, look, true), far = new CarMeshes(spec, look, false);
            Set s = new Set
            {
                Key = key, Users = 1,
                Body = near.Body().ToMesh("Carroceria"), BodyFar = far.Body().ToMesh("Carroceria leve"),
                WheelRight = near.Wheel(1).ToMesh("Roda direita"), WheelLeft = near.Wheel(-1).ToMesh("Roda esquerda"),
                WheelRightFar = far.Wheel(1).ToMesh("Roda direita leve"), WheelLeftFar = far.Wheel(-1).ToMesh("Roda esquerda leve"),
                Interior = near.Interior().ToMesh("Interior"), Steering = CarMeshes.SteeringWheel().ToMesh("Volante")
            };
            sets.Add(s);
            return s;
        }

        public static void Release(Set set)
        {
            if (set == null) return;
            set.Users--;
            int free = 0;
            for (int i = sets.Count - 1; i >= 0; i--)
            {
                if (sets[i].Users > 0 || ++free <= Spare) continue;
                foreach (Mesh m in sets[i].All()) Object.Destroy(m);
                sets.RemoveAt(i);
            }
        }
    }
}
