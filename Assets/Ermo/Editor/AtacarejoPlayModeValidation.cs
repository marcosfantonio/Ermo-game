using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ermo.Editor
{
    // Plays the whole phase in a real Play Mode session, from Atacarejo.unity:
    // 1. the scene builds its own player in the vestibule,
    // 2. the lit row leads to SAÍDA, which opens into the dock vestibule,
    // 3. the normal elevator is called, entered, closed, raised for show and
    //    reopens in the same place,
    // 4. open, enter, leave and close cold room 13,
    // 5. the special elevator at the back of room 13 falls, floats, crashes
    //    and wakes the player lying in Escola.
    // The player walks with its own CharacterController; E goes through the
    // same centre-screen raycast as the keyboard. Frames come from the
    // Dreamcore output (what the screen shows) into Logs/Atacarejo/.
    [InitializeOnLoad]
    public static class AtacarejoPlayModeValidation
    {
        const string Key = "Ermo.AtacarejoSmoke";
        const string ShotDir = "Logs/Atacarejo";
        const float WalkSpeed = 5f;
        static IEnumerator<object> run;
        static string failure;
        static float waitUntil;
        static bool finishing;
        static readonly StringBuilder report = new StringBuilder();
        static FirstPersonWalker walker;
        static AtacarejoWorld market;
        static PixelDisplay display;
        static AtacarejoUse use;

        static AtacarejoPlayModeValidation()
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

        [MenuItem("Ermo/Test Atacarejo Play Mode")]
        public static void RunFromMenu() => Begin();

        // Unity.exe -batchmode -projectPath ... -executeMethod Ermo.Editor.AtacarejoPlayModeValidation.RunBatch
        public static void RunBatch()
        {
            try { Begin(); }
            catch (Exception e)
            {
                Debug.LogError("ERMO ATACAREJO PLAYMODE FAILED: " + e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        static void Begin()
        {
            AtacarejoValidation.Validate();
            EditorSceneManager.OpenScene(AtacarejoWorld.ScenePath);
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
            if (error == null) Debug.Log("ERMO ATACAREJO PLAYMODE PASSED:\n" + report);
            else Debug.LogError("ERMO ATACAREJO PLAYMODE FAILED: " + error + "\n" + report);
            SessionState.SetInt(Key + ".exit", error == null ? 0 : 1);
            run = null;
            EditorApplication.isPlaying = false;
        }

        static void Note(string text)
        {
            report.AppendLine(text);
            Debug.Log("[Atacarejo] " + text);
        }

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        static AtacarejoElevator FindElevator(Vector3 layoutPoint, AtacarejoElevator.Mode mode)
        {
            foreach (var elevator in UnityEngine.Object.FindObjectsByType<AtacarejoElevator>(FindObjectsSortMode.None))
            {
                if (elevator.ElevatorMode != mode) continue;
                Vector3 p = market.LayoutPosition(elevator.transform.position);
                float dx = p.x - layoutPoint.x, dz = p.z - layoutPoint.z;
                if (dx * dx + dz * dz < 16f) return elevator;
            }
            return null;
        }

        static IEnumerator<object> Sequence()
        {
            // 1. Atacarejo.unity starts alone and builds its own player.
            float started = Time.time;
            while (true)
            {
                walker = UnityEngine.Object.FindAnyObjectByType<FirstPersonWalker>();
                market = AtacarejoWorld.Instance;
                if (walker != null && market != null && market.Started && !walker.WakingUp) break;
                Require(Time.time - started < 25f, "O Atacarejo não montou o jogador sozinho.");
                yield return null;
            }
            display = UnityEngine.Object.FindAnyObjectByType<PixelDisplay>();
            use = walker.GetComponent<AtacarejoUse>();
            Require(display != null && use != null, "Tela Dreamcore ou AtacarejoUse ausente no jogador do mercado.");
            Require(UnityEngine.Object.FindAnyObjectByType<WaterPassage>() == null && UnityEngine.Object.FindAnyObjectByType<WaterImmersionEffects>() == null,
                "O mercado não deve depender da água do Sítio (WaterPassage / efeito molhado).");
            Require(UnityEngine.Object.FindObjectsByType<FirstPersonWalker>().Length == 1, "Há mais de um jogador.");
            Require(walker.View.isActiveAndEnabled, "A câmera do olho está desligada no mercado.");
            Require(walker.View.clearFlags == CameraClearFlags.SolidColor && RenderSettings.skybox == null, "Céu aparecendo no mercado.");
            Require(walker.View.backgroundColor.maxColorComponent < .25f && RenderSettings.fogColor.maxColorComponent < .25f, "O fundo do mercado está claro demais.");
            Vector3 spawn = market.LayoutPosition(walker.transform.position);
            Require(Vector2.Distance(Flat(spawn), Flat(AtacarejoLayout.Spawn)) < .6f, $"Nasceu fora do vestíbulo: {spawn}.");
            Note($"Vestíbulo: a cena montou o próprio jogador em {spawn:F2}, setor {market.CurrentSector}.");
            Hold();
            Look(0f, -3f);
            yield return 1.5f;
            Shot("01_vestibulo", .06f);

            // 2. Follow the lights to the SAÍDA door; it opens into the dock vestibule.
            int stepsBefore = market.Sound.StepsPlayed;
            foreach (var step in WalkTo(new Vector2(1.8f, -8f), new Vector2(1.8f, -2f), new Vector2(4f, -2f), new Vector2(4f, 12f))) yield return step;
            Require(market.Sound.StepsPlayed - stepsBefore >= 8, $"Poucos passos de sapato: {market.Sound.StepsPlayed - stepsBefore} em 22 m.");
            Note($"Passos: {market.Sound.StepsPlayed - stepsBefore} passos de sapato em 22 m de corredor.");
            Look(0f, -3f); yield return 1f;
            Shot("02_corredor_aceso", .06f);
            Look(90f, -3f); yield return 1f;
            Shot("03_corredor_lateral_apagado", .015f);
            foreach (var step in WalkTo(new Vector2(4f, 26f))) yield return step;
            Look(0f, 6f); yield return 1f;
            Shot("04_placas_saida_e_13", .06f);
            foreach (var step in WalkTo(new Vector2(4f, 32f))) yield return step;
            Look(90f, -2f); yield return 1.2f;
            Shot("05_rota_azul_para_13", .03f);
            foreach (var step in WalkTo(new Vector2(4f, 57.4f))) yield return step;
            Look(0f, 4f); yield return 1.2f;
            Shot("06_saida", .08f);
            foreach (var step in WalkTo(new Vector2(4f, 59.6f))) yield return step;
            LookAtWorld(market.LayoutToWorld(new Vector3(4f, 1.4f, 62f)));
            yield return .3f;
            var exitDoor = use.Probe(false) as AtacarejoExitDoor;
            Require(exitDoor != null && exitDoor.Destination == AtacarejoExitDoor.Leads.BackToVestibule && use.PromptText == "Aperte E para sair",
                "A porta SAÍDA não oferece \"Aperte E para sair\".");
            Require(use.Activate(), "A porta SAÍDA recusou o E.");
            yield return null;
            Require(!market.Looping, "A porta SAÍDA não deve mais devolver ao vestíbulo diretamente.");
            started = Time.time;
            while (!exitDoor.IsOpen)
            {
                Require(Time.time - started < 5f, "A porta SAÍDA não terminou de abrir.");
                yield return null;
            }
            Note("Saída: a porta abriu para a antessala; o elevador normal fica no fundo.");

            // Walk through the open SAÍDA into the loading-dock vestibule.
            foreach (var step in WalkTo(new Vector2(4f, 62f), new Vector2(4f, 63.4f))) yield return step;
            var normal = FindElevator(new Vector3(4f, 0f, 64.93f), AtacarejoElevator.Mode.Normal);
            Require(normal != null && normal.Rig != null, "O elevador normal da antessala não foi construído.");
            LookAtWorld(normal.Rig.ExternalButton.transform.position);
            yield return .35f;
            var callButton = use.Probe(false) as ElevatorButton;
            Require(callButton == normal.Rig.ExternalButton && callButton.Inside == false &&
                    use.PromptText == "Aperte E para chamar o elevador",
                "O botão externo do elevador normal não oferece o prompt de chamar.");
            Require(use.Activate(), "O botão externo do elevador normal recusou o E.");
            yield return null;
            started = Time.time;
            while (normal.CurrentState != AtacarejoElevator.State.Open)
            {
                Require(Time.time - started < 8f, "As portas do elevador normal não abriram.");
                yield return null;
            }
            Shot("06b_elevador_normal_aberto", .01f);

            // Enter the cab; the doors close on their own.
            Vector3 normalInsideWorld = normal.transform.TransformPoint(new Vector3(0f, 0f, .85f));
            foreach (var step in WalkTo(Flat(market.LayoutPosition(normalInsideWorld)))) yield return step;
            started = Time.time;
            while (normal.CurrentState != AtacarejoElevator.State.ReadyInside)
            {
                Require(Time.time - started < 8f, "As portas do elevador normal não fecharam sozinhas com o jogador dentro.");
                yield return null;
            }
            LookAtWorld(normal.Rig.InternalButton.transform.position);
            yield return .3f;
            var internalButton = use.Probe(false) as ElevatorButton;
            Require(internalButton == normal.Rig.InternalButton && internalButton.Inside &&
                    use.PromptText == "Aperte E para subir",
                "O botão interno do elevador normal não oferece o prompt de subir.");
            Vector3 normalRidePos = market.LayoutPosition(walker.transform.position);
            float normalRideYaw = walker.transform.eulerAngles.y;
            float normalRidePitch = walker.LookPitch;
            var pause = walker.GetComponent<PauseMenu>();
            Require(pause != null, "PauseMenu ausente no jogador do mercado.");
            Require(use.Activate(), "O botão interno do elevador normal recusou o E.");
            yield return null;
            Require(normal.CurrentState == AtacarejoElevator.State.RidingNormal, "O elevador normal não iniciou a subida falsa.");
            Require(walker.InputLocked && pause.Blocked, "A viagem normal não travou os controles e a pausa.");
            started = Time.time;
            while (normal.CurrentState == AtacarejoElevator.State.RidingNormal ||
                   normal.CurrentState == AtacarejoElevator.State.Opening)
            {
                Require(Time.time - started < 25f, "A viagem normal não terminou.");
                yield return null;
            }
            Require(normal.CurrentState == AtacarejoElevator.State.Open, "O elevador normal não reabriu no mesmo lugar.");
            Vector3 normalAfter = market.LayoutPosition(walker.transform.position);
            Require(Vector2.Distance(Flat(normalRidePos), Flat(normalAfter)) < .08f,
                $"A viagem normal deslocou o jogador: {normalRidePos:F2} -> {normalAfter:F2}.");
            Require(Mathf.Abs(Mathf.DeltaAngle(normalRideYaw, walker.transform.eulerAngles.y)) < 1f &&
                    Mathf.Abs(normalRidePitch - walker.LookPitch) < 1f,
                "A viagem normal não restaurou a direção do olhar.");
            Require(!walker.InputLocked && !pause.Blocked && !walker.TraversalActive,
                "A viagem normal não devolveu os controles.");
            Require(!market.Looping && SceneManager.GetActiveScene().path == AtacarejoWorld.ScenePath,
                "A viagem normal não deveria trocar de cena nem voltar ao vestíbulo.");
            Shot("06c_elevador_normal_reaberto", .01f);
            Note("Elevador normal: chamou, entrou, portas fecharam, subiu com tremor, tocou chegada e reabriu no mesmo lugar.");
            foreach (var step in WalkTo(new Vector2(4f, 63.4f), new Vector2(4f, 62f), new Vector2(4f, 60f))) yield return step;

            // 3. Cold room 13: the active slot is the nearest one that passes
            // the 800 m passage curve; the layout test walks the whole route,
            // here the player jumps to the active room so the test stays short.
            Vector2 spawnPoint = new Vector2(AtacarejoLayout.Spawn.x, AtacarejoLayout.Spawn.z);
            Require(AtacarejoLayout.TryNearestColdRoom(market.Seed, spawnPoint, 30, out int coldSlotX, out int coldSlotY, out _),
                "Nenhuma câmara 13 ativa encontrada no mercado.");
            float ox = coldSlotX * AtacarejoLayout.LandmarkPeriodMeters;
            float oz = coldSlotY * AtacarejoLayout.LandmarkPeriodMeters;
            Vector3 coldSpot = new Vector3(100.4f + ox, 0.1f, 103f + oz);
            market.RevealFrigorifico(coldSpot);
            walker.Teleport(market.LayoutToWorld(coldSpot), 90f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Vector3 coldDoorPoint = market.LayoutToWorld(new Vector3(AtacarejoLayout.ColdDoor.x + ox, 1.2f,
                AtacarejoLayout.ColdDoor.z + AtacarejoLayout.ColdFirstShift.z + oz));
            LookAtWorld(coldDoorPoint); yield return .6f;
            Shot("07_porta_13_fechada", .03f);
            var door = use.Probe(false) as ColdDoor;
            Require(door != null && use.PromptText == "Aperte E para abrir a câmara", "A porta da câmara 13 não responde ao E.");
            use.Activate();
            yield return 1.3f;
            Require(door.IsOpen && door.Angle > 85f, $"A porta abriu só {door.Angle:0} graus.");
            Require(!Physics.Raycast(walker.View.transform.position, walker.View.transform.forward, out var leaf, 1.2f) ||
                    leaf.collider.GetComponentInParent<ColdDoor>() == null, "A folha da porta ficou na frente da câmera.");
            Shot("08_porta_13_aberta", .03f);
            foreach (var step in WalkTo(new Vector2(104.6f + ox, 103.6f + oz))) yield return step;
            Look(100f, -6f); yield return 1f;
            Shot("09_dentro_da_camara_13", .02f);
            foreach (var step in WalkTo(new Vector2(100.4f + ox, 103f + oz))) yield return step;
            LookAtWorld(coldDoorPoint); yield return .4f;
            Require(use.Probe(false) == door && use.PromptText == "Aperte E para fechar a câmara", "Não dá para fechar a câmara de fora.");
            use.Activate();
            yield return 1.3f;
            Require(!door.IsOpen && door.Angle < 1f, "A porta da câmara não fechou.");
            Note("Câmara 13: abriu com E, folha girou na dobradiça, entrou, saiu e fechou com E.");
            LookAtWorld(coldDoorPoint); yield return .3f;
            Require(use.Probe(false) == door, "A porta da câmara sumiu da mira.");
            use.Activate();
            yield return 1.3f;
            Require(door.IsOpen, "A porta da câmara não reabriu.");

            // 4. The special elevator replaces the old staff door at the back wall.
            foreach (var step in WalkTo(new Vector2(104.6f + ox, 103.6f + oz), new Vector2(106.4f + ox, 103f + oz))) yield return step;
            var special = FindElevator(new Vector3(AtacarejoLayout.NextDoor.x - .26f + ox, 0f,
                AtacarejoLayout.NextDoor.z + AtacarejoLayout.ColdFirstShift.z + oz),
                AtacarejoElevator.Mode.SchoolDescent);
            Require(special != null && special.Rig != null, "O elevador especial do fundo da câmara 13 não foi construído.");
            Require(special.Rig.TunnelRoot != null,
                "O elevador especial não tem o túnel escuro cavado sob o piso.");
            Require(special.Rig.HasEmergencyLighting,
                "O elevador especial não tem as luzes de emergência vermelhas.");
            Vector3 specialButton = special.Rig.ExternalButton.transform.position;
            Vector3 specialButtonLayout = market.LayoutPosition(specialButton);
            Vector2 specialStand = new Vector2(specialButtonLayout.x - .95f, specialButtonLayout.z);
            foreach (var step in WalkTo(new Vector2(106.55f + ox, 103f + oz), specialStand)) yield return step;
            LookAtWorld(specialButton);
            yield return .35f;
            var specialCall = use.Probe(false) as ElevatorButton;
            Require(specialCall == special.Rig.ExternalButton && specialCall.Inside == false &&
                    use.PromptText == "Aperte E para chamar o elevador",
                "O botão externo do elevador especial não oferece o prompt de chamar.");
            Require(use.Activate(), "O botão externo do elevador especial recusou o E.");
            yield return null;
            started = Time.time;
            while (special.CurrentState != AtacarejoElevator.State.Open)
            {
                Require(Time.time - started < 8f, "As portas do elevador especial não abriram.");
                yield return null;
            }
            Shot("10_elevador_especial_aberto", .008f);

            // Enter the cab; the doors close on their own.
            Vector3 specialInsideWorld = special.transform.TransformPoint(new Vector3(0f, 0f, .85f));
            Vector2 specialInside = Flat(market.LayoutPosition(specialInsideWorld));
            foreach (var step in WalkTo(new Vector2(106.9f + ox, 103f + oz), specialInside)) yield return step;
            started = Time.time;
            while (special.CurrentState != AtacarejoElevator.State.ReadyInside)
            {
                Require(Time.time - started < 8f, "As portas do elevador especial não fecharam sozinhas com o jogador dentro.");
                yield return null;
            }
            LookAtWorld(special.Rig.InternalButton.transform.position);
            yield return .35f;
            var specialInternal = use.Probe(false) as ElevatorButton;
            Require(specialInternal == special.Rig.InternalButton && specialInternal.Inside &&
                    use.PromptText == "Aperte E para descer",
                "O botão interno do elevador especial não oferece o prompt de descer.");
            Shot("11_elevador_especial_cabine", .006f);

            // 5. The special descent ends in Escola with the lying arrival.
            var next = UnityEngine.Object.FindAnyObjectByType<AtacarejoBootstrap>().NextPhase;
            int transitions = PhaseTransition.Completed;
            int linesBefore = market.Announcer.LinesSpoken;
            var pauseSpecial = walker.GetComponent<PauseMenu>();
            Require(use.Activate(), "O botão interno do elevador especial recusou o E.");
            yield return null;
            Require(special.CurrentState == AtacarejoElevator.State.Descending, "O elevador especial não iniciou a descida.");
            Require(walker.InputLocked && pauseSpecial.Blocked, "A descida especial não travou os controles e a pausa.");
            Require(!PhaseTransition.Busy && !market.Departing, "A transição começou antes do impacto e do fade.");
            float descentStart = Time.time;
            bool beganTransition = false;
            Transform specialCab = special.Rig.CabVisual;
            float maxCabDrop = 0f;
            while (AtacarejoWorld.Instance == market && SceneManager.GetActiveScene().path == AtacarejoWorld.ScenePath)
            {
                if (PhaseTransition.Busy) beganTransition = true;
                if (specialCab != null)
                    maxCabDrop = Mathf.Max(maxCabDrop, -specialCab.localPosition.y);
                Require(Time.time - descentStart < 45f, "A descida do elevador especial não terminou.");
                yield return null;
            }
            Require(beganTransition, "O elevador especial não acionou a transição de fase.");
            Require(maxCabDrop > AtacarejoElevatorRig.FallDropDistance * .8f,
                $"A cabine do elevador especial não despencou pelo túnel (desceu só {maxCabDrop:0.0} m).");
            started = Time.time;
            while (PhaseTransition.Busy)
            {
                Require(Time.time - started < 20f, "A transição para a próxima fase não terminou.");
                yield return null;
            }
            Require(PhaseTransition.Completed == transitions + 1, "A transição não foi concluída.");
            Require(SceneManager.GetActiveScene().path == next.scenePath,
                $"Cena ativa {SceneManager.GetActiveScene().path}, esperava {next.scenePath}.");
            Require(AtacarejoWorld.Instance == null, "O mercado continuou carregado depois da transição.");
            Note($"Transição: elevador especial → {next} em {Time.time - started:0.0} s.");

            walker = UnityEngine.Object.FindAnyObjectByType<FirstPersonWalker>();
            Require(walker != null, "A próxima fase não criou o jogador.");
            if (next.scenePath == SchoolWorld.ScenePath)
            {
                Require(SchoolWorld.Instance != null && SchoolWorld.Instance.Started, "A escola não iniciou depois do elevador.");
                Require(walker.WakingUp, "O elevador especial não acordou o jogador deitado na Escola.");
                Require(walker.transform.position.y > -2f, "O jogador não chegou ao piso da escola.");
            }
            started = Time.time;
            while (walker != null && walker.WakingUp)
            {
                Require(Time.time - started < 15f, "A próxima fase não terminou de acordar o jogador.");
                yield return null;
            }
            display = UnityEngine.Object.FindAnyObjectByType<PixelDisplay>();
            Require(UnityEngine.Object.FindObjectsByType<FirstPersonWalker>().Length == 1, "Há mais de um jogador na próxima fase.");
            int listeners = 0;
            foreach (var listener in UnityEngine.Object.FindObjectsByType<AudioListener>())
                if (listener.isActiveAndEnabled) listeners++;
            Require(listeners == 1, $"{listeners} AudioListeners ativos na próxima fase.");
            Hold();
            Look(walker.transform.eulerAngles.y, -3f);
            yield return 2.5f;
            Shot("12_escola_depois_do_elevador", .001f, .97f);
            Note($"Próxima fase: jogador em {walker.transform.position:F1}, 1 AudioListener, {PhaseTransition.Completed} transições, {linesBefore} falas no mercado antes do elevador.");
        }

        // Scripted control: the walker's own Update needs a focused, locked
        // cursor, which a batch editor does not have. Movement still goes
        // through FirstPersonWalker.MoveCharacter and its CharacterController.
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

        static void LookAtWorld(Vector3 target)
        {
            Vector3 eye = walker.transform.position + Vector3.up * 1.65f;
            Vector3 delta = target - eye;
            float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            float pitch = -Mathf.Atan2(delta.y, Mathf.Max(horizontal, .001f)) * Mathf.Rad2Deg;
            Look(yaw, Mathf.Clamp(pitch, -80f, 80f));
        }

        static IEnumerable<object> WalkTo(params Vector2[] points)
        {
            foreach (var target in points)
            {
                float best = float.MaxValue, progressAt = Time.time;
                while (true)
                {
                    Vector3 here = market.LayoutPosition(walker.transform.position);
                    Vector2 delta = target - Flat(here);
                    if (delta.magnitude < .3f) break;
                    if (delta.magnitude < best - .05f) { best = delta.magnitude; progressAt = Time.time; }
                    Require(Time.time - progressAt < 3f, $"Jogador bloqueado indo para {target}: parou em {here:F2}.");
                    Vector3 direction = new Vector3(delta.x, 0f, delta.y).normalized;
                    Look(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, -3f);
                    float speed = Mathf.Min(WalkSpeed, delta.magnitude / Mathf.Max(Time.deltaTime, .001f));
                    walker.MoveCharacter(direction * speed, Mathf.Min(Time.deltaTime, .05f));
                    CheckStreaming();
                    yield return null;
                }
            }
        }

        // The rule: any sector within 12 m of the feet is complete.
        static void CheckStreaming()
        {
            Vector3 feet = market.LayoutPosition(walker.transform.position);
            var cell = AtacarejoLayout.SectorOf(feet.x, feet.z);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var other = cell + new Vector2Int(x, z);
                Vector3 center = AtacarejoLayout.SectorOrigin(other);
                float dx = Mathf.Max(Mathf.Abs(feet.x - center.x) - AtacarejoLayout.Half, 0f);
                float dz = Mathf.Max(Mathf.Abs(feet.z - center.z) - AtacarejoLayout.Half, 0f);
                if (Mathf.Sqrt(dx * dx + dz * dz) < 8f)
                    Require(market.IsSectorReady(other), $"Setor {other} ainda incompleto com o jogador a {Mathf.Sqrt(dx * dx + dz * dz):0.0} m da borda (em {feet:F1}).");
            }
            Require(walker.transform.position.y > market.transform.position.y - 2f, "O jogador caiu do piso.");
        }

        static void Shot(string name, float minimumMean, float maxDark = .92f)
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
                double sum = 0, r = 0, b = 0;
                int dark = 0;
                foreach (var p in pixels)
                {
                    float l = (.2126f * p.r + .7152f * p.g + .0722f * p.b) / 255f;
                    sum += l; r += p.r; b += p.b;
                    if (l < .03f) dark++;
                }
                float mean = (float)(sum / pixels.Length), darkShare = dark / (float)pixels.Length;
                float blue = (float)((b - r) / pixels.Length / 255.0);
                Note($"{name}: brilho médio {mean:0.000}, pixels quase pretos {darkShare:P0}, azul-vermelho {blue:+0.000;-0.000}, exposição {display.CameraSimulation.ExposureEV:+0.00;-0.00} EV.");
                Require(mean >= minimumMean && darkShare < maxDark, $"Tela escura em {name}: brilho {mean:0.000} (mínimo {minimumMean:0.000}), {darkShare:P0} preto.");
                // Sky check only before the cold route: from 07 on, the blue of
                // room 13 and the school green are on purpose.
                if (string.CompareOrdinal(name, "07") < 0) Require(blue < .06f, $"Azul de céu aparecendo no mercado em {name}.");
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
