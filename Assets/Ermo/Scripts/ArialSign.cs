using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Arial lettering for the market plates. Unity ships the Arial stand-in as
    // the built-in legacy runtime font, so no font asset has to be imported.
    // The letters are real geometry (a quad per glyph, UVs into the font
    // atlas), which keeps them hidden by walls and cheap to cache.
    public static class ArialSign
    {
        // One bake of the whole character set on first use: a dynamic font
        // atlas is rebuilt (and its UVs change) every time new glyphs are
        // requested, so all the glyphs must be in place before any mesh is
        // measured. 96 px keeps the atlas at 1024 without losing crispness.
        const int FontSize = 96;
        const FontStyle Style = FontStyle.Bold;
        const string Alphabet =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ" +
            "ÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇ" +
            "0123456789 .,:;/-–—+%()!?&*=";

        struct Entry
        {
            public string text;
            public float width;
            public Mesh mesh;
        }

        static Font font;
        static Shader shader;
        static bool baked, healing;
        static readonly List<Entry> entries = new List<Entry>();
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> inks = new Dictionary<string, Material>();

        public static Font Atlas()
        {
            if (font != null) return font;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
                font = UnityEngine.Font.CreateDynamicFontFromOSFont(
                    new[] { "Arial", "Liberation Sans", "DejaVu Sans" }, FontSize);
            if (font != null) UnityEngine.Font.textureRebuilt += OnTextureRebuilt;
            return font;
        }

        // A centred mesh whose ink measures exactly `width` in metres, facing
        // -Z like the pixel plates. Lines split by '\n' stack downward. Null
        // when no font is found.
        public static Mesh Build(string text, float width)
        {
            if (string.IsNullOrEmpty(text) || width <= .01f) return null;
            var atlas = Atlas();
            if (atlas == null) return null;
            text = text.ToUpperInvariant();
            Bake(atlas);
            string key = text + "|" + width.ToString("0.000");
            if (meshes.TryGetValue(key, out var cached) && cached != null) return cached;
            if (!Compose(text, width, out var vertices, out var uvs, out var triangles)) return null;

            var mesh = new Mesh { name = "Letreiro " + text.Replace('\n', ' ') };
            Apply(mesh, vertices, uvs, triangles);
            meshes[key] = mesh;
            entries.Add(new Entry { text = text, width = width, mesh = mesh });
            return mesh;
        }

        // Dynamic atlases can be rebuilt later (resolution changes, extra
        // glyph requests elsewhere). Refreshing the UVs of every cached plate
        // keeps the lettering correct instead of sampling stale cells.
        static void OnTextureRebuilt(Font rebuilt)
        {
            if (healing || entries.Count == 0) return;
            healing = true;
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.mesh == null) continue;
                if (!Compose(entry.text, entry.width, out var vertices, out var uvs, out var triangles)) continue;
                Apply(entry.mesh, vertices, uvs, triangles);
            }
            if (rebuilt != null && rebuilt.material != null)
                foreach (var material in inks.Values)
                    if (material != null) material.mainTexture = rebuilt.material.mainTexture;
            healing = false;
        }

        static void Bake(Font atlas)
        {
            if (baked) return;
            baked = true;
            atlas.RequestCharactersInTexture(Alphabet, FontSize, Style);
        }

        static void Apply(Mesh mesh, List<Vector3> vertices, List<Vector2> uvs, List<int> triangles)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            for (int n = 0; n < normals.Length; n++) normals[n] = Vector3.back;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        static bool Compose(string text, float width,
            out List<Vector3> vertices, out List<Vector2> uvs, out List<int> triangles)
        {
            vertices = null; uvs = null; triangles = null;
            var atlas = Atlas();
            if (atlas == null || string.IsNullOrEmpty(text) || width <= .01f) return false;

            string[] lines = text.Split('\n');
            var lineGlyphs = new List<Glyph>[lines.Length];
            var lineLefts = new float[lines.Length];
            var lineWidths = new float[lines.Length];
            var lineHeights = new float[lines.Length];
            var lineMiddles = new float[lines.Length];
            float widest = 0f;
            for (int l = 0; l < lines.Length; l++)
            {
                var glyphs = new List<Glyph>();
                float pen = 0f, minX = float.MaxValue, maxX = float.MinValue;
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (char c in lines[l])
                {
                    if (!atlas.GetCharacterInfo(c, out var info, FontSize, Style))
                    {
                        pen += FontSize * .28f;
                        continue;
                    }
                    if (info.maxX > info.minX && info.maxY > info.minY)
                    {
                        glyphs.Add(new Glyph { info = info, pen = pen });
                        minX = Mathf.Min(minX, pen + info.minX);
                        maxX = Mathf.Max(maxX, pen + info.maxX);
                        minY = Mathf.Min(minY, info.minY);
                        maxY = Mathf.Max(maxY, info.maxY);
                    }
                    pen += info.advance;
                }
                lineGlyphs[l] = glyphs;
                if (glyphs.Count == 0)
                {
                    lineLefts[l] = 0f;
                    lineWidths[l] = 0f;
                    lineHeights[l] = FontSize * .72f;
                    lineMiddles[l] = 0f;
                    continue;
                }
                lineLefts[l] = minX;
                lineWidths[l] = maxX - minX;
                lineHeights[l] = maxY - minY;
                lineMiddles[l] = (minY + maxY) * .5f;
                widest = Mathf.Max(widest, lineWidths[l]);
            }
            if (widest < .01f) return false;

            float gap = FontSize * .30f;
            float total = gap * (lines.Length - 1);
            foreach (float h in lineHeights) total += h;

            float scale = width / widest;
            vertices = new List<Vector3>();
            uvs = new List<Vector2>();
            triangles = new List<int>();
            float top = total * .5f;
            for (int l = 0; l < lines.Length; l++)
            {
                float center = top - lineHeights[l] * .5f;
                top -= lineHeights[l] + gap;
                if (lineGlyphs[l].Count == 0) continue;
                float left = lineLefts[l];
                float half = lineWidths[l] * .5f;
                foreach (var glyph in lineGlyphs[l])
                {
                    var info = glyph.info;
                    float x0 = (glyph.pen + info.minX - left - half) * scale;
                    float x1 = (glyph.pen + info.maxX - left - half) * scale;
                    float y0 = (info.minY - lineMiddles[l] + center) * scale;
                    float y1 = (info.maxY - lineMiddles[l] + center) * scale;
                    int start = vertices.Count;
                    vertices.Add(new Vector3(x0, y0, 0f));
                    vertices.Add(new Vector3(x0, y1, 0f));
                    vertices.Add(new Vector3(x1, y1, 0f));
                    vertices.Add(new Vector3(x1, y0, 0f));
                    uvs.Add(info.uvBottomLeft);
                    uvs.Add(info.uvTopLeft);
                    uvs.Add(info.uvTopRight);
                    uvs.Add(info.uvBottomRight);
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
            }
            return vertices.Count > 0;
        }

        struct Glyph
        {
            public CharacterInfo info;
            public float pen;
        }

        // Unlit material tinted with the paint used by the plate, so the
        // lettering keeps the same cold blue / dark red as the old plates.
        public static Material Ink(Material paint)
        {
            if (shader == null) shader = Shader.Find("Ermo/Text Sign");
            if (shader == null) return paint;
            Color color = paint != null ? paint.color : Color.white;
            if (paint != null && paint.HasProperty("_BaseColor")) color = paint.GetColor("_BaseColor");
            if (paint != null && paint.HasProperty("_EmissionColor"))
                color = Color.Lerp(color, paint.GetColor("_EmissionColor"), .55f);
            color.a = 1f;
            string key = ColorUtility.ToHtmlStringRGBA(color);
            if (!inks.TryGetValue(key, out var material) || material == null)
            {
                material = new Material(shader) { name = "Letreiro " + key, color = color };
                inks[key] = material;
            }
            var atlas = Atlas();
            if (atlas != null && atlas.material != null)
                material.mainTexture = atlas.material.mainTexture;
            return material;
        }
    }
}
