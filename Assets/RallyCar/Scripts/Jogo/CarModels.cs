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
            /// <summary>Near e Far: o que vai em cada uma das quatro peças móveis. No carro, as rodas; na moto, roda da frente, garfo com guidão, roda de trás e piloto.</summary>
            public Mesh Body, BodyFar, Interior, Steering, Stand;
            public Mesh[] Near, Far;
            public int Users;
            public IEnumerable<Mesh> All() { yield return Body; yield return BodyFar; for (int i = 0; i < (Near[2] == Near[0] ? 2 : 4); i++) { yield return Near[i]; yield return Far[i]; } yield return Interior; if (Steering != null) yield return Steering; if (Stand != null) yield return Stand; }
        }

        const int Spare = 6;
        static readonly List<Set> sets = new List<Set>();

        public static Set Take(CarSpec spec, CarLook look)
        {
            string key = spec.Key + "/" + look.Wing + "/" + look.Number + "/" + look.Wheel + "/" + spec.PipeSize.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + (spec.Cylinders >= 6 ? "d" : "") + (spec.Clean ? spec.Name : "");
            for (int i = 0; i < sets.Count; i++)
                if (sets[i].Key == key && sets[i].Body != null)
                {
                    Set found = sets[i];
                    sets.RemoveAt(i);
                    sets.Add(found); // o mais recente fica no fim
                    found.Users++;
                    return found;
                }
            Set s = spec.Bike ? Bike(spec, look) : Car(spec, look);
            s.Key = key;
            s.Users = 1;
            sets.Add(s);
            return s;
        }

        static Set Bike(CarSpec spec, CarLook look)
        {
            BikeMeshes near = new BikeMeshes(spec, look, true), far = new BikeMeshes(spec, look, false);
            return new Set
            {
                Body = near.Body().ToMesh("Moto"), BodyFar = far.Body().ToMesh("Moto leve"),
                Near = new[] { near.Wheel(true).ToMesh("Roda da frente"), near.Front().ToMesh("Garfo"), near.Wheel(false).ToMesh("Roda de trás"), near.Rider(false).ToMesh("Piloto") },
                Far = new[] { far.Wheel(true).ToMesh("Roda da frente leve"), far.Front().ToMesh("Garfo leve"), far.Wheel(false).ToMesh("Roda de trás leve"), far.Rider(false).ToMesh("Piloto leve") },
                Interior = near.Rider(true).ToMesh("Braços"), Stand = near.Stand().ToMesh("Cavalete")
            };
        }

        static Set Car(CarSpec spec, CarLook look)
        {
            CarMeshes near = new CarMeshes(spec, look, true), far = new CarMeshes(spec, look, false);
            Mesh left = near.Wheel(-1).ToMesh("Roda esquerda"), right = near.Wheel(1).ToMesh("Roda direita"), leftFar = far.Wheel(-1).ToMesh("Roda esquerda leve"), rightFar = far.Wheel(1).ToMesh("Roda direita leve");
            return new Set
            {
                Body = near.Body().ToMesh("Carroceria"), BodyFar = far.Body().ToMesh("Carroceria leve"),
                Near = new[] { left, right, left, right }, Far = new[] { leftFar, rightFar, leftFar, rightFar },
                Interior = near.Interior().ToMesh("Interior"), Steering = CarMeshes.SteeringWheel().ToMesh("Volante")
            };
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
