using System.Collections.Generic;
using UnityEngine;

namespace RallyCar
{
    /// <summary>Letras de blocos 5x7 para pórticos e números dos carros.</summary>
    public static class PixelText
    {
        static readonly Dictionary<char, string> Font = new Dictionary<char, string>
        {
            { 'A', "01110100011000111111100011000110001" }, { 'C', "01110100011000010000100001000101110" }, { 'E', "11111100001000011110100001000011111" },
            { 'H', "10001100011000111111100011000110001" }, { 'K', "10001100101010011000101001001010001" }, { 'L', "10000100001000010000100001000011111" },
            { 'R', "11110100011000111110101001001010001" }, { 'Y', "10001100010101000100001000010000100" }, { ' ', "00000000000000000000000000000000000" },
            { 'I', "01110001000010000100001000010001110" }, { 'N', "10001110011010110011100011000110001" }, { 'O', "01110100011000110001100011000101110" }, { 'T', "11111001000010000100001000010000100" }, { '0', "01110100011001110101110011000101110" },
            { '1', "00100011000010000100001000010001110" }, { '2', "01110100010000100010001000100011111" }, { '3', "11111000100010000010000011000101110" },
            { '4', "00010001100101010010111110001000010" }, { '5', "11111100001111000001000011000101110" }, { '6', "00110010001000011110100011000101110" },
            { '7', "11111000010001000100010000100001000" }, { '8', "01110100011000101110100011000101110" }, { '9', "01110100011000101111000010001001100" }
        };

        /// <summary>Escreve centralizado em "center"; "right" é a direita de quem lê.</summary>
        public static void Write(MeshBuilder m, string text, Vector3 center, Vector3 right, Vector3 up, float size, Color color)
        {
            float left = -(text.Length * 6 - 1) * 0.5f;
            for (int c = 0; c < text.Length; c++)
            {
                string glyph;
                if (!Font.TryGetValue(text[c], out glyph)) continue;
                for (int row = 0; row < 7; row++)
                {
                    for (int col = 0; col < 5; col++)
                    {
                        if (glyph[row * 5 + col] != '1') continue;
                        int end = col;
                        while (end < 4 && glyph[row * 5 + end + 1] == '1') end++;
                        float x0 = (left + c * 6 + col) * size, x1 = (left + c * 6 + end + 1) * size, y0 = (3.5f - row) * size, y1 = y0 - size;
                        m.Quad(center + right * x0 + up * y1, center + right * x0 + up * y0, center + right * x1 + up * y0, center + right * x1 + up * y1, color);
                        col = end;
                    }
                }
            }
        }
    }
}
