using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Day-lit material set for the "Estação" prologue set. It wraps the
    // existing RodoviariaAssets (so the terminal keeps the same primitive and
    // texture language) and adds only what the real, sunlit station needs:
    // the green ribbed ceiling, blue ticket tiles, the fibreglass bench green,
    // dark terrazzo, daylight grass and the bus interior surfaces. The final
    // infinite Rodoviária can reuse this same set at dusk.
    public sealed class EstacaoAssets : IDisposable
    {
        public RodoviariaAssets Base { get; }
        public WorldSettings Settings { get; }

        public Material Wall { get; private set; }
        public Material WallBand { get; private set; }
        public Material Concrete { get; private set; }
        public Material Ceiling { get; private set; }
        public Material CeilingHall { get; private set; }
        public Material Skylight { get; private set; }
        public Material LightStrip { get; private set; }
        public Material FloorHall { get; private set; }
        public Material FloorPlatform { get; private set; }
        public Material MezzanineFloor { get; private set; }
        public Material PlatformCurb { get; private set; }
        public Material TileBlue { get; private set; }
        public Material CounterTop { get; private set; }
        public Material SeatGreen { get; private set; }
        public Material SeatFrame { get; private set; }
        public Material Metal { get; private set; }
        public Material DarkMetal { get; private set; }
        public Material Dark { get; private set; }
        public Material SafetyYellow { get; private set; }
        public Material Tactile { get; private set; }
        public Material WhitePaint { get; private set; }
        public Material RoadAsphalt { get; private set; }
        public Material RoadLine { get; private set; }
        public Material RoadCenter { get; private set; }
        public Material RoadShoulder { get; private set; }
        public Material Grass { get; private set; }
        public Material HillGrass { get; private set; }
        public Material Fence { get; private set; }
        public Material Pole { get; private set; }
        public Material Wire { get; private set; }
        public Material HouseWall { get; private set; }
        public Material HouseRoof { get; private set; }
        public Material HouseDoor { get; private set; }
        public Material TreeLeaf { get; private set; }
        public Material TreeTrunk { get; private set; }
        public Material AlgarobaBark { get; private set; }
        public Material AlgarobaLeaf { get; private set; }
        public Material AlgarobaPod { get; private set; }
        public Material MandacaruBark { get; private set; }
        public Material MandacaruBody { get; private set; }
        public Material MandacaruSpine { get; private set; }
        public Material MandacaruFlower { get; private set; }
        public Material MandacaruFruit { get; private set; }
        public Material WaterTower { get; private set; }
        public Material SignalMetal { get; private set; }
        public Material Skin { get; private set; }
        public Material ClothA { get; private set; }
        public Material ClothB { get; private set; }
        public Material ClothC { get; private set; }
        public Material ClothD { get; private set; }
        public Material BusFloor { get; private set; }
        public Material BusShell { get; private set; }
        public Material BusCeiling { get; private set; }
        public Material BusSeat { get; private set; }
        public Material BusSeatTrim { get; private set; }
        public Material BusDark { get; private set; }
        public Material BusGlass { get; private set; }
        public Material BusCurtain { get; private set; }
        public Material Backpack { get; private set; }
        public Material Paper { get; private set; }

        private readonly List<Material> materials = new List<Material>();
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly Dictionary<string, Material> tiled = new Dictionary<string, Material>();

        public EstacaoAssets(RodoviariaAssets rodoviaria, WorldSettings settings)
        {
            Base = rodoviaria;
            Settings = settings;
        }

        public void Initialize()
        {
            var ribCeiling = MakeTexture("estacao_ceiling_ribs", 64, RibCeilingPixels);
            var blueTile = MakeTexture("estacao_blue_tile", 64, BlueTilePixels);
            var terrazzo = MakeTexture("estacao_terrazzo", 96, TerrazzoPixels);
            var seatGreen = MakeTexture("estacao_seat_green", 32, SeatGreenPixels);
            var busSeat = MakeTexture("estacao_bus_seat", 32, BusSeatPixels);
            var busFloor = MakeTexture("estacao_bus_floor", 32, BusFloorPixels);
            var curtain = MakeTexture("estacao_curtain", 32, CurtainPixels);
            var concrete = Base.Concrete != null ? Base.Concrete.GetTexture("_BaseMap") : null;
            var plaster = Settings != null ? Settings.plasterTexture : null;
            var skin = PrologoSkin.Load();

            Wall = Lit("Station plaster", new Color(.82f, .83f, .83f), Photo(skin, skin?.concreteWall, plaster), .06f);
            var band = Photo(skin, skin?.bandedWall, null);
            WallBand = Lit("Station lower band", band != null ? Color.white : new Color(.30f, .40f, .34f), band, .08f);
            Concrete = Lit("Exposed concrete", new Color(.74f, .74f, .74f), Photo(skin, skin?.darkConcrete, concrete), .07f);
            Ceiling = Lit("Green ribbed ceiling", Color.white, Photo(skin, skin?.asphaltLine, ribCeiling), .36f, .10f);
            CeilingHall = Lit("Hall ribbed ceiling", Color.white, Photo(skin, skin?.bandedWall, ribCeiling), .34f, .10f);
            Skylight = Lit("Day skylight", new Color(.64f, .70f, .70f), null, .20f);
            Emission(Skylight, new Color(.48f, .54f, .54f), .28f);
            LightStrip = Lit("Ceiling light strip", new Color(.98f, .96f, .86f), null, .1f);
            Emission(LightStrip, new Color(1f, .94f, .78f), 1.1f);
            FloorHall = Lit("Hall floor", new Color(.78f, .78f, .78f), Photo(skin, skin?.hallFloor, terrazzo), .68f);
            FloorPlatform = Lit("Platform floor", new Color(.68f, .69f, .68f), Photo(skin, skin?.platformFloor,
                Base.FloorPlatform != null ? Base.FloorPlatform.GetTexture("_BaseMap") : null), .16f);
            MezzanineFloor = Lit("Mezzanine floor", Color.white, Photo(skin, skin?.lightTile, terrazzo), .24f);
            PlatformCurb = Lit("Platform curb", Color.white, Photo(skin, skin?.stripedConcrete, concrete), .08f);
            TileBlue = Lit("Blue ticket tile", new Color(.94f, .95f, .96f), Photo(skin, skin?.blueTile, blueTile), .30f);
            CounterTop = Lit("Counter stone", new Color(.62f, .61f, .58f), null, .38f);
            SeatGreen = Lit("Green fibreglass", Color.white, seatGreen, .55f);
            SeatFrame = Lit("Bench frame", new Color(.30f, .31f, .30f), null, .5f, .4f);
            Metal = Base.Metal;
            DarkMetal = Base.DarkMetal;
            Dark = Base.DarkPaint;
            SafetyYellow = Base.SafetyYellow;
            var tactile = Photo(skin, skin?.safetyStripes, null);
            Tactile = Lit("Tactile strip", tactile != null ? Color.white : new Color(.72f, .55f, .10f), tactile, .10f);
            WhitePaint = Base.WhitePaint;
            RoadAsphalt = Lit("Day asphalt", new Color(.88f, .89f, .87f), Photo(skin, skin?.darkAsphalt,
                Base.Asphalt != null ? Base.Asphalt.GetTexture("_BaseMap") : null), .10f);
            RoadLine = Lit("Road paint", new Color(.86f, .86f, .82f), null, .05f);
            var centre = Photo(skin, skin?.wornYellow, null);
            RoadCenter = Lit("Road centre paint", centre != null ? Color.white : new Color(.78f, .62f, .14f), centre, .05f);
            RoadShoulder = Lit("Road shoulder", new Color(.46f, .43f, .35f), null, .03f);
            var grassTexture = Settings != null ? Settings.grassTexture : null;
            Grass = Lit("Day grass", new Color(.98f, 1f, .92f), Photo(skin, skin?.grass, grassTexture), .03f);
            HillGrass = Lit("Distant grass", new Color(.62f, .70f, .56f), Photo(skin, skin?.grass, grassTexture), .02f);
            Fence = Lit("Fence wire", new Color(.52f, .54f, .52f), null, .50f, .35f);
            Pole = Lit("Concrete pole", new Color(.68f, .68f, .64f), null, .06f);
            Wire = Lit("Power line", new Color(.08f, .08f, .08f), null, .30f);
            HouseWall = Lit("House whitewash", Color.white, Photo(skin, skin?.stainedWall, plaster), .03f);
            HouseRoof = Lit("Tile roof", new Color(.86f, .82f, .78f), Settings != null ? Settings.roofTexture : null, .05f);
            HouseDoor = Lit("House door", new Color(.20f, .15f, .11f), null, .10f);
            TreeLeaf = Lit("Tree leaf", new Color(.46f, .58f, .38f), Settings != null ? Settings.leafTexture : null, .02f);
            TreeTrunk = Lit("Tree trunk", new Color(.78f, .70f, .60f), Settings != null ? Settings.woodTexture : null, .03f);
            // The authored algaroba has flat colours instead of UVs/textures.
            AlgarobaBark = Lit("Algaroba bark", new Color(.12f, .08f, .06f), null, .04f);
            AlgarobaLeaf = Lit("Algaroba leaf", new Color(.38f, .52f, .14f), null, .03f);
            AlgarobaLeaf.SetFloat("_Cull", 0f);
            AlgarobaPod = Lit("Algaroba pod", Color.white,
                Resources.Load<Texture2D>("Ermo/Algaroba/algaroba_vagem"), .04f);
            MandacaruBark = Lit("Mandacaru tronco", Color.white,
                Resources.Load<Texture2D>("Ermo/Mandacaru/mandacaru_tronco"), .04f);
            MandacaruBody = Lit("Mandacaru cacto", Color.white,
                Resources.Load<Texture2D>("Ermo/Mandacaru/mandacaru_ps1"), .04f);
            MandacaruSpine = Lit("Mandacaru espinho", Color.white,
                Resources.Load<Texture2D>("Ermo/Mandacaru/mandacaru_espinho"), .04f);
            MandacaruFlower = Lit("Mandacaru flor", new Color(.95f, .35f, .65f), null, .35f);
            MandacaruFruit = Lit("Mandacaru fruto", Color.white,
                Resources.Load<Texture2D>("Ermo/Mandacaru/mandacaru_fruto"), .04f);
            WaterTower = Lit("Water tower", new Color(.58f, .60f, .58f), null, .30f, .30f);
            SignalMetal = Lit("Sign metal", new Color(.46f, .48f, .46f), null, .35f, .30f);
            Skin = Lit("Skin", new Color(.52f, .38f, .28f), null, .10f);
            ClothA = Lit("Cloth blue", new Color(.20f, .29f, .40f), null, .04f);
            ClothB = Lit("Cloth green", new Color(.24f, .36f, .28f), null, .04f);
            ClothC = Lit("Cloth red", new Color(.42f, .19f, .15f), null, .04f);
            ClothD = Lit("Cloth sand", new Color(.56f, .50f, .38f), null, .04f);
            BusFloor = Lit("Bus floor", Color.white, busFloor, .18f);
            BusShell = Lit("Bus interior shell", new Color(.86f, .84f, .76f), null, .12f);
            BusCeiling = Lit("Bus ceiling", new Color(.90f, .89f, .82f), null, .10f);
            BusSeat = Lit("Bus seat", Color.white, busSeat, .22f);
            BusSeatTrim = Lit("Bus seat trim", new Color(.08f, .10f, .14f), null, .28f);
            BusDark = Lit("Bus dark trim", new Color(.055f, .06f, .065f), null, .18f);
            BusGlass = Lit("Bus window glass", new Color(.10f, .13f, .15f), null, .78f, .08f);
            BusCurtain = Lit("Bus curtain", Color.white, curtain, .02f);
            Backpack = Lit("Backpack", new Color(.13f, .20f, .28f), null, .06f);
            Paper = Base.Paper;
        }

        public void Dispose()
        {
            foreach (var material in materials) if (material != null) UnityEngine.Object.Destroy(material);
            foreach (var texture in textures) if (texture != null) UnityEngine.Object.Destroy(texture);
            materials.Clear(); textures.Clear(); tiled.Clear();
        }

        // The prologue textures are optional: without the skin asset every
        // surface keeps the texture it was built with.
        private static Texture Photo(PrologoSkin skin, Texture2D photo, Texture fallback) =>
            skin != null && photo != null ? photo : fallback;

        public Material Lit(string name, Color color, Texture texture, float smoothness, float metallic = 0f)
        {
            var material = new Material(Base.LitShader) { name = name };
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

        public Material Tiled(Material source, string key, float metersU, float metersV, float tileMeters)
        {
            key = "estacao|" + key + "|" + Mathf.RoundToInt(metersU / Mathf.Max(.1f, tileMeters)) + "x" +
                  Mathf.RoundToInt(metersV / Mathf.Max(.1f, tileMeters));
            if (tiled.TryGetValue(key, out var cached) && cached != null) return cached;
            var material = new Material(source) { name = source.name + " tiled" };
            material.SetTextureScale("_BaseMap", new Vector2(
                Mathf.Max(1, Mathf.RoundToInt(metersU / Mathf.Max(.1f, tileMeters))),
                Mathf.Max(1, Mathf.RoundToInt(metersV / Mathf.Max(.1f, tileMeters)))));
            tiled[key] = material;
            materials.Add(material);
            return material;
        }

        private static void Emission(Material material, Color color, float intensity)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        private Texture2D MakeTexture(string name, int size, Func<int, int, int, int, Color> pixel)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++) pixels[y * size + x] = pixel(x, y, size, size);
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            textures.Add(texture);
            return texture;
        }

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }

        private static float Noise(float x, float y) => Mathf.PerlinNoise(x, y);

        private static Color RibCeilingPixels(int x, int y, int w, int h)
        {
            // Long painted-metal ribs run along the station. Each 8 px band is
            // one rib: a lighter crown, a dark valley and a little grime.
            int rib = y % 8;
            float shade = rib < 2 ? .055f : rib < 5 ? .012f : -.035f;
            float n = Noise(x * .07f + 3, y * .21f) * .022f;
            var c = new Color(.17f + shade + n, .31f + shade + n, .24f + shade * .8f + n);
            if (y % 32 < 1) c *= .8f;
            return c;
        }

        private static Color BlueTilePixels(int x, int y, int w, int h)
        {
            int tile = 16;
            bool grout = x % tile < 2 || y % tile < 2;
            float n = Noise(x * .24f, y * .24f) * .018f;
            var c = new Color(.10f + n, .24f + n, .40f + n);
            if (grout) c = new Color(.66f, .68f, .66f);
            if (Hash(x / 3, y / 3, 4) > .995f) c *= .85f;
            return c;
        }

        private static Color TerrazzoPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .09f, y * .09f) * .014f;
            var c = new Color(.145f + n, .152f + n, .150f + n);
            float chip = Hash(x / 2, y / 2, 11);
            if (chip > .972f) c = new Color(.36f, .35f, .31f);
            else if (chip < .04f) c = new Color(.08f, .085f, .085f);
            if (x % 48 < 1 || y % 48 < 1) c *= .72f;
            return c;
        }

        private static Color SeatGreenPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .28f, y * .28f) * .035f;
            float weave = Mathf.Sin((x + y) * 1.7f) * .008f;
            return new Color(.155f + n + weave, .40f + n + weave, .285f + n + weave);
        }

        private static Color BusSeatPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .4f, y * .4f) * .028f;
            float weave = (x % 4 == 0 || y % 4 == 0) ? -.012f : 0f;
            return new Color(.115f + n + weave, .175f + n + weave, .275f + n + weave);
        }

        private static Color BusFloorPixels(int x, int y, int w, int h)
        {
            float n = Noise(x * .3f, y * .3f) * .02f;
            var c = new Color(.16f + n, .155f + n, .145f + n);
            if (y % 8 < 1) c *= .72f;
            return c;
        }

        private static Color CurtainPixels(int x, int y, int w, int h)
        {
            float fold = Mathf.Abs(Mathf.Sin(x * .38f)) * .06f;
            float n = Noise(x * .2f, y * .2f) * .015f;
            return new Color(.60f + fold + n, .57f + fold + n, .48f + fold + n);
        }
    }
}
