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
            /// <summary>Near e Far: as quatro rodas, de perto e de longe.</summary>
            public Mesh Body, BodyFar, Interior, Steering, Distant;
            public Mesh[] Near, Far;
            public int Users;
            /// <summary>As malhas só deste conjunto; o volante é de todos.</summary>
            public IEnumerable<Mesh> All() { yield return Body; yield return BodyFar; for (int i = 0; i < (Near[2] == Near[0] ? 2 : 4); i++) { yield return Near[i]; yield return Far[i]; } yield return Interior; yield return Distant; }
        }

        const int Spare = 6;
        static readonly List<Set> sets = new List<Set>();

        public static Set Take(CarSpec spec, CarLook look)
        {
            string key = spec.Key + "/" + look.Wing + "/" + look.Shape + "/" + look.Number + "/" + look.Wheel + "/" + spec.PipeSize.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + (spec.Cylinders >= 6 ? "d" : "") + (spec.Clean ? spec.Name : "");
            for (int i = 0; i < sets.Count; i++)
                if (sets[i].Key == key && sets[i].Body != null)
                {
                    Set found = sets[i];
                    sets.RemoveAt(i);
                    sets.Add(found); // o mais recente fica no fim
                    found.Users++;
                    return found;
                }
            Set s = Car(spec, look);
            s.Key = key;
            s.Users = 1;
            sets.Add(s);
            return s;
        }

        /// <summary>O volante é o mesmo em todos os carros.</summary>
        static Mesh steering;

        static Set Car(CarSpec spec, CarLook look)
        {
            CarMeshes near = new CarMeshes(spec, look, true), far = new CarMeshes(spec, look, false);
            MeshBuilder bodyFar = far.Body(), leftFar = far.Wheel(-1), rightFar = far.Wheel(1);
            Mesh left = near.Wheel(-1).ToSealed("Roda esquerda"), right = near.Wheel(1).ToSealed("Roda direita"), a = leftFar.ToSealed("Roda esquerda leve"), b = rightFar.ToSealed("Roda direita leve");
            if (steering == null) steering = CarMeshes.SteeringWheel().ToSealed("Volante");
            return new Set
            {
                // A carroceria amassa: a batida lê os vértices dela, então esta fica na memória.
                Body = near.Body().ToMesh("Carroceria"), BodyFar = bodyFar.ToMesh("Carroceria leve"),
                Near = new[] { left, right, left, right }, Far = new[] { a, b, a, b },
                Interior = near.Interior().ToSealed("Interior"), Steering = steering,
                Distant = Whole(spec, bodyFar, leftFar, rightFar).ToSealed("Carro ao longe")
            };
        }

        /// <summary>O carro inteiro em uma malha só, com as rodas no lugar: bem longe ninguém vê que elas não giram.</summary>
        public static MeshBuilder Whole(CarSpec spec, MeshBuilder body, MeshBuilder left, MeshBuilder right)
        {
            MeshBuilder all = body.Copy();
            for (int i = 0; i < 4; i++)
                all.Append(i % 2 == 0 ? left : right, new Vector3((i % 2 == 0 ? -1f : 1f) * spec.HalfTrack, spec.WheelRadius, i < 2 ? spec.FrontAxle : spec.RearAxle), 0f, Vector3.one, 1f);
            return all.Reduced(0.16f);
        }

        /// <summary>A malha de bem longe do carro que usa esta carroceria leve.</summary>
        public static Mesh DistantOf(Mesh bodyFar)
        {
            for (int i = sets.Count - 1; i >= 0; i--) if (sets[i].BodyFar == bodyFar) return sets[i].Distant;
            return null;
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
