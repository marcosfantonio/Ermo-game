using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Mobília determinística das salas. A planta é uma função pura de
    // (seed, anel, posição da sala): o mesmo sítio recebe sempre as mesmas
    // peças, mas o sino troca o anel e, com ele, o arranjo.
    //
    // Moldura local da sala: a porta fica em (0, 0), a sala cresce em +X e o
    // piso está em y = 0. O corredor de entrada (|z| <= 0,75) fica livre na
    // sala grande para o jogador atravessar de frente para o fundo.
    public static class SchoolFurniture
    {
        public const string HolderName = "Mobília";

        public enum Piece { MesaAluno, CadeiraAluno, MesaProfessor, MesaSecretaria }

        public readonly struct Spot
        {
            public readonly Piece Piece;
            public readonly Vector3 Local;
            public readonly float Yaw;
            // Peças tombadas da sala especial. 0 mantém a mobília normal.
            public readonly float Tilt;

            public Spot(Piece piece, Vector3 local, float yaw, float tilt = 0f)
            {
                Piece = piece;
                Local = local;
                Yaw = yaw;
                Tilt = tilt;
            }
        }

        // Limites internos usados pelos testes de planta (faces internas das
        // paredes; a parede da porta tem 30 cm e as demais 25 cm).
        public const float AisleHalf = .75f;
        public const float RoomMinX = .3f;
        public const float RoomMaxX = 7.75f;
        public const float LargeMinZ = -5.75f;
        public const float LargeMaxZ = 1.75f;
        public const float SmallMinZ = -1.75f;
        public const float SmallMaxZ = 1.75f;
        public const float EntryClearX = 2.6f;
        // Face interna da parede do fundo e da lousa (a lousa avança 4 cm).
        // A mesa do professor deixa ProfessorGap livre para o jogador passar
        // entre ela e a parede/lousa.
        public const float BoardFace = 7.70f;
        public const float ProfessorGap = .78f;

        const float RowStart = 1.7f;
        const float RowStep = 1.26f;
        // Chance baixa de uma sala sair totalmente revirada, grande ou pequena.
        const uint MessyPercent = 4u;
        // As peças soltas param antes da lousa para não atravessá-la.
        const float MessyMaxX = 7.45f;
        // Cadeira atrás da carteira: metade da profundidade das duas peças
        // mais uma folga de 6 cm.
        const float ChairBack = .6165f;

        // Mesa do professor normalizada (1,02 x 1,00 x 2,06 m) no fundo e
        // deslocada para o lado da janela, fora do corredor. A folga atrás
        // (0,78 m até a lousa) deixa o jogador passar entre ela e a parede.
        const float ProfessorX = 6.40f;
        const float ProfessorZ = -3f;
        // Secretária de frente para a porta, com a janela da sala B atrás.
        const float SecretariaX = 6.35f;

        static readonly float[] Columns = { -1.3f, -2.4f, -3.5f, -4.6f };
        static readonly float[] SparseColumns = { -1.3f, -2.4f, -3.5f };

        // Salas quase vazias: poucas carteiras soltas, longe do corredor.
        static readonly Vector3[] Scatter =
        {
            new Vector3(2.6f, 0f, -4.4f),
            new Vector3(4.2f, 0f, -3f),
            new Vector3(3.3f, 0f, -1.5f),
        };

        // Extensões no eixo local do modelo (x, z), antes do giro.
        public static Vector2 HalfExtents(Piece piece)
        {
            switch (piece)
            {
                case Piece.MesaAluno: return new Vector2(.422f, .292f);
                case Piece.CadeiraAluno: return new Vector2(.258f, .265f);
                case Piece.MesaProfessor: return new Vector2(.509f, 1.03f);
                default: return new Vector2(.9f, .711f);
            }
        }

        public static uint Hash(string seed, int ring, Vector3 world)
        {
            return WorldHash.Of(seed + ":mobilia:" + ring + ":" +
                                Mathf.RoundToInt(world.x) + ":" +
                                Mathf.RoundToInt(world.z));
        }

        // A sala revirada é decidida pela base do hash, independente da
        // variante de ocupação, para aparecer em ~4% das salas de qualquer
        // tamanho sem engolir as outras plantas.
        public static bool IsMessy(uint hash) => hash % 100u < MessyPercent;

        public static List<Spot> Plan(bool large, uint hash)
        {
            var spots = new List<Spot>(40);
            var rng = new Rng(hash ^ 0x5bd1e995u);
            if (IsMessy(hash))
            {
                Messy(spots, ref rng, large);
                return spots;
            }
            if (!large)
            {
                spots.Add(new Spot(Piece.MesaSecretaria,
                    new Vector3(SecretariaX, 0f, 0f), 180f));
                return spots;
            }

            // O lado de uso da mesa fica em -X no modelo; a sala cresce para
            // +X, então o giro de 180° coloca as gavetas/joelhos para a
            // parede do fundo e o painel para as carteiras.
            spots.Add(new Spot(Piece.MesaProfessor,
                new Vector3(ProfessorX, 0f, ProfessorZ), 180f));

            // Hash separado: a variante bagunçada não muda as proporções das
            // salas cheia/esparsa/quase vazia entre as demais.
            int roll = (int)((hash ^ 0x85ebca6bu) % 100u);
            if (roll < 55)
            {
                // Maioria: sala cheia, 3 ou 4 fileiras de 4 carteiras.
                int rows = 3 + (int)((hash / 100u) % 2u);
                Grid(spots, ref rng, rows, Columns, 4);
            }
            else if (roll < 85)
            {
                // Esparsa: duas fileiras, duas ou três colunas.
                int columns = 2 + (int)((hash / 100u) % 2u);
                Grid(spots, ref rng, 2, SparseColumns, columns);
            }
            else
            {
                // Quase vazia: 0 a 3 conjuntos soltos e tortos.
                int count = (int)((hash / 100u) % 4u);
                for (int i = 0; i < count && i < Scatter.Length; i++)
                {
                    float yaw = 90f + Signed(ref rng) * 12f;
                    var desk = Scatter[i] +
                               new Vector3(Signed(ref rng) * .08f, 0f, Signed(ref rng) * .08f);
                    AddSet(spots, desk, yaw - 90f);
                }
            }
            return spots;
        }

        // Instancia a mobília como filha da sala: gira e descarrega com ela.
        // specialLevel > 0 é a sala bagunçada da Etapa 3 (1 a 3 visitas).
        public static void Populate(Transform room, bool large, Vector3 world, int ring,
                                    SchoolKit kit, string seed, int specialLevel = 0,
                                    List<GameObject> detailObjects = null)
        {
            if (room == null || kit == null) return;
            uint hash = Hash(seed, ring, world);
            var spots = specialLevel > 0
                ? PlanSpecial(specialLevel, hash)
                : Plan(large, hash);
            if (spots.Count == 0) return;

            var holder = new GameObject(HolderName);
            holder.transform.SetParent(room, false);
            detailObjects?.Add(holder);
            foreach (var spot in spots)
            {
                var prefab = Prefab(kit, spot.Piece);
                if (prefab == null) continue;
                var go = Object.Instantiate(prefab, holder.transform);
                go.name = Label(spot.Piece);
                go.transform.localPosition = spot.Local;
                go.transform.localRotation =
                    Quaternion.Euler(0f, spot.Yaw, 0f) * Quaternion.Euler(spot.Tilt, 0f, 0f);
            }
        }

        // Sala especial: a mesma sala grande, mas cada visita aumenta o caos.
        // O quadro e o resto da encenação ficam no SchoolSpecialRoom; aqui a
        // mobília é a base física do estado 1, 2 e 3.
        public static List<Spot> PlanSpecial(int level, uint hash)
        {
            level = Mathf.Clamp(level, 1, 3);
            var spots = new List<Spot>(64);
            var rng = new Rng(hash ^ 0x9e3779b9u);
            float professorYaw = 120f + (rng.Next() % 161u);
            float professorTilt = level >= 3 ? 8f : 0f;
            MessyAdd(spots, Piece.MesaProfessor, ref rng, true, professorYaw,
                     professorTilt, 0f, .25f);

            int sets = level == 1 ? 10 + (int)(rng.Next() % 4u)
                     : level == 2 ? 15 + (int)(rng.Next() % 5u)
                                  : 20 + (int)(rng.Next() % 6u);
            for (int i = 0; i < sets; i++)
            {
                float yaw = (rng.Next() % 3600u) * .1f;
                bool fallen = level >= 2 && rng.Next() % 100u < (level == 2 ? 28u : 52u);
                float tilt = fallen ? 90f : 0f;
                float y = fallen ? .28f : 0f;
                MessyAdd(spots, Piece.MesaAluno, ref rng, true, yaw, tilt, y, fallen ? .22f : 0f);
                float chairYaw = (rng.Next() % 3600u) * .1f;
                bool fallenChair = level >= 2 && rng.Next() % 100u < (level == 2 ? 34u : 60u);
                MessyAdd(spots, Piece.CadeiraAluno, ref rng, true, chairYaw,
                         fallenChair ? 90f : 0f, fallenChair ? .3f : 0f,
                         fallenChair ? .22f : 0f);
            }

            // No terceiro estado algumas carteiras e cadeiras se empilham.
            if (level >= 3)
            {
                for (int i = 0; i < 3; i++)
                {
                    var baseSpot = new Vector3(2.9f + i * .95f, 0f, -4.35f);
                    spots.Add(new Spot(Piece.MesaAluno, baseSpot, 90f + i * 11f));
                    spots.Add(new Spot(Piece.CadeiraAluno,
                        baseSpot + new Vector3(0f, .78f, 0f), 270f - i * 9f, 90f));
                }
            }
            return spots;
        }

        static void Grid(List<Spot> spots, ref Rng rng, int rows, float[] columns, int count)
        {
            for (int row = 0; row < rows; row++)
            {
                float x = RowStart + row * RowStep;
                for (int column = 0; column < count; column++)
                {
                    var jitter = new Vector3(Signed(ref rng) * .03f, 0f, Signed(ref rng) * .03f);
                    AddSet(spots, new Vector3(x, 0f, columns[column]) + jitter,
                           Signed(ref rng) * 1.5f);
                }
            }
        }

        // Carteira e cadeira formam um conjunto: a cadeira fica atrás (lado
        // -X da sala) e o aluno olha para o fundo (+X), onde fica o professor.
        static void AddSet(List<Spot> spots, Vector3 desk, float jitter)
        {
            spots.Add(new Spot(Piece.MesaAluno, desk, 90f + jitter));
            var back = Quaternion.Euler(0f, jitter, 0f) * new Vector3(-ChairBack, 0f, 0f);
            spots.Add(new Spot(Piece.CadeiraAluno, desk + back, 270f + jitter));
        }

        // Sala revirada: a peça principal continua existindo, mas entra torta
        // junto com carteiras e cadeiras soltas. A faixa de entrada (até
        // EntryClearX, no eixo da porta) fica livre para o jogador entrar e
        // sair; no resto da sala as peças podem se sobrepor.
        static void Messy(List<Spot> spots, ref Rng rng, bool large)
        {
            float yaw = large ? 120f + (rng.Next() % 161u) : (rng.Next() % 3600u) * .1f;
            MessyAdd(spots, large ? Piece.MesaProfessor : Piece.MesaSecretaria,
                     ref rng, large, yaw);
            int sets = large ? 10 + (int)(rng.Next() % 5u)
                             : 3 + (int)(rng.Next() % 3u);
            for (int i = 0; i < sets; i++)
            {
                MessyAdd(spots, Piece.MesaAluno, ref rng, large, -1f);
                MessyAdd(spots, Piece.CadeiraAluno, ref rng, large, -1f);
            }
        }

        static void MessyAdd(List<Spot> spots, Piece piece, ref Rng rng, bool large, float yaw,
                             float tilt = 0f, float y = 0f, float margin = 0f)
        {
            if (yaw < 0f) yaw = (rng.Next() % 3600u) * .1f;
            var half = HalfExtents(piece);
            float rad = yaw * Mathf.Deg2Rad;
            float ex = half.x * Mathf.Abs(Mathf.Cos(rad)) + half.y * Mathf.Abs(Mathf.Sin(rad)) + margin;
            float ez = half.x * Mathf.Abs(Mathf.Sin(rad)) + half.y * Mathf.Abs(Mathf.Cos(rad)) + margin;
            float minX = RoomMinX + ex;
            float maxX = MessyMaxX - ex;
            float minZ = (large ? LargeMinZ : SmallMinZ) + ez;
            float maxZ = (large ? LargeMaxZ : SmallMaxZ) - ez;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, Unit(ref rng));
                float z = Mathf.Lerp(minZ, maxZ, Unit(ref rng));
                // Entrada livre: nada invade o corredor da porta até 2,6 m.
                if (x - ex < EntryClearX && Mathf.Abs(z) < AisleHalf + ez) continue;
                spots.Add(new Spot(piece, new Vector3(x, y, z), yaw, tilt));
                return;
            }
            // Reserva determinística: sempre além da faixa de entrada.
            float fx = Mathf.Min(maxX, Mathf.Max(minX, EntryClearX + ex + .15f));
            float fz = Mathf.Clamp(-(AisleHalf + ez + .05f), minZ, maxZ);
            spots.Add(new Spot(piece, new Vector3(fx, y, fz), yaw, tilt));
        }

        static float Unit(ref Rng rng) => (rng.Next() % 10001u) / 10000f;

        static GameObject Prefab(SchoolKit kit, Piece piece)
        {
            switch (piece)
            {
                case Piece.MesaAluno: return kit.mesaAluno;
                case Piece.CadeiraAluno: return kit.cadeiraAluno;
                case Piece.MesaProfessor: return kit.mesaProfessor;
                default: return kit.mesaSecretaria;
            }
        }

        static string Label(Piece piece)
        {
            switch (piece)
            {
                case Piece.MesaAluno: return "Mesa aluno";
                case Piece.CadeiraAluno: return "Cadeira aluno";
                case Piece.MesaProfessor: return "Mesa professor";
                default: return "Mesa secretária";
            }
        }

        static float Signed(ref Rng rng) => (rng.Next() % 2001u) / 1000f - 1f;

        struct Rng
        {
            uint state;

            public Rng(uint seed) { state = seed == 0u ? 0x9e3779b9u : seed; }

            public uint Next()
            {
                state = state * 1664525u + 1013904223u;
                return state;
            }
        }
    }
}
