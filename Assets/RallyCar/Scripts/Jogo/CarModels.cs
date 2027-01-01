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
            public Mesh Body, BodyFar, Interior, Steering, Driver, Distant;
            public Mesh[] Near, Far;
            public int Users;
            /// <summary>As malhas só deste conjunto; volante e piloto são de todos.</summary>
            public IEnumerable<Mesh> All() { yield return Body; yield return BodyFar; for (int i = 0; i < (Near[2] == Near[0] ? 2 : 4); i++) { yield return Near[i]; yield return Far[i]; } yield return Interior; yield return Distant; }
        }

        const int Spare = 6;
        static readonly List<Set> sets = new List<Set>();

        static byte[] Read(string name)
        {
            TextAsset file = Resources.Load<TextAsset>(name);
            if (file == null) { Debug.LogError("Modelo de carro não encontrado: " + name); return null; }
            byte[] data = file.bytes;
            Resources.UnloadAsset(file);
            return data;
        }

        public static Set Take(CarSpec spec, CarLook look)
        {
            ModelFile.Read = Read;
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

        /// <summary>Volantes (corrida, rua e clássico) e piloto, divididos por todos os carros.</summary>
        static readonly Mesh[] steering = new Mesh[CarMeshes.Wheels];
        static Mesh driver;

        /// <summary>Carroceria com um segundo grupo de triângulos, só das janelas: é o que CarInterior desenha como vidro transparente.</summary>
        static Mesh Glazed(MeshBuilder data, CarSpec spec)
        {
            Mesh m = data.ToMesh("Carroceria");
            float glass = spec.Model != null ? CarMeshes.Glass : CarMeshes.Canopy;
            List<int> panes = new List<int>();
            for (int i = 0; i < data.Triangles.Count; i += 3)
                if (data.Uvs[data.Triangles[i]].y == glass) { panes.Add(data.Triangles[i]); panes.Add(data.Triangles[i + 1]); panes.Add(data.Triangles[i + 2]); }
            if (panes.Count == 0) return m;
            m.subMeshCount = 2;
            m.SetTriangles(panes, 1);
            return m;
        }

        static Set Car(CarSpec spec, CarLook look)
        {
            CarMeshes near = new CarMeshes(spec, look, true), far = new CarMeshes(spec, look, false);
            MeshBuilder bodyFar = far.Body(), leftFar = far.Wheel(-1), rightFar = far.Wheel(1);
            Mesh left = near.Wheel(-1).ToMesh("Roda esquerda"), right = near.Wheel(1).ToMesh("Roda direita"), a = leftFar.ToMesh("Roda esquerda leve"), b = rightFar.ToMesh("Roda direita leve");
            int wheel = CarMeshes.WheelOf(spec);
            if (steering[wheel] == null) steering[wheel] = CarMeshes.SteeringWheel(wheel).ToMesh("Volante");
            if (driver == null) driver = CarMeshes.Driver().ToMesh("Piloto");
            return new Set
            {
                // Todas ficam na memória: a batida e as peças que se soltam leem os vértices durante o jogo.
                Body = Glazed(near.Body(), spec), BodyFar = bodyFar.ToMesh("Carroceria leve"),
                Near = new[] { left, right, left, right }, Far = new[] { a, b, a, b },
                Interior = near.Interior().ToMesh("Interior"), Steering = steering[wheel], Driver = driver,
                Distant = Whole(spec, bodyFar, leftFar, rightFar).ToMesh("Carro ao longe")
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

        /// <summary>O conjunto que usa este interior.</summary>
        public static Set Of(Mesh interior)
        {
            for (int i = sets.Count - 1; i >= 0; i--) if (sets[i].Interior == interior) return sets[i];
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
