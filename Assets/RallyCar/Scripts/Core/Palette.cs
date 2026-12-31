using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Art bible: "Low-poly Nordic rally at golden hour: crisp facets, cold blue shadows, one hot red car."
    /// Every colour in the game comes from here.
    /// </summary>
    public static class Palette
    {
        public static readonly Color Snow = Hex(0xEEF4FA);
        public static readonly Color SnowShade = Hex(0xC3D4E6);
        public static readonly Color IceRoad = Hex(0xB4C8DA);
        public static readonly Color RoadRut = Hex(0x93AABF);
        public static readonly Color Pine = Hex(0x2A524A);
        public static readonly Color PineDark = Hex(0x1D3C39);
        public static readonly Color Bark = Hex(0x4A3A32);
        public static readonly Color Rock = Hex(0x5F6C7B);
        public static readonly Color CarRed = Hex(0xD9281E);
        public static readonly Color CarWhite = Hex(0xF5F5F0);
        public static readonly Color Accent = Hex(0xFFB81C);
        public static readonly Color Ink = Hex(0x111C2B);
        public static readonly Color Rubber = Hex(0x17191D);
        public static readonly Color Glass = Hex(0x1B2A38);
        public static readonly Color Metal = Hex(0x8C96A1);
        public static readonly Color SkyTop = Hex(0x3B75B4);
        public static readonly Color SkyHorizon = Hex(0xD9E6F0);
        public static readonly Color Sun = Hex(0xFFE2B8);
        public static readonly Color Mountain = Hex(0x8FAAC6);
        public static readonly Color Good = Hex(0x57D38C);

        public static readonly Color Gold = Hex(0xFFC93C);
        public static readonly Color Silver = Hex(0xCDD6E0);
        public static readonly Color Bronze = Hex(0xD08A4E);

        public static Color WithAlpha(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }
    }
}
