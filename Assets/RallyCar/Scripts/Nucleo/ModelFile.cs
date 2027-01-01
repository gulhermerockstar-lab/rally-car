using System;
using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>
    /// Carro modelado à mão, lido de Modelos/Resources/(nome).bytes: carroceria, roda esquerda e roda direita, de perto e de longe.
    /// Quem prepara o arquivo é Ferramentas/modelo.py, que já deixa tudo no tamanho, na posição e com os materiais do jogo.
    /// Cada ponto tem 10 bytes: posição em décimos de milímetro, direção e o número da cor em Palette.
    /// </summary>
    public static class ModelFile
    {
        /// <summary>Quem lê o arquivo. O jogo usa Resources; os testes, o disco.</summary>
        public static Func<string, byte[]> Read = n => null;

        struct Ink { public Vector2 Uv; public Color Color; }
        static Ink I(float tint, float material, float r, float g, float b) { return new Ink { Uv = new Vector2(tint, material), Color = new Color(r, g, b, 1f) }; }

        // A ordem é a mesma de modelo.py. Em faróis e lanternas a cor é a posição dentro da peça (ver RallyCarro.shader).
        static readonly Ink[] Palette =
        {
            I(1f, CarMeshes.Paint, 0.86f, 0.86f, 0.85f),      // lataria
            I(0f, CarMeshes.Rubber, 0.03f, 0.03f, 0.033f),    // plástico preto
            I(0f, CarMeshes.Metal, 0.03f, 0.03f, 0.034f),     // preto brilhante
            I(0f, CarMeshes.Glass, 0.03f, 0.04f, 0.05f),
            I(0f, CarMeshes.Metal, 0.62f, 0.64f, 0.67f),      // espelho
            I(0f, CarMeshes.Metal, 0.55f, 0.56f, 0.58f),      // ponteiras
            I(1f, CarMeshes.HeadLight, 0.60f, 0.50f, 0f),     // filetes de LED
            I(1f, CarMeshes.HeadLight, 0.66f, 0.50f, 0f),     // projetor
            I(0f, CarMeshes.BrakeLight, 0.50f, 0.17f, 0f),    // aro da lanterna, sempre aceso
            I(0f, CarMeshes.BrakeLight, 0.50f, 0.50f, 0f),    // lanterna que acende ao frear
            I(0f, CarMeshes.Paint, 0.75f, 0.30f, 0.05f),      // setas
            I(2f, CarMeshes.Metal, 0.92f, 0.92f, 0.92f),      // aro da roda
            I(0f, CarMeshes.Metal, 0.60f, 0.61f, 0.63f),      // porcas
            I(0f, CarMeshes.Rubber, 0.02f, 0.02f, 0.023f),    // pneu
            I(0f, CarMeshes.Metal, 0.42f, 0.42f, 0.43f),      // disco de freio
            I(0f, CarMeshes.Rubber, 0.012f, 0.012f, 0.014f)   // assoalho
        };

        static readonly Dictionary<string, MeshBuilder[]> ready = new Dictionary<string, MeshBuilder[]>();

        /// <summary>Carroceria (0), roda esquerda (1) e roda direita (2), ou null se o arquivo não existir.</summary>
        public static MeshBuilder Part(string name, bool fine, int part)
        {
            MeshBuilder[] all;
            if (!ready.TryGetValue(name, out all)) ready[name] = all = Parse(Read(name));
            return all == null ? null : all[(fine ? 0 : 3) + part].Copy();
        }

        static MeshBuilder[] Parse(byte[] b)
        {
            if (b == null) return null;
            MeshBuilder[] all = new MeshBuilder[6];
            int at = 0;
            for (int k = 0; k < all.Length; k++)
            {
                MeshBuilder m = all[k] = new MeshBuilder();
                int n = BitConverter.ToInt32(b, at), t = BitConverter.ToInt32(b, at + 4);
                int p = at + 8, d = p + n * 6, c = d + n * 3, f = c + n;
                for (int i = 0; i < n; i++)
                {
                    Ink ink = Palette[b[c + i]];
                    Vector3 v = new Vector3(BitConverter.ToInt16(b, p + i * 6), BitConverter.ToInt16(b, p + i * 6 + 2), BitConverter.ToInt16(b, p + i * 6 + 4)) * 0.0001f;
                    Vector3 way = new Vector3((sbyte)b[d + i * 3], (sbyte)b[d + i * 3 + 1], (sbyte)b[d + i * 3 + 2]);
                    m.Vertex(v, way.normalized, ink.Uv, ink.Color);
                }
                for (int i = 0; i < t; i++) m.Triangles.Add(BitConverter.ToUInt16(b, f + i * 2));
                at = f + t * 2;
            }
            return all;
        }
    }
}
