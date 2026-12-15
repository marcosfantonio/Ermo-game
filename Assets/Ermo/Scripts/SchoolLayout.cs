using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Deterministic plan of one 24 m chunk. The corridor grid is global:
    // corridor lines every 12 m, crossings where they meet. The 8 x 8 m blocks
    // between them hold rooms (Etapa 2): a large room, two half rooms or a
    // closed block. Everything is a pure function of (seed, ring, block), so
    // neighbours always agree and a bell can shuffle the rooms by changing the
    // ring.
    public sealed class SchoolLayout
    {
        public const float Tile = 4f;
        public const int TilesPerModule = 3;
        public const int TilesPerChunk = 6;
        public const int HalfTiles = TilesPerChunk / 2;
        public const float ModuleSize = Tile * TilesPerModule; // 12 m
        public const float BlockSize = 8f;
        public const float ChunkSize = Tile * TilesPerChunk;   // 24 m
        public const float HalfChunk = ChunkSize * .5f;        // 12 m

        // Spawn in the middle of a corridor tile, looking down the corridor.
        public static readonly Vector3 Spawn = new Vector3(0f, .1f, 4f);
        public const float SpawnYaw = 0f;

        public enum Kind { CorredorZ, CorredorX, Cruzamento }
        public enum Style { A = 0, B = 1, C = 2 }

        public readonly struct Item
        {
            public readonly Kind Kind;
            public readonly Style Style;
            public readonly Vector3 World;
            public readonly int Yaw;
            public readonly bool Door;
            // Porta da sala bagunçada: recebe luz fria e guia as lâmpadas.
            public readonly bool Special;
            public Item(Kind kind, Style style, Vector3 world, int yaw,
                        bool door = false, bool special = false)
            {
                Kind = kind; Style = style; World = world; Yaw = yaw;
                Door = door; Special = special;
            }
        }

        // Pivot = centro da porta, no piso. A sala se estende a partir daí.
        public readonly struct Room
        {
            public readonly bool Large;
            public readonly Vector3 World;
            public readonly int Yaw;
            // Sala especial da Etapa 3; Visit é 1, 2 ou 3. Marlon é o
            // laboratório de jogos do atalho digitado.
            public readonly bool Special;
            public readonly int Visit;
            public readonly bool Marlon;
            public Room(bool large, Vector3 world, int yaw, bool special = false, int visit = 0,
                        bool marlon = false)
            {
                Large = large; World = world; Yaw = yaw;
                Special = special; Visit = visit; Marlon = marlon;
            }
        }

        // Plano da sala bagunçada ativa. Fica em coordenadas da planta e é
        // passado para todos os chunks: o chunk do bloco cria a sala, o chunk
        // do tile de corredor cria a porta. Pode haver dois chunks pinados.
        public readonly struct SpecialPlan
        {
            public readonly bool Active;
            public readonly int BlockX;
            public readonly int BlockZ;
            public readonly int Side;
            public readonly int Visit;
            public readonly Vector3 Door;
            public readonly int Yaw;
            public readonly int CorridorYaw;
            public readonly bool Marlon;

            public SpecialPlan(bool active, int blockX, int blockZ, int side, int visit,
                               Vector3 door, int yaw, int corridorYaw, bool marlon = false)
            {
                Active = active;
                BlockX = blockX; BlockZ = blockZ; Side = side; Visit = visit;
                Door = door; Yaw = yaw; CorridorYaw = corridorYaw;
                Marlon = marlon;
            }
        }

        public readonly struct Bell
        {
            public readonly Vector3 World;
            public readonly int Yaw;
            public Bell(Vector3 world, int yaw) { World = world; Yaw = yaw; }
        }

        public Vector2Int Chunk { get; }
        public Vector3 Origin { get; }
        public Style Selection { get; }
        public int Ring { get; }
        public List<Item> Items { get; } = new List<Item>();
        public List<Room> Rooms { get; } = new List<Room>();
        public List<Bell> Bells { get; } = new List<Bell>();

        public SchoolLayout(string seed, Vector2Int chunk, Style style, int ring = 0,
                            SpecialPlan special = default)
        {
            Chunk = chunk;
            Selection = style;
            Ring = ring;
            Origin = ChunkOrigin(chunk);
            var corridors = new List<(int cx, int cz, Kind kind, int yaw)>();
            int firstX = chunk.x * TilesPerChunk - HalfTiles;
            int firstZ = chunk.y * TilesPerChunk - HalfTiles;
            for (int ix = 0; ix < TilesPerChunk; ix++)
            for (int iz = 0; iz < TilesPerChunk; iz++)
            {
                int cx = firstX + ix, cz = firstZ + iz;
                int modX = Mod(cx, TilesPerModule), modZ = Mod(cz, TilesPerModule);
                Kind kind;
                int yaw;
                if (modX == 0 && modZ == 0) { kind = Kind.Cruzamento; yaw = 0; }
                else if (modX == 0) { kind = Kind.CorredorZ; yaw = 0; }
                else if (modZ == 0) { kind = Kind.CorredorX; yaw = 90; }
                else continue;
                corridors.Add((cx, cz, kind, yaw));
                if (kind == Kind.Cruzamento && WorldHash.Of(seed + "/escola/sino/" + cx + "," + cz) % 4u == 0)
                    Bells.Add(new Bell(new Vector3(cx * Tile + 1.5f, 2.55f, cz * Tile - 1.75f), 180));
            }

            // Portas: uma por tile de corredor, no máximo. A paridade do bloco
            // com o anel decide de qual lado do corredor a porta pode existir;
            // dois blocos opostos nunca pedem a mesma parede do mesmo tile.
            var doors = new Dictionary<Vector2Int, int>();
            var rooms = new List<Room>();
            var reserved = new HashSet<Vector2Int>();
            Vector2Int specialDoorCell = default;
            bool specialDoorHere = false;
            if (special.Active)
            {
                float bx0 = 2f + ModuleSize * special.BlockX;
                float bz0 = 2f + ModuleSize * special.BlockZ;
                if (ChunkOf(bx0 + BlockSize * .5f, bz0 + BlockSize * .5f) == Chunk)
                    rooms.Add(new Room(true, special.Door, special.Yaw, true, special.Visit,
                                       special.Marlon));

                specialDoorCell = DoorCell(special.Door, special.Yaw);
                // Todos os chunks precisam saber que este tile está reservado,
                // senão um bloco vizinho na emenda criaria uma sala sem porta.
                // Reservar os quatro lados também impede que um bloco oposto
                // abra uma segunda porta para dentro da sala especial.
                for (int side = 0; side < 4; side++)
                {
                    Vector3 sideDoor = BlockDoor(special.BlockX, special.BlockZ, side,
                                                out int sideYaw, out _);
                    reserved.Add(DoorCell(sideDoor, sideYaw));
                }
                if (ChunkOf(specialDoorCell.x * Tile, specialDoorCell.y * Tile) == Chunk)
                {
                    specialDoorHere = true;
                    if (!doors.ContainsKey(specialDoorCell))
                        doors.Add(specialDoorCell, special.CorridorYaw);
                }
            }

            int range = 4;
            for (int bx = Mathf.FloorToInt((Origin.x - HalfChunk) / ModuleSize) - range;
                 bx <= Mathf.CeilToInt((Origin.x + HalfChunk) / ModuleSize) + range; bx++)
            for (int bz = Mathf.FloorToInt((Origin.z - HalfChunk) / ModuleSize) - range;
                 bz <= Mathf.CeilToInt((Origin.z + HalfChunk) / ModuleSize) + range; bz++)
            {
                // O bloco especial substitui inteiro qualquer sala normal.
                if (special.Active && bx == special.BlockX && bz == special.BlockZ) continue;
                float x0 = 2f + ModuleSize * bx;
                float z0 = 2f + ModuleSize * bz;
                bool owner = ChunkOf(x0 + BlockSize * .5f, z0 + BlockSize * .5f) == Chunk;
                uint hash = WorldHash.Of(seed + "/escola/bloco/" + bx + "," + bz + "/" + ring);
                // Blocos pares abrem portas nas laterais leste/oeste; ímpares,
                // nas laterais norte/sul.
                bool eastWest = Mod(bx + bz + ring, 2) == 0;
                int roll = (int)(hash % 100u);
                if (roll < 45)
                {
                    int pick = (int)((hash / 100u) % 2u);
                    int side = eastWest ? (pick == 0 ? 0 : 1) : (pick == 0 ? 2 : 3);
                    AddRoom(rooms, doors, owner, true, x0, z0, side, 0, reserved);
                }
                else if (roll < 70)
                {
                    int strip = (int)((hash / 1000u) % 2u);
                    if (eastWest)
                    {
                        AddRoom(rooms, doors, owner, false, x0, z0, 0, strip == 0 ? 2 : 6, reserved);
                        AddRoom(rooms, doors, owner, false, x0, z0, 1, strip == 0 ? 6 : 2, reserved);
                    }
                    else
                    {
                        AddRoom(rooms, doors, owner, false, x0, z0, 2, strip == 0 ? 2 : 6, reserved);
                        AddRoom(rooms, doors, owner, false, x0, z0, 3, strip == 0 ? 6 : 2, reserved);
                    }
                }
            }

            foreach (var corridor in corridors)
            {
                var cell = new Vector2Int(corridor.cx, corridor.cz);
                bool door = doors.TryGetValue(cell, out int doorYaw);
                bool specialDoor = specialDoorHere && cell == specialDoorCell;
                Items.Add(new Item(corridor.kind, style,
                    new Vector3(corridor.cx * Tile, 0f, corridor.cz * Tile),
                    door ? doorYaw : corridor.yaw, door, specialDoor));
            }
            Rooms.AddRange(rooms);
        }

        // side: 0 oeste, 1 leste, 2 sul, 3 norte. Em salas pequenas, offset é
        // a posição da porta dentro do bloco (2 ou 6 m).
        static void AddRoom(List<Room> rooms, Dictionary<Vector2Int, int> doors, bool owner,
                            bool large, float x0, float z0, int side, int offset,
                            HashSet<Vector2Int> reserved = null)
        {
            Vector3 door;
            int yaw, corridorYaw;
            switch (side)
            {
                case 0:
                    door = new Vector3(x0, 0f, z0 + (large ? 6f : offset));
                    yaw = 0; corridorYaw = 0; break;
                case 1:
                    door = new Vector3(x0 + BlockSize, 0f, z0 + (large ? 2f : offset));
                    yaw = 180; corridorYaw = 180; break;
                case 2:
                    door = new Vector3(x0 + (large ? 2f : offset), 0f, z0);
                    yaw = 270; corridorYaw = 270; break;
                default:
                    door = new Vector3(x0 + (large ? 6f : offset), 0f, z0 + BlockSize);
                    yaw = 90; corridorYaw = 90; break;
            }
            var cell = DoorCell(door, yaw);
            // A porta especial tem prioridade: uma sala normal que cairia no
            // mesmo tile simplesmente não existe neste anel.
            if (reserved != null && reserved.Contains(cell)) return;
            if (doors.ContainsKey(cell)) return;
            if (owner) rooms.Add(new Room(large, door, yaw));
            doors.Add(cell, corridorYaw);
        }

        // Porta de uma sala grande num bloco. Usada pelo SchoolWorld para
        // escolher onde a sala bagunçada vai nascer e pelos testes.
        public static Vector3 BlockDoor(int blockX, int blockZ, int side,
                                        out int yaw, out int corridorYaw)
        {
            float x0 = 2f + ModuleSize * blockX;
            float z0 = 2f + ModuleSize * blockZ;
            switch (side)
            {
                case 0:
                    yaw = 0; corridorYaw = 0;
                    return new Vector3(x0, 0f, z0 + 6f);
                case 1:
                    yaw = 180; corridorYaw = 180;
                    return new Vector3(x0 + BlockSize, 0f, z0 + 2f);
                case 2:
                    yaw = 270; corridorYaw = 270;
                    return new Vector3(x0 + 2f, 0f, z0);
                default:
                    yaw = 90; corridorYaw = 90;
                    return new Vector3(x0 + 6f, 0f, z0 + BlockSize);
            }
        }

        public static Vector2Int ChunkOfBlock(int blockX, int blockZ)
        {
            float x0 = 2f + ModuleSize * blockX;
            float z0 = 2f + ModuleSize * blockZ;
            return ChunkOf(x0 + BlockSize * .5f, z0 + BlockSize * .5f);
        }

        // Tile de corredor que atende a porta de uma sala. A porta fica na
        // borda do bloco; o tile está 2 m à frente, na direção do corredor.
        public static Vector2Int DoorCell(Vector3 door, int yaw)
        {
            switch (yaw)
            {
                case 0: return CellOf(door.x - 2f, door.z);
                case 180: return CellOf(door.x + 2f, door.z);
                case 270: return CellOf(door.x, door.z - 2f);
                default: return CellOf(door.x, door.z + 2f);
            }
        }

        public static Vector3 DoorAnchor(Vector3 door, int yaw)
        {
            switch (yaw)
            {
                case 0: return new Vector3(door.x - 2f, 0f, door.z);
                case 180: return new Vector3(door.x + 2f, 0f, door.z);
                case 270: return new Vector3(door.x, 0f, door.z - 2f);
                default: return new Vector3(door.x, 0f, door.z + 2f);
            }
        }

        // Pure rule: true where a corridor or a crossing exists, anywhere in
        // the infinite grid. Used by the validations and by the seams.
        // Distância até o eixo do corredor mais próximo (as linhas ficam a
        // cada 12 m, em x = 12k e z = 12k). A parede interna do corredor está
        // a 1,5 m do eixo.
        public static float DistanceToCorridorAxis(float x, float z)
        {
            float half = ModuleSize * .5f;
            float dx = Mathf.Abs(Mathf.Repeat(x + half, ModuleSize) - half);
            float dz = Mathf.Abs(Mathf.Repeat(z + half, ModuleSize) - half);
            return Mathf.Min(dx, dz);
        }

        // Regra do sino: o jogador precisa estar no miolo de um corredor.
        // Salas e vãos de porta ficam fora dessa faixa; como o corredor não
        // muda com o anel, o piso debaixo dele continua lá.
        public static bool IsCorridorInterior(Vector3 point, float margin = .3f) =>
            DistanceToCorridorAxis(point.x, point.z) <= 1.5f - margin;

        public static bool IsOpen(int cx, int cz) =>
            Mod(cx, TilesPerModule) == 0 || Mod(cz, TilesPerModule) == 0;

        public static bool IsCrossing(int cx, int cz) =>
            Mod(cx, TilesPerModule) == 0 && Mod(cz, TilesPerModule) == 0;

        public static Vector2Int ChunkOf(float x, float z) => new Vector2Int(
            Mathf.FloorToInt((x + HalfChunk) / ChunkSize),
            Mathf.FloorToInt((z + HalfChunk) / ChunkSize));

        public static Vector2Int CellOf(float x, float z) => new Vector2Int(
            Mathf.RoundToInt(x / Tile), Mathf.RoundToInt(z / Tile));

        public static Vector3 ChunkOrigin(Vector2Int chunk) =>
            new Vector3(chunk.x * ChunkSize, 0f, chunk.y * ChunkSize);

        public static Style StyleOf(string seed) =>
            (Style)(WorldHash.Of(seed + "/escola/estilo") % 3u);

        // Intervalo do sino: 60 a 90 s, determinístico por toque.
        public static float BellInterval(string seed, int ring) =>
            60f + WorldHash.Of(seed + "/escola/intervalo/" + ring) % 31u;

        public static int Mod(int value, int modulus) => ((value % modulus) + modulus) % modulus;

        // Distância livre até a parede lateral do corredor que contém o ponto.
        // Só o tile que de fato contém o ponto conta (|lx| <= 1,5 dentro do
        // corredor, |lz| <= 2 ao longo dele); os outros corredores paralelos
        // não são paredes deste. Num cruzamento o ponto é aberto (99).
        public float Clearance(Vector2 point)
        {
            float best = 99f;
            foreach (var item in Items)
            {
                if (item.Kind == Kind.Cruzamento) continue;
                float dx = point.x - item.World.x, dz = point.y - item.World.z;
                float rad = item.Yaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(-rad), s = Mathf.Sin(-rad);
                float lx = dx * c + dz * s, lz = -dx * s + dz * c;
                if (Mathf.Abs(lx) > 1.5f || Mathf.Abs(lz) > 2f) continue;
                best = Mathf.Min(best, 1.5f - Mathf.Abs(lx));
            }
            return best;
        }
    }
}
