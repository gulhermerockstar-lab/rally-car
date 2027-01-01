using System;
using System.Collections.Generic;

// Só o que o núcleo do jogo usa da Unity, com as mesmas contas. Não desenha nada.
namespace UnityEngine
{
    public static class Mathf
    {
        public const float PI = MathF.PI, Deg2Rad = PI / 180f, Rad2Deg = 180f / PI, Infinity = float.PositiveInfinity, Epsilon = 1.401298E-45f;
        public static float Abs(float f) { return MathF.Abs(f); }
        public static int Abs(int f) { return Math.Abs(f); }
        public static float Sqrt(float f) { return MathF.Sqrt(f); }
        public static float Sin(float f) { return MathF.Sin(f); }
        public static float Cos(float f) { return MathF.Cos(f); }
        public static float Tan(float f) { return MathF.Tan(f); }
        public static float Asin(float f) { return MathF.Asin(f); }
        public static float Acos(float f) { return MathF.Acos(f); }
        public static float Atan(float f) { return MathF.Atan(f); }
        public static float Atan2(float a, float b) { return MathF.Atan2(a, b); }
        public static float Exp(float f) { return MathF.Exp(f); }
        public static float Pow(float a, float b) { return MathF.Pow(a, b); }
        public static float Log(float f) { return MathF.Log(f); }
        public static float Log(float f, float p) { return MathF.Log(f, p); }
        public static float Log10(float f) { return MathF.Log10(f); }
        public static float Floor(float f) { return MathF.Floor(f); }
        public static float Ceil(float f) { return MathF.Ceiling(f); }
        public static float Round(float f) { return MathF.Round(f); }
        public static int FloorToInt(float f) { return (int)MathF.Floor(f); }
        public static int CeilToInt(float f) { return (int)MathF.Ceiling(f); }
        public static int RoundToInt(float f) { return (int)MathF.Round(f); }
        public static float Sign(float f) { return f >= 0f ? 1f : -1f; }
        public static float Max(float a, float b) { return a > b ? a : b; }
        public static float Min(float a, float b) { return a < b ? a : b; }
        public static int Max(int a, int b) { return a > b ? a : b; }
        public static int Min(int a, int b) { return a < b ? a : b; }
        public static float Max(params float[] v) { float m = v[0]; foreach (float f in v) m = Max(m, f); return m; }
        public static float Min(params float[] v) { float m = v[0]; foreach (float f in v) m = Min(m, f); return m; }
        public static float Clamp(float v, float a, float b) { return v < a ? a : v > b ? b : v; }
        public static int Clamp(int v, int a, int b) { return v < a ? a : v > b ? b : v; }
        public static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * Clamp01(t); }
        public static float LerpUnclamped(float a, float b, float t) { return a + (b - a) * t; }
        public static float InverseLerp(float a, float b, float v) { return a == b ? 0f : Clamp01((v - a) / (b - a)); }
        public static float Repeat(float t, float l) { return Clamp(t - MathF.Floor(t / l) * l, 0f, l); }
        public static float PingPong(float t, float l) { t = Repeat(t, l * 2f); return l - MathF.Abs(t - l); }
        public static float MoveTowards(float c, float t, float d) { return MathF.Abs(t - c) <= d ? t : c + Sign(t - c) * d; }
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3f - 2f * t); return a + (b - a) * t; }
        public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360f); return d > 180f ? d - 360f : d; }
        public static bool Approximately(float a, float b) { return MathF.Abs(b - a) < Max(1e-6f * Max(MathF.Abs(a), MathF.Abs(b)), Epsilon * 8f); }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero { get { return new Vector2(0f, 0f); } }
        public static Vector2 one { get { return new Vector2(1f, 1f); } }
        public static Vector2 up { get { return new Vector2(0f, 1f); } }
        public static Vector2 right { get { return new Vector2(1f, 0f); } }
        public float sqrMagnitude { get { return x * x + y * y; } }
        public float magnitude { get { return MathF.Sqrt(sqrMagnitude); } }
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? new Vector2(x / m, y / m) : zero; } }
        public static float Dot(Vector2 a, Vector2 b) { return a.x * b.x + a.y * b.y; }
        public static float Distance(Vector2 a, Vector2 b) { return (a - b).magnitude; }
        public static Vector2 Scale(Vector2 a, Vector2 b) { return new Vector2(a.x * b.x, a.y * b.y); }
        public static Vector2 Lerp(Vector2 a, Vector2 b, float t) { return a + (b - a) * Mathf.Clamp01(t); }
        public static Vector2 operator +(Vector2 a, Vector2 b) { return new Vector2(a.x + b.x, a.y + b.y); }
        public static Vector2 operator -(Vector2 a, Vector2 b) { return new Vector2(a.x - b.x, a.y - b.y); }
        public static Vector2 operator -(Vector2 a) { return new Vector2(-a.x, -a.y); }
        public static Vector2 operator *(Vector2 a, float f) { return new Vector2(a.x * f, a.y * f); }
        public static Vector2 operator *(float f, Vector2 a) { return a * f; }
        public static Vector2 operator /(Vector2 a, float f) { return new Vector2(a.x / f, a.y / f); }
        public static implicit operator Vector3(Vector2 a) { return new Vector3(a.x, a.y, 0f); }
        public static implicit operator Vector2(Vector3 a) { return new Vector2(a.x, a.y); }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public Vector3(float x, float y) { this.x = x; this.y = y; z = 0f; }
        public static Vector3 zero { get { return new Vector3(0f, 0f, 0f); } }
        public static Vector3 one { get { return new Vector3(1f, 1f, 1f); } }
        public static Vector3 up { get { return new Vector3(0f, 1f, 0f); } }
        public static Vector3 down { get { return new Vector3(0f, -1f, 0f); } }
        public static Vector3 right { get { return new Vector3(1f, 0f, 0f); } }
        public static Vector3 left { get { return new Vector3(-1f, 0f, 0f); } }
        public static Vector3 forward { get { return new Vector3(0f, 0f, 1f); } }
        public static Vector3 back { get { return new Vector3(0f, 0f, -1f); } }
        public float sqrMagnitude { get { return x * x + y * y + z * z; } }
        public float magnitude { get { return MathF.Sqrt(sqrMagnitude); } }
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
        public void Normalize() { this = normalized; }
        public static float Dot(Vector3 a, Vector3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vector3 Cross(Vector3 a, Vector3 b) { return new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x); }
        public static float Distance(Vector3 a, Vector3 b) { return (a - b).magnitude; }
        public static Vector3 Scale(Vector3 a, Vector3 b) { return new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); }
        public static Vector3 Min(Vector3 a, Vector3 b) { return new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z)); }
        public static Vector3 Max(Vector3 a, Vector3 b) { return new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z)); }
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { return a + (b - a) * Mathf.Clamp01(t); }
        public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) { return a + (b - a) * t; }
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) { return Lerp(a, b, t).normalized * Mathf.Lerp(a.magnitude, b.magnitude, t); }
        public static Vector3 ClampMagnitude(Vector3 a, float m) { return a.magnitude > m ? a.normalized * m : a; }
        public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) { float d = Dot(n, n); return d < 1e-15f ? v : v - n * (Dot(v, n) / d); }
        public static Vector3 Reflect(Vector3 d, Vector3 n) { return d - n * (2f * Dot(d, n)); }
        public static float Angle(Vector3 a, Vector3 b) { return MathF.Acos(Mathf.Clamp(Dot(a.normalized, b.normalized), -1f, 1f)) * Mathf.Rad2Deg; }
        public static float SignedAngle(Vector3 a, Vector3 b, Vector3 axis) { return Angle(a, b) * (Dot(axis, Cross(a, b)) < 0f ? -1f : 1f); }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vector3 operator -(Vector3 a, Vector3 b) { return new Vector3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vector3 operator -(Vector3 a) { return new Vector3(-a.x, -a.y, -a.z); }
        public static Vector3 operator *(Vector3 a, float f) { return new Vector3(a.x * f, a.y * f, a.z * f); }
        public static Vector3 operator *(float f, Vector3 a) { return a * f; }
        public static Vector3 operator /(Vector3 a, float f) { return new Vector3(a.x / f, a.y / f, a.z / f); }
        public static bool operator ==(Vector3 a, Vector3 b) { return (a - b).sqrMagnitude < 1e-10f; }
        public static bool operator !=(Vector3 a, Vector3 b) { return !(a == b); }
    }

    public struct Vector4
    {
        public float x, y, z, w;
        public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Vector4 zero { get { return new Vector4(0f, 0f, 0f, 0f); } }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white { get { return new Color(1f, 1f, 1f); } }
        public static Color black { get { return new Color(0f, 0f, 0f); } }
        public static Color gray { get { return new Color(0.5f, 0.5f, 0.5f); } }
        public static Color clear { get { return new Color(0f, 0f, 0f, 0f); } }
        public static Color Lerp(Color a, Color b, float t) { return a + (b + a * -1f) * Mathf.Clamp01(t); }
        public static Color operator +(Color a, Color b) { return new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a); }
        public static Color operator *(Color a, Color b) { return new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a); }
        public static Color operator *(Color a, float f) { return new Color(a.r * f, a.g * f, a.b * f, a.a * f); }
        public static bool operator ==(Color a, Color b) { return a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a; }
        public static bool operator !=(Color a, Color b) { return !(a == b); }
        static byte Byte(float f) { return (byte)MathF.Round(Mathf.Clamp01(f) * 255f); }
        public static implicit operator Color32(Color c) { return new Color32(Byte(c.r), Byte(c.g), Byte(c.b), Byte(c.a)); }
        public static implicit operator Color(Color32 c) { return new Color(c.r / 255f, c.g / 255f, c.b / 255f, c.a / 255f); }
    }

    public struct Color32
    {
        public byte r, g, b, a;
        public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity { get { return new Quaternion(0f, 0f, 0f, 1f); } }
        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            float h = degrees * Mathf.Deg2Rad * 0.5f, s = MathF.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(h));
        }
        public static Quaternion Euler(float x, float y, float z) { return AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward); }
        public static Quaternion Inverse(Quaternion q) { return new Quaternion(-q.x, -q.y, -q.z, q.w); }
        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
                a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        }
        public static Vector3 operator *(Quaternion q, Vector3 v)
        {
            Vector3 u = new Vector3(q.x, q.y, q.z), t = Vector3.Cross(u, v) * 2f;
            return v + t * q.w + Vector3.Cross(u, t);
        }
        public static Quaternion LookRotation(Vector3 f) { return LookRotation(f, Vector3.up); }
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            // Vira o eixo Z para "f" e depois gira em torno dele até o topo combinar com "up".
            f = f.normalized;
            float yaw = MathF.Atan2(f.x, f.z) * Mathf.Rad2Deg, pitch = -MathF.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
            Quaternion q = Euler(pitch, yaw, 0f);
            Vector3 flat = Vector3.ProjectOnPlane(up, f);
            return flat.sqrMagnitude < 1e-8f ? q : AngleAxis(Vector3.SignedAngle(q * Vector3.up, flat, f), f) * q;
        }
    }

    public static class Random
    {
        static readonly System.Random dice = new System.Random(1);
        public static int Range(int from, int below) { return dice.Next(from, below); }
        public static float Range(float from, float to) { return from + (to - from) * (float)dice.NextDouble(); }
    }

    public static class AudioListener { public static float volume; }

    public static class PlayerPrefs
    {
        static Dictionary<string, object> all = new Dictionary<string, object>();
        /// <summary>Troca os dados pelos de outro aparelho e devolve os de antes.</summary>
        public static Dictionary<string, object> Swap(Dictionary<string, object> other) { Dictionary<string, object> old = all; all = other; return old; }
        public static void DeleteAll() { all.Clear(); }
        public static void DeleteKey(string k) { all.Remove(k); }
        public static bool HasKey(string k) { return all.ContainsKey(k); }
        public static void Save() { }
        // Como na Unity: o valor de outro tipo é ignorado.
        static T Get<T>(string k, T d) { object v; return all.TryGetValue(k, out v) && v is T ? (T)v : d; }
        public static int GetInt(string k, int d = 0) { return Get(k, d); }
        public static float GetFloat(string k, float d = 0f) { return Get(k, d); }
        public static string GetString(string k, string d = "") { return Get(k, d); }
        public static void SetInt(string k, int v) { all[k] = v; }
        public static void SetFloat(string k, float v) { all[k] = v; }
        public static void SetString(string k, string v) { all[k] = v; }
    }
}

namespace RallyCar
{
    /// <summary>A parte da corrida e da página que Profile.cs consulta.</summary>
    public static class RaceManager { public const int MaxCars = 8; }
    public static class WebBridge { public static void Music(float volume) { } }
}
