using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Materials, small authored textures and the three imported Blender models.
    // Everything loaded here lives under Resources/Ermo/Rodoviaria so the
    // phase also works in a player build without editor-only assets.
    public sealed class RodoviariaAssets : IDisposable
    {
        public const string ModelRoot = "Ermo/Rodoviaria/Modelos/";

        public Material FloorTile { get; private set; }
        public Material FloorTerrazzo { get; private set; }
        public Material FloorPlatform { get; private set; }
        public Material Asphalt { get; private set; }
        public Material WallPlaster { get; private set; }
        public Material WallBand { get; private set; }
        public Material Ceiling { get; private set; }
        public Material Roof { get; private set; }
        public Material Concrete { get; private set; }
        public Material Metal { get; private set; }
        public Material DarkMetal { get; private set; }
        public Material Rust { get; private set; }
        public Material Glass { get; private set; }
        public Material BusWindow { get; private set; }
        public Material BusDoorGlass { get; private set; }
        public Material Skylight { get; private set; }
        public Material SkylightGlow { get; private set; }
        public Material LightTube { get; private set; }
        public Material LightWarm { get; private set; }
        public Material Wood { get; private set; }
        public Material WhitePaint { get; private set; }
        public Material OrangePaint { get; private set; }
        public Material GreenPaint { get; private set; }
        public Material RedPaint { get; private set; }
        public Material BluePaint { get; private set; }
        public Material YellowPaint { get; private set; }
        public Material SafetyYellow { get; private set; }
        public Material Cardboard { get; private set; }
        public Material Shutter { get; private set; }
        public Material Rubber { get; private set; }
        public Material Wet { get; private set; }
        public Material Painting { get; private set; }
        public Material DarkPaint { get; private set; }
        public Material Paper { get; private set; }

        public Texture2D PaintingTexture { get; private set; }
        public Shader LitShader { get; private set; }
        public Shader UnlitShader { get; private set; }

        private readonly Dictionary<string, Material> converted = new Dictionary<string, Material>();
        private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private readonly Dictionary<string, string[]> colliderLines = new Dictionary<string, string[]>();
        private readonly Dictionary<string, Material> tiled = new Dictionary<string, Material>();
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Material> materials = new List<Material>();

        public void Initialize()
        {
            LitShader = Shader.Find("Universal Render Pipeline/Lit");
            UnlitShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (LitShader == null) LitShader = Shader.Find("Standard");
            if (UnlitShader == null) UnlitShader = LitShader;

            var floor = MakeTexture("rodoviaria_floor", 128, TilePixels);
            var terrazzo = MakeTexture("rodoviaria_terrazzo", 128, TerrazzoPixels);
            var platform = MakeTexture("rodoviaria_platform", 128, PlatformPixels);
            var asphalt = MakeTexture("rodoviaria_asphalt", 128, AsphaltPixels);
            var plaster = MakeTexture("rodoviaria_plaster", 64, PlasterPixels);
            var band = MakeTexture("rodoviaria_band", 64, BandPixels);
            var ceiling = MakeTexture("rodoviaria_ceiling", 64, CeilingPixels);
            var roof = MakeTexture("rodoviaria_roof", 64, RoofPixels);
            var concrete = MakeTexture("rodoviaria_concrete", 64, ConcretePixels);
            var wood = MakeTexture("rodoviaria_wood", 64, WoodPixels);
            var paper = MakeTexture("rodoviaria_paper", 32, PaperPixels);

            FloorTile = Lit("Floor tile", Color.white, floor, .18f);
            FloorTerrazzo = Lit("Food court terrazzo", new Color(.92f, .86f, .72f), terrazzo, .24f);
            FloorPlatform = Lit("Platform concrete", Color.white, platform, .12f);
            Asphalt = Lit("Asphalt", Color.white, asphalt, .08f);
            WallPlaster = Lit("Old plaster", new Color(.86f, .82f, .70f), plaster, .04f);
            WallBand = Lit("Painted wall band", new Color(.30f, .44f, .38f), band, .08f);
            Ceiling = Lit("Ceiling", new Color(.48f, .48f, .44f), ceiling, .03f);
            Roof = Lit("Corrugated roof", new Color(.38f, .41f, .39f), roof, .15f, .25f);
            Emission(Roof, new Color(.28f, .32f, .34f), .07f);
            Concrete = Lit("Concrete", Color.white, concrete, .04f);
            Metal = Lit("Galvanized metal", new Color(.48f, .51f, .52f), null, .55f, .45f);
            DarkMetal = Lit("Dark metal", new Color(.10f, .11f, .12f), null, .45f, .35f);
            Rust = Lit("Rust", new Color(.37f, .20f, .11f), null, .08f, .15f);
            Glass = Lit("Dirty glass", new Color(.055f, .085f, .095f), null, .82f, .08f);
            // The bus model's windows are a separate submesh, so they can be
            // real glass: the cabin is the model itself and has to be visible
            // through them, from inside and from the platform.
            BusWindow = GlassPane("Bus window", new Color(.07f, .11f, .13f, .20f));
            BusDoorGlass = Lit("Bus door glass", Color.white,
                MakeTexture("rodoviaria_bus_door_glass", 64, BusDoorGlassPixels), .9f, .05f);
            Skylight = Lit("Skylight", new Color(.70f, .80f, .80f), null, .25f);
            Emission(Skylight, new Color(.58f, .72f, .78f), 1.15f);
            SkylightGlow = Lit("Skylight glow", new Color(.52f, .62f, .70f), null, .2f);
            Emission(SkylightGlow, new Color(.24f, .33f, .40f), .34f);
            LightTube = Lit("Fluorescent tube", new Color(.96f, .94f, .80f), null, .1f);
            Emission(LightTube, new Color(1f, .93f, .74f), 2.4f);
            LightWarm = Lit("Warm lamp", new Color(1f, .82f, .52f), null, .1f);
            Emission(LightWarm, new Color(1f, .62f, .28f), 2.2f);
            Wood = Lit("Dark wood", new Color(.32f, .22f, .14f), wood, .12f);
            WhitePaint = Lit("Dirty white paint", new Color(.78f, .77f, .69f), null, .06f);
            OrangePaint = Lit("Faded orange", new Color(.72f, .31f, .12f), null, .08f);
            GreenPaint = Lit("Institutional green", new Color(.16f, .35f, .27f), null, .08f);
            RedPaint = Lit("Faded red", new Color(.56f, .09f, .07f), null, .08f);
            BluePaint = Lit("Faded blue", new Color(.10f, .24f, .40f), null, .08f);
            YellowPaint = Lit("Safety yellow", new Color(.86f, .66f, .08f), null, .06f);
            SafetyYellow = Lit("Tactile yellow", new Color(.72f, .55f, .10f), null, .22f);
            Cardboard = Lit("Cardboard", new Color(.44f, .32f, .18f), null, .03f);
            Shutter = Lit("Shutter", new Color(.40f, .41f, .39f), null, .38f, .25f);
            Rubber = Lit("Rubber", new Color(.045f, .045f, .05f), null, .16f);
            Wet = Lit("Wet floor", new Color(.04f, .055f, .06f), null, .93f, .15f);
            DarkPaint = Lit("Near black", new Color(.025f, .028f, .03f), null, .15f);
            Paper = Lit("Paper", new Color(.82f, .78f, .62f), paper, .02f);
            PaintingTexture = MakeTexture("rodoviaria_painting", 64, PaintingPixels, 48);
            Painting = Lit("Painting", new Color(.82f, .78f, .68f), PaintingTexture, .04f);
            Emission(Painting, new Color(.24f, .21f, .16f), .55f);
        }

        public void Dispose()
        {
            // Only destroy what this class created. Imported textures are
            // project assets: calling Destroy on them logs "Destroying assets
            // is not permitted" when the phase is torn down.
            foreach (var prefab in prefabs.Values) if (prefab != null) UnityEngine.Object.Destroy(prefab);
            foreach (var material in materials) if (material != null) UnityEngine.Object.Destroy(material);
            foreach (var texture in textures) if (texture != null) UnityEngine.Object.Destroy(texture);
            materials.Clear(); textures.Clear(); converted.Clear(); tiled.Clear(); prefabs.Clear();
        }

        // ---------------- imported models ----------------

        public GameObject Template(string name)
        {
            if (prefabs.TryGetValue(name, out var prefab) && prefab != null) return prefab;
            var source = Resources.Load<GameObject>(ModelRoot + name);
            if (source == null)
            {
                Debug.LogWarning("Rodoviaria: modelo ausente em Resources: " + ModelRoot + name);
                return null;
            }
            // Never mutate the imported asset in place: convert one hidden working
            // clone and share its URP materials with every placement.
            prefab = UnityEngine.Object.Instantiate(source);
            prefab.name = name + " template";
            prefab.hideFlags = HideFlags.DontSaveInBuild | HideFlags.DontSaveInEditor;
            Convert(prefab);
            prefab.SetActive(false);
            prefabs[name] = prefab;
            return prefab;
        }

        public GameObject Place(string name, Transform parent, Vector3 center, Vector3 front, float yaw = 0f,
            float baseY = 0f, Color? tint = null, bool collider = true, bool shadows = true)
        {
            var template = Template(name);
            if (template == null) return null;
            var go = UnityEngine.Object.Instantiate(template, parent, false);
            go.name = name;
            go.hideFlags = HideFlags.None;
            go.SetActive(true);
            if (tint.HasValue) Tint(go, tint.Value);
            // Unity's OBJ import assigns the bus body texture to every
            // material on the model, so the door and the tyres used to show
            // the livery's window stripes and read as restroom parts. Keep
            // the body (and its tint) and give the other bus submeshes their
            // proper materials.
            if (name == "Onibus") FixBusMaterials(go);
            go.transform.localScale = Vector3.one;
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.LookRotation(front.sqrMagnitude > .001f ? front.normalized : Vector3.forward)
                * Quaternion.Euler(0, yaw, 0);
            Bounds bounds = BoundsOf(go);
            go.transform.position += new Vector3(center.x - bounds.center.x, baseY - bounds.min.y, center.z - bounds.center.z);
            if (collider) AddColliders(go, name);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
            if (name == "Onibus") AttachBusDoor(go);
            return go;
        }

        // The bus body is exported with an open doorway; the door itself is a
        // second model whose origin sits on the hinge.
        private void AttachBusDoor(GameObject bus)
        {
            var hinge = new Vector3(1.68f, 0f, 4.82f);
            var data = Resources.Load<TextAsset>(ModelRoot + "Onibus_porta");
            if (data != null)
            {
                var parts = data.text.Trim().Split(' ');
                var values = new float[3];
                bool valid = true;
                for (int i = 0; i < 3; i++)
                    valid &= float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture,
                        out values[i]);
                if (valid) hinge = new Vector3(values[0], values[1], values[2]);
            }

            var pivot = new GameObject("Dobradiça da porta").transform;
            pivot.SetParent(bus.transform, false);
            pivot.localPosition = hinge;
            var door = Attach("OnibusPorta", pivot);
            if (door == null)
            {
                UnityEngine.Object.Destroy(pivot.gameObject);
                return;
            }
            PrepareBus(bus);
            pivot.gameObject.AddComponent<BusDoor>().Initialize(door.transform);
        }

        public bool HasModel(string name) => Resources.Load<GameObject>(ModelRoot + name) != null;

        // Instantiates an extra part (the bus door) in the local frame of an
        // already placed model, without recentering it like Place does.
        public GameObject Attach(string name, Transform parent)
        {
            var template = Template(name);
            if (template == null) return null;
            var go = UnityEngine.Object.Instantiate(template, parent, false);
            go.name = name;
            go.hideFlags = HideFlags.None;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.SetActive(true);
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            return go;
        }

        // The bus door is a separate model, so it needs the same material pass
        // the whole bus gets inside Place.
        public void PrepareBus(GameObject bus) => FixBusMaterials(bus);

        public Bounds BoundsOf(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        public static Vector3 PaintingAnchor(GameObject snackBar, out Vector3 normal)
        {
            var text = Resources.Load<TextAsset>(ModelRoot + "Lanchonete_quadro");
            normal = Vector3.forward;
            if (text == null) return snackBar.transform.TransformPoint(new Vector3(5.276f, 2.7f, -1.993f));
            var parts = text.text.Trim().Split(' ');
            var values = new float[6];
            for (int i = 0; i < 6 && i < parts.Length; i++)
                float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]);
            normal = snackBar.transform.TransformDirection(new Vector3(values[3], values[4], values[5])).normalized;
            return snackBar.transform.TransformPoint(new Vector3(values[0], values[1], values[2]));
        }

        private void AddColliders(GameObject go, string name)
        {
            if (!colliderLines.TryGetValue(name, out var lines))
            {
                var text = Resources.Load<TextAsset>(ModelRoot + name + "_col");
                lines = text != null ? text.text.Split('\n') : Array.Empty<string>();
                colliderLines[name] = lines;
            }
            foreach (var line in lines)
            {
                var parts = line.Trim().Split(' ');
                if (parts.Length < 6) continue;
                var values = new float[6];
                bool valid = true;
                for (int i = 0; i < 6; i++)
                    valid &= float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]);
                if (!valid) continue;
                var child = new GameObject("Collider");
                child.transform.SetParent(go.transform, false);
                child.transform.localPosition = new Vector3(values[0], values[1], values[2]);
                child.AddComponent<BoxCollider>().size = new Vector3(values[3], values[4], values[5]);
            }
        }

        private void Convert(GameObject go)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                var old = renderer.sharedMaterials;
                var next = new Material[old.Length];
                for (int i = 0; i < old.Length; i++) next[i] = Converted(old[i]);
                renderer.sharedMaterials = next;
                renderer.receiveShadows = true;
            }
        }

        private Material Converted(Material source)
        {
            string name = source != null ? source.name.Replace(" (Instance)", "") : "missing";
            if (converted.TryGetValue(name, out var material)) return material;
            var texture = source != null ? source.mainTexture as Texture2D : null;
            if (texture == null) texture = Resources.Load<Texture2D>(ModelRoot + "tex_" + MaterialTexture(name));
            if (texture != null)
            {
                // The texture belongs to the imported model (or to Resources),
                // so it is not ours to destroy later.
                texture.filterMode = FilterMode.Point;
                texture.anisoLevel = 0;
                texture.wrapMode = TextureWrapMode.Repeat;
            }
            Color color = Color.white;
            if (source != null)
            {
                if (source.HasProperty("_BaseColor")) color = source.GetColor("_BaseColor");
                else if (source.HasProperty("_Color")) color = source.GetColor("_Color");
            }
            float smoothness = name == "vidro" ? .72f : .1f;
            material = Lit("Model " + name, color, texture, smoothness);
            converted[name] = material;
            return material;
        }

        private static string MaterialTexture(string name)
        {
            switch (name)
            {
                case "body": return "onibus";
                case "tela": return "quadro";
                case "moldura": return "madeira";
                case "balcao": return "cabine";
                case "placa": return "guiche";
                default: return name;
            }
        }

        private void Tint(GameObject go, Color tint)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                var shared = renderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    var source = shared[i];
                    if (source == null) continue;
                    string name = source.name.Replace("Model ", "").Replace(" (Instance)", "");
                    if (name != "body" && name != "carroceria" && name != "plastico" &&
                        name != "TB_Pintura") continue;
                    string key = "tint|" + name + "|" + tint;
                    if (!converted.TryGetValue(key, out var tinted))
                    {
                        tinted = new Material(source) { name = name + " tinted" };
                        tinted.SetColor("_BaseColor", tint);
                        converted[key] = tinted; materials.Add(tinted);
                    }
                    shared[i] = tinted;
                }
                renderer.sharedMaterials = shared;
            }
        }

        // The imported bus has one submesh per material, but the importer
        // collapsed all of them onto the body texture. Reassign the submeshes
        // that are not part of the painted body: door glass and its black
        // frame, handle, rubber tyres, galvanised trim, destination blind and
        // lights. The door's lower half keeps the body submesh, so it follows
        // each bus tint and its livery. This is scoped to the bus instances and
        // does not touch the shared material cache used by the restrooms, snack
        // bars or platform shelters.
        private void FixBusMaterials(GameObject bus)
        {
            foreach (var renderer in bus.GetComponentsInChildren<Renderer>())
            {
                var shared = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    var source = shared[i];
                    if (source == null) continue;
                    string name = source.name.Replace("Model ", "").Replace(" (Instance)", "");
                    Material replacement = null;
                    switch (name)
                    {
                        case "tire":
                        case "TB_Pneu_Banda":
                        case "TB_Pneu_Lateral": replacement = Rubber; break;
                        case "metal":
                        case "TB_Aro":
                        case "TB_Cubo":
                        case "TB_Espelho": replacement = Metal; break;
                        case "vidro":
                        case "TB_Vidro":
                        case "TB_Parabrisa": replacement = BusWindow; break;
                        case "porta": replacement = BusDoorGlass; break;
                        case "porta_frame":
                        case "TB_PlasticoPreto": replacement = DarkPaint; break;
                        case "porta_handle": replacement = DarkMetal; break;
                        case "emis_letreiro":
                        case "TB_Letreiro_LED": replacement = LightWarm; break;
                        case "emis_farol":
                        case "TB_Farol":
                        case "TB_Luz_Interna": replacement = LightWarm; break;
                        case "emis_lanterna":
                        case "TB_Lanterna":
                        case "TB_Pisca": replacement = RedPaint; break;
                    }
                    if (replacement == null) continue;
                    shared[i] = replacement;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = shared;
            }
        }

        // ---------------- generated textures ----------------

        public Material Tiled(Material source, string key, float metersU, float metersV, float tileMeters)
        {
            key += "|" + Mathf.RoundToInt(metersU / Mathf.Max(.1f, tileMeters)) + "x" +
                   Mathf.RoundToInt(metersV / Mathf.Max(.1f, tileMeters));
            if (tiled.TryGetValue(key, out var material) && material != null) return material;
            material = new Material(source) { name = source.name + " tiled" };
            material.SetTextureScale("_BaseMap", new Vector2(
                Mathf.Max(1, Mathf.RoundToInt(metersU / Mathf.Max(.1f, tileMeters))),
                Mathf.Max(1, Mathf.RoundToInt(metersV / Mathf.Max(.1f, tileMeters)))));
            tiled[key] = material; materials.Add(material);
            return material;
        }

        private Material Lit(string name, Color color, Texture2D texture, float smoothness, float metallic = 0f)
        {
            var material = new Material(LitShader) { name = name };
            material.SetColor("_BaseColor", color);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Surface", 0);
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_Cull", 2);
            material.enableInstancing = true;
            materials.Add(material);
            return material;
        }

        // Alpha-blended, double-sided pane: the bus windows are single sheets
        // and are looked at from both the platform and the cabin. Glass casts
        // no shadow, so daylight still reaches the seats through the windows.
        // Uses the always-included Ermo/Glass shader: URP Lit transparent
        // variants are compiled on demand in the Editor, and in the player the
        // panes rendered as an opaque milky layer hiding the cabin.
        private Material GlassPane(string name, Color color)
        {
            var glass = Resources.Load<Shader>("Ermo/Glass");
            if (glass != null)
            {
                var pane = new Material(glass) { name = name };
                pane.SetColor("_BaseColor", color);
                pane.renderQueue = (int)RenderQueue.Transparent;
                materials.Add(pane);
                return pane;
            }
            var material = Lit(name, color, null, .92f);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        private static void Emission(Material material, Color color, float intensity)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        private Texture2D MakeTexture(string name, int width, Func<int, int, int, int, Color> pixel, int height = 0)
        {
            if (height == 0) height = width;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0
            };
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) pixels[y * width + x] = pixel(x, y, width, height);
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            textures.Add(texture);
            return texture;
        }

        private static float Hash(int x, int y, int seed = 0)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        private static float Noise(float x, float y) => Mathf.PerlinNoise(x, y);

        private static Color TilePixels(int x, int y, int w, int h)
        {
            int tile = 32;
            int tx = x / tile, ty = y / tile;
            bool grout = x % tile < 2 || y % tile < 2;
            float n = Hash(tx, ty, 9) * .014f + Noise(x * .19f, y * .19f) * .018f;
            float stain = Mathf.SmoothStep(.72f, .96f, Noise(x * .055f + 11, y * .05f + 7)) * .042f;
            var c = new Color(.268f + n - stain, .272f + n * .85f - stain, .262f + n * .9f - stain);
            if (grout) c = new Color(.345f, .348f, .338f);
            if (Hash(x / 3, y / 3, 41) > .9997f) c *= .72f;
            return c;
        }

        private static Color TerrazzoPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .11f, y * .11f) * .022f;
            var c = new Color(.405f + n, .372f + n, .300f + n * .84f);
            float chip = Hash(x / 2, y / 2, 17);
            if (chip > .977f) c = new Color(.52f, .49f, .40f);
            else if (chip < .035f) c = new Color(.24f, .225f, .20f);
            if (x % 64 < 1 || y % 64 < 1) c *= .66f;
            if (Noise(x * .035f + 30, y * .035f + 9) > .80f) c *= .84f;
            return c;
        }

        private static Color PlatformPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .18f, y * .18f) * .055f;
            var c = new Color(.31f + n, .31f + n, .30f + n);
            if (Hash(x / 4, y / 4, 5) > .994f) c *= .7f;
            if (x % 64 < 2) c *= .86f;
            return c;
        }

        private static Color AsphaltPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .5f, y * .5f) * .035f;
            return new Color(.135f + n, .14f + n, .145f + n);
        }

        private static Color PlasterPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .08f, y * .11f) * .055f;
            var c = new Color(.58f + n, .55f + n, .46f + n * .8f);
            float streak = Mathf.SmoothStep(.75f, 1f, Noise(x * .32f + 3, y * .012f)) * .18f;
            float peel = Mathf.SmoothStep(.83f, .97f, Noise(x * .18f + 19, y * .18f)) * .22f;
            c -= new Color(streak + peel, streak + peel * .9f, streak + peel * .7f);
            if (Hash(x, y, 2) > .998f) c *= .62f;
            return c;
        }

        private static Color BandPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .16f, y * .12f) * .045f;
            var c = new Color(.08f + n, .20f + n, .15f + n);
            float peel = Mathf.SmoothStep(.84f, .98f, Noise(x * .22f + 5, y * .22f)) * .25f;
            if (peel > .08f) c = new Color(.47f, .46f, .39f) * (.8f + n);
            return c;
        }

        private static Color CeilingPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .22f, y * .22f) * .05f;
            var c = new Color(.38f + n, .38f + n, .35f + n);
            if (x % 32 < 1 || y % 16 < 1) c *= .72f;
            return c;
        }

        private static Color RoofPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .3f, y * .3f) * .035f;
            float corrugation = (x % 8 < 3) ? .035f : -.012f;
            return new Color(.34f + n + corrugation, .37f + n + corrugation, .355f + n + corrugation);
        }

        private static Color ConcretePixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .2f, y * .2f) * .07f;
            var c = new Color(.36f + n, .36f + n, .34f + n);
            if (Hash(x / 5, y / 5, 21) > .99f) c *= .65f;
            return c;
        }

        private static Color WoodPixels(int x, int y, int w, int h)
        {
            float grain = Mathf.Sin(y * .42f + Noise(x * .16f, y * .03f) * 7) * .035f;
            return new Color(.23f + grain, .145f + grain * .7f, .08f + grain * .4f);
        }

        private static Color PaperPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .3f, y * .3f) * .05f;
            var c = new Color(.66f + n, .62f + n, .48f + n);
            if (y < 2 || y > h - 3) c *= .8f;
            return c;
        }

        private static Color BusDoorGlassPixels(int x, int y, int w, int h)
        {
            // A cold pane with the sky caught as two soft diagonal bands. The
            // door frame and the painted lower leaf are separate submeshes, so
            // this texture only has to read as glass.
            float u = x / (float)Mathf.Max(1, w - 1), v = y / (float)Mathf.Max(1, h - 1);
            Color c = new Color(.028f, .042f, .052f) * (.9f + v * .55f);
            float diagonal = u * .85f + v * .55f;
            float band = Mathf.Exp(-Mathf.Pow((diagonal - .92f) / .11f, 2f));
            float streak = Mathf.Exp(-Mathf.Pow((diagonal - .55f) / .05f, 2f));
            c += new Color(.10f, .14f, .16f) * band;
            c += new Color(.03f, .042f, .05f) * streak;
            float grain = (Hash(x, y, 12) - .5f) * .012f;
            return new Color(c.r + grain, c.g + grain, c.b + grain, 1f);
        }

        private static Color PaintingPixels(int x, int y, int w, int h)
        {
            // A 64 x 48 memory of a rural porch: low horizon, whitewashed house,
            // a dark doorway and a small figure that may or may not be there.
            float u = x / (float)(w - 1), v = y / (float)(h - 1);
            float noise = (Hash(x, y, 31) - .5f) * .055f;
            Color sky = Color.Lerp(new Color(.47f, .52f, .48f), new Color(.71f, .65f, .51f), Mathf.Pow(v, 1.7f));
            Color ground = Color.Lerp(new Color(.12f, .17f, .12f), new Color(.26f, .27f, .18f), v * .7f);
            Color color = v < .46f ? sky : ground;
            // far hills
            float hill = .43f + Mathf.Sin(u * 5.8f + 1.3f) * .035f + Mathf.Sin(u * 13.1f) * .012f;
            if (v < hill) color = Color.Lerp(new Color(.19f, .26f, .21f), new Color(.27f, .32f, .25f), v / Mathf.Max(.01f, hill));
            // house body
            float houseLeft = .30f, houseRight = .69f, houseTop = .69f, houseBottom = .38f;
            if (u > houseLeft && u < houseRight && v > houseBottom && v < houseTop)
                color = new Color(.74f, .70f, .57f);
            // roof
            float roofBase = houseTop, roofPeak = .85f;
            if (v > roofBase && v < roofPeak && Mathf.Abs(u - .495f) < (roofPeak - v) * 1.15f + .19f)
                color = new Color(.25f, .14f, .09f);
            // porch posts and dark openings
            if (v > .40f && v < .68f && (Mathf.Abs(u - .38f) < .012f || Mathf.Abs(u - .50f) < .012f || Mathf.Abs(u - .62f) < .012f))
                color = new Color(.79f, .73f, .57f);
            if (u > .415f && u < .475f && v > .44f && v < .64f) color = new Color(.055f, .06f, .05f);
            if (u > .525f && u < .585f && v > .44f && v < .64f) color = new Color(.085f, .08f, .065f);
            // small standing figure under the porch
            if (u > .445f && u < .465f && v > .45f && v < .575f) color = new Color(.055f, .045f, .04f);
            if (u > .440f && u < .470f && v > .565f && v < .592f) color = new Color(.07f, .055f, .045f);
            // dirt path and grass
            if (v < .26f && Mathf.Abs(u - .5f) < (.055f + v * .35f))
                color = Color.Lerp(color, new Color(.44f, .35f, .22f), .7f);
            // aged varnish, scratches and vignette
            color += new Color(noise, noise * .9f, noise * .7f);
            if (Hash(x, y, 77) > .995f) color *= .55f;
            float edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
            color *= Mathf.Lerp(.64f, 1f, Mathf.Clamp01(edge * 7f));
            return color;
        }
    }
}
