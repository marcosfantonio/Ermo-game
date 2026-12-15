using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Blocky 5 x 7 letters built as a mesh, the same look as the "SAÍDA" and
    // "13" plates modelled in Blender. Real geometry, so walls hide it (the
    // legacy TextMesh shader draws through everything).
    public static class PixelLetters
    {
        // Two accent rows on top, then seven rows of the letter.
        static readonly Dictionary<char, string[]> glyphs = new Dictionary<char, string[]>
        {
            { 'A', new[] { ".....", ".....", ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
            { 'C', new[] { ".....", ".....", ".###.", "#...#", "#....", "#....", "#....", "#...#", ".###." } },
            { 'D', new[] { ".....", ".....", "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." } },
            { 'E', new[] { ".....", ".....", "#####", "#....", "#....", "####.", "#....", "#....", "#####" } },
            { 'F', new[] { ".....", ".....", "#####", "#....", "#....", "####.", "#....", "#....", "#...." } },
            { 'G', new[] { ".....", ".....", ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".###." } },
            { 'I', new[] { ".....", ".....", ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." } },
            { 'M', new[] { ".....", ".....", "#...#", "##.##", "#.#.#", "#.#.#", "#...#", "#...#", "#...#" } },
            { 'N', new[] { ".....", ".....", "#...#", "##..#", "#.#.#", "#..##", "#...#", "#...#", "#...#" } },
            { 'O', new[] { ".....", ".....", ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'Q', new[] { ".....", ".....", ".###.", "#...#", "#...#", "#...#", "#.#.#", "#..#.", ".##.#" } },
            { 'Ç', new[] { ".....", ".....", ".###.", "#...#", "#....", "#....", "#...#", ".###.", "..##." } },
            { 'R', new[] { ".....", ".....", "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" } },
            { 'S', new[] { ".....", ".....", ".####", "#....", "#....", ".###.", "....#", "....#", "####." } },
            { 'T', new[] { ".....", ".....", "#####", "..#..", "..#..", "..#..", "..#..", "..#..", "..#.." } },
            { 'U', new[] { ".....", ".....", "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'Í', new[] { "...#.", "..#..", ".###.", "..#..", "..#..", "..#..", "..#..", "..#..", ".###." } },
            { 'Á', new[] { "...#.", "..#..", ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
        };

        // Two display faces for the frigorífico hall signs: tall bold marquee
        // caps and a wide geometric face. Other signs keep the original 5x7.
        static readonly Dictionary<char, string[]> glyphsMarquee = new Dictionary<char, string[]>
        {
            { 'A', new[] { ".###.", "#...#", "#...#", "#...#", "#####", "#...#", "#...#", "#...#", "#...#" } },
            { 'Ç', new[] { "..###", ".#...", "#....", "#....", "#....", "#....", "#....", ".###.", "..##." } },
            { 'O', new[] { ".###.", "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'U', new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." } },
            { 'G', new[] { ".####", "#....", "#....", "#....", "#.###", "#...#", "#...#", "#...#", ".###." } },
            { 'E', new[] { "#####", "#....", "#....", "#....", "####.", "#....", "#....", "#....", "#####" } },
        };

        static readonly Dictionary<char, string[]> glyphsWide = new Dictionary<char, string[]>
        {
            { 'F', new[] { "#######", "#......", "#......", "######.", "#......", "#......", "#......", "#......", "#......" } },
            { 'R', new[] { "######.", "#.....#", "#.....#", "#.....#", "######.", "#..#...", "#...#..", "#....#.", "#.....#" } },
            { 'I', new[] { "#######", "...#...", "...#...", "...#...", "...#...", "...#...", "...#...", "...#...", "#######" } },
            { 'G', new[] { ".#####.", "#.....#", "#......", "#......", "#..####", "#.....#", "#.....#", "#.....#", ".#####." } },
            { 'O', new[] { ".#####.", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", "#.....#", ".#####." } },
            { 'Í', new[] { "....#..", "...#...", "#######", "...#...", "...#...", "...#...", "...#...", "...#...", "#######" } },
            { 'C', new[] { ".#####.", "#.....#", "#......", "#......", "#......", "#......", "#......", "#.....#", ".#####." } },
        };

        public const int Rows = 9;

        static Dictionary<char,string[]> Glyphs(int face) =>
            face == 1 ? glyphsMarquee : face == 2 ? glyphsWide : glyphs;
        static int GlyphWidth(int face) => face == 2 ? 7 : 5;
        static int GlyphGap(int face) => face == 2 ? 2 : 1;

        // Width of the widest line in pixels.
        public static int Columns(string text, int face = 0)
        {
            int width = GlyphWidth(face), gap = GlyphGap(face);
            int best = 0;
            foreach (var line in text.Split('\n')) best = Mathf.Max(best, line.Length * (width + gap) - gap);
            return best;
        }

        // A mesh in the XY plane, centred, reading along +X, facing -Z
        // (visible from a camera on -Z looking +Z). Lines stack downward.
        public static Mesh Build(string text, float pixel, float lineGap = 2f, int face = 0)
        {
            var table = Glyphs(face);
            int glyphWidth = GlyphWidth(face), gap = GlyphGap(face);
            var lines = text.Split('\n');
            float height = lines.Length * Rows + (lines.Length - 1) * lineGap;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                float left = -(line.Length * (glyphWidth + gap) - gap) * .5f;
                float top = height * .5f - l * (Rows + lineGap);
                for (int c = 0; c < line.Length; c++)
                {
                    if (!table.TryGetValue(char.ToUpperInvariant(line[c]), out var glyph))
                    {
                        if (face == 0 || !glyphs.TryGetValue(char.ToUpperInvariant(line[c]), out glyph)) continue;
                    }
                    for (int row = 0; row < Rows; row++)
                    for (int col = 0; col < glyphWidth; col++)
                    {
                        if (col >= glyph[row].Length || glyph[row][col] != '#') continue;
                        float x0 = (left + c * (glyphWidth + gap) + col) * pixel, x1 = x0 + pixel;
                        float y1 = (top - row) * pixel, y0 = y1 - pixel;
                        int start = vertices.Count;
                        vertices.Add(new Vector3(x0, y0, 0f));
                        vertices.Add(new Vector3(x0, y1, 0f));
                        vertices.Add(new Vector3(x1, y1, 0f));
                        vertices.Add(new Vector3(x1, y0, 0f));
                        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                        triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                    }
                }
            }
            var mesh = new Mesh { name = "Letreiro " + text.Replace('\n', ' ') };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.back;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        // A point-filtered texture of the same glyphs, used by the main menu so
        // the logo needs no imported asset. Lines are centred; padding is in
        // glyph pixels. A transparent paper makes it composite over black.
        public static Texture2D BuildTexture(string text, Color ink, Color paper, int pixel = 8, int padding = 2, float lineGap = 2f)
        {
            var lines = text.Split('\n');
            int columns = Columns(text);
            int gapRows = Mathf.RoundToInt(lineGap);
            int contentRows = lines.Length * Rows + (lines.Length - 1) * gapRows;
            int width = Mathf.Max(1, (columns + padding * 2) * pixel);
            int height = Mathf.Max(1, (contentRows + padding * 2) * pixel);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Pixel letters " + text.Replace('\n', ' '),
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[width * height];
            Color32 background = paper;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background;
            Color32 foreground = ink;

            for (int l = 0; l < lines.Length; l++)
            {
                string line = lines[l];
                int lineColumns = Mathf.Max(1, line.Length * 6 - 1);
                int left = (columns - lineColumns) / 2;
                int top = padding + l * (Rows + gapRows);
                for (int c = 0; c < line.Length; c++)
                {
                    if (!glyphs.TryGetValue(char.ToUpperInvariant(line[c]), out var glyph)) continue;
                    for (int row = 0; row < Rows; row++)
                    for (int col = 0; col < 5; col++)
                    {
                        if (glyph[row][col] != '#') continue;
                        int x0 = (padding + left + c * 6 + col) * pixel;
                        int y0 = height - (top + row + 1) * pixel;
                        for (int py = 0; py < pixel; py++)
                        for (int px = 0; px < pixel; px++)
                        {
                            int x = x0 + px, y = y0 + py;
                            if (x < 0 || x >= width || y < 0 || y >= height) continue;
                            pixels[y * width + x] = foreground;
                        }
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
