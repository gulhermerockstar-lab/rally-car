using UnityEngine;

namespace RallyCar
{
    /// <summary>Builds the rally hatchback. Origin is on the ground between the wheels, +Z is forward.</summary>
    public static class CarMesh
    {
        public const float HalfTrack = 0.78f;
        public const float FrontAxle = 1.27f;
        public const float RearAxle = -1.25f;

        static readonly Color Paint = Palette.WithAlpha(Palette.CarRed, 0.75f);
        static readonly Color White = Palette.WithAlpha(Palette.CarWhite, 0.7f);
        static readonly Color Dark = Palette.WithAlpha(Palette.Rubber, 0.25f);
        static readonly Color Glass = Palette.WithAlpha(Palette.Glass, 0.92f);
        static readonly Color Lamp = Palette.WithAlpha(Palette.Accent, 0.9f);
        static readonly Color Steel = Palette.WithAlpha(Palette.Metal, 0.7f);

        // z, bottom, sill, shoulder, top, half width
        static readonly float[][] Stations =
        {
            new[] { -2.00f, 0.44f, 0.52f, 0.78f, 0.86f, 0.70f },
            new[] { -1.80f, 0.30f, 0.42f, 0.84f, 1.00f, 0.83f },
            new[] { -0.90f, 0.23f, 0.36f, 0.82f, 0.99f, 0.86f },
            new[] { 0.80f, 0.23f, 0.36f, 0.78f, 0.96f, 0.86f },
            new[] { 1.45f, 0.26f, 0.38f, 0.72f, 0.87f, 0.84f },
            new[] { 1.90f, 0.30f, 0.40f, 0.62f, 0.74f, 0.77f },
            new[] { 2.05f, 0.36f, 0.42f, 0.56f, 0.62f, 0.64f }
        };

        public static MeshData Body()
        {
            MeshData m = new MeshData();
            Hull(m);
            Cabin(m);
            for (int side = -1; side <= 1; side += 2)
            {
                Arch(m, side, FrontAxle);
                Arch(m, side, RearAxle);
                // Mud flaps, sills, mirrors and door plates.
                m.Box(P(side * 0.80f, 0.26f, FrontAxle - 0.50f), P(0.24f, 0.30f, 0.03f), Paint);
                m.Box(P(side * 0.80f, 0.26f, RearAxle - 0.50f), P(0.24f, 0.30f, 0.03f), Paint);
                m.Box(P(side * 0.86f, 0.27f, 0f), P(0.10f, 0.12f, 1.45f), Dark);
                m.Box(P(side * 0.90f, 1.04f, 0.62f), P(0.20f, 0.12f, 0.10f), White);
                m.Box(P(side * 0.865f, 0.62f, -0.05f), P(0.03f, 0.34f, 0.80f), White);
                Seven(m, side);
                // Headlights and exhaust-side detail.
                m.Box(P(side * 0.53f, 0.55f, 1.99f), P(0.24f, 0.13f, 0.16f), White);
            }

            // Bonnet stripe follows the slope between hull stations.
            Stripe(m, 0.82f, 0.965f, 1.45f, 0.875f);
            Stripe(m, 1.45f, 0.875f, 1.90f, 0.745f);
            m.Box(P(0f, 0.95f, 1.12f), P(0.34f, 0.06f, 0.30f), Dark); // bonnet vent

            // Front bumper, sump guard and four-lamp rally pod.
            m.Box(P(0f, 0.37f, 2.03f), P(1.22f, 0.16f, 0.10f), Dark);
            m.Box(P(0f, 0.25f, 1.70f), P(1.10f, 0.05f, 0.60f), Steel);
            m.Box(P(0f, 0.66f, 2.02f), P(1.02f, 0.04f, 0.05f), Dark);
            for (int i = 0; i < 4; i++)
            {
                float x = -0.39f + i * 0.26f;
                m.Cylinder(P(x, 0.79f, 1.93f), P(x, 0.79f, 2.07f), 0.085f, 0.115f, 10, Dark, Lamp);
            }

            // Rear bumper, exhaust, roof scoop and wing.
            m.Box(P(0f, 0.44f, -1.98f), P(1.34f, 0.18f, 0.12f), Dark);
            m.Cylinder(P(0.45f, 0.36f, -1.85f), P(0.45f, 0.36f, -2.12f), 0.06f, 0.06f, 8, Steel, Dark);
            m.Hexahedron(P(-0.16f, 1.45f, -0.42f), P(0.16f, 1.45f, -0.42f), P(0.18f, 1.45f, 0.02f), P(-0.18f, 1.45f, 0.02f),
                         P(-0.14f, 1.49f, -0.42f), P(0.14f, 1.49f, -0.42f), P(0.18f, 1.57f, 0.02f), P(-0.18f, 1.57f, 0.02f), Dark);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(P(side * 0.48f, 1.44f, -1.52f), P(0.04f, 0.30f, 0.26f), Dark);
                m.Box(P(side * 0.72f, 1.58f, -1.66f), P(0.03f, 0.24f, 0.44f), White);
            }
            m.Box(P(0f, 1.60f, -1.66f), P(1.42f, 0.04f, 0.36f), P(1f, 0f, 0f), P(0f, 0.985f, 0.17f), P(0f, -0.17f, 0.985f), Paint);
            m.Cylinder(P(0.3f, 1.45f, -0.7f), P(0.36f, 1.95f, -1.0f), 0.012f, 0.004f, 4, Dark, Dark); // antenna
            return m;
        }

