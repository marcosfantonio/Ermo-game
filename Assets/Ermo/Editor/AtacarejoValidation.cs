using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Ermo.Editor
{
    public static class AtacarejoValidation
    {
        [MenuItem("Ermo/Validate Atacarejo Layout")]
        public static void Validate()
        {
            var a = new AtacarejoLayout("ermo-001", Vector2Int.zero);
            var b = new AtacarejoLayout("ermo-001", Vector2Int.zero);
            Require(a.Items.Count == b.Items.Count && a.Theme == b.Theme, "O setor (0,0) mudou com a mesma seed.");
            for (int i = 0; i < a.Items.Count; i++)
                Require(a.Items[i].World == b.Items[i].World && a.Items[i].Kind == b.Items[i].Kind && a.Items[i].Yaw == b.Items[i].Yaw,
                    "A planta do vestíbulo não é determinística.");
            Require(a.Clearance(new Vector2(AtacarejoLayout.Spawn.x, AtacarejoLayout.Spawn.z)) > .8f,
                "O spawn está a menos de 0,8 m de um sólido.");
            Require(a.Clearance(new Vector2(4f, 10f)) > 2f, "O centro do corredor não deixa o raio de 0,28 m passar.");
            Require(a.Clearance(new Vector2(4f, 0f)) > 2f, "A travessia em z = 0 está ocupada.");
            Require(Count(a, AtacarejoLayout.Kind.Portal) == 1, "O vestíbulo não tem o portal.");
            Require(Count(a, AtacarejoLayout.Kind.CaixaAtendimento) == 3, "O vestíbulo não tem as três caixas.");

            var spawn = new Vector2(AtacarejoLayout.Spawn.x, AtacarejoLayout.Spawn.z);
            Require(AtacarejoLayout.TryNearestColdRoom("ermo-001", spawn, 30, out int slotX, out int slotY, out _),
                "Nenhuma câmara 13 ativa encontrada para a seed padrão.");
            var coldSector = AtacarejoLayout.ColdSectorForSlot(slotX, slotY);
            var cold = new AtacarejoLayout("ermo-001", coldSector);
            var exit = new AtacarejoLayout("ermo-001", AtacarejoLayout.ExitSector);
            Require(cold.HasColdRoom && Count(cold, AtacarejoLayout.Kind.PortaCamara) == 1 &&
                Count(cold, AtacarejoLayout.Kind.PlacaSetor) == 1,
                "O Setor 13 ativo perdeu a câmara.");
            var nearLattice = new AtacarejoLayout("ermo-001", new Vector2Int(3, 3));
            Require(!nearLattice.HasColdRoom && Count(nearLattice, AtacarejoLayout.Kind.PortaCamara) == 0,
                "A câmara 13 não pode nascer antes de 800 m das chegadas.");
            Require(Count(exit, AtacarejoLayout.Kind.PortaSaida) == 1, "A saída não está no setor (0,2).");
            Require(Count(cold, AtacarejoLayout.Kind.PortaFundo) == 0 && Count(cold, AtacarejoLayout.Kind.PortaFrigorifico) == 0,
                "A câmara 13 não deve mais ter a porta de fundo nem a porta do frigorífico.");
            Require(Count(a, AtacarejoLayout.Kind.PortaCamara) == 0 && Count(a, AtacarejoLayout.Kind.PortaSaida) == 0,
                "Câmara ou saída vazou para o vestíbulo.");
            Require(PassageChance.Chance(799f, AtacarejoLayout.LandmarkPeriodMeters) <= 0f &&
                PassageChance.Chance(800f, AtacarejoLayout.LandmarkPeriodMeters) > 0f,
                "A distância mínima da câmara 13 saiu de 800 m.");
            Require(Mathf.Approximately(PassageChance.Chance(2400f, AtacarejoLayout.LandmarkPeriodMeters), 1f),
                "A câmara 13 não garante 100% em 2400 m.");
            Vector2 activeLamp = new Vector2(20f + slotX * AtacarejoLayout.LandmarkPeriodMeters,
                96f + slotY * AtacarejoLayout.LandmarkPeriodMeters);
            Require(AtacarejoLayout.OnColdRoute("ermo-001", activeLamp.x, activeLamp.y),
                "A rota fria não nasceu na câmara 13 ativa.");
            Require(!AtacarejoLayout.OnColdRoute("ermo-001", 20f, 96f),
                "A rota fria não deveria existir no slot inativo perto do spawn.");

            var east = new AtacarejoLayout("ermo-001", Vector2Int.right);
            var north = new AtacarejoLayout("ermo-001", Vector2Int.up);
            Require(Shared(a, east).Count == 0, "Gôndola duplicada na emenda (0,0)–(1,0).");
            Require(Shared(a, north).Count == 0, "Gôndola duplicada na emenda (0,0)–(0,1).");
            Require(AtacarejoLayout.IsCrossAisle(0f) && AtacarejoLayout.IsCrossAisle(32f) && !AtacarejoLayout.IsCrossAisle(8f),
                "A faixa da travessia mudou.");
            Require(AtacarejoLayout.SectorOf(15.9f, 0f) == Vector2Int.zero && AtacarejoLayout.SectorOf(16f, 0f) == Vector2Int.right,
                "A fronteira x = 16 não tem um dono só.");
            bool themeChanged = false;
            for (int i = 0; i < 12; i++)
                themeChanged |= new AtacarejoLayout("atacarejo-" + i, new Vector2Int(2, 2)).Theme != a.Theme;
            Require(themeChanged, "O miolo não muda com a seed.");
            var again = new AtacarejoLayout("atacarejo-7", new Vector2Int(-3, 4));
            var repeat = new AtacarejoLayout("atacarejo-7", new Vector2Int(-3, 4));
            Require(again.Items.Count == repeat.Items.Count, "Setor negativo mudou ao ser refeito.");
            ValidateRoutes("ermo-001", slotX, slotY);
            if (AtacarejoLayout.TryNearestColdRoom("atacarejo-7", spawn, 30, out int sx2, out int sy2, out _))
                ValidateRoutes("atacarejo-7", sx2, sy2);
            Debug.Log("ERMO ATACAREJO LAYOUT PASSED: vestíbulo, Setor 13 ativo, elevador especial, saída, spawn, travessia, emenda, luzes e rotas.");
        }

        // Batch entry: Unity.exe -batchmode -executeMethod Ermo.Editor.AtacarejoValidation.ValidateBatch
        public static void ValidateBatch()
        {
            int code = 0;
            try { Validate(); }
            catch (System.Exception e) { Debug.LogError("ERMO ATACAREJO LAYOUT FAILED: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // The walks the playable level depends on, checked against every solid
        // of every sector they cross, with the player capsule radius and margin.
        public static readonly Vector2[] ExitWalk =
        {
            new Vector2(0f, -8f), new Vector2(1.8f, -8f), new Vector2(1.8f, -2f), new Vector2(4f, -2f), new Vector2(4f, 61.3f)
        };
        // Template-space walk for the room at slot (0,0): route at z=96 and
        // room lane at z=103. Shifted by the active slot offset below.
        public static readonly Vector2[] ColdWalk =
        {
            new Vector2(20f, 96f), new Vector2(100f, 96f), new Vector2(100f, 103f),
            new Vector2(104.6f, 103.6f), new Vector2(105.8f, 103f), new Vector2(106.7f, 103f)
        };

        static void ValidateRoutes(string seed, int coldSlotX, int coldSlotY)
        {
            var cache = new Dictionary<Vector2Int, AtacarejoLayout>();
            AtacarejoLayout Plan(Vector2Int cell)
            {
                if (!cache.TryGetValue(cell, out var plan)) cache[cell] = plan = new AtacarejoLayout(seed, cell);
                return plan;
            }
            float Clear(Vector2 p, bool ignoreDoor)
            {
                var home = AtacarejoLayout.SectorOf(p.x, p.y);
                float best = 99f;
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    best = Mathf.Min(best, Plan(home + new Vector2Int(x, z)).Clearance(p, ignoreDoor));
                return best;
            }
            void Walk(Vector2[] points, bool ignoreDoor, string name)
            {
                for (int i = 0; i + 1 < points.Length; i++)
                {
                    float length = Vector2.Distance(points[i], points[i + 1]);
                    for (float d = 0f; d <= length; d += .25f)
                    {
                        var p = Vector2.Lerp(points[i], points[i + 1], d / Mathf.Max(length, .001f));
                        float c = Clear(p, ignoreDoor);
                        Require(c > .36f, $"{name} ({seed}) bloqueado em {p}: folga {c:0.00} m para a cápsula de 0,28 m.");
                    }
                }
            }
            Walk(ExitWalk, false, "Caminho até a saída");

            float ox = coldSlotX * AtacarejoLayout.LandmarkPeriodMeters;
            float oz = coldSlotY * AtacarejoLayout.LandmarkPeriodMeters;
            if (Plan(AtacarejoLayout.ColdSectorForSlot(coldSlotX, coldSlotY)).HasColdRoom)
            {
                var coldWalk = new Vector2[ColdWalk.Length];
                for (int i = 0; i < ColdWalk.Length; i++)
                    coldWalk[i] = ColdWalk[i] + new Vector2(ox, oz);
                Walk(coldWalk, true, "Caminho até a câmara 13");
                var coldDoor = new Vector2(AtacarejoLayout.ColdDoor.x + ox,
                    AtacarejoLayout.ColdDoor.z + AtacarejoLayout.ColdFirstShift.z + oz);
                var elevatorGap = new Vector2(AtacarejoLayout.NextDoor.x + ox,
                    AtacarejoLayout.NextDoor.z + AtacarejoLayout.ColdFirstShift.z + oz);
                Require(Clear(coldDoor, false) < .05f, "A porta da câmara não fecha o vão.");
                Require(Clear(elevatorGap, false) > .8f, "O vão de 2 m do elevador especial está obstruído.");
                Require(Clear(new Vector2(elevatorGap.x, elevatorGap.y + 1.08f), false) < .15f,
                    "As paredes do fundo da câmara não fecham as laterais do elevador especial.");
                Vector2[] coldLamps =
                {
                    new Vector2(20f, 96f), new Vector2(36f, 96f), new Vector2(52f, 96f),
                    new Vector2(68f, 96f), new Vector2(84f, 96f), new Vector2(100f, 96f), new Vector2(100f, 104f)
                };
                foreach (var lamp in coldLamps)
                {
                    var lampPoint = lamp + new Vector2(ox, oz);
                    var plan = Plan(AtacarejoLayout.SectorOf(lampPoint.x, lampPoint.y));
                    bool lit = false;
                    foreach (var item in plan.Items)
                        lit |= item.Kind == AtacarejoLayout.Kind.Luminaria &&
                            item.Variant == (int)AtacarejoLayout.Lamp.Cold &&
                            Mathf.Abs(item.World.x - lampPoint.x) < .01f &&
                            Mathf.Abs(item.World.z - lampPoint.y) < .01f;
                    Require(lit, $"Falta luz fria da rota em {lampPoint}.");
                }
            }

            int exits = 0, plates = 0;
            for (int x = -1; x <= 3; x++)
            for (int z = -1; z <= 3; z++)
            {
                var plan = Plan(new Vector2Int(x, z));
                foreach (var item in plan.Items)
                {
                    if (item.Kind == AtacarejoLayout.Kind.PortaSaida) exits++;
                    if (item.Kind == AtacarejoLayout.Kind.PlacaSaida) plates++;
                    if (item.Kind != AtacarejoLayout.Kind.Luminaria) continue;
                    var lamp = (AtacarejoLayout.Lamp)item.Variant;
                    if (lamp == AtacarejoLayout.Lamp.Cold) { }
                    bool vestibule = plan.Sector == Vector2Int.zero && Mathf.Abs(item.World.x) < .01f && Mathf.Abs(item.World.z + 6f) < .01f;
                    bool exitLamp = lamp == AtacarejoLayout.Lamp.Exit;
                    if (lamp != AtacarejoLayout.Lamp.Cold)
                        Require(vestibule || exitLamp || AtacarejoLayout.OnPath(item.World.x, item.World.z),
                            $"Luz acesa fora da fileira da saída em {item.World}.");
                }
            }
            Require(exits == 1 && plates == 1, $"A saída deveria ser uma porta com uma placa: {exits} portas, {plates} placas.");
            for (float z = AtacarejoLayout.PathStartZ; z <= AtacarejoLayout.PathEndZ; z += 8f)
            {
                var plan = Plan(AtacarejoLayout.SectorOf(AtacarejoLayout.PathX, z));
                bool lit = false;
                foreach (var item in plan.Items)
                    lit |= item.Kind == AtacarejoLayout.Kind.Luminaria && Mathf.Abs(item.World.x - AtacarejoLayout.PathX) < .01f &&
                           Mathf.Abs(item.World.z - z) < .01f;
                Require(lit, $"Falta luz acesa na fileira em z = {z}.");
            }
        }

        static int Count(AtacarejoLayout layout, AtacarejoLayout.Kind kind)
        {
            int count = 0;
            foreach (var item in layout.Items) if (item.Kind == kind) count++;
            return count;
        }

        static List<Vector2> Shared(AtacarejoLayout left, AtacarejoLayout right)
        {
            var hits = new List<Vector2>();
            foreach (var a in left.Items)
            {
                if (a.Kind != AtacarejoLayout.Kind.Gondola && a.Kind != AtacarejoLayout.Kind.Piso) continue;
                foreach (var b in right.Items)
                    if (b.Kind == a.Kind && (a.World - b.World).sqrMagnitude < .01f)
                        hits.Add(new Vector2(a.World.x, a.World.z));
            }
            return hits;
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new System.InvalidOperationException(message);
        }
    }
}
