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
        // Back wall of room 13: the special elevator to the school replaces
        // the old staff door. Locker/LockerDoor are kept for the announcer's
        // existing cue region.
        public static readonly Vector3 LockerDoor = new Vector3(107.7f, 0f, 39f);
        public static readonly Vector3 NextDoor = new Vector3(107.7f, 0f, 39f);
        public static readonly Rect Locker = Rect.MinMaxRect(107.8f, 34.3f, 111.8f, 43.7f);

        // Footprint of the dark shaft dug under the special elevator. In the
        // cold-room template the rig sits at (NextDoor.x - .26, NextDoor.z),
        // turned 90 degrees: local +Z becomes layout +X and local X becomes -Z.
        public static Rect SpecialElevatorShaftTemplateRect()
        {
            float rigX = NextDoor.x - .26f, rigZ = NextDoor.z;
            return Rect.MinMaxRect(
                rigX + AtacarejoElevatorRig.ShaftFront,
                rigZ - AtacarejoElevatorRig.ShaftHalfWidth,
                rigX + AtacarejoElevatorRig.ShaftBack,
                rigZ + AtacarejoElevatorRig.ShaftHalfWidth);
        }

        public static bool SpecialElevatorFloorTileOverlaps(Vector2Int sector, float worldX, float worldZ)
        {
            Vector3 shift = SectorShift(sector, ColdSector);
            Rect shaft = SpecialElevatorShaftTemplateRect();
            shaft.xMin += shift.x; shaft.xMax += shift.x;
            shaft.yMin += shift.z; shaft.yMax += shift.z;
            Rect tile = Rect.MinMaxRect(worldX - 2f, worldZ - 2f, worldX + 2f, worldZ + 2f);
            return tile.Overlaps(shaft);
        }

        // Union of the 4 x 4 m shell tiles removed around the shaft, in the
        // cold-room template coordinates used by AtacarejoDressing.
        public static Rect SpecialElevatorFloorPatchTemplate()
        {
            Rect shaft = SpecialElevatorShaftTemplateRect();
            Vector3 origin = SectorOrigin(ColdSector);
            bool any = false;
            float xMin = 0f, xMax = 0f, zMin = 0f, zMax = 0f;
            for (int ix = 0; ix < 8; ix++)
            for (int iz = 0; iz < 8; iz++)
            {
                float x = origin.x - 14f + ix * 4f;
                float z = origin.z - 14f + iz * 4f;
                Rect tile = Rect.MinMaxRect(x - 2f, z - 2f, x + 2f, z + 2f);
                if (!tile.Overlaps(shaft)) continue;
                if (!any)
                {
                    xMin = tile.xMin; xMax = tile.xMax;
                    zMin = tile.yMin; zMax = tile.yMax;
                    any = true;
                }
                else
                {
                    xMin = Mathf.Min(xMin, tile.xMin); xMax = Mathf.Max(xMax, tile.xMax);
                    zMin = Mathf.Min(zMin, tile.yMin); zMax = Mathf.Max(zMax, tile.yMax);
                }
            }
            return any ? Rect.MinMaxRect(xMin, zMin, xMax, zMax) : shaft;
        }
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
            LuminariaAcesa,
            // Pallet-rack load modelled at its final size. Variant is a Cargo.
            Carga
        }

        // Variants of Kind.Carga. Each one is a ready-made stack that sits on a
        // rack level (about 0.65 m wide, 1.4 m tall), so it is never stretched.
        public enum Cargo
        {
            Caixas, CaixasGrandes, FardosPapel, FardosLimpeza, FardosAgua,
            LatasCola, LatasLimao, SacosArroz, SacosAcucar, Garrafoes,
            FileiraLimpeza, FileiraHigiene, FileiraBebidas, FileiraMercearia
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

        public readonly string Seed;
        public Vector2Int Sector { get; }
        public int Theme { get; }
        // Most of the store still has power. A few whole sectors are dark:
        // dead tubes, no working fixtures, only what the fog and the emergency
        // lighting leave behind. The route itself stays lit.
        public bool Powered { get; }
        public List<Item> Items { get; } = new List<Item>();
        public bool HasColdRoom => IsColdLandmark(Seed, Sector);
        public bool HasExit => IsExitLandmark(Sector);
        public bool ColdLightsOff { get; }
        public Vector3 ColdDoorWorld => ColdDoor + SectorShift(Sector, ColdSector);
        public Vector3 ExitDoorWorld => ExitDoor + SectorShift(Sector, ExitSector);
        readonly Dictionary<Vector2Int, bool> coldSlotCache = new Dictionary<Vector2Int, bool>();

        public static int PositiveMod(int value, int mod) => ((value % mod) + mod) % mod;

        // Room 13 candidates sit on the old 4x4-sector lattice, but each slot
        // is only built when its deterministic roll passes the shared
        // distance curve. Inactive slots are ordinary store.
        public static Vector2 ColdDoorPosition(int slotX, int slotY) => new Vector2(
            ColdDoor.x + slotX * LandmarkPeriodMeters,
            ColdDoor.z + ColdFirstShift.z + slotY * LandmarkPeriodMeters);

        public static Vector2Int ColdSectorForSlot(int slotX, int slotY) => new Vector2Int(
            PositiveMod(ColdSector.x, LandmarkPeriod) + slotX * LandmarkPeriod,
            ColdLandmarkYResidue + slotY * LandmarkPeriod);

        public static bool TryColdSlot(Vector2Int sector, out int slotX, out int slotY)
        {
            slotX = slotY = 0;
            if (PositiveMod(sector.x, LandmarkPeriod) != PositiveMod(ColdSector.x, LandmarkPeriod) ||
                PositiveMod(sector.y, LandmarkPeriod) != ColdLandmarkYResidue) return false;
            slotX = (sector.x - PositiveMod(ColdSector.x, LandmarkPeriod)) / LandmarkPeriod;
            slotY = (sector.y - ColdLandmarkYResidue) / LandmarkPeriod;
            return true;
        }

        public static bool IsColdSlotActive(string seed, int slotX, int slotY)
        {
            Vector2 door = ColdDoorPosition(slotX, slotY);
            Vector2 spawn = new Vector2(Spawn.x, Spawn.z);
            Vector2 freezer = new Vector2(FreezerArrival.ArrivalPoint.x, FreezerArrival.ArrivalPoint.z);
            float distance = Mathf.Min(Vector2.Distance(door, spawn), Vector2.Distance(door, freezer));
            uint roll = WorldHash.Of(seed + "/camara13/" + slotX + "/" + slotY) % 1000u;
            return PassageChance.Rolls(distance, LandmarkPeriodMeters, roll,
                PassageChance.MinimumDistance, PassageChance.BaseChance);
        }

        public static bool IsColdLandmark(string seed, Vector2Int sector) =>
            TryColdSlot(sector, out int slotX, out int slotY) && IsColdSlotActive(seed, slotX, slotY);

        bool SlotActive(int slotX, int slotY)
        {
            var key = new Vector2Int(slotX, slotY);
            if (!coldSlotCache.TryGetValue(key, out bool active))
            {
                active = IsColdSlotActive(Seed, slotX, slotY);
                coldSlotCache[key] = active;
            }
            return active;
        }

        public static bool TryNearestColdRoom(string seed, Vector2 from, int maxSlotRadius,
            out int slotX, out int slotY, out Vector2 door)
        {
            Vector2 baseDoor = ColdDoorPosition(0, 0);
            int baseX = Mathf.RoundToInt((from.x - baseDoor.x) / LandmarkPeriodMeters);
            int baseY = Mathf.RoundToInt((from.y - baseDoor.y) / LandmarkPeriodMeters);
            slotX = slotY = 0; door = default;
            float best = float.MaxValue;
            bool found = false;
            for (int x = -maxSlotRadius; x <= maxSlotRadius; x++)
            for (int y = -maxSlotRadius; y <= maxSlotRadius; y++)
            {
                int cx = baseX + x, cy = baseY + y;
                if (!IsColdSlotActive(seed, cx, cy)) continue;
                Vector2 candidate = ColdDoorPosition(cx, cy);
                float distance = (candidate - from).sqrMagnitude;
                if (distance >= best) continue;
                best = distance; door = candidate; slotX = cx; slotY = cy; found = true;
            }
            return found;
        }

        public static bool IsExitLandmark(Vector2Int sector) =>
            PositiveMod(sector.x, LandmarkPeriod) == PositiveMod(ExitSector.x, LandmarkPeriod) &&
            PositiveMod(sector.y, LandmarkPeriod) == PositiveMod(ExitSector.y, LandmarkPeriod);
        public static Vector3 SectorShift(Vector2Int sector, Vector2Int template) =>
            new Vector3((sector.x - template.x) * SectorSize, 0f, (sector.y - template.y) * SectorSize);

        public AtacarejoLayout(string seed, Vector2Int sector)
        {
            Seed = seed;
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
            if (IsColdLandmark(seed, sector)) return false;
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

        bool OverlapsActiveColdRect(float x0, float x1, float z0, float z1,
            float baseXMin, float baseXMax, float baseZMin, float baseZMax)
        {
            int i0 = Mathf.FloorToInt((x0 - baseXMax) / LandmarkPeriodMeters);
            int i1 = Mathf.FloorToInt((x1 - baseXMin) / LandmarkPeriodMeters);
            int j0 = Mathf.FloorToInt((z0 - baseZMax) / LandmarkPeriodMeters);
            int j1 = Mathf.FloorToInt((z1 - baseZMin) / LandmarkPeriodMeters);
            for (int i = i0; i <= i1; i++)
            for (int j = j0; j <= j1; j++)
            {
                if (!SlotActive(i, j)) continue;
                float dx = i * LandmarkPeriodMeters, dz = j * LandmarkPeriodMeters;
                if (Overlaps(x0, x1, z0, z1,
                    baseXMin + dx, baseXMax + dx, baseZMin + dz, baseZMax + dz)) return true;
            }
            return false;
        }

        bool HitsReserve(float x0, float x1, float z0, float z1) =>
            Overlaps(x0, x1, z0, z1, -11f, 11f, -13f, -1f) ||
            (OverlapsPeriodic(x0, x1, -6f, 16f, LandmarkPeriodMeters) &&
             OverlapsPeriodic(z0, z1, 58f, 12f, LandmarkPeriodMeters)) ||
            OverlapsActiveColdRect(x0, x1, z0, z1, 102.5f, 112.05f, 98f, 108f) ||
            Overlaps(x0, x1, z0, z1,
                FrigorificoHall.xMin, FrigorificoHall.xMax, FrigorificoHall.yMin, FrigorificoHall.yMax) ||
            (FreezerArrival.DreamRoomActive &&
             Overlaps(x0, x1, z0, z1,
                FrigorificoDarkRoom.xMin, FrigorificoDarkRoom.xMax, FrigorificoDarkRoom.yMin, FrigorificoDarkRoom.yMax)) ||
            OverlapsActiveColdRect(x0, x1, z0, z1, 107.5f, 110.3f, 100.7f, 105.3f);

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

        // 4 prateleiras inferiores (gôndola) + 2 níveis superiores (paletes aéreos).
        static readonly float[] LowerShelfLevels = { .155f, .615f, 1.075f, 1.535f };
        static readonly float[] UpperPalletLevels = { 2.27f, 3.34f };

        void AddRackStock(string seed, int n, int r, int side, float x, float z, float yaw)
        {
            // Metade inferior: 3 colunas de fileiras densas de produtos coloridos.
            for (int level = 0; level < LowerShelfLevels.Length; level++)
            for (int column = 0; column < 3; column++)
            {
                uint hash = WorldHash.Of(seed + ":gondola:" + n + ":" + r + ":" + side + ":" + level + ":" + column);
                if (hash % 37u == 0u) continue;
                float localZ = -.66f + column * .66f;
                Vector3 point = Rotate(x, z, yaw, 0f, localZ);
                Cargo cargo;
                if (Theme == 2) cargo = (hash & 1u) == 0u ? Cargo.FileiraBebidas : Cargo.FileiraMercearia;
                else if (Theme == 3) cargo = (hash & 1u) == 0u ? Cargo.FileiraMercearia : Cargo.FileiraHigiene;
                else if (Theme == 1) cargo = (hash & 1u) == 0u ? Cargo.FileiraLimpeza : Cargo.FileiraHigiene;
                else
                {
                    switch ((int)((hash + (uint)level) % 4u))
                    {
                        case 0: cargo = Cargo.FileiraLimpeza; break;
                        case 1: cargo = Cargo.FileiraHigiene; break;
                        case 2: cargo = Cargo.FileiraBebidas; break;
                        default: cargo = Cargo.FileiraMercearia; break;
                    }
                }
                Add(Kind.Carga, point.x, LowerShelfLevels[level] * RackScale, point.z, yaw, (int)cargo, Vector3.one);
            }

            // Metade superior: 2 paletes por nível com caixas de papelão e fardos aéreos.
            for (int level = 0; level < UpperPalletLevels.Length; level++)
            for (int column = 0; column < 2; column++)
            {
                uint hash = WorldHash.Of(seed + ":estoque:" + n + ":" + r + ":" + side + ":" + level + ":" + column);
                if (hash % 29u == 0u) continue;
                float localZ = column == 0 ? -.52f : .52f;
                Vector3 point = Rotate(x, z, yaw, 0f, localZ);
                int pick = (int)(hash % 3u);
                int sub = (int)((hash >> 8) & 1u);
                Cargo cargo;
                if (Theme == 1) cargo = sub == 0 ? Cargo.CaixasGrandes : Cargo.Caixas;
                else if (Theme == 2) cargo = pick == 0 ? Cargo.Garrafoes : (sub == 0 ? Cargo.LatasCola : Cargo.FardosAgua);
                else if (Theme == 3) cargo = pick == 0 ? (sub == 0 ? Cargo.SacosArroz : Cargo.SacosAcucar)
                                                      : (sub == 0 ? Cargo.FardosPapel : Cargo.FardosLimpeza);
                else
                {
                    switch ((int)((hash >> 4) % 5u))
                    {
                        case 0: cargo = Cargo.CaixasGrandes; break;
                        case 1: cargo = sub == 0 ? Cargo.FardosPapel : Cargo.FardosLimpeza; break;
                        case 2: cargo = Cargo.FardosAgua; break;
                        case 3: cargo = sub == 0 ? Cargo.SacosArroz : Cargo.SacosAcucar; break;
                        default: cargo = Cargo.Caixas; break;
                    }
                }
                Add(Kind.Carga, point.x, UpperPalletLevels[level] * RackScale, point.z, yaw, (int)cargo, Vector3.one);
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

        public static bool OnColdRoute(string seed, float x, float z)
        {
            foreach (var lamp in ColdLamps)
            {
                float dx = x - lamp.x, dz = z - lamp.y;
                int slotX = Mathf.RoundToInt(dx / LandmarkPeriodMeters);
                int slotY = Mathf.RoundToInt(dz / LandmarkPeriodMeters);
                if (Mathf.Abs(dx - slotX * LandmarkPeriodMeters) > .01f ||
                    Mathf.Abs(dz - slotY * LandmarkPeriodMeters) > .01f) continue;
                if (IsColdSlotActive(seed, slotX, slotY)) return true;
            }
            return false;
        }

        public bool OnColdRoute(float x, float z) => OnColdRoute(Seed, x, z);

        public static bool InRepeatedRect(Vector2 point, Rect rect)
        {
            float px = Mathf.Repeat(point.x - rect.xMin, LandmarkPeriodMeters);
            float pz = Mathf.Repeat(point.y - rect.yMin, LandmarkPeriodMeters);
            return px <= rect.width && pz <= rect.height;
        }

        static Rect ColdRectForSlot(Rect rect, int slotX, int slotY) => Rect.MinMaxRect(
            rect.xMin + slotX * LandmarkPeriodMeters,
            rect.yMin + ColdFirstShift.z + slotY * LandmarkPeriodMeters,
            rect.xMax + slotX * LandmarkPeriodMeters,
            rect.yMax + ColdFirstShift.z + slotY * LandmarkPeriodMeters);

        static bool SlotIndexNearPoint(Vector2 point, out int slotX, out int slotY)
        {
            Vector2 baseDoor = ColdDoorPosition(0, 0);
            slotX = Mathf.RoundToInt((point.x - baseDoor.x) / LandmarkPeriodMeters);
            slotY = Mathf.RoundToInt((point.y - baseDoor.y) / LandmarkPeriodMeters);
            return true;
        }

        public static bool InColdRoom(string seed, Vector2 point)
        {
            SlotIndexNearPoint(point, out int slotX, out int slotY);
            return IsColdSlotActive(seed, slotX, slotY) &&
                ColdRectForSlot(ColdRoom, slotX, slotY).Contains(point);
        }

        public static bool InLocker(string seed, Vector2 point)
        {
            SlotIndexNearPoint(point, out int slotX, out int slotY);
            return IsColdSlotActive(seed, slotX, slotY) &&
                ColdRectForSlot(Locker, slotX, slotY).Contains(point);
        }

        public static bool InColdRoomOrLocker(string seed, Vector2 point) =>
            InColdRoom(seed, point) || InLocker(seed, point);

        public bool InColdRoom(Vector2 point) => InColdRoom(Seed, point);
        public bool InLocker(Vector2 point) => InLocker(Seed, point);
        public bool InColdRoomOrLocker(Vector2 point) => InColdRoomOrLocker(Seed, point);

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, .0001f));
            return Vector2.Distance(p, a + ab * t);
        }

        public static float DistanceToColdRoute(string seed, Vector2 point)
        {
            SlotIndexNearPoint(point, out int baseX, out int baseY);
            float best = float.MaxValue;
            for (int x = baseX - 1; x <= baseX + 1; x++)
            for (int y = baseY - 1; y <= baseY + 1; y++)
            {
                if (!IsColdSlotActive(seed, x, y)) continue;
                float ox = x * LandmarkPeriodMeters, oz = y * LandmarkPeriodMeters;
                Vector2 a = new Vector2(20f + ox, 96f + oz), b = new Vector2(100f + ox, 96f + oz);
                Vector2 c = new Vector2(100f + ox, 104f + oz);
                best = Mathf.Min(best, DistanceToSegment(point, a, b));
                best = Mathf.Min(best, DistanceToSegment(point, b, c));
            }
            return best;
        }

        public bool NearColdRoute(Vector2 point, float radius)
        {
            SlotIndexNearPoint(point, out int baseX, out int baseY);
            for (int x = baseX - 1; x <= baseX + 1; x++)
            for (int y = baseY - 1; y <= baseY + 1; y++)
            {
                if (!SlotActive(x, y)) continue;
                float ox = x * LandmarkPeriodMeters, oz = y * LandmarkPeriodMeters;
                Vector2 a = new Vector2(20f + ox, 96f + oz), b = new Vector2(100f + ox, 96f + oz);
                Vector2 c = new Vector2(100f + ox, 104f + oz);
                if (DistanceToSegment(point, a, b) <= radius ||
                    DistanceToSegment(point, b, c) <= radius) return true;
            }
            return false;
        }

        public bool InColdDressingReserve(Vector2 point)
        {
            SlotIndexNearPoint(point, out int baseX, out int baseY);
            for (int x = baseX - 1; x <= baseX + 1; x++)
            for (int y = baseY - 1; y <= baseY + 1; y++)
            {
                if (!SlotActive(x, y)) continue;
                float ox = x * LandmarkPeriodMeters, oz = y * LandmarkPeriodMeters;
                var coldBlock = Rect.MinMaxRect(105.8f + ox, 97f + oz, 109.7f + ox, 109f + oz);
                if (coldBlock.Contains(point)) return true;
                var elevator = Rect.MinMaxRect(107.5f + ox, 100.7f + oz, 110.3f + ox, 105.3f + oz);
                if (elevator.Contains(point)) return true;
            }
            return false;
        }

        bool ColdRouteCorridor(float x, float z)
        {
            int slotY = Mathf.RoundToInt((z - ColdRouteZ) / LandmarkPeriodMeters);
            if (Mathf.Abs(z - (ColdRouteZ + slotY * LandmarkPeriodMeters)) > .01f) return false;
            int slotX = Mathf.RoundToInt((x - 60f) / LandmarkPeriodMeters);
            for (int i = slotX - 1; i <= slotX + 1; i++)
            {
                if (!SlotActive(i, slotY)) continue;
                float start = ColdLamps[0].x + i * LandmarkPeriodMeters;
                float end = ColdAisleX + i * LandmarkPeriodMeters;
                if (x >= start && x <= end + 4f) return true;
            }
            return false;
        }

        public static bool InFrigorificoHall(Vector2 point) => FrigorificoHall.Contains(point);
        public static bool IsFrigorificoArea(string seed, Vector2Int sector) =>
            sector == FrigorificoSector || IsColdLandmark(seed, sector);
        public static bool InFrigorificoDarkRoom(Vector2 point) => FrigorificoDarkRoom.Contains(point);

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
                else if (Powered && !ColdRouteCorridor(x, z))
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
            // Leave a 2 cm reveal at the elevator jamb so the wall end faces
            // never share a plane with the cab side walls (no z-fighting).
            Add(Kind.Parede, 107.7f + s.x, 0f, 35.98f + s.z, 0f);
            Add(Kind.Parede, 107.7f + s.x, 0f, 42.02f + s.z, 0f);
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
                case Kind.Carga: hx = 0.35f; hz = 0.3f; break;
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
