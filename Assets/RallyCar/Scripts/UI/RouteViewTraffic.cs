using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Carros do trânsito no mapa pequeno: pontos cinza, só os que estão perto; caminhões e ônibus são maiores.</summary>
    public partial class RouteView
    {
        partial void DrawTraffic()
        {
            IReadOnlyList<Transform> cars = race.World.Traffic != null ? race.World.Traffic.Cars : null;
            if (cars == null) return;
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == null || !cars[i].gameObject.activeInHierarchy) continue;
                Vector3 p = cars[i].position;
                Vector2 at = On(new Vector2(p.x, p.z));
                if (at.magnitude < radius - 9f) Disc(at, race.World.Traffic.HeavyAt(i) ? 6.5f : 4.5f, new Color(0.72f, 0.77f, 0.84f, 0.9f));
            }
        }
    }
}