        public static MeshData BrakeLights()
        {
            MeshData m = new MeshData();
            for (int side = -1; side <= 1; side += 2) m.Box(P(side * 0.60f, 0.73f, -1.955f), P(0.24f, 0.15f, 0.10f), White);
            m.Box(P(0f, 1.36f, -1.50f), P(0.40f, 0.04f, 0.05f), White);
            return m;
        }

        /// <summary>Wheel centred on its hub, axle along X.</summary>
        public static MeshData Wheel()
        {
            MeshData m = new MeshData();
            const float r = VehicleModel.WheelRadius, w = 0.12f;
            Color hub = Palette.WithAlpha(Palette.CarWhite, 0.65f);
            m.Cylinder(P(-w, 0f, 0f), P(w, 0f, 0f), r, r, 18, Dark, Dark);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Cylinder(P(side * w, 0f, 0f), P(side * (w + 0.012f), 0f, 0f), 0.225f, 0.21f, 14, hub, Steel);
                m.Cylinder(P(side * w, 0f, 0f), P(side * (w + 0.035f), 0f, 0f), 0.05f, 0.04f, 8, Paint, Paint);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Vector3 dir = P(0f, Mathf.Sin(a), Mathf.Cos(a)), tangent = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                    m.Box(P(side * (w + 0.015f), 0f, 0f) + dir * 0.125f, P(0.02f, 0.05f, 0.17f), P(1f, 0f, 0f), tangent, dir, hub);
                }
            }
            return m;
        }

        static void Hull(MeshData m)
        {
            for (int i = 0; i < Stations.Length - 1; i++)
            {
                Vector3[] a = Ring(Stations[i]), b = Ring(Stations[i + 1]);
                for (int k = 0; k < a.Length; k++)
                {
                    int n = (k + 1) % a.Length;
                    bool sillOrFloor = k == 0 || k == 6 || k == 7;
                    Color c = sillOrFloor ? Dark : Paint;
                    m.Quad(a[k], a[n], b[n], b[k], c);
                }
            }
            Cap(m, Ring(Stations[0]), false);
            Cap(m, Ring(Stations[Stations.Length - 1]), true);
        }

        static Vector3[] Ring(float[] s)
        {
            float z = s[0], w = s[5];
            return new[]
            {
                P(w * 0.86f, s[1], z), P(w, s[2], z), P(w, s[3], z), P(w * 0.86f, s[4], z),
                P(-w * 0.86f, s[4], z), P(-w, s[3], z), P(-w, s[2], z), P(-w * 0.86f, s[1], z)
            };
        }

        static void Cap(MeshData m, Vector3[] r, bool front)
        {
            for (int i = 1; i < r.Length - 1; i++)
            {
                if (front) m.Triangle(r[0], r[i], r[i + 1], Paint);
                else m.Triangle(r[0], r[i + 1], r[i], Paint);
            }
        }

        static void Cabin(MeshData m)
        {
            // Bottom ring then roof ring: back-left, back-right, front-right, front-left.
            Vector3 a = P(-0.73f, 0.97f, -1.78f), b = P(0.73f, 0.97f, -1.78f), c = P(0.74f, 0.94f, 0.88f), d = P(-0.74f, 0.94f, 0.88f);
            Vector3 e = P(-0.57f, 1.43f, -1.38f), f = P(0.57f, 1.43f, -1.38f), g = P(0.57f, 1.45f, 0.16f), h = P(-0.57f, 1.45f, 0.16f);
            m.Hexahedron(a, b, c, d, e, f, g, h, Paint);
            m.Box(P(0f, 1.455f, -0.60f), P(1.0f, 0.02f, 1.35f), White);

            Pane(m, a, e, f, b, 0.07f, 0.93f, 0.16f, 0.88f); // rear window
            Windscreen(m, d, h, g, c);
            // Side glass, split by the B pillar.
            Pane(m, d, h, e, a, 0.12f, 0.88f, 0.10f, 0.46f);
            Pane(m, d, h, e, a, 0.12f, 0.88f, 0.51f, 0.90f);
            Pane(m, b, f, g, c, 0.12f, 0.88f, 0.54f, 0.90f);
            Pane(m, b, f, g, c, 0.12f, 0.88f, 0.10f, 0.49f);
        }

        static void Windscreen(MeshData m, Vector3 bottomL, Vector3 topL, Vector3 topR, Vector3 bottomR)
        {
            // Seen from the front, the car's right side is on the left.
            Pane(m, bottomR, topR, topL, bottomL, 0.08f, 0.80f, 0.07f, 0.93f);
            PaneColored(m, bottomR, topR, topL, bottomL, 0.82f, 0.98f, 0.05f, 0.95f, White); // sun strip
        }

        // Corners: bottom-left, top-left, top-right, bottom-right as seen from outside. v is height, u is width.
        static void Pane(MeshData m, Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, float v0, float v1, float u0, float u1)
        {
            PaneColored(m, bl, tl, tr, br, v0, v1, u0, u1, Glass);
        }

        static void PaneColored(MeshData m, Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, float v0, float v1, float u0, float u1, Color color)
        {
            Vector3 n = Vector3.Cross(tl - bl, tr - bl);
            n = n / n.magnitude * 0.008f;
            m.Quad(At(bl, tl, tr, br, u0, v0) + n, At(bl, tl, tr, br, u0, v1) + n,
                   At(bl, tl, tr, br, u1, v1) + n, At(bl, tl, tr, br, u1, v0) + n, color);
        }

        static Vector3 At(Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, float u, float v)
        {
            Vector3 left = bl + (tl - bl) * v, right = br + (tr - br) * v;
            return left + (right - left) * u;
        }

        static void Arch(MeshData m, int side, float z)
        {
            const float cy = 0.35f;
            Vector3 inner = P(side * 0.60f, cy, z), outer = P(side * 0.872f, cy, z);
            m.Cylinder(inner, outer, 0.40f, 0.40f, 14, Dark, Dark);
            const int parts = 7;
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.PI * (i + 0.5f) / parts;
                Vector3 dir = P(0f, Mathf.Sin(a), Mathf.Cos(a)), tangent = P(0f, Mathf.Cos(a), -Mathf.Sin(a));
                m.Box(P(side * 0.86f, cy, z) + dir * 0.415f, P(0.13f, 0.055f, 0.20f), P(1f, 0f, 0f), dir, tangent, Paint);
            }
        }

        static void Seven(MeshData m, int side)
        {
            float x = side * 0.884f;
            m.Box(P(x, 0.735f, -0.05f), P(0.012f, 0.05f, 0.20f), Dark);
            Vector3 up = P(0f, 0.93f, side * 0.37f), fwd = P(0f, -up.z, up.y);
            m.Box(P(x, 0.61f, -0.05f + side * 0.035f), P(0.012f, 0.25f, 0.05f), P(1f, 0f, 0f), up, fwd, Dark);
        }

        static void Stripe(MeshData m, float z0, float y0, float z1, float y1)
        {
            m.Quad(P(0.14f, y0 + 0.012f, z0), P(-0.14f, y0 + 0.012f, z0), P(-0.14f, y1 + 0.012f, z1), P(0.14f, y1 + 0.012f, z1), White);
        }

        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, z); }
    }
}
