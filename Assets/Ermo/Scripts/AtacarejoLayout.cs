using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Deterministic plan of one 32 m sector. Corridor positions are global.
    // The seed only changes the interior, never the aisle or a border module.
    public sealed class AtacarejoLayout
    {
        public const float SectorSize = 32f;
        public const float Half = 16f;
        public const float Inset = 4f;
        public const float BaseCeilingHeight = 5.5f;
        public const float CeilingHeight = 10f;
        public const float RackHeight = 6f;
        public const float RackScale = RackHeight / 4.2f;
        public const float RackStackScale = 1.45f;
        public const float AislePitch = 8f;
        public const float GondolaDepth = 1.2f;
        public const float GondolaStep = 2f;
        public const float RackDepth = 1.1f;
        public const float RackStep = 2.2f;
        public const float CrossHalf = 2f;
        public const int LandmarkPeriod = 4;
        public const float LandmarkPeriodMeters = LandmarkPeriod * SectorSize;
        public static readonly Vector2Int ColdSector = new Vector2Int(3, 1);
        public static readonly Vector2Int ExitSector = new Vector2Int(0, 2);
        // The room 13 lattice sits one row after the false-exit row: every
        // exit is at sector y ≡ 2 and every room 13 at sector y ≡ 3.
        public const int ColdLandmarkYResidue = 3;
        public static readonly Vector3 ColdFirstShift = new Vector3(0f, 0f, 64f);
        public static readonly Vector3 Spawn = new Vector3(0f, 0.1f, -8f);
        // The lit row. It starts at the vestibule and stops at the exit wall.
        public const float PathX = 4f;
        public const float PathStartZ = -8f;
        public const float PathEndZ = 56f;
        public static readonly Vector3 ExitDoor = new Vector3(4f, 0f, 62f);
        public static readonly Rect ExitAntessala = Rect.MinMaxRect(2.9f, 62.35f, 5.1f, 64.95f);
        public static readonly Vector3 ColdDoor = new Vector3(102.9f, 0f, 39f);
        public const float ColdRouteZ = 96f;
        public const float ColdAisleX = 100f;
        // Room interior, wall faces included.
        public static readonly Rect ColdRoom = Rect.MinMaxRect(103f, 34.3f, 107.6f, 43.7f);
        // Back wall of room 13: the staff door leaves straight into the
        // school corridor for the next phase (AtacarejoExitDoor, Leads.NextPhase).
        public static readonly Vector3 LockerDoor = new Vector3(107.7f, 0f, 39f);
        public static readonly Vector3 NextDoor = new Vector3(107.7f, 0f, 39f);
        // Behind the staff door: the spiralling school transition corridor.
        // Its square footprint is reserved in the layout so no shelf, pillar,
        // lamp or loose prop is generated inside it while it is built there.
        public const float CorridorSize = 16f;
        public const float CorridorHalfWidth = 1.9f;
        public static readonly Rect Locker = Rect.MinMaxRect(107.8f, 34.3f, 111.8f, 43.7f);
        // Stand-alone butcher/freezer hall for the Balneário arrival. It is
        // carved out of the ordinary store grid; racks resume around it.
        public static readonly Vector2Int FrigorificoSector = new Vector2Int(3, 1);
        public static readonly Rect FrigorificoHall = Rect.MinMaxRect(84f, 24f, 101.35f, 43.5f);
        // A sala 13 / frigorífico só entra no streaming depois que o jogador
        // se afasta esta distância do ponto de chegada.
        public const float FrigorificoMinDistance = 180f;
        // Ponto livre no vão da entrada do frigorífico (corredor transversal).
        public static readonly Vector3 FrigorificoEntry = new Vector3(86f, 0.1f, 32f);
        // Footprint of the temporary dark room behind the freezer door while
        // the Balneário arrival illusion is active.
        public static readonly Rect FrigorificoDarkRoom = Rect.MinMaxRect(100.9f, 27.2f, 126.7f, 45.2f);
        // Cold lamps every 16 m along the cross aisle, then up the last aisle.
        static readonly Vector2[] ColdLamps =
        {
            new Vector2(20f, 96f), new Vector2(36f, 96f), new Vector2(52f, 96f),
            new Vector2(68f, 96f), new Vector2(84f, 96f), new Vector2(100f, 96f), new Vector2(100f, 104f)
        };

        // Variant of Kind.Luminaria.
        public enum Lamp { Path = 0, Cold = 1, Exit = 2, Sick = 3 }

        public enum Kind
        {
            Piso, Forro, Luminaria, Pilar, Gondola, Bandeja, Testeira, Produto,
            Palete, Caixa, PortaPalete, Ilha, Freezer, Portal, CaixaAtendimento,
            Parede, PortaCamara, PlacaSetor, PlacaCorredor, PortaSaida,
            LuminariaMorta, PlacaSaida, Seta, Placa13, Evaporador,
            PortaFrigorifico, PortaFundo,
            // Ordinary store lighting, outside the route. Variant 0 = lit,
            // 1 = sick starter, 2 = tube lit but the ballast is dead.
            LuminariaAcesa
        }

        public readonly struct Item
        {
            public readonly Kind Kind;
            public readonly Vector3 World;
            public readonly float Yaw;
            public readonly int Variant;
            public readonly Vector3 Scale;
            public Item(Kind kind, Vector3 world, float yaw, int variant = 0, Vector3 scale = default)
            {
                Kind = kind; World = world; Yaw = yaw; Variant = variant;
                Scale = scale.sqrMagnitude > 0f ? scale : Vector3.one;
            }
        }

        public Vector2Int Sector { get; }
        public int Theme { get; }
        // Most of the store still has power. A few whole sectors are dark:
        // dead tubes, no working fixtures, only what the fog and the emergency
        // lighting leave behind. The route itself stays lit.
        public bool Powered { get; }
        public List<Item> Items { get; } = new List<Item>();
        public bool HasColdRoom => IsColdLandmark(Sector);
        public bool HasExit => IsExitLandmark(Sector);
        public bool ColdLightsOff { get; }
        public Vector3 ColdDoorWorld => ColdDoor + SectorShift(Sector, ColdSector);
        public Vector3 ExitDoorWorld => ExitDoor + SectorShift(Sector, ExitSector);

        public static int PositiveMod(int value, int mod) => ((value % mod) + mod) % mod;
        public static bool IsColdLandmark(Vector2Int sector) =>
            PositiveMod(sector.x, LandmarkPeriod) == PositiveMod(ColdSector.x, LandmarkPeriod) &&
            PositiveMod(sector.y, LandmarkPeriod) == ColdLandmarkYResidue;
        public static bool IsExitLandmark(Vector2Int sector) =>
            PositiveMod(sector.x, LandmarkPeriod) == PositiveMod(ExitSector.x, LandmarkPeriod) &&
            PositiveMod(sector.y, LandmarkPeriod) == PositiveMod(ExitSector.y, LandmarkPeriod);
        public static Vector3 SectorShift(Vector2Int sector, Vector2Int template) =>
            new Vector3((sector.x - template.x) * SectorSize, 0f, (sector.y - template.y) * SectorSize);

        public AtacarejoLayout(string seed, Vector2Int sector)
        {
            Sector = sector;
            Theme = (int)(WorldHash.Of(seed + "/atacarejo/" + sector.x + "/" + sector.y) % 4u);
            Powered = PowerOn(seed, sector);
            ColdLightsOff = HasColdRoom &&
                (WorldHash.Of(seed + "/frios/" + sector.x + "/" + sector.y) & 1u) == 0u;
            AddShell();
            AddAisles(seed);
            AddPillarsAndSigns();
            AddLamps(seed);
            if (sector == Vector2Int.zero) AddVestibule();
            if (sector == FrigorificoSector) AddFrigorificoHall();
            if (HasColdRoom) AddColdRoom(SectorShift(sector, ColdSector));
            if (HasExit) AddExit(SectorShift(sector, ExitSector));
        }

        public static bool IsCrossAisle(float worldZ)
        {
            float nearest = 32f * Mathf.Round(worldZ / 32f);
            return Mathf.Abs(worldZ - nearest) <= CrossHalf;
        }

        // A dark sector is not an event; it is just part of the grid that never
        // got its power back. The vestibule, the exit row and the cold route
        // are always powered so the player can still read the way out.
        static bool PowerOn(string seed, Vector2Int sector)
        {
            if (sector == Vector2Int.zero || IsExitLandmark(sector)) return true;
            if (IsColdLandmark(sector)) return false;
            uint hash = WorldHash.Of(seed + "/energia/" + sector.x + "/" + sector.y);
            if (hash % 9u == 0u) return false;
            return (sector.x * 5 + sector.y * 3) % 7 != 0;
        }

        public static Vector2Int SectorOf(float x, float z) => new Vector2Int(
            Mathf.FloorToInt((x + Half) / SectorSize),
            Mathf.FloorToInt((z + Half) / SectorSize));

        public static Vector3 SectorOrigin(Vector2Int sector) => new Vector3(sector.x * SectorSize, 0f, sector.y * SectorSize);

        static bool Overlaps(float a0, float a1, float b0, float b1, float c0, float c1, float d0, float d1)
            => a0 < c1 && a1 > c0 && b0 < d1 && b1 > d0;

        static bool HitsCross(float z0, float z1)
        {
            float nearest = 32f * Mathf.Round(((z0 + z1) * 0.5f) / 32f);
            return z0 < nearest + CrossHalf && z1 > nearest - CrossHalf;
        }

        static bool OverlapsPeriodic(float a0, float a1, float min, float width, float period)
        {
            float k = Mathf.Floor((a0 - min) / period);
            for (int i = -1; i <= 2; i++)
            {
                float start = min + (k + i) * period;
                if (a0 < start + width && a1 > start) return true;
            }
            return false;
        }

        static bool HitsReserve(float x0, float x1, float z0, float z1) =>
            Overlaps(x0, x1, z0, z1, -11f, 11f, -13f, -1f) ||
            (OverlapsPeriodic(x0, x1, -6f, 16f, LandmarkPeriodMeters) &&
             OverlapsPeriodic(z0, z1, 58f, 12f, LandmarkPeriodMeters)) ||
            (OverlapsPeriodic(x0, x1, 102.5f, 9.55f, LandmarkPeriodMeters) &&
             OverlapsPeriodic(z0, z1, 34f + ColdFirstShift.z, 10f, LandmarkPeriodMeters)) ||
            Overlaps(x0, x1, z0, z1,
                FrigorificoHall.xMin, FrigorificoHall.xMax, FrigorificoHall.yMin, FrigorificoHall.yMax) ||
            (FreezerArrival.DreamRoomActive &&
             Overlaps(x0, x1, z0, z1,
                FrigorificoDarkRoom.xMin, FrigorificoDarkRoom.xMax, FrigorificoDarkRoom.yMin, FrigorificoDarkRoom.yMax)) ||
            (OverlapsPeriodic(x0, x1, NextDoor.x, CorridorSize + CorridorHalfWidth * 2f, LandmarkPeriodMeters) &&
             OverlapsPeriodic(z0, z1, NextDoor.z - CorridorHalfWidth + ColdFirstShift.z,
                 CorridorSize + CorridorHalfWidth * 2f, LandmarkPeriodMeters));

        bool Interior(float x0, float x1, float z0, float z1)
        {
            float minX = Sector.x * SectorSize - Half + Inset;
            float maxX = Sector.x * SectorSize + Half - Inset;
            float minZ = Sector.y * SectorSize - Half + Inset;
            float maxZ = Sector.y * SectorSize + Half - Inset;
            return x0 >= minX && x1 <= maxX && z0 >= minZ && z1 <= maxZ;
        }

        bool Owns(float x, float z) => SectorOf(x, z) == Sector;

        void Add(Kind kind, float x, float y, float z, float yaw, int variant = 0, Vector3 scale = default)
            => Items.Add(new Item(kind, new Vector3(x, y, z), yaw, variant, scale));

        void AddShell()
        {
            for (int ix = 0; ix < 8; ix++)
            for (int iz = 0; iz < 8; iz++)
            {
                float x = Sector.x * SectorSize - 14f + ix * 4f;
                float z = Sector.y * SectorSize - 14f + iz * 4f;
                Add(Kind.Piso, x, 0f, z, 0f);
                Add(Kind.Forro, x, CeilingHeight, z, 0f);
            }
        }

        // Every aisle is now a tall warehouse rack (4.2 m) filled across its
        // four levels. The theme only changes the product mix and how the
        // load is packed, never the height of the racks.
        void AddAisles(string seed)
        {
            int n0 = Mathf.FloorToInt((Sector.x * SectorSize - Half) / AislePitch) - 1;
            int n1 = Mathf.CeilToInt((Sector.x * SectorSize + Half) / AislePitch) + 1;
            int r0 = Mathf.FloorToInt((Sector.y * SectorSize - Half) / RackStep) - 1;
            int r1 = Mathf.CeilToInt((Sector.y * SectorSize + Half) / RackStep) + 1;
            for (int n = n0; n <= n1; n++)
            for (int side = 0; side < 2; side++)
            {
                float x0 = side == 0 ? n * AislePitch : n * AislePitch + 6.8f;
                float x1 = x0 + RackDepth;
                float yaw = side == 0 ? 0f : 180f;
                for (int r = r0; r <= r1; r++)
                {
                    float z0 = r * RackStep, z1 = z0 + RackStep;
                    if (!ShelfHere(x0, x1, z0, z1, true)) continue;
                    float x = (x0 + x1) * 0.5f, z = (z0 + z1) * 0.5f;
                    Add(Kind.PortaPalete, x, 0f, z, yaw, 0, new Vector3(1f, RackScale, 1f));
                    AddRackStock(seed, n, r, side, x, z, yaw);
                    if (!ShelfHere(x0, x1, z0 - RackStep, z0, true) && !IsCrossAisle(z0 - .075f))
                        Add(Kind.Testeira, x, 0f, z0 - .075f, yaw, 0, new Vector3(1f, RackHeight / 2.2f, 1f));
                }
            }
        }

        bool ShelfHere(float x0, float x1, float z0, float z1, bool gondola)
        {
            if (HitsCross(z0, z1) || HitsReserve(x0, x1, z0, z1)) return false;
            if (!Owns((x0 + x1) * 0.5f, z0 + 0.01f)) return false;
            if (!gondola && !Interior(x0, x1, z0, z1)) return false;
            return true;
        }

        static readonly float[] RackLevels = { .28f, 1.48f, 2.68f, 3.88f };

        // Fills the four rack levels with tall stacks, leaving only the
        // occasional booked hole so it still reads as a working store.
        void AddRackStock(string seed, int n, int r, int side, float x, float z, float yaw)
        {
            bool bulk = Theme == 1;
            int columns = bulk ? 2 : 3;
            for (int level = 0; level < RackLevels.Length; level++)
            for (int column = 0; column < columns; column++)
            {
                uint hash = WorldHash.Of(seed + ":estoque:" + n + ":" + r + ":" + side + ":" + level + ":" + column);
                if (hash % 29u == 0u) continue;
                float localZ = bulk
                    ? (column == 0 ? -.52f : .52f)
                    : -.66f + column * .66f;
                Vector3 point = Rotate(x, z, yaw, 0f, localZ);

                Kind kind;
                int variant;
                Vector3 scale;
                if (bulk)
                {
                    kind = Kind.Caixa;
                    variant = 0;
                    scale = new Vector3(1.45f, 2.5f, 2.2f);
                }
                else
                {
                    int pick = (int)(hash % 3u);
                    if (Theme == 2)
                    {
                        // Beverage aisle: jugs and can packs.
                        kind = Kind.Produto;
                        variant = pick == 0 ? 2 : 1;
                        scale = variant == 2
                            ? new Vector3(2.2f, 2.4f, 2.6f)
                            : new Vector3(2.4f, 3.0f, 4.5f);
                    }
                    else if (Theme == 3)
                    {
                        // Dry goods and household packs.
                        kind = Kind.Produto;
                        variant = pick == 0 ? 3 : 0;
                        scale = variant == 3
                            ? new Vector3(1.75f, 6.4f, 1.9f)
                            : new Vector3(1.45f, 2.9f, 2.1f);
                    }
                    else if (pick == 2)
                    {
                        // Mixed aisle with some cartons and retail packs.
                        kind = Kind.Produto;
                        variant = (int)((hash >> 4) % 4u);
                        scale = variant == 0 ? new Vector3(1.55f, 2.7f, 1.7f)
                            : variant == 1 ? new Vector3(2.6f, 3.1f, 3.4f)
                            : variant == 2 ? new Vector3(2f, 2.4f, 2f)
                            : new Vector3(1.7f, 6.2f, 1.7f);
                    }
                    else
                    {
                        kind = Kind.Caixa;
                        variant = 0;
                        scale = new Vector3(1.45f, 2.5f, 1.45f);
                    }
                }
                scale.y *= RackStackScale;
                Add(kind, point.x, RackLevels[level] * RackScale, point.z, yaw, variant, scale);
            }
        }

        void AddPillarsAndSigns()
        {
            float minX = Sector.x * SectorSize - Half - 1f, maxX = Sector.x * SectorSize + Half + 1f;
            float minZ = Sector.y * SectorSize - Half - 1f, maxZ = Sector.y * SectorSize + Half + 1f;
            for (float x = Mathf.Floor(minX / AislePitch) * AislePitch; x <= maxX; x += AislePitch)
            for (float z = Mathf.Floor(minZ / AislePitch) * AislePitch; z <= maxZ; z += AislePitch)
            {
                if (!Owns(x, z) || IsCrossAisle(z) || HitsReserve(x - 0.2f, x + 0.2f, z - 0.2f, z + 0.2f)) continue;
                Add(Kind.Pilar, x, 0f, z, 0f);
            }
        }

        public static bool OnPath(float x, float z) =>
            Mathf.Abs(x - PathX) < .01f && z >= PathStartZ - .01f && z <= PathEndZ + .01f;

        public static bool OnColdRoute(float x, float z)
        {
            foreach (var lamp in ColdLamps)
            {
                float dx = Mathf.Repeat(x - lamp.x + LandmarkPeriodMeters * .5f, LandmarkPeriodMeters) -
                    LandmarkPeriodMeters * .5f;
                float dz = Mathf.Repeat(z - lamp.y + LandmarkPeriodMeters * .5f, LandmarkPeriodMeters) -
                    LandmarkPeriodMeters * .5f;
                if (Mathf.Abs(dx) < .01f && Mathf.Abs(dz) < .01f) return true;
            }
            return false;
        }

        public static bool InRepeatedRect(Vector2 point, Rect rect)
        {
            float px = Mathf.Repeat(point.x - rect.xMin, LandmarkPeriodMeters);
            float pz = Mathf.Repeat(point.y - rect.yMin, LandmarkPeriodMeters);
            return px <= rect.width && pz <= rect.height;
        }

        static Rect ShiftColdRect(Rect rect) => Rect.MinMaxRect(
            rect.xMin, rect.yMin + ColdFirstShift.z, rect.xMax, rect.yMax + ColdFirstShift.z);
        public static bool InFrigorificoHall(Vector2 point) => FrigorificoHall.Contains(point);
        public static bool IsFrigorificoArea(Vector2Int sector) => sector == FrigorificoSector || IsColdLandmark(sector);
        public static bool InFrigorificoDarkRoom(Vector2 point) => FrigorificoDarkRoom.Contains(point);
        public static bool InColdRoom(Vector2 point) => InRepeatedRect(point, ShiftColdRect(ColdRoom));
        public static bool InLocker(Vector2 point) => InRepeatedRect(point, ShiftColdRect(Locker));
        public static bool InColdRoomOrLocker(Vector2 point) => InColdRoom(point) || InLocker(point);
        public static Vector2 ColdProbePoint => new Vector2(ColdAisleX, ColdDoor.z + ColdFirstShift.z);

        public static bool NearRepeatedPoint(Vector2 point, Vector2 center, float radius)
        {
            float dx = Mathf.Repeat(point.x - center.x + LandmarkPeriodMeters * .5f, LandmarkPeriodMeters) -
                LandmarkPeriodMeters * .5f;
            float dz = Mathf.Repeat(point.y - center.y + LandmarkPeriodMeters * .5f, LandmarkPeriodMeters) -
                LandmarkPeriodMeters * .5f;
            return dx * dx + dz * dz < radius * radius;
        }

        // One fixture over every aisle every 8 m. The route to the exit and
        // the cold route are always on; every other aisle follows the sector's
        // power state, except the cross aisle to the cold room, which stays
        // dark so the blue lamps read as a line. Unpowered sectors keep only
        // dead tubes.
        void AddLamps(string seed)
        {
            float minX = Sector.x * SectorSize - Half - 1f, maxX = Sector.x * SectorSize + Half + 1f;
            float minZ = Sector.y * SectorSize - Half - 1f, maxZ = Sector.y * SectorSize + Half + 1f;
            int n0 = Mathf.FloorToInt(minX / AislePitch) - 1;
            int n1 = Mathf.CeilToInt(maxX / AislePitch) + 1;
            for (int n = n0; n <= n1; n++)
            for (float z = Mathf.Floor(minZ / 8f) * 8f; z <= maxZ; z += 8f)
            {
                float x = n * AislePitch + 4f;
                if (!Owns(x, z)) continue;
                // Ceiling fixtures collide with nothing. Reserves only drop the
                // dead ones, so the vestibule keeps its lit fixture at z = -8.
                if (!OnPath(x, z) && HitsReserve(x - 0.6f, x + 0.6f, z - 0.15f, z + 0.15f)) continue;
                uint hash = WorldHash.Of(seed + ":lampada:" + n + ":" + Mathf.RoundToInt(z / 8f));
                if (OnPath(x, z))
                {
                    bool sick = z > PathStartZ + 9f && z < PathEndZ - 1f && hash % 5u == 0u;
                    Add(Kind.Luminaria, x, CeilingHeight, z, 90f, (int)(sick ? Lamp.Sick : Lamp.Path));
                }
                else if (OnColdRoute(x, z)) Add(Kind.Luminaria, x, CeilingHeight, z, 90f, (int)Lamp.Cold);
                else if (Powered && !(Mathf.Abs(z - ColdRouteZ) < .01f && x > PathX + 4f))
                {
                    // The ordinary ceiling grid. Not every tube gets a real
                    // light: the emissive tube plus the fill light carry the
                    // aisle, and only one fixture in three casts a pool. That
                    // keeps the lit store affordable while whole sectors stay
                    // dark. The cross aisle to the cold room keeps its dead
                    // tubes, so the blue lamps still read as a line.
                    int iz = Mathf.RoundToInt(z / 8f);
                    bool casts = Mathf.Abs(n + iz) % 3 == 0;
                    uint pick = hash >> 3;
                    int variant = !casts ? 2 : pick % 9u == 0u ? 1 : 0;
                    Add(Kind.LuminariaAcesa, x, CeilingHeight, z, 90f, variant);
                }
                else
                {
                    // Power never came back to this sector. Rarely a dead
                    // tube still twitches, far from the routes.
                    bool faint = Mathf.Abs(x - PathX) >= 16f && Mathf.Abs(z - ColdRouteZ) >= 8f && hash % 23u == 7u;
                    Add(Kind.LuminariaMorta, x, CeilingHeight, z, 90f, faint ? 1 : 0);
                }
            }
        }

        void AddVestibule()
        {
            Add(Kind.Portal, 0f, 0f, -12f, 90f);
            Add(Kind.CaixaAtendimento, -3.6f, 0f, -4.5f, 90f);
            Add(Kind.CaixaAtendimento, 0f, 0f, -4.5f, 90f);
            Add(Kind.CaixaAtendimento, 3.6f, 0f, -4.5f, 90f);
            Add(Kind.Luminaria, 0f, CeilingHeight, -6f, 90f, (int)Lamp.Path);
        }

        void AddColdRoom(Vector3 s)
        {
            float x = 102.9f + s.x;
            Add(Kind.Parede, x, 0f, 36.2f + s.z, 0f);
            Add(Kind.Parede, x, 0f, 41.8f + s.z, 0f);
            Add(Kind.PortaCamara, x, 0f, 39f + s.z, 180f);
            Add(Kind.Parede, 104.8f + s.x, 0f, 34.2f + s.z, 90f);
            Add(Kind.Parede, 106.4f + s.x, 0f, 34.2f + s.z, 90f);
            Add(Kind.Parede, 104.8f + s.x, 0f, 43.8f + s.z, 90f);
            Add(Kind.Parede, 106.4f + s.x, 0f, 43.8f + s.z, 90f);
            Add(Kind.Parede, 107.7f + s.x, 0f, 36.2f + s.z, 0f);
            Add(Kind.Parede, 107.7f + s.x, 0f, 41.8f + s.z, 0f);
            Add(Kind.PortaFundo, NextDoor.x + s.x, 0f, NextDoor.z + s.z, 180f);
            Add(Kind.Ilha, 105.3f + s.x, 0f, 36.6f + s.z, 0f);
            Add(Kind.Freezer, 106.2f + s.x, 0f, 41.4f + s.z, 180f);
            // The glass-door fridge wall of the cold aisle, as in a real
            // atacarejo. It faces the corridor, leaving the lane to door 13.
            Add(Kind.Freezer, 101.45f + s.x, 0f, 34.6f + s.z, 180f);
            Add(Kind.Freezer, 101.45f + s.x, 0f, 36.2f + s.z, 180f);
            Add(Kind.Freezer, 101.45f + s.x, 0f, 37.6f + s.z, 180f);
            Add(Kind.Freezer, 101.45f + s.x, 0f, 41.0f + s.z, 180f);
            Add(Kind.Caixa, 106.9f + s.x, 0f, 35.4f + s.z, 20f);
            Add(Kind.Caixa, 106.9f + s.x, 0.4f, 35.5f + s.z, -15f);
            // Pantry goods inside the cold room: a bay that does not belong
            // to this sector. They were put down on the floor anyway.
            Add(Kind.Produto, 104.15f + s.x, 0f, 42.85f + s.z, 0f, 1);
            Add(Kind.Produto, 104.55f + s.x, 0f, 42.9f + s.z, 0f, 3);
            Add(Kind.PlacaSetor, 102.55f + s.x, 2.7f, 39f + s.z, 180f);
            Add(Kind.Evaporador, 107.6f + s.x, 3.9f, 39f + s.z, 180f);
        }

        // Freezer islands in two rows north and south of the cross aisle,
        // plus a wall of glass-door freezers around the arrival bay.
        void AddFrigorificoHall()
        {
            float[] xs = { 86.6f, 90f, 93.4f, 96.8f };
            float[] zs = { 27.4f, 40.8f };
            foreach (float z in zs)
            foreach (float x in xs)
                Add(Kind.Ilha, x, 0f, z, 0f, 0, new Vector3(1.3f, 1f, 1.4f));
            float[] doors =
            {
                24.8f, 26.2f, 27.6f, 29f, 30.4f, 31.8f, 33.2f, 34.6f,
                37.6f, 39f, 40.4f, 41.8f
            };
            foreach (float z in doors)
                Add(Kind.Freezer, 101.45f, 0f, z, 180f);
        }

        // Meat locker: 4 x 9.4 m, one lane down the middle at z = 39 from the
        // cold room to the back door. Carcasses and blood are built at run
        // time by AtacarejoBuilder (primitives, no model needed).
        void AddLocker(Vector3 s)
        {
            Add(Kind.Parede, 109.8f + s.x, 0f, 34.2f + s.z, 90f);
            Add(Kind.Parede, 109.8f + s.x, 0f, 43.8f + s.z, 90f);
            Add(Kind.Parede, NextDoor.x + s.x, 0f, 36.2f + s.z, 0f);
            Add(Kind.Parede, NextDoor.x + s.x, 0f, 41.8f + s.z, 0f);
            Add(Kind.PortaFundo, NextDoor.x + s.x, 0f, NextDoor.z + s.z, 180f);
        }

        // The lit row ends at a wall with one door in it, centred on the row.
        void AddExit(Vector3 s)
        {
            Add(Kind.PortaSaida, ExitDoor.x + s.x, 0f, ExitDoor.z + s.z, 90f);
            Add(Kind.Parede, 1.3f + s.x, 0f, ExitDoor.z + s.z, 90f);
            Add(Kind.Parede, -2.7f + s.x, 0f, ExitDoor.z + s.z, 90f);
            Add(Kind.Parede, 6.7f + s.x, 0f, ExitDoor.z + s.z, 90f);
            Add(Kind.PlacaSaida, ExitDoor.x + s.x, 2.4f, ExitDoor.z + s.z, 90f);
            Add(Kind.Luminaria, PathX + s.x, CeilingHeight, 59.5f + s.z, 90f, (int)Lamp.Exit);
        }

        static Vector3 Rotate(float x, float z, float yaw, float localX, float localZ)
        {
            float rad = yaw * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector3(x + localX * c + localZ * s, 0f, z - localX * s + localZ * c);
        }

        public float Clearance(Vector2 point) => Clearance(point, false);

        public float Clearance(Vector2 point, bool ignoreColdDoor)
        {
            float best = 99f;
            foreach (var item in Items)
            {
                if (!Solid(item.Kind)) continue;
                if (ignoreColdDoor && (item.Kind == Kind.PortaCamara || item.Kind == Kind.PortaFrigorifico)) continue;
                Extents(item, out float hx, out float hz);
                float dx = point.x - item.World.x, dz = point.y - item.World.z;
                float rad = item.Yaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(-rad), s = Mathf.Sin(-rad);
                float lx = dx * c + dz * s, lz = -dx * s + dz * c;
                float ox = Mathf.Max(Mathf.Abs(lx) - hx, 0f), oz = Mathf.Max(Mathf.Abs(lz) - hz, 0f);
                best = Mathf.Min(best, Mathf.Sqrt(ox * ox + oz * oz));
            }
            return best;
        }

        static bool Solid(Kind kind)
        {
            switch (kind)
            {
                case Kind.Piso: case Kind.Forro: case Kind.Luminaria:
                case Kind.LuminariaAcesa:
                case Kind.Bandeja: case Kind.PlacaSetor: case Kind.PlacaCorredor:
                case Kind.LuminariaMorta: case Kind.PlacaSaida: case Kind.Seta:
                case Kind.Placa13: case Kind.Evaporador:
                    return false;
                default: return true;
            }
        }

        static void Extents(Item item, out float hx, out float hz)
        {
            if (item.Kind == Kind.Portal)
            {
                // Jambs only. The opening stays empty. Yaw 90 turns local Z into world X.
                hx = 0.225f; hz = 0.15f;
                return;
            }
            switch (item.Kind)
            {
                case Kind.Gondola: hx = 0.6f; hz = 1f; break;
                case Kind.Testeira: hx = 0.6f; hz = 0.075f; break;
                case Kind.Pilar: hx = 0.2f; hz = 0.2f; break;
                case Kind.Produto: hx = 0.25f; hz = 0.2f; break;
                case Kind.Palete: hx = 0.6f; hz = 0.5f; break;
                case Kind.Caixa: hx = 0.3f; hz = 0.225f; break;
                case Kind.PortaPalete: hx = 0.55f; hz = 1.1f; break;
                case Kind.Ilha: hx = 0.5f; hz = 1f; break;
                case Kind.Freezer: hx = 0.375f; hz = 0.6f; break;
                case Kind.CaixaAtendimento: hx = 0.65f; hz = 1.15f; break;
                case Kind.Parede: hx = 0.1f; hz = 2f; break;
                case Kind.PortaCamara: case Kind.PortaFrigorifico: hx = 0.1f; hz = 0.8f; break;
                case Kind.PortaFundo: hx = 0.06f; hz = 0.8f; break;
                default: hx = 0.06f; hz = 0.7f; break;
            }
        }
    }
}
