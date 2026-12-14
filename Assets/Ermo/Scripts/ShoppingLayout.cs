using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Deterministic plan for the 1985 mall. The geometry builder only reads this:
    // no store position, sign colour or spawn point is decided while creating meshes.
    public sealed class ShoppingLayout
    {
        public const string DefaultSeed = "shopping-1985";
        public const float GroundY = 0f;
        public const float UpperY = 4.7f;
        public const float RoofY = 8.9f;
        public const float HalfWidth = 26f;
        public const float HalfLength = 46f;
        public const float AtriumHalfX = 10.5f;
        public const float AtriumHalfZ = 18f;
        public const float StorefrontX = 14.5f;
        public const float StoreWidth = 16f;
        public const float CorridorZ = 35.5f;
        public const float CorridorHalfWidth = 2f;
        public const float CorridorEndX = -42f;
        public const float AnnexEndX = -48f;
        public static readonly Vector3 DefaultSpawn = new Vector3(0f, .08f, -40f);

        public sealed class Store
        {
            public int side;          // -1 = west, +1 = east
            public int floor;         // 0 = ground, 1 = upper
            public float centerZ;
            public float width;
            public string name;
            public Color accent;
            public bool open;
            public bool lit;
            public bool anomaly;
            public float FloorY => floor == 0 ? GroundY : UpperY;
            public float CeilingY => floor == 0 ? 4.22f : 8.28f;
            public float SignCenterY => floor == 0 ? 3.62f : 7.98f;
            public float SignHeight => floor == 0 ? 1.05f : 1.15f;
            public float FrontX => side * StorefrontX;
            public float BackX => side * (HalfWidth - .22f);
            public float Depth => HalfWidth - StorefrontX;
            public float CenterX => (FrontX + BackX) * .5f;
        }

        public struct Escalator
        {
            public Vector3 lower;
            public Vector3 upper;
            public float width;
            public Color accent;
            // Both flights connect the same floors; the tread animation tells
            // the rider which one is going down.
            public bool down;
        }

        public readonly string seedText;
        public readonly int seed;
        public readonly List<Store> stores = new List<Store>();
        public readonly List<Escalator> escalators = new List<Escalator>();
        public readonly Vector3 spawn = DefaultSpawn;
        public readonly Vector3 atriumCenter = new Vector3(0f, GroundY, 0f);
        public readonly Vector3 arcadeCenter = new Vector3(0f, GroundY, 30f);
        public readonly Vector3 foodCourtCenter = new Vector3(0f, UpperY, 30f);
        public readonly Vector3 cinemaCenter = new Vector3(0f, GroundY, -44f);
        public readonly Vector3 kioskCenter = new Vector3(0f, GroundY, -12f);
        public readonly Vector3 serviceCenter = new Vector3(-30f, GroundY, CorridorZ);
        public readonly Vector3 annexCenter = new Vector3(-45f, GroundY, CorridorZ);

        public ShoppingLayout(string requestedSeed)
        {
            seedText = string.IsNullOrWhiteSpace(requestedSeed) ? DefaultSeed : requestedSeed.Trim();
            seed = Hash(seedText);

            // A parallel pair, side by side: both flights run east ground to
            // west upper, one carrying up and the other down. Their landings
            // meet the upper slab at the atrium edge.
            escalators.Add(new Escalator
            {
                lower = new Vector3(9.6f, GroundY, -3f),
                upper = new Vector3(-AtriumHalfX, UpperY, -3f),
                width = 1.65f,
                accent = new Color(.16f, .86f, .98f)
            });
            escalators.Add(new Escalator
            {
                lower = new Vector3(9.6f, GroundY, 3f),
                upper = new Vector3(-AtriumHalfX, UpperY, 3f),
                width = 1.65f,
                accent = new Color(1f, .30f, .78f),
                down = true
            });

            BuildStores();
        }

        public static Vector2Int Coordinate(Vector3 position) => new Vector2Int(
            Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.z));

        public static int Hash(string text)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in text) hash = (hash ^ c) * 16777619;
                return (int)hash;
            }
        }

        private void BuildStores()
        {
            // Four bays per side and floor. 16 m bays leave a two-metre structural pier
            // between shops and keep the plan readable while walking the concourse.
            float[] centers = { -33f, -15f, 3f, 21f };

            Color[] accents =
            {
                new Color(1f, .30f, .78f),  // magenta
                new Color(.86f, .20f, .18f),// red
                new Color(.98f, .74f, .14f),// yellow
                new Color(.22f, .82f, .90f),// cyan
                new Color(.20f, .40f, .88f),// blue
                new Color(.98f, .48f, .12f),// orange
                new Color(.34f, .76f, .38f),// green
                new Color(.22f, .68f, .62f) // teal
            };

            Add("DISCOS & FITAS", -1, 0, centers[0], accents[0], true, true, false);
            Add("MODA AURORA", -1, 0, centers[1], accents[1], true, true, false);
            Add("LOJA 13", -1, 0, centers[2], new Color(.80f, .10f, .10f), false, false, true);
            Add("DOCES DO SUL", -1, 0, centers[3], accents[2], true, true, false);

            Add("FOTO REVELA", 1, 0, centers[0], accents[3], false, true, false);
            Add("CALÇADOS PÉ", 1, 0, centers[1], accents[5], false, true, false);
            Add("ELETRO SOM", 1, 0, centers[2], accents[4], true, true, false);
            Add("LANCHES ÓRBITA", 1, 0, centers[3], accents[1], false, true, false);

            Add("LIVRARIA PÁGINA", -1, 1, centers[0], accents[6], true, true, false);
            Add("BRINQUEDOS KID", -1, 1, centers[1], accents[2], true, true, false);
            Add("PERFUMARIA LUZ", -1, 1, centers[2], accents[0], false, true, false);
            Add("TECIDOS 85", -1, 1, centers[3], accents[4], false, true, false);

            Add("SOM & IMAGEM", 1, 1, centers[0], accents[3], false, true, false);
            Add("CÂMERAS 35", 1, 1, centers[1], accents[2], false, true, false);
            Add("MÓVEIS CASA", 1, 1, centers[2], accents[7], false, true, false);
            Add("VITRINE VAZIA", 1, 1, centers[3], new Color(.82f, .78f, .70f), false, false, true);
        }

        private void Add(string name, int side, int floor, float centerZ, Color accent, bool open, bool lit, bool anomaly)
        {
            stores.Add(new Store
            {
                name = name, side = side, floor = floor, centerZ = centerZ,
                width = StoreWidth, accent = accent, open = open, lit = lit, anomaly = anomaly
            });
        }

        public void Validate()
        {
            if (stores.Count != 16) throw new System.InvalidOperationException("Shopping layout must contain sixteen stores.");
            foreach (var store in stores)
            {
                if (store.side != -1 && store.side != 1) throw new System.InvalidOperationException("Store has an invalid side.");
                if (store.floor != 0 && store.floor != 1) throw new System.InvalidOperationException("Store has an invalid floor.");
                if (store.centerZ - store.width * .5f < -HalfLength + 1 || store.centerZ + store.width * .5f > HalfLength - 1)
                    throw new System.InvalidOperationException("Store leaves the mall footprint: " + store.name);
            }
            if (escalators.Count != 2) throw new System.InvalidOperationException("Two escalators are required.");
            foreach (var escalator in escalators)
            {
                if (Mathf.Abs(escalator.upper.y - UpperY) > .01f || Mathf.Abs(escalator.lower.y - GroundY) > .01f)
                    throw new System.InvalidOperationException("Escalator must connect the ground and upper floors.");
                if (Mathf.Abs(Mathf.Abs(escalator.upper.x) - AtriumHalfX) > .01f)
                    throw new System.InvalidOperationException("Escalator must land on the upper slab edge.");
            }
            // The player must start in the south concourse, clear of every shopfront.
            if (Mathf.Abs(spawn.x) >= StorefrontX - 1 || spawn.z <= -HalfLength + 1)
                throw new System.InvalidOperationException("Spawn is outside the south concourse.");
        }
    }
}
