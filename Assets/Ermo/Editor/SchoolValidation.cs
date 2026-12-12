using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ermo.Editor
{
    public static class SchoolValidation
    {
        const string KitAssetPath = "Assets/Ermo/Settings/SchoolKit.asset";

        [MenuItem("Ermo/Validate School Layout")]
        public static void Validate()
        {
            var problems = new List<string>();
            CheckPlan(problems);
            CheckSceneRegistered(problems);
            CheckMeshes(problems);
            CheckRooms(problems);
            CheckDetails(problems);
            CheckMobilia(problems);
            CheckFurniturePlan(problems);
            CheckSpecial(problems);
            if (problems.Count > 0) throw new System.InvalidOperationException(string.Join("\n", problems));
            Debug.Log("ERMO ESCOLA LAYOUT PASSED: grade 12 m determinística, corredores contínuos, spawn livre.");
        }

        // Batch entry: Unity -batchmode -executeMethod Ermo.Editor.SchoolValidation.Batch
        public static void Batch()
        {
            int code = 0;
            try
            {
                var problems = new List<string>();
                CheckPlan(problems);
                CheckSceneRegistered(problems);
                CheckMeshes(problems);
                CheckRooms(problems);
                CheckDetails(problems);
                CheckMobilia(problems);
                CheckFurniturePlan(problems);
                CheckSpecial(problems);
                CheckPrefabs(problems);
                if (problems.Count > 0) throw new System.InvalidOperationException(string.Join("\n", problems));
                Debug.Log("ERMO ESCOLA CHECKS PASSED.");
            }
            catch (System.Exception e) { Debug.LogError("ESCOLA CHECKS FAILED: " + e); code = 1; }
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        // A cena tem que estar no build settings, senão o atalho 4 (e o
        // PhaseTransition) não consegue carregá-la em Play Mode.
        static void CheckSceneRegistered(List<string> problems)
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SchoolWorld.ScenePath);
            Require(scene != null, "Assets/Ermo/Scenes/Escola.unity não existe.", problems);
            bool registered = false;
            foreach (var entry in EditorBuildSettings.scenes)
                if (entry.path == SchoolWorld.ScenePath && entry.enabled) registered = true;
            Require(registered, "Escola.unity não está habilitada no EditorBuildSettings.", problems);
        }

        // As caixas dos modelos originais são de dentro para fora. O exportador
        // inverte as faces; aqui o volume assinado e os triângulos do piso
        // garantem que a correção não se perdeu no FBX nem na importação.
        static void CheckMeshes(List<string> problems)
        {
            var files = new[]
            {
                "corredor_A", "corredor_A_porta", "corredor_B", "corredor_B_porta",
                "corredor_C", "corredor_C_porta", "cruzamento_A", "cruzamento_B",
                "cruzamento_C", "sala_A", "sala_B", "porta", "marco_sala", "batente", "sino"
            };
            foreach (var file in files)
            {
                Mesh mesh = null;
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(
                             "Assets/Ermo/Modelos/Escola/" + file + ".fbx"))
                    if (asset is Mesh found) { mesh = found; break; }
                if (mesh == null) { problems.Add("Malha ausente: " + file + ".fbx"); continue; }

                float volume = SignedVolume(mesh);
                Require(volume > 0f, $"{file}: malha de dentro para fora (volume {volume:F2}).", problems);

                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                int up = 0, down = 0;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    Vector3 a = vertices[triangles[i]];
                    Vector3 b = vertices[triangles[i + 1]];
                    Vector3 c = vertices[triangles[i + 2]];
                    Vector3 normal = Vector3.Cross(b - a, c - a);
                    if (Mathf.Abs(normal.y) < .9f * normal.magnitude) continue;
                    // Lajes do piso: horizontais em y = 0, em quadrantes de 2 x 2 m.
                    // As bases de rodapé/azulejo também ficam em y = 0, mas os
                    // triângulos delas são bem menores (<= 1 m²).
                    if (Mathf.Abs((a.y + b.y + c.y) / 3f) > .03f) continue;
                    if (normal.magnitude / 2f <= 1.5f) continue;
                    if (normal.y > 0f) up++; else down++;
                }
                // Porta, batente e sino não têm piso; para eles basta o volume.
                if (file != "porta" && file != "marco_sala" && file != "batente" && file != "sino")
                    Require(up > 0 && down == 0,
                        $"{file}: piso com {down} triângulos virados para baixo.", problems);
                Debug.Log($"ESCOLA MALHA {file}: volume {volume:F2}, piso para cima {up}, para baixo {down}.");
            }
        }

        static float SignedVolume(Mesh mesh)
        {
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            double total = 0;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];
                total += Vector3.Dot(a, Vector3.Cross(b, c)) / 6.0;
            }
            return (float)total;
        }

        static void CheckPlan(List<string> problems)
        {
            var a = new SchoolLayout("ermo-001", Vector2Int.zero, SchoolLayout.Style.A);
            var b = new SchoolLayout("ermo-001", Vector2Int.zero, SchoolLayout.Style.A);
            Require(a.Items.Count == b.Items.Count, "O setor (0,0) mudou com a mesma seed.", problems);
            for (int i = 0; i < a.Items.Count; i++)
                Require(a.Items[i].World == b.Items[i].World && a.Items[i].Kind == b.Items[i].Kind &&
                        a.Items[i].Yaw == b.Items[i].Yaw, "A planta não é determinística.", problems);

            // Um chunk tem 6x6 tiles; 20 deles são corredor ou cruzamento.
            Require(a.Items.Count == 20, $"O chunk (0,0) tem {a.Items.Count} tiles, esperado 20.", problems);
            int crossings = 0;
            foreach (var item in a.Items) if (item.Kind == SchoolLayout.Kind.Cruzamento) crossings++;
            Require(crossings == 4, $"O chunk (0,0) tem {crossings} cruzamentos, esperado 4.", problems);

            // Os centros pertencem ao próprio chunk e os vizinhos continuam a grade.
            for (int cx = -12; cx <= 12; cx++)
            for (int cz = -12; cz <= 12; cz++)
            {
                if (!SchoolLayout.IsOpen(cx, cz)) continue;
                var chunk = SchoolLayout.ChunkOf(cx * SchoolLayout.Tile, cz * SchoolLayout.Tile);
                // Um corredor só tem vizinho no próprio eixo; no cruzamento, nos dois.
                bool crossing = SchoolLayout.IsCrossing(cx, cz);
                bool alongX = crossing || SchoolLayout.Mod(cx, SchoolLayout.TilesPerModule) != 0;
                bool alongZ = crossing || SchoolLayout.Mod(cz, SchoolLayout.TilesPerModule) != 0;
                Require((!alongX || SchoolLayout.IsOpen(cx + 1, cz) && SchoolLayout.IsOpen(cx - 1, cz)) &&
                        (!alongZ || SchoolLayout.IsOpen(cx, cz + 1) && SchoolLayout.IsOpen(cx, cz - 1)),
                        $"Corredor sem vizinho no eixo em ({cx},{cz}).", problems);
                var plan = new SchoolLayout("ermo-001", chunk, SchoolLayout.Style.A);
                bool found = false;
                foreach (var item in plan.Items)
                    if (Mathf.RoundToInt(item.World.x / SchoolLayout.Tile) == cx &&
                        Mathf.RoundToInt(item.World.z / SchoolLayout.Tile) == cz) found = true;
                Require(found, $"O chunk {chunk} não constrói a célula ({cx},{cz}).", problems);
            }

            // Corredor fechado nas laterais: 1,5 m livres até a parede.
            foreach (var item in a.Items)
            {
                if (item.Kind == SchoolLayout.Kind.Cruzamento) continue;
                var point = new Vector2(item.World.x, item.World.z);
                Require(a.Clearance(point) > 1.45f,
                    $"O centro do corredor em {point} está a menos de 1,45 m da parede.", problems);
            }

            // Spawn no meio de um corredor, longe das paredes.
            var spawn = SchoolLayout.Spawn;
            var spawnChunk = SchoolLayout.ChunkOf(spawn.x, spawn.z);
            var spawnPlan = new SchoolLayout("ermo-001", spawnChunk, SchoolLayout.Style.A);
            Require(SchoolLayout.IsOpen(SchoolLayout.CellOf(spawn.x, spawn.z).x,
                                        SchoolLayout.CellOf(spawn.x, spawn.z).y),
                "O spawn não está num corredor.", problems);
            Require(spawnPlan.Clearance(new Vector2(spawn.x, spawn.z)) > 1.45f,
                "O spawn está a menos de 1,45 m de uma parede.", problems);

            // Estilo derivado da seed é estável.
            Require(SchoolLayout.StyleOf("ermo-001") == SchoolLayout.StyleOf("ermo-001"),
                "O estilo da escola não é determinístico.", problems);
        }

        static void CheckRooms(List<string> problems)
        {
            const string seed = "ermo-001";
            var plans = new List<SchoolLayout>();
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
                plans.Add(new SchoolLayout(seed, new Vector2Int(x, z), SchoolLayout.Style.A, 0));

            var doorCells = new Dictionary<Vector2Int, int>();
            foreach (var plan in plans)
            foreach (var item in plan.Items)
            {
                if (!item.Door) continue;
                var cell = SchoolLayout.CellOf(item.World.x, item.World.z);
                Require(!doorCells.ContainsKey(cell), $"Duas portas no tile {cell}.", problems);
                Require(item.Kind != SchoolLayout.Kind.Cruzamento, $"Porta num cruzamento em {cell}.", problems);
                doorCells[cell] = item.Yaw;
            }

            var roomCells = new HashSet<Vector2Int>();
            var centralRooms = new List<SchoolLayout.Room>();
            foreach (var plan in plans)
            foreach (var room in plan.Rooms)
            {
                if (plan.Chunk == Vector2Int.zero) centralRooms.Add(room);
                var cell = SchoolLayout.DoorCell(room.World, room.Yaw);
                Require(!roomCells.Contains(cell), $"Duas salas com a mesma porta em {cell}.", problems);
                roomCells.Add(cell);

                // Nenhum canto da sala pode cair num corredor. Os cantos são
                // levemente recolhidos: a borda exata do bloco arredonda para
                // o tile do corredor vizinho.
                Vector2[] corners = room.Large
                    ? new[] { new Vector2(.05f, -5.95f), new Vector2(7.95f, -5.95f), new Vector2(7.95f, 1.95f), new Vector2(.05f, 1.95f) }
                    : new[] { new Vector2(.05f, -1.95f), new Vector2(7.95f, -1.95f), new Vector2(7.95f, 1.95f), new Vector2(.05f, 1.95f) };
                float radians = room.Yaw * Mathf.Deg2Rad;
                float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
                foreach (var corner in corners)
                {
                    float x = room.World.x + corner.x * c + corner.y * s;
                    float z = room.World.z - corner.x * s + corner.y * c;
                    var cornerCell = SchoolLayout.CellOf(x, z);
                    Require(!SchoolLayout.IsOpen(cornerCell.x, cornerCell.y),
                        $"A sala de {cell} invade o corredor em {cornerCell}.", problems);
                }
            }
            foreach (var room in centralRooms)
            {
                var cell = SchoolLayout.DoorCell(room.World, room.Yaw);
                Require(doorCells.ContainsKey(cell), $"Sala sem porta no tile {cell}.", problems);
            }
            foreach (var cell in doorCells.Keys)
            {
                if (SchoolLayout.ChunkOf(cell.x * SchoolLayout.Tile, cell.y * SchoolLayout.Tile) !=
                    Vector2Int.zero) continue;
                Require(roomCells.Contains(cell), $"Porta sem sala no tile {cell}.", problems);
            }

            // O sino muda a distribuição: pelo menos uma porta some/aparece.
            var after = new SchoolLayout(seed, Vector2Int.zero, SchoolLayout.Style.A, 1);
            int changed = 0;
            foreach (var room in after.Rooms)
            {
                var cell = SchoolLayout.DoorCell(room.World, room.Yaw);
                if (!roomCells.Contains(cell)) changed++;
            }
            Require(changed > 0, "O anel do sino não mudou nenhuma sala.", problems);
            Debug.Log($"ESCOLA PORTAS: {roomCells.Count} salas e {doorCells.Count} portas nos 25 setores.");
        }

        // O batente precisa cobrir os 0,75 m entre as duas paredes e estar
        // aninhado nas três variantes com porta. A folha, por sua vez, não
        // pode ter o collider atrás da dobradiça.
        static void CheckDetails(List<string> problems)
        {
            const string dir = "Assets/Ermo/Prefabs/Escola/";
            var lining = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Detalhe/Batente.prefab");
            if (lining == null) problems.Add("Batente.prefab ausente; rode Rebuild School Prefabs.");
            else
            {
                var filter = lining.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) problems.Add("Batente sem malha.");
                else
                {
                    var b = filter.sharedMesh.bounds;
                    Require(Mathf.Abs(b.min.x - 1.445f) < .02f && Mathf.Abs(b.max.x - 2.355f) < .02f &&
                            Mathf.Abs(b.min.y) < .02f && Mathf.Abs(b.max.y - 2.26f) < .02f &&
                            Mathf.Abs(b.min.z + .66f) < .02f && Mathf.Abs(b.max.z - .66f) < .02f,
                        $"Batente fora do vão esperado: {b.min:F3}..{b.max:F3}.", problems);
                }
            }
            foreach (var name in new[] { "CorredorAPorta", "CorredorBPorta", "CorredorCPorta" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Corredor/" + name + ".prefab");
                if (prefab == null) { problems.Add($"{name}.prefab ausente."); continue; }
                Require(prefab.transform.Find("Batente") != null, $"{name} não tem Batente.", problems);
            }
            var leaf = AssetDatabase.LoadAssetAtPath<GameObject>(dir + "Detalhe/Porta.prefab");
            if (leaf == null) problems.Add("Porta.prefab ausente.");
            else
            {
                var boxes = leaf.GetComponents<BoxCollider>();
                Require(boxes.Length == 1, $"Porta tem {boxes.Length} colliders, esperado 1.", problems);
                if (boxes.Length == 1)
                    Require(boxes[0].center.z > .5f,
                        $"O collider da porta está atrás da dobradiça (z {boxes[0].center.z:F2}).", problems);
            }

            // Diagnóstico: a face inferior do forro precisa estar virada para
            // baixo, senão o fundo do vão aparece preto.
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(
                         "Assets/Ermo/Modelos/Escola/batente.fbx"))
            {
                if (!(asset is Mesh mesh)) continue;
                var vertices = mesh.vertices;
                var normals = mesh.normals;
                var triangles = mesh.triangles;
                int down = 0, up = 0;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    float y = (vertices[triangles[i]].y + vertices[triangles[i + 1]].y +
                               vertices[triangles[i + 2]].y) / 3f;
                    if (Mathf.Abs(y - 2.19f) > .003f) continue;
                    float ny = (normals[triangles[i]].y + normals[triangles[i + 1]].y +
                                normals[triangles[i + 2]].y) / 3f;
                    if (ny < -.5f) down++; else if (ny > .5f) up++;
                }
                Debug.Log($"ESCOLA BATENTE FUNDO: {down} triângulos para baixo, {up} para cima.");
                Require(down > 0 && up == 0, "O fundo do batente não está virado para baixo.", problems);
                break;
            }
        }

        // A mobília é opcional para o layout, mas o kit precisa apontar para
        // prefabs completos: malha, materiais e pelo menos um BoxCollider.
        static void CheckMobilia(List<string> problems)
        {
            var kit = AssetDatabase.LoadAssetAtPath<SchoolKit>(KitAssetPath);
            if (kit == null) { problems.Add("SchoolKit.asset ausente; rode Rebuild School Prefabs."); return; }
            var pieces = new (string name, GameObject prefab)[]
            {
                ("MesaAluno", kit.mesaAluno),
                ("CadeiraAluno", kit.cadeiraAluno),
                ("MesaProfessor", kit.mesaProfessor),
                ("MesaSecretaria", kit.mesaSecretaria),
            };
            int linked = 0;
            foreach (var piece in pieces)
            {
                Require(piece.prefab != null, $"{piece.name} não está no SchoolKit.", problems);
                if (piece.prefab == null) continue;
                linked++;
                var filter = piece.prefab.GetComponent<MeshFilter>();
                var renderer = piece.prefab.GetComponent<MeshRenderer>();
                Require(filter != null && filter.sharedMesh != null, $"{piece.name} sem malha.", problems);
                Require(renderer != null && renderer.sharedMaterials.Length > 0, $"{piece.name} sem materiais.", problems);
                Require(piece.prefab.GetComponents<BoxCollider>().Length > 0, $"{piece.name} sem BoxCollider.", problems);
            }
            Require(linked == pieces.Length, $"Só {linked} de {pieces.Length} peças de mobília no kit.", problems);
            Debug.Log($"ESCOLA MOBILIA: {linked} peças no kit.");
        }

        // A planta da mobília é pura, então dá para testá-la sem instanciar
        // nada: limites internos, corredor de entrada livre, ausência de
        // sobreposição, determinismo e as três variantes de sala grande.
        static void CheckFurniturePlan(List<string> problems)
        {
            int full = 0, sparse = 0, empty = 0, messyLarge = 0, messySmall = 0;
            for (uint i = 0; i < 400u; i++)
            {
                uint hash = i * 2654435761u;
                bool messy = SchoolFurniture.IsMessy(hash);
                var first = SchoolFurniture.Plan(true, hash);
                var second = SchoolFurniture.Plan(true, hash);
                Require(first.Count == second.Count, "Planta da mobília não é determinística.", problems);
                if (first.Count == 0) { problems.Add("Sala grande sem mesa do professor."); continue; }
                Require(first[0].Piece == SchoolFurniture.Piece.MesaProfessor,
                    $"Sala grande começa com {first[0].Piece}, não com o professor.", problems);

                for (int s = 0; s < first.Count; s++)
                {
                    var a = first[s];
                    var b = second[s];
                    Require(a.Piece == b.Piece && a.Local == b.Local && Mathf.Approximately(a.Yaw, b.Yaw),
                        "A mesma seed gerou mobília diferente.", problems);
                    Require(InsideRoom(a, true),
                        $"{a.Piece} em {a.Local:F2} saiu dos limites da sala A.", problems);
                    if (messy)
                        Require(!InEntryLane(a),
                            $"{a.Piece} em {a.Local:F2} bloqueia a entrada da sala A bagunçada.", problems);
                    else
                        Require(!InAisle(a),
                            $"{a.Piece} em {a.Local:F2} bloqueia o corredor de entrada da sala A.", problems);
                }
                if (messy)
                {
                    messyLarge++;
                    Require(first.Count >= 21,
                        $"Sala grande bagunçada só tem {first.Count} peças.", problems);
                    continue;
                }

                NoOverlap(first, problems);

                var professor = first[0];
                Extents(professor, out float px, out _);
                float behind = SchoolFurniture.BoardFace - (professor.Local.x + px);
                Require(behind >= SchoolFurniture.ProfessorGap - .001f,
                    $"A mesa do professor deixa {behind:F2} m até a lousa; o jogador não passa atrás.", problems);

                int sets = (first.Count - 1) / 2;
                if (sets >= 8) full++;
                else if (sets >= 4) sparse++;
                else empty++;
            }

            for (uint i = 0; i < 200u; i++)
            {
                uint hash = i * 2246822519u;
                bool messy = SchoolFurniture.IsMessy(hash);
                var plan = SchoolFurniture.Plan(false, hash);
                Require(plan.Count >= 1 && plan[0].Piece == SchoolFurniture.Piece.MesaSecretaria,
                    "Sala B deveria começar com a mesa da secretária.", problems);
                if (plan.Count < 1) continue;
                foreach (var spot in plan)
                {
                    Require(InsideRoom(spot, false),
                        $"{spot.Piece} em {spot.Local:F2} saiu dos limites da sala B.", problems);
                    if (messy)
                        Require(!InEntryLane(spot),
                            $"{spot.Piece} em {spot.Local:F2} bloqueia a entrada da sala B bagunçada.", problems);
                }
                if (messy)
                {
                    messySmall++;
                    Require(plan.Count >= 7,
                        $"Sala B bagunçada só tem {plan.Count} peças.", problems);
                    continue;
                }

                Require(plan.Count == 1 && plan[0].Piece == SchoolFurniture.Piece.MesaSecretaria,
                    "Sala B organizada deveria ter só a mesa da secretária.", problems);
                var spot0 = plan[0];
                Extents(spot0, out float ex, out _);
                Require(spot0.Local.x - ex >= SchoolFurniture.EntryClearX,
                    $"Mesa da secretária começa a {spot0.Local.x - ex:F2} m da porta; a entrada fica bloqueada.", problems);
            }

            Require(full > 0 && sparse > 0 && empty > 0,
                $"As três variantes não aparecem: cheia {full}, esparsa {sparse}, quase vazia {empty}.", problems);
            Require(messyLarge > 0 && messySmall > 0,
                $"A variante bagunçada não aparece: grande {messyLarge}, pequena {messySmall}.", problems);
            Debug.Log($"ESCOLA MOBILIA: variantes cheia {full}, esparsa {sparse}, quase vazia {empty}, " +
                      $"bagunçada {messyLarge} grandes e {messySmall} pequenas.");
        }

        // Etapa 3: chance/pity da sala, os três níveis de mobília e o caso de
        // emenda em que a sala fica num chunk e o tile da porta no vizinho.
        static void CheckSpecial(List<string> problems)
        {
            double expected = 0, survive = 1;
            for (int bell = 1; bell <= SchoolWorld.SpecialPityBells; bell++)
            {
                double chance = SchoolWorld.SpecialForcedAt(bell)
                    ? 1.0
                    : SchoolWorld.SpecialChanceAt(0, bell) / 100.0;
                expected += bell * survive * chance;
                survive *= 1.0 - chance;
            }
            Require(expected >= 2.0 && expected <= 4.0,
                $"A sala bagunçada aparece em média a cada {expected:F2} badaladas; a meta é 2 a 4.", problems);
            Require(SchoolWorld.SpecialForcedAt(SchoolWorld.SpecialPityBells),
                "O pity timer da sala bagunçada não garante o aparecimento.", problems);
            Require(SchoolWorld.SpecialChanceAt(1, 1) > SchoolWorld.SpecialChanceAt(0, 1),
                "A chance mínima não sobe depois da primeira visita.", problems);

            // A rota da exploração começa baixa, sobe com os chunks e para no
            // teto. O limite de uma sala por sino continua valendo.
            Require(SchoolWorld.SpecialChunkChance > 0f &&
                    SchoolWorld.SpecialChunkChance <= 3f,
                $"A chance base por chunk está em {SchoolWorld.SpecialChunkChance:F1}%; " +
                "o esperado é 2% ou 3%.", problems);
            Require(SchoolWorld.SpecialChunkChanceMax > SchoolWorld.SpecialChunkChance &&
                    SchoolWorld.SpecialChunkChanceMax <= 20f,
                $"O teto da rampa está em {SchoolWorld.SpecialChunkChanceMax:F1}%.", problems);
            Require(Mathf.Abs(SchoolWorld.SpecialChunkChanceAt(1) -
                              SchoolWorld.SpecialChunkChance) < .001f,
                "A rampa já começa acima da chance base.", problems);
            Require(Mathf.Abs(SchoolWorld.SpecialChunkChanceAt(
                              SchoolWorld.SpecialChunkStepChunks) -
                              SchoolWorld.SpecialChunkChance) < .001f,
                "A rampa sobe antes da quantidade de chunks configurada.", problems);
            Require(SchoolWorld.SpecialChunkChanceAt(
                        SchoolWorld.SpecialChunkStepChunks + 1) >
                    SchoolWorld.SpecialChunkChance,
                "A rampa não sobe depois da quantidade de chunks configurada.", problems);
            Require(Mathf.Abs(SchoolWorld.SpecialChunkChanceAt(100000) -
                              SchoolWorld.SpecialChunkChanceMax) < .001f,
                "A rampa não respeita o teto.", problems);
            Require(SchoolWorld.SpecialChunkCooldownBells == 2,
                $"O cooldown da exploração está em {SchoolWorld.SpecialChunkCooldownBells} sinos; " +
                "o esperado é 2.", problems);
            Require(!SchoolWorld.ChunkSpecialAllowedAt(0, -1),
                "A exploração pode revelar a sala antes do primeiro sino.", problems);
            Require(SchoolWorld.ChunkSpecialAllowedAt(1, -1),
                "A exploração nunca pode revelar a sala depois do primeiro sino.", problems);
            Require(!SchoolWorld.ChunkSpecialAllowedAt(2, 1),
                "A exploração pode revelar outra sala logo no sino seguinte.", problems);
            Require(SchoolWorld.ChunkSpecialAllowedAt(3, 1),
                "A exploração não volta a valer depois de dois sinos.", problems);

            // A sala não visitada precisa expirar para não ficar perdida.
            Require(SchoolWorld.SpecialRoomLifetimeBells >= 2 &&
                    SchoolWorld.SpecialRoomLifetimeBells <= 3,
                $"A sala especial expira em {SchoolWorld.SpecialRoomLifetimeBells} sinos; " +
                "o esperado é 2 ou 3.", problems);
            Require(!SchoolWorld.SpecialRoomExpiredAt(0, 1, false),
                "A sala especial expira cedo demais.", problems);
            Require(SchoolWorld.SpecialRoomExpiredAt(0, 2, false),
                "A sala especial não expira depois do limite de sinos.", problems);
            Require(!SchoolWorld.SpecialRoomExpiredAt(0, 2, true),
                "Uma sala já visitada não pode ser tratada como expirada.", problems);

            uint hash = 0x1234abcd;
            var level1 = SchoolFurniture.PlanSpecial(1, hash);
            var level2 = SchoolFurniture.PlanSpecial(2, hash);
            var level3 = SchoolFurniture.PlanSpecial(3, hash);
            Require(level1.Count > 0 && level1[0].Piece == SchoolFurniture.Piece.MesaProfessor,
                "A sala especial nível 1 não começa com a mesa do professor.", problems);
            Require(level2.Count > level1.Count && level3.Count > level2.Count,
                $"A sala especial não piora: {level1.Count}, {level2.Count}, {level3.Count} peças.", problems);
            foreach (var plan in new[] { level1, level2, level3 })
            {
                var again = SchoolFurniture.PlanSpecial(plan == level1 ? 1 : plan == level2 ? 2 : 3, hash);
                Require(plan.Count == again.Count, "A sala especial não é determinística.", problems);
                foreach (var spot in plan)
                {
                    Require(InsideRoom(spot, true),
                        $"{spot.Piece} em {spot.Local:F2} saiu dos limites da sala especial.", problems);
                    Require(!InEntryLane(spot),
                        $"{spot.Piece} em {spot.Local:F2} bloqueia a entrada da sala especial.", problems);
                }
            }

            Vector3 door = SchoolLayout.BlockDoor(0, 0, 0, out int yaw, out int corridorYaw);
            var special = new SchoolLayout.SpecialPlan(true, 0, 0, 0, 1, door, yaw, corridorYaw);
            var planA = new SchoolLayout("ermo-001", Vector2Int.zero, SchoolLayout.Style.A, 0, special);
            var planB = new SchoolLayout("ermo-001", Vector2Int.zero, SchoolLayout.Style.A, 0, special);
            bool specialRoom = false, specialDoor = false;
            foreach (var room in planA.Rooms)
                if (room.Special && room.Visit == 1 && room.Large &&
                    room.World == door && room.Yaw == yaw) specialRoom = true;
            foreach (var item in planA.Items)
                if (item.Special && item.Door && item.Yaw == corridorYaw) specialDoor = true;
            Require(specialRoom, "A sala especial não entrou na planta do bloco.", problems);
            Require(specialDoor, "A porta especial não entrou no tile de corredor.", problems);
            Require(planA.Items.Count == planB.Items.Count && planA.Rooms.Count == planB.Rooms.Count,
                "A planta com sala especial não é determinística.", problems);

            // Bloco 0,0 lado leste: a sala fica no chunk 0 e o tile da porta
            // no chunk 1, para exercitar a emenda.
            Vector3 splitDoor = SchoolLayout.BlockDoor(0, 0, 1, out int splitYaw, out int splitCorridorYaw);
            var split = new SchoolLayout.SpecialPlan(true, 0, 0, 1, 2, splitDoor,
                                                     splitYaw, splitCorridorYaw);
            var roomChunk = new SchoolLayout("ermo-001", Vector2Int.zero, SchoolLayout.Style.A, 0, split);
            var doorChunk = new SchoolLayout("ermo-001", new Vector2Int(1, 0), SchoolLayout.Style.A, 0, split);
            Require(SchoolLayout.ChunkOfBlock(0, 0) == Vector2Int.zero,
                "O teste de emenda assumiu o chunk errado para a sala.", problems);
            Require(SchoolLayout.ChunkOf(splitDoor.x + 2f, splitDoor.z) == new Vector2Int(1, 0),
                "O teste de emenda assumiu o chunk errado para a porta.", problems);
            bool roomInA = false, doorInB = false;
            foreach (var room in roomChunk.Rooms) if (room.Special) roomInA = true;
            foreach (var item in doorChunk.Items) if (item.Special && item.Door) doorInB = true;
            Require(roomInA, "A sala especial não ficou no chunk do bloco.", problems);
            Require(doorInB, "A porta especial não ficou no chunk do tile de corredor.", problems);
            Require(!roomChunk.Items.Exists(item => item.Special),
                "O chunk da sala também criou a porta especial.", problems);
            Require(!doorChunk.Rooms.Exists(room => room.Special),
                "O chunk da porta também criou a sala especial.", problems);

            Debug.Log($"ESCOLA ESPECIAL: aparecimento médio {expected:F2} badaladas, " +
                      $"chunk {SchoolWorld.SpecialChunkChance:F1}%.." +
                      $"{SchoolWorld.SpecialChunkChanceMax:F0}% " +
                      $"({SchoolWorld.SpecialChunkCooldownBells} sinos), " +
                      $"mobília {level1.Count}/{level2.Count}/{level3.Count} peças.");
        }

        static bool InsideRoom(SchoolFurniture.Spot spot, bool large)
        {
            Extents(spot, out float ex, out float ez);
            float minZ = large ? SchoolFurniture.LargeMinZ : SchoolFurniture.SmallMinZ;
            float maxZ = large ? SchoolFurniture.LargeMaxZ : SchoolFurniture.SmallMaxZ;
            return spot.Local.x - ex >= SchoolFurniture.RoomMinX - .001f &&
                   spot.Local.x + ex <= SchoolFurniture.RoomMaxX + .001f &&
                   spot.Local.z - ez >= minZ - .001f &&
                   spot.Local.z + ez <= maxZ + .001f;
        }

        static bool InAisle(SchoolFurniture.Spot spot)
        {
            Extents(spot, out float ex, out float ez);
            return spot.Local.x - ex < 8f &&
                   spot.Local.z - ez < SchoolFurniture.AisleHalf - .001f &&
                   spot.Local.z + ez > -SchoolFurniture.AisleHalf + .001f;
        }

        // Nas salas bagunçadas o resto pode ficar caótico, mas a faixa de
        // entrada até 2,6 m continua livre para o jogador entrar e sair.
        static bool InEntryLane(SchoolFurniture.Spot spot)
        {
            Extents(spot, out float ex, out float ez);
            return spot.Local.x - ex < SchoolFurniture.EntryClearX - .001f &&
                   spot.Local.z - ez < SchoolFurniture.AisleHalf - .001f &&
                   spot.Local.z + ez > -SchoolFurniture.AisleHalf + .001f;
        }

        // Caixa alinhada ao mundo depois do giro; a folga de 1 cm evita
        // acusar peças que se tocam por arredondamento.
        static void Extents(SchoolFurniture.Spot spot, out float ex, out float ez)
        {
            var half = SchoolFurniture.HalfExtents(spot.Piece);
            float rad = spot.Yaw * Mathf.Deg2Rad;
            float c = Mathf.Abs(Mathf.Cos(rad));
            float s = Mathf.Abs(Mathf.Sin(rad));
            ex = half.x * c + half.y * s;
            ez = half.x * s + half.y * c;
        }

        static void NoOverlap(List<SchoolFurniture.Spot> spots, List<string> problems)
        {
            for (int i = 0; i < spots.Count; i++)
            for (int j = i + 1; j < spots.Count; j++)
            {
                if (!Overlaps(spots[i], spots[j])) continue;
                problems.Add($"Mobília sobreposta: {spots[i].Piece} em {spots[i].Local:F2} e " +
                             $"{spots[j].Piece} em {spots[j].Local:F2}.");
                return;
            }
        }

        // Separação de retângulos girados (SAT em 2D). A caixa alinhada
        // inflaria com o jitter das peças soltas e acusaria carteira e
        // cadeira do mesmo conjunto, que na verdade têm 6 cm de folga.
        static bool Overlaps(SchoolFurniture.Spot a, SchoolFurniture.Spot b)
        {
            var ha = SchoolFurniture.HalfExtents(a.Piece);
            var hb = SchoolFurniture.HalfExtents(b.Piece);
            var delta = new Vector2(b.Local.x - a.Local.x, b.Local.z - a.Local.z);
            float ar = a.Yaw * Mathf.Deg2Rad, br = b.Yaw * Mathf.Deg2Rad;
            var ax = new Vector2(Mathf.Cos(ar), -Mathf.Sin(ar));
            var az = new Vector2(Mathf.Sin(ar), Mathf.Cos(ar));
            var bx = new Vector2(Mathf.Cos(br), -Mathf.Sin(br));
            var bz = new Vector2(Mathf.Sin(br), Mathf.Cos(br));
            var axes = new[] { ax, az, bx, bz };
            foreach (var axis in axes)
            {
                float distance = Mathf.Abs(Vector2.Dot(delta, axis));
                float ra = ha.x * Mathf.Abs(Vector2.Dot(ax, axis)) +
                           ha.y * Mathf.Abs(Vector2.Dot(az, axis));
                float rb = hb.x * Mathf.Abs(Vector2.Dot(bx, axis)) +
                           hb.y * Mathf.Abs(Vector2.Dot(bz, axis));
                if (distance > ra + rb - .005f) return false;
            }
            return true;
        }

        // Builds four chunks of real prefabs in an empty scene and checks the
        // floor, the side walls and the seams with Physics, no Play Mode.
        static void CheckPrefabs(List<string> problems)
        {
            var kit = AssetDatabase.LoadAssetAtPath<SchoolKit>(KitAssetPath);
            if (kit == null) { problems.Add("SchoolKit.asset ausente; rode Ermo/Rebuild School Prefabs."); return; }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Checagem da escola");
            var chunks = new[]
            {
                new Vector2Int(0, 0), new Vector2Int(1, 0),
                new Vector2Int(0, 1), new Vector2Int(1, 1)
            };
            var plans = new List<SchoolLayout>();
            int tiles = 0;
            foreach (var chunk in chunks)
            {
                var plan = new SchoolLayout("checagem", chunk, SchoolLayout.Style.A);
                plans.Add(plan);
                foreach (var item in plan.Items)
                {
                    var prefab = kit.Prefab(item.Kind, item.Style);
                    if (prefab == null) { problems.Add("Prefab ausente para " + item.Kind); continue; }
                    var go = Object.Instantiate(prefab, item.World, Quaternion.Euler(0f, item.Yaw, 0f), root.transform);
                    go.name = item.Kind + " " + item.World.x + "," + item.World.z;
                    tiles++;
                }
            }
            Physics.SyncTransforms();
            Require(tiles > 60, $"Só {tiles} tiles foram instanciados nos quatro chunks.", problems);

            int floors = 0, walls = 0, sweeps = 0;
            foreach (var plan in plans)
            foreach (var item in plan.Items)
            {
                Vector3 center = item.World + Vector3.up;
                // Piso sob cada tile.
                if (Physics.Raycast(center + Vector3.up * .5f, Vector3.down, out var floor, 2.5f) &&
                    Mathf.Abs(floor.point.y) < .02f) floors++;
                else Require(false, $"Sem piso em {item.World}.", problems);

                if (item.Kind == SchoolLayout.Kind.Cruzamento) continue;
                // Parede lateral a 1,5 m do eixo.
                Vector3 side = item.Kind == SchoolLayout.Kind.CorredorZ ? Vector3.right : Vector3.forward;
                if (Physics.Raycast(center + Vector3.up * .2f, side, out var wall, 3f) &&
                    wall.distance > 1.35f && wall.distance < 1.65f) walls++;
                else Require(false, $"Parede lateral ausente ou fora do lugar em {item.World}.", problems);

                // Cápsula do jogador atravessa o tile inteiro e a emenda.
                Vector3 forward = item.Kind == SchoolLayout.Kind.CorredorZ ? Vector3.forward : Vector3.right;
                if (!Physics.SphereCast(center + Vector3.up * .05f, .3f, forward, out _, 3.9f))
                    sweeps++;
                else Require(false, $"Obstáculo no eixo do corredor em {item.World}.", problems);
            }
            Require(floors == tiles, $"Piso em {floors} de {tiles} tiles.", problems);

            // Emenda de chunk: 12 m em linha reta por cima da borda em z = 12.
            Vector3 start = new Vector3(0f, .95f, 4f);
            bool seamZ = !Physics.SphereCast(start, .3f, Vector3.forward, out _, 11.9f);
            Require(seamZ, "A emenda em z = 12 tem obstáculo.", problems);
            Vector3 startX = new Vector3(4f, .95f, 0f);
            bool seamX = !Physics.SphereCast(startX, .3f, Vector3.right, out _, 11.9f);
            Require(seamX, "A emenda em x = 12 tem obstáculo.", problems);

            // O jogador cabe no spawn.
            Vector3 feet = SchoolLayout.Spawn;
            bool free = !Physics.CheckCapsule(feet + Vector3.up * .3f, feet + Vector3.up * 1.7f, .3f);
            Require(free, "O spawn está dentro de um collider.", problems);

            Debug.Log($"ESCOLA COLLIDERS: {tiles} tiles, {floors} pisos, {walls} paredes, " +
                      $"{sweeps} eixos livres, emendas z {seamZ} x {seamX}.");

            // Porta fechada: nenhum raio atravessa o vão, nem do corredor
            // (x 0) nem do lado da sala (x 2,4). O collider antigo ficava
            // atrás da dobradiça e deixava passar z > -0,6.
            var doorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Ermo/Prefabs/Escola/Corredor/CorredorCPorta.prefab");
            if (doorPrefab == null) problems.Add("CorredorCPorta.prefab ausente.");
            else
            {
                Vector3 at = new Vector3(1000f, 0f, 1000f);
                Object.Instantiate(doorPrefab, at, Quaternion.identity, root.transform);
                Physics.SyncTransforms();
                int blocked = 0, rays = 0;
                foreach (float y in new[] { .3f, 1.1f, 1.9f })
                foreach (float z in new[] { -.5f, -.25f, 0f, .25f, .5f })
                for (int side = 0; side < 2; side++)
                {
                    rays++;
                    Vector3 from = at + new Vector3(side == 0 ? 0f : 2.4f, y, z);
                    Vector3 direction = side == 0 ? Vector3.right : Vector3.left;
                    if (Physics.Raycast(from, direction, out var hit, 2.4f) &&
                        hit.collider.GetComponentInParent<SchoolDoor>() != null) blocked++;
                    else problems.Add($"Porta fechada deixa passar raio em y={y:F1}, z={z:F1}, lado {side}.");
                }
                Require(blocked == rays, $"A porta fechada bloqueou {blocked} de {rays} raios.", problems);
                Debug.Log($"ESCOLA PORTA FECHADA: {blocked}/{rays} raios bloqueados.");
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static void Require(bool condition, string message, List<string> problems)
        {
            if (!condition) problems.Add(message);
        }
    }
}
