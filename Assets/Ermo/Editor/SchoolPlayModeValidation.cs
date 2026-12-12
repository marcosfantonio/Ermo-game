using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo.Editor
{
    // Plays Escola.unity in a real Play Mode session:
    // 1. the scene builds its own player in the corridor,
    // 2. walks 120 m straight, through three crossings and two chunk borders,
    // 3. turns at a crossing and walks 36 m down another corridor,
    // 4. checks the floor, the streaming radius and the Dreamcore frames,
    // 5. rings the bell and checks the dark dropout, the deferred rebuild, the
    //    measured rebuild time and that the loaded doors actually changed,
    // 6. walks the messy room through its three states, checks the door, the
    //    furniture, the chalk tallies, the ceiling collider, the exploration
    //    spawn (and that it never duplicates) and the start of the finale.
    // Frames come from the Dreamcore output (what the screen shows) into
    // Logs/Escola/.
    [InitializeOnLoad]
    public static class SchoolPlayModeValidation
    {
        const string Key = "Ermo.SchoolSmoke";
        const string ShotDir = "Logs/Escola";
        const float WalkSpeed = 5f;
        static IEnumerator<object> run;
        static string failure;
        static float waitUntil;
        static bool finishing;
        static readonly StringBuilder report = new StringBuilder();
        static FirstPersonWalker walker;
        static SchoolWorld world;
        static PixelDisplay display;

        static SchoolPlayModeValidation()
        {
            if (SessionState.GetBool(Key, false)) Attach();
        }

        static void Attach()
        {
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            Application.logMessageReceived -= Capture;
            Application.logMessageReceived += Capture;
        }

        [MenuItem("Ermo/Test School Play Mode")]
        public static void RunFromMenu() => Begin();

        // Unity -batchmode -projectPath ... -executeMethod Ermo.Editor.SchoolPlayModeValidation.RunBatch
        public static void RunBatch()
        {
            try { Begin(); }
            catch (Exception e)
            {
                Debug.LogError("ERMO ESCOLA PLAYMODE FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void Begin()
        {
            SchoolValidation.Validate();
            EditorSceneManager.OpenScene(SchoolWorld.ScenePath);
            Directory.CreateDirectory(ShotDir);
            report.Clear();
            run = null; failure = null; finishing = false; waitUntil = 0f;
            SessionState.SetBool(Key, true);
            SessionState.SetInt(Key + ".exit", -1);
            SessionState.SetFloat(Key + ".start", (float)EditorApplication.timeSinceStartup);
            Attach();
            EditorApplication.isPlaying = true;
        }

        static void Capture(string condition, string trace, LogType type)
        {
            if (trace != null && trace.Contains("UnityEditor.Search.")) return;
            if (!EditorApplication.isPlaying || finishing) return;
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && failure == null)
                failure = condition + "\n" + trace;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Key, false)) return;
            int exit = SessionState.GetInt(Key + ".exit", -1);
            if (exit >= 0)
            {
                if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
                SessionState.SetBool(Key, false);
                EditorApplication.update -= Tick;
                Application.logMessageReceived -= Capture;
                if (Application.isBatchMode) EditorApplication.Exit(exit);
                return;
            }
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".start", 0f) > 420f)
            {
                End("timeout de 420 s");
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (failure != null) { End(failure); return; }
            if (run == null) run = Sequence();
            if (Time.time < waitUntil) return;
            try
            {
                if (!run.MoveNext()) { End(null); return; }
                if (run.Current is float seconds) waitUntil = Time.time + seconds;
            }
            catch (Exception e) { End(e.Message + "\n" + e.StackTrace); }
        }

        static void End(string error)
        {
            finishing = true;
            File.WriteAllText(Path.Combine(ShotDir, "relatorio.txt"), report.ToString() + (error == null ? "PASSOU\n" : "FALHOU: " + error + "\n"));
            if (error == null) Debug.Log("ERMO ESCOLA PLAYMODE PASSED:\n" + report);
            else Debug.LogError("ERMO ESCOLA PLAYMODE FAILED: " + error + "\n" + report);
            SessionState.SetInt(Key + ".exit", error == null ? 0 : 1);
            run = null;
            EditorApplication.isPlaying = false;
        }

        static void Note(string text)
        {
            report.AppendLine(text);
            Debug.Log("[Escola] " + text);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static IEnumerator<object> Sequence()
        {
            float started = Time.time;
            while (true)
            {
                walker = UnityEngine.Object.FindAnyObjectByType<FirstPersonWalker>();
                world = SchoolWorld.Instance;
                if (walker != null && world != null && world.Started && !walker.WakingUp) break;
                Require(Time.time - started < 30f, "A Escola não montou o jogador sozinha.");
                yield return null;
            }
            display = UnityEngine.Object.FindAnyObjectByType<PixelDisplay>();
            Require(display != null, "Tela Dreamcore ausente no jogador da escola.");
            // O teste de Play Mode precisa ser determinístico: a sala
            // especial só nasce quando o teste manda (sino/chunk explícitos).
            world.DebugSetSpecialSpawning(false);
            Hold();
            Note($"Estilo {world.Style}, seed {world.Seed}, chunks carregados na chegada: {world.LoadedChunkCount}.");
            Vector3 start = world.LayoutPosition(walker.transform.position);
            Require(new Vector2(start.x - SchoolLayout.Spawn.x, start.z - SchoolLayout.Spawn.z).magnitude < 1f,
                $"A Escola não colocou o jogador no spawn: {start:F2}.");
            Require(world.LoadedChunkCount >= 5, "Menos de 5 chunks prontos na chegada.");
            CheckStreaming();
            yield return 1.2f;
            Shot("01_corredor", .012f);

            foreach (var step in WalkTo(new Vector2(0f, 60f))) yield return step;
            Note($"Aos 60 m: {world.LayoutPosition(walker.transform.position):F1}.");
            var footsteps = walker.GetComponent<SchoolFootsteps>();
            Require(footsteps != null && footsteps.HasClip, "Passos da escola ausentes.");
            Require(footsteps.StepsPlayed > 0, "Nenhum passo emitido ao caminhar.");
            Note($"Passos emitidos até 60 m: {footsteps.StepsPlayed}.");
            var lightAudio = world.GetComponent<SchoolLightAudio>();
            Require(lightAudio != null && lightAudio.Ready, "Áudio das lâmpadas ausente.");
            Require(lightAudio.HumVolume > .0001f, "O zumbido das lâmpadas ficou mudo.");
            Note($"Zumbido das lâmpadas: {lightAudio.HumVolume:0.000}.");
            Shot("02_corredor_longe", .012f);

            foreach (var step in WalkTo(new Vector2(0f, 120f))) yield return step;
            Note($"Aos 120 m: {world.LayoutPosition(walker.transform.position):F1}, chunks {world.LoadedChunkCount}.");
            Shot("03_cruzamento", .012f);

            foreach (var step in WalkTo(new Vector2(36f, 120f))) yield return step;
            Note($"Depois da curva: {world.LayoutPosition(walker.transform.position):F1}, chunks {world.LoadedChunkCount}.");
            Shot("04_outro_corredor", .012f);

            foreach (var step in WalkTo(new Vector2(36f, 156f))) yield return step;
            Vector3 end = world.LayoutPosition(walker.transform.position);
            Note($"Fim: ({end.x:F1}, {end.y:F1}, {end.z:F1}), chunks {world.LoadedChunkCount}.");
            Require(end.y > -1f, "O jogador caiu do piso da escola.");
            Require(new Vector2(end.x - 36f, end.z - 156f).magnitude < 1f, $"O jogador parou longe do alvo: {end:F1}.");
            Require(world.LoadedChunkCount <= 9, $"Chunks demais carregados: {world.LoadedChunkCount}.");
            Require(world.LoadedChunkCount >= 5, $"Chunks de menos carregados: {world.LoadedChunkCount}.");
            CheckStreaming();
            Shot("05_fim", .012f);

            // Etapa 2: porta fechada, mira por E, entrada na sala e sino.
            Note($"Sinos carregados: {world.BellCount}.");
            Require(world.BellCount > 0, "Nenhum sino carregado nos chunks da escola.");
            Require(FindRoomNear(end, out var room, out Vector3 anchor), "Nenhuma sala com porta perto do fim.");
            foreach (var step in WalkTo(new Vector2(anchor.x, anchor.z))) yield return step;
            Vector3 toDoor = room.World - anchor;
            Vector3 inward = room.Yaw == 0 ? Vector3.right : room.Yaw == 180 ? Vector3.left :
                             room.Yaw == 270 ? Vector3.forward : Vector3.back;
            Look(Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg, 0f);
            yield return .5f;
            Shot("06_porta", .01f);

            // Visão oblíqua: o forro do vão (Batente) precisa tapar a sala
            // pelas frestas da folha.
            Vector3 tangent = Vector3.Cross(Vector3.up, inward);
            Vector3 oblique = anchor + tangent * 1.1f;
            foreach (var step in WalkTo(new Vector2(oblique.x, oblique.z))) yield return step;
            Vector3 fromSide = room.World - world.LayoutPosition(walker.transform.position);
            Look(Mathf.Atan2(fromSide.x, fromSide.z) * Mathf.Rad2Deg, 0f);
            yield return .4f;
            Shot("06b_porta_obliqua", .01f);
            foreach (var step in WalkTo(new Vector2(anchor.x, anchor.z))) yield return step;
            Look(Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg, 0f);

            var interaction = walker.GetComponent<SchoolInteraction>();
            Require(interaction != null, "O jogador não tem SchoolInteraction.");
            var door = NearestDoor(world.LayoutToWorld(room.World));
            Require(door != null, "A porta da sala não tem SchoolDoor.");
            Physics.SyncTransforms();
            interaction.RefreshTarget();
            Require(interaction.Target == door, "A mira não escolheu a porta da sala.");

            // Empurra contra a folha fechada: o collider tem que segurar.
            foreach (var step in Push(inward, 1.2f)) yield return step;
            Vector3 stopped = world.LayoutPosition(walker.transform.position);
            float outside = Vector3.Dot(stopped - room.World, inward);
            Require(outside < -.35f, $"A porta fechada deixou o jogador atravessar ({outside:F2} m).");
            Look(Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg, 0f);
            Physics.SyncTransforms();
            interaction.RefreshTarget();
            Require(interaction.Target == door, "A porta saiu da mira depois de empurrar.");
            Require(interaction.TryInteract(), "E não abriu a porta.");
            yield return 1.2f;
            Require(door.OpeningFraction > .8f, $"A porta não abriu ({(door.OpeningFraction * 100f):F0}%).");

            Vector3 inside = room.World + inward * (room.Large ? 4f : 2.2f);
            Look(Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, 0f);
            foreach (var step in WalkTo(new Vector2(inside.x, inside.z))) yield return step;
            Vector3 inRoom = world.LayoutPosition(walker.transform.position);
            var cellInside = SchoolLayout.CellOf(inRoom.x, inRoom.z);
            Require(!SchoolLayout.IsOpen(cellInside.x, cellInside.y),
                $"O jogador não entrou na sala (célula {cellInside} ainda aberta).");
            Require(!world.CanRing(), "O sino poderia tocar com o jogador dentro da sala.");
            int ringInside = world.Ring;
            Require(!world.TryRing(), "O sino tocou com o jogador dentro da sala.");
            Require(world.Ring == ringInside, "O anel avançou dentro da sala.");
            Note($"Dentro da sala ({(room.Large ? "A" : "B")}) em {inRoom:F1}.");
            yield return .4f;
            Shot("07_sala", .008f);
            CheckFurniture(room);
            // A sala grande tem as carteiras de um lado do corredor central:
            // a foto reta mostraria só a parede do fundo. Um giro de 45° para
            // o lado da janela enquadra as fileiras e a mesa do professor.
            float showYaw = Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg + (room.Large ? 45f : 0f);
            Look(showYaw, -8f);
            yield return .2f;
            Shot("11_sala_mobiliada", .006f);

            Require(world.RingPaused, "O contador do sino não pausou dentro da sala.");
            float frozen = world.NextRingIn;
            yield return 1.2f;
            Require(Mathf.Abs(world.NextRingIn - frozen) < .15f,
                $"O contador do sino correu dentro da sala ({frozen:F1} -> {world.NextRingIn:F1}).");

            Vector3 back = -inward;
            Look(Mathf.Atan2(back.x, back.z) * Mathf.Rad2Deg, 0f);
            yield return .4f;
            Shot("08_porta_sala", .008f);

            foreach (var step in WalkTo(new Vector2(anchor.x, anchor.z))) yield return step;
            yield return .3f;
            Require(!world.RingPaused, "O sino continuou pausado no corredor.");
            int before = world.Ring;
            float resume = world.NextRingIn;
            yield return 1f;
            Require(world.Ring == before, "O sino tocou antes da folga de 1,5 s.");
            Require(world.NextRingIn < resume - .4f, "O contador do sino não voltou a correr no corredor.");

            // O sino inicia o deslocamento e adia o rebuild para quando a tela
            // já está escura. A captura do dropout prova o efeito; a comparação
            // das portas carregadas prova que as salas realmente mudaram.
            var doorsBefore = DoorCells();
            Require(world.TryRing(), "O sino não tocou com o jogador no corredor.");
            Require(!world.TryRing(), "O sino tocou de novo durante o deslocamento.");
            var bellClip = SchoolBellAudio.Clip;
            Require(bellClip != null && bellClip.length > 4.5f,
                "O sino não carregou a gravação de 5 s em Resources/Ermo/Audio/sino_escola.wav.");
            Note($"Sino: {bellClip.length:F2} s de gravação.");
            Note($"Sino {world.Ring}: deslocamento iniciado.");
            yield return .16f;
            Shot("10_sino_dropout", .0005f, .12f);
            yield return 1.25f;

            Require(!world.RebuildPending, "O rebuild do sino não terminou.");
            Require(!SchoolShift.Active, "O deslocamento do sino não terminou.");
            Require(world.LastRebuildMilliseconds > 0f, "O rebuild do sino não foi medido.");
            Note($"Rebuild do sino: {world.LastRebuildMilliseconds:F0} ms.");
            Require(world.Ring == before + 1, $"O sino não avançou o anel ({world.Ring}).");
            Vector3 afterRing = world.LayoutPosition(walker.transform.position);
            Require(afterRing.y > -1f, "O jogador caiu depois do sino.");
            Require(world.CanRing(), "O sino deixou o jogador fora do miolo do corredor.");
            Require(!DoorCells().SetEquals(doorsBefore), "As salas carregadas não mudaram depois do sino.");
            Note($"Sino {world.Ring}: salas redistribuídas, chunks {world.LoadedChunkCount}.");
            yield return .3f;
            Shot("09_sino", .008f);

            // Etapa 3: sala bagunçada, luzes, três visitas e final.
            foreach (var step in TestSpecialRooms()) yield return step;
        }

        static IEnumerable<object> TestSpecialRooms()
        {
            for (int level = 1; level <= 3; level++)
            {
                while (world.Busy) yield return .1f;
                if (level == 1)
                {
                    // A primeira visita nasce pelo caminho da exploração
                    // normal, não pelo DebugSpawn do sino. Em seguida, a
                    // segunda tentativa prova a regra de nunca duplicar.
                    Require(world.DebugSpawnSpecialFromChunk(),
                        "A sala especial não nasceu pela exploração do chunk.");
                    yield return .25f;
                    Require(world.SpecialActive,
                        "A sala especial da exploração não ficou ativa.");
                    Require(!world.DebugSpawnSpecialFromChunk(),
                        "Uma segunda sala especial nasceu com a primeira ainda ativa.");
                }
                else
                {
                    Require(world.DebugSpawnSpecialRoom(),
                        $"Não foi possível criar a sala especial {level}/3.");
                    yield return .25f;
                    Require(world.SpecialActive, $"A sala especial {level}/3 não ficou ativa.");
                }
                var plan = world.SpecialPlan;
                Require(plan.Active && plan.Visit == level,
                    $"A visita {level} veio com o nível {plan.Visit}.");

                Vector3 doorWorld = world.LayoutToWorld(plan.Door);
                Vector3 anchor = SchoolLayout.DoorAnchor(plan.Door, plan.Yaw);
                Teleport(new Vector2(anchor.x, anchor.z));
                Vector3 toDoor = plan.Door - world.LayoutPosition(walker.transform.position);
                Look(Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg, 0f);
                foreach (var step in CheckGuideFlicker()) yield return step;
                var lightAudio = world.GetComponent<SchoolLightAudio>();
                Require(lightAudio != null && lightAudio.FlickerVolume > .0001f,
                    $"A crepitação da sala especial {level}/3 não subiu.");
                Note($"Crepitação da sala especial {level}/3: {lightAudio.FlickerVolume:0.000}.");
                yield return .3f;
                Shot($"12_sala_especial_{level}_porta", .002f);

                var door = NearestDoor(doorWorld);
                Require(door != null, $"A porta especial {level}/3 não tem SchoolDoor.");
                var interaction = walker.GetComponent<SchoolInteraction>();
                Physics.SyncTransforms();
                interaction.RefreshTarget();
                Require(interaction.Target == door, $"A mira não escolheu a porta especial {level}/3.");
                Require(interaction.TryInteract(), $"E não abriu a porta especial {level}/3.");
                yield return 1.1f;
                Require(door.OpeningFraction > .8f,
                    $"A porta especial {level}/3 não abriu ({(door.OpeningFraction * 100f):F0}%).");

                Vector3 inward = Inward(plan.Yaw);
                // Foto antes de contar a visita: no nível 3 a entrada já
                // dispara o final e o glitch cobriria a sala.
                Vector3 view = plan.Door + inward * .8f;
                Teleport(new Vector2(view.x, view.z));
                Look(Mathf.Atan2(inward.x, inward.z) * Mathf.Rad2Deg, -5f);
                yield return .15f;
                Shot($"13_sala_especial_{level}", .002f);

                Vector3 inside = plan.Door + inward * 1.6f;
                Teleport(new Vector2(inside.x, inside.z));
                // Um frame depois da entrada a náusea ainda não cobriu a sala;
                // a terceira visita ganha também a foto desse instante.
                if (level == 3)
                {
                    yield return null;
                    Shot("14_final_sala_inicio", .002f);
                }
                yield return .25f;
                Require(world.Visits == level,
                    $"Entrar na sala especial {level}/3 deixou o contador em {world.Visits}.");
                Require(!world.SpecialActive, $"A sala especial {level}/3 continuou ativa depois da entrada.");
                var room = UnityEngine.Object.FindAnyObjectByType<SchoolSpecialRoom>();
                Require(room != null, $"A sala especial {level}/3 não tem SchoolSpecialRoom.");
                Require(room.Level == level && room.TallyCount == level,
                    $"A sala especial {level}/3 mostra nível {room.Level} e {room.TallyCount} riscos.");
                var holder = room.transform.Find(SchoolFurniture.HolderName);
                Require(holder != null && holder.childCount > 0,
                    $"A sala especial {level}/3 não recebeu mobília.");
                Note($"Sala especial {level}/3: {holder.childCount} peças, {room.TallyCount} riscos.");

                if (level < 3) Teleport(new Vector2(anchor.x, anchor.z)); // anchor já está na planta
            }

            Require(world.FinaleActive, "O final da escola não começou na terceira visita.");
            Require(world.NextPhase != null && world.NextPhase.IsValid,
                "A escola não tem uma próxima fase válida para o final.");
            Note("Final da sala bagunçada iniciado.");
            yield return .55f;
            Shot("15_final_sala", .0005f, .5f);
        }

        static Vector3 Inward(int yaw)
        {
            switch (yaw)
            {
                case 0: return Vector3.right;
                case 180: return Vector3.left;
                case 270: return Vector3.forward;
                default: return Vector3.back;
            }
        }

        static void Teleport(Vector2 layout)
        {
            var controller = walker.GetComponent<CharacterController>();
            bool enabled = controller != null && controller.enabled;
            if (enabled) controller.enabled = false;
            walker.transform.position = world.LayoutToWorld(new Vector3(layout.x, .1f, layout.y));
            if (enabled) controller.enabled = true;
            Physics.SyncTransforms();
        }

        static bool FindRoomNear(Vector3 end, out SchoolLayout.Room room, out Vector3 anchor)
        {
            room = default;
            anchor = end;
            bool found = false;
            float best = 60f;
            Vector2Int chunk = SchoolLayout.ChunkOf(end.x, end.z);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var plan = new SchoolLayout(world.Seed, chunk + new Vector2Int(x, z), world.Style, world.Ring);
                foreach (var candidate in plan.Rooms)
                {
                    if (candidate.Special) continue;
                    Vector3 point = SchoolLayout.DoorAnchor(candidate.World, candidate.Yaw);
                    // Só portas no mesmo corredor do jogador, para a caminhada
                    // ser reta e não atravessar parede.
                    if (Mathf.Abs(point.x - end.x) > .5f && Mathf.Abs(point.z - end.z) > .5f) continue;
                    float distance = Vector2.Distance(Flat(point), Flat(end));
                    if (distance >= best) continue;
                    best = distance;
                    room = candidate;
                    anchor = point;
                    found = true;
                }
            }
            return found;
        }

        // A luz do corredor tem que variar de verdade perto da porta especial,
        // e não só mudar de cor. Mede a lâmpada ativa mais próxima do jogador.
        static IEnumerable<object> CheckGuideFlicker()
        {
            var lamps = new List<SchoolLamp>();
            var lights = new List<Light>();
            var minimums = new List<float>();
            var maximums = new List<float>();
            foreach (var lamp in UnityEngine.Object.FindObjectsByType<SchoolLamp>(
                         FindObjectsSortMode.None))
            {
                if (!lamp.isActiveAndEnabled || !lamp.enabled) continue;
                var light = lamp.GetComponent<Light>();
                if (light == null) continue;
                if (Vector3.Distance(lamp.transform.position, walker.transform.position) > 14f)
                    continue;
                lamps.Add(lamp);
                lights.Add(light);
                minimums.Add(float.MaxValue);
                maximums.Add(float.MinValue);
            }
            Require(lamps.Count > 0, "Nenhuma lâmpada ativa perto da porta especial.");

            for (int frame = 0; frame < 40; frame++)
            {
                for (int i = 0; i < lights.Count; i++)
                {
                    minimums[i] = Mathf.Min(minimums[i], lights[i].intensity);
                    maximums[i] = Mathf.Max(maximums[i], lights[i].intensity);
                }
                yield return null;
            }

            int best = -1;
            float range = 0f;
            for (int i = 0; i < lamps.Count; i++)
            {
                float current = maximums[i] - minimums[i];
                if (current <= range) continue;
                range = current;
                best = i;
            }
            Require(best >= 0 && range > .20f,
                $"As lâmpadas do corredor não piscam perto da sala " +
                $"({lamps.Count} lâmpadas, maior variação {range:F2}).");
            Note($"Pisca da aproximação: {lamps.Count} lâmpadas, " +
                 $"maior variação {range:F2} ({minimums[best]:F2}..{maximums[best]:F2}, " +
                 $"a {Vector3.Distance(lamps[best].transform.position, walker.transform.position):F1} m).");
        }

        // A mobília vive como filha da instância da sala; aqui conferimos que
        // ela existe, tem malha/materiais e pelo menos um collider por peça.
        static void CheckFurniture(SchoolLayout.Room room)
        {
            string name = (room.Large ? "Sala A " : "Sala B ") +
                          Mathf.RoundToInt(room.World.x / SchoolLayout.Tile) + "," +
                          Mathf.RoundToInt(room.World.z / SchoolLayout.Tile);
            var go = GameObject.Find(name);
            Require(go != null, $"A sala {name} não está na cena.");
            if (go == null) return;
            var holder = go.transform.Find(SchoolFurniture.HolderName);
            Require(holder != null, $"A sala {name} não recebeu mobília.");
            if (holder == null) return;

            int pieces = holder.childCount, colliders = 0;
            Require(pieces > 0, $"A sala {name} não tem nenhuma peça de mobília.");
            Require(holder.Find(room.Large ? "Mesa professor" : "Mesa secretária") != null,
                $"A sala {name} não tem a peça principal da mobília.");
            foreach (Transform piece in holder)
            {
                var filter = piece.GetComponent<MeshFilter>();
                var renderer = piece.GetComponent<MeshRenderer>();
                Require(filter != null && filter.sharedMesh != null, $"{piece.name} sem malha.");
                Require(renderer != null && renderer.sharedMaterials.Length > 0, $"{piece.name} sem materiais.");
                colliders += piece.GetComponents<BoxCollider>().Length;
            }
            Require(colliders >= pieces, $"Só {colliders} colliders para {pieces} peças na sala {name}.");

            // O forro da sala também precisa segurar o jogador quando ele
            // pula de cima de uma carteira. O raio sai de dentro da sala e
            // tem que bater na caixa invisível em y ~ 3,0.
            Vector3 inward = room.Yaw == 0 ? Vector3.right :
                             room.Yaw == 180 ? Vector3.left :
                             room.Yaw == 270 ? Vector3.forward : Vector3.back;
            Vector3 probe = world.LayoutToWorld(room.World) +
                            inward * (room.Large ? 2f : 1f) + Vector3.up * 1.6f;
            Physics.SyncTransforms();
            Require(Physics.Raycast(probe, Vector3.up, out var ceiling, 2f),
                $"A sala {name} não tem collider de teto.");
            Require(ceiling.point.y > 2.85f && ceiling.point.y < 3.25f,
                $"O collider de teto da sala {name} está em y {ceiling.point.y:F2}.");
            Note($"Mobília da sala {name}: {pieces} peças, {colliders} colliders, " +
                 $"teto em y {ceiling.point.y:F2}.");
        }

        static SchoolDoor NearestDoor(Vector3 point)
        {
            SchoolDoor best = null;
            float distance = 3f;
            foreach (var door in UnityEngine.Object.FindObjectsByType<SchoolDoor>(FindObjectsSortMode.None))
            {
                float current = Vector3.Distance(door.transform.position, point);
                if (current >= distance) continue;
                distance = current;
                best = door;
            }
            return best;
        }

        // Tiles de corredor com porta no mundo carregado. A dobradiça fica a
        // menos de 2 m do centro do tile, então o arredondamento devolve o
        // próprio tile.
        static HashSet<Vector2Int> DoorCells()
        {
            var cells = new HashSet<Vector2Int>();
            foreach (var door in UnityEngine.Object.FindObjectsByType<SchoolDoor>(FindObjectsSortMode.None))
                cells.Add(SchoolLayout.CellOf(door.transform.position.x, door.transform.position.z));
            return cells;
        }

        static IEnumerable<object> WalkTo(Vector2 target)
        {
            float best = float.MaxValue, progressAt = Time.time;
            while (true)
            {
                Vector3 here = world.LayoutPosition(walker.transform.position);
                Vector2 delta = target - Flat(here);
                if (delta.magnitude < .3f) break;
                if (delta.magnitude < best - .05f) { best = delta.magnitude; progressAt = Time.time; }
                Require(Time.time - progressAt < 4f, $"Jogador bloqueado indo para {target}: parou em {here:F2}.");
                Vector3 direction = new Vector3(delta.x, 0f, delta.y).normalized;
                Look(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -3f);
                float speed = Mathf.Min(WalkSpeed, delta.magnitude / Mathf.Max(Time.deltaTime, .001f));
                walker.MoveCharacter(direction * speed, Mathf.Min(Time.deltaTime, .05f));
                Require(walker.transform.position.y > world.transform.position.y - 2f, "O jogador caiu do piso.");
                yield return null;
            }
        }

        // Empurra o jogador numa direção fixa, sem alvo: usado para provar
        // que a folha fechada segura o CharacterController.
        static IEnumerable<object> Push(Vector3 direction, float seconds)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < .0001f) yield break;
            direction.Normalize();
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                walker.MoveCharacter(direction * 3.3f, Mathf.Min(Time.deltaTime, .05f));
                elapsed += Time.deltaTime;
                Require(walker.transform.position.y > world.transform.position.y - 2f, "O jogador caiu do piso.");
                yield return null;
            }
        }

        // Every chunk touching the player's chunk is complete.
        static void CheckStreaming()
        {
            Vector3 feet = world.LayoutPosition(walker.transform.position);
            var chunk = SchoolLayout.ChunkOf(feet.x, feet.z);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var other = chunk + new Vector2Int(x, z);
                float dx = Mathf.Max(Mathf.Abs(feet.x - SchoolLayout.ChunkOrigin(other).x) - SchoolLayout.HalfChunk, 0f);
                float dz = Mathf.Max(Mathf.Abs(feet.z - SchoolLayout.ChunkOrigin(other).z) - SchoolLayout.HalfChunk, 0f);
                if (Mathf.Sqrt(dx * dx + dz * dz) < 8f)
                    Require(world.IsChunkReady(other), $"Chunk {other} incompleto com o jogador perto da borda (em {feet:F1}).");
            }
        }

        static void Hold()
        {
            walker.enabled = false;
            walker.Handheld.enabled = false;
            walker.Handheld.transform.localPosition = Vector3.zero;
            walker.Handheld.transform.localRotation = Quaternion.identity;
        }

        static void Look(float yaw, float pitch)
        {
            walker.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            walker.ViewOrientation.localPosition = Vector3.up * 1.65f;
            walker.ViewOrientation.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        static void Shot(string name, float minimumMean, float maximumMean = 1f)
        {
            var frame = display.ProcessedFrame;
            Require(frame != null && frame.IsCreated(), "A tela Dreamcore não tem imagem.");
            var previous = RenderTexture.active;
            var image = new Texture2D(frame.width, frame.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = frame;
                image.ReadPixels(new Rect(0, 0, frame.width, frame.height), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), image.EncodeToPNG());
                var pixels = image.GetPixels32();
                double sum = 0;
                int dark = 0;
                foreach (var p in pixels)
                {
                    float l = (.2126f * p.r + .7152f * p.g + .0722f * p.b) / 255f;
                    sum += l;
                    if (l < .03f) dark++;
                }
                float mean = (float)(sum / pixels.Length), darkShare = dark / (float)pixels.Length;
                Note($"{name}: brilho médio {mean:0.000}, quase preto {darkShare:P0}, exposição {display.CameraSimulation.ExposureEV:+0.00;-0.00} EV.");
                // No dropout do sino o frame é escuro de propósito: ali a
                // exigência é o contrário, um teto de brilho.
                bool darkExpected = maximumMean < .5f;
                Require(mean >= minimumMean && mean <= maximumMean && (darkExpected || darkShare < .95f),
                    $"Tela inesperada em {name}: brilho {mean:0.000} (faixa {minimumMean:0.000}..{maximumMean:0.000}), {darkShare:P0} preto.");
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);
    }
}
