using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // A tiny 5x7 pixel font used for the terminal's signs. Text is baked into
    // point-filtered textures so lettering keeps the same hard PS1 edges as
    // everything else, and the phase never depends on a system font.
    public sealed class RodoviariaSignage : IDisposable
    {
        private readonly Material litMaterial;
        private readonly Material unlitMaterial;
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private readonly Dictionary<GameObject, Texture2D> dynamicTextures = new Dictionary<GameObject, Texture2D>();

        private static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            {'A',"01110 10001 10001 11111 10001 10001 10001"},
            {'B',"11110 10001 10001 11110 10001 10001 11110"},
            {'C',"01110 10001 10000 10000 10000 10001 01110"},
            {'D',"11110 10001 10001 10001 10001 10001 11110"},
            {'E',"11111 10000 10000 11110 10000 10000 11111"},
            {'F',"11111 10000 10000 11110 10000 10000 10000"},
            {'G',"01110 10001 10000 10111 10001 10001 01110"},
            {'H',"10001 10001 10001 11111 10001 10001 10001"},
            {'I',"11111 00100 00100 00100 00100 00100 11111"},
            {'J',"00111 00010 00010 00010 00010 10010 01100"},
            {'K',"10001 10010 10100 11000 10100 10010 10001"},
            {'L',"10000 10000 10000 10000 10000 10000 11111"},
            {'M',"10001 11011 10101 10101 10001 10001 10001"},
            {'N',"10001 11001 10101 10011 10001 10001 10001"},
            {'O',"01110 10001 10001 10001 10001 10001 01110"},
            {'P',"11110 10001 10001 11110 10000 10000 10000"},
            {'Q',"01110 10001 10001 10001 10101 10010 01101"},
            {'R',"11110 10001 10001 11110 10100 10010 10001"},
            {'S',"01111 10000 10000 01110 00001 00001 11110"},
            {'T',"11111 00100 00100 00100 00100 00100 00100"},
            {'U',"10001 10001 10001 10001 10001 10001 01110"},
            {'V',"10001 10001 10001 10001 10001 01010 00100"},
            {'W',"10001 10001 10001 10101 10101 11011 10001"},
            {'X',"10001 10001 01010 00100 01010 10001 10001"},
            {'Y',"10001 10001 01010 00100 00100 00100 00100"},
            {'Z',"11111 00001 00010 00100 01000 10000 11111"},
            {'0',"01110 10001 10011 10101 11001 10001 01110"},
            {'1',"00100 01100 00100 00100 00100 00100 01110"},
            {'2',"01110 10001 00001 00010 00100 01000 11111"},
            {'3',"11110 00001 00001 01110 00001 00001 11110"},
            {'4',"00010 00110 01010 10010 11111 00010 00010"},
            {'5',"11111 10000 11110 00001 00001 10001 01110"},
            {'6',"01110 10000 10000 11110 10001 10001 01110"},
            {'7',"11111 00001 00010 00100 01000 01000 01000"},
            {'8',"01110 10001 10001 01110 10001 10001 01110"},
            {'9',"01110 10001 10001 01111 00001 00001 01110"},
            {'-',"00000 00000 00000 11111 00000 00000 00000"},
            {'.',"00000 00000 00000 00000 00000 01100 01100"},
            {',',"00000 00000 00000 00000 01100 01100 11000"},
            {':',"00000 01100 01100 00000 01100 01100 00000"},
            {'/',"00001 00010 00010 00100 01000 01000 10000"},
            {'>',"10000 01000 00100 00010 00100 01000 10000"},
            {'<',"00001 00010 00100 01000 00100 00010 00001"},
            {'!',"00100 00100 00100 00100 00100 00000 00100"},
            {'?',"01110 10001 00001 00010 00100 00000 00100"},
            {'(',"00010 00100 01000 01000 01000 00100 00010"},
            {')',"01000 00100 00010 00010 00010 00100 01000"},
            {'+',"00000 00100 00100 11111 00100 00100 00000"},
            {'=',"00000 00000 11111 00000 11111 00000 00000"}
        };

        public RodoviariaSignage(Shader lit, Shader unlit)
        {
            litMaterial = new Material(lit) { name = "Rodoviaria sign (lit)" };
            litMaterial.SetFloat("_Smoothness", .05f);
            litMaterial.SetFloat("_Cull", 0);
            unlitMaterial = new Material(unlit) { name = "Rodoviaria sign (emissive)" };
            unlitMaterial.SetFloat("_Cull", 0);
            owned.Add(litMaterial); owned.Add(unlitMaterial);
        }

        public void Dispose()
        {
            foreach (var texture in textures.Values) if (texture != null) UnityEngine.Object.Destroy(texture);
            foreach (var item in owned) if (item != null) UnityEngine.Object.Destroy(item);
            textures.Clear(); owned.Clear();
        }

        // Creates a flat quad whose local +Z points along "facing". The material
        // can be lit (painted boards) or unlit (departure boards, numbers).
        public GameObject Plate(Transform parent, string name, string text, Vector3 center, Vector3 facing,
            float height, Color ink, Color paper, bool emissive = false, float glow = 2f)
        {
            var texture = Text(text, ink, paper);
            var material = MaterialFor(name, texture, ink, emissive, glow);
            return Quad(parent, name, center, facing,
                new Vector2(height * texture.width / texture.height, height), material, false);
        }

        // Fits the sign to an exact width instead of an exact height.
        public GameObject PlateWidth(Transform parent, string name, string text, Vector3 center, Vector3 facing,
            float width, Color ink, Color paper, bool emissive = false, float glow = 2f)
        {
            var texture = Text(text, ink, paper);
            var material = MaterialFor(name, texture, ink, emissive, glow);
            return Quad(parent, name, center, facing,
                new Vector2(width, width * texture.height / texture.width), material, false);
        }

        // Uses a pre-drawn sign texture from Resources instead of the 5x7 font.
        // Returns null when the texture is absent so callers can fall back.
        public GameObject TexturePlate(Transform parent, string name, string resource, Vector3 center,
            Vector3 facing, float width, bool emissive = false, float glow = 1.5f)
        {
            var texture = Resources.Load<Texture2D>("Ermo/PrologoSigns/" + resource);
            if (texture == null) return null;
            var material = new Material(emissive ? unlitMaterial : litMaterial) { name = name + " material" };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(.85f, .95f, .85f) * glow);
            }
            owned.Add(material);
            return Quad(parent, name, center, facing,
                new Vector2(width, width * texture.height / texture.width), material, false);
        }

        private Material MaterialFor(string name, Texture2D texture, Color ink, bool emissive, float glow)
        {
            var material = new Material(emissive ? unlitMaterial : litMaterial) { name = name + " material" };
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(ink.r, ink.g, ink.b) * glow);
            }
            owned.Add(material);
            return material;
        }

        public GameObject Plate(Transform parent, string name, string[] lines, Vector3 center, Vector3 facing,
            float height, Color ink, Color paper, bool emissive = false, float glow = 2f)
        {
            return Plate(parent, name, string.Join("\n", lines), center, facing, height, ink, paper, emissive, glow);
        }

        // Reuses an existing plate and swaps only its baked lettering. The
        // departure board uses this when the timetable advances. The texture is
        // rewritten in place so a minute-by-minute board does not leak one
        // Texture2D per game minute.
        public void SetPlateText(GameObject plate, string text, Color ink, Color paper, bool emissive = false,
            float glow = 2f)
        {
            if (plate == null) return;
            var renderer = plate.GetComponent<MeshRenderer>();
            if (renderer == null || renderer.sharedMaterial == null) return;
            var material = renderer.sharedMaterial;
            Measure(text, out int width, out int height);
            if (!dynamicTextures.TryGetValue(plate, out var texture) || texture == null)
            {
                texture = NewTexture(width, height);
                dynamicTextures[plate] = texture;
                owned.Add(texture);
            }
            else if (texture.width != width || texture.height != height)
            {
                UnityEngine.Object.Destroy(texture);
                texture = NewTexture(width, height);
                dynamicTextures[plate] = texture;
                owned.Add(texture);
            }
            Bake(texture, text, ink, paper);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            if (!emissive) return;
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(ink.r, ink.g, ink.b) * glow);
        }

        public GameObject Quad(Transform parent, string name, Vector3 center, Vector3 facing, Vector2 size,
            Material material, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.LookRotation(facing.sqrMagnitude > .001f ? facing.normalized : Vector3.forward);
            go.transform.localScale = new Vector3(size.x, size.y, 1);
            var mesh = new Mesh { name = name + " quad" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f,-.5f,0), new Vector3(.5f,-.5f,0),
                new Vector3(.5f,.5f,0), new Vector3(-.5f,.5f,0)
            };
            mesh.uv = new[] { new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            mesh.UploadMeshData(false);
            owned.Add(mesh);
            if (collider) go.AddComponent<BoxCollider>().size = new Vector3(1, 1, .04f);
            return go;
        }

        private Texture2D Text(string text, Color ink, Color paper)
        {
            string key = text + "|" + ColorUtility.ToHtmlStringRGBA(ink) + "|" + ColorUtility.ToHtmlStringRGBA(paper);
            if (textures.TryGetValue(key, out var cached) && cached != null) return cached;
            Measure(text, out int width, out int height);
            var texture = NewTexture(width, height);
            Bake(texture, text, ink, paper);
            textures[key] = texture;
            return texture;
        }

        private static void Measure(string text, out int width, out int height)
        {
            var lines = text.Replace("\r", "").Split('\n');
            int columns = 1;
            foreach (var line in lines) columns = Mathf.Max(columns, line.Length);
            const int glyphWidth = 5, gap = 1, glyphHeight = 7, lineGap = 2;
            width = Mathf.Max(2, columns * (glyphWidth + gap) + gap);
            height = Mathf.Max(2, lines.Length * (glyphHeight + lineGap) + lineGap);
        }

        private static Texture2D NewTexture(int width, int height)
        {
            return new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = "Rodoviaria text", filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 0
            };
        }

        private static void Bake(Texture2D texture, string text, Color ink, Color paper)
        {
            const int glyphWidth = 5, glyphHeight = 7, gap = 1, lineGap = 2;
            int width = texture.width, height = texture.height;
            var lines = text.Replace("\r", "").Split('\n');
            var pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = paper;
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex].ToUpperInvariant();
                int top = height - lineGap - (lineIndex + 1) * (glyphHeight + lineGap) + lineGap;
                for (int c = 0; c < line.Length; c++)
                {
                    if (!Glyphs.TryGetValue(line[c], out var rows)) continue;
                    var shape = rows.Split(' ');
                    int left = gap + c * (glyphWidth + gap);
                    for (int y = 0; y < glyphHeight; y++)
                        for (int x = 0; x < glyphWidth; x++)
                        {
                            if (shape[y][x] != '1') continue;
                            int px = left + x, py = top + (glyphHeight - 1 - y);
                            if (px >= 0 && px < width && py >= 0 && py < height) pixels[py * width + px] = ink;
                        }
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
        }
    }
}
