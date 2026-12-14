using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ermo.Editor
{
    // Layout, scene, shader and play-mode checks for the 1985 mall.
    [InitializeOnLoad]
    public static class ShoppingValidation
    {
        private const string Key = "Ermo.ShoppingBatch";
        private const string ScenePath = "Assets/Ermo/Scenes/Shopping.unity";

        static ShoppingValidation()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        [MenuItem("Ermo/Debug/Ir para a Porta da Sala de Cinema Anômala")]
        public static void DebugEnterAnomalousCinema()
        {
            var world = ShoppingWorld.Instance;
            if (!Application.isPlaying || world == null || world.Corridor == null || !world.Corridor.Ready)
            {
                Debug.LogWarning("ERMO SHOPPING: inicie o Play e digite 'cinema' para usar o atalho da porta anômala.");
                return;
            }
            world.DebugEnterAnomalousCinema();
        }

        [MenuItem("Ermo/Validate Shopping Layout")]
        public static void ValidateLayout()
        {
            var baseline = new ShoppingLayout(ShoppingLayout.DefaultSeed);
            var rebuilt = new ShoppingLayout(ShoppingLayout.DefaultSeed);
            baseline.Validate();
            rebuilt.Validate();
            Require(baseline.stores.Count == 16, "Shopping must have sixteen stores.");
            int ground = 0, upper = 0;
            var names = new HashSet<string>();
            for (int i = 0; i < baseline.stores.Count; i++)
            {
                var store = baseline.stores[i];
                var copy = rebuilt.stores[i];
                Require(store.name == copy.name && store.centerZ == copy.centerZ && store.side == copy.side,
                    "Store layout is not deterministic.");
                Require(names.Add(store.name), "Duplicate store name: " + store.name);
                if (store.floor == 0) ground++; else upper++;
                Require(Mathf.Abs(store.centerZ) < ShoppingLayout.HalfLength, "Store leaves the mall length.");
            }
            Require(ground == 8 && upper == 8, "Shopping must have eight stores per floor.");
            Require(baseline.escalators.Count == 2, "Shopping needs two escalators.");
            Require(baseline.escalators[0].upper.x < 0f && baseline.escalators[1].upper.x < 0f &&
                Mathf.Abs(baseline.escalators[0].lower.x - baseline.escalators[1].lower.x) < .01f &&
                baseline.escalators[0].down != baseline.escalators[1].down,
                "Escalators must be a parallel pair, one up and one down.");
            Require(Vector3.Distance(baseline.spawn, ShoppingLayout.DefaultSpawn) < .001f,
                "Spawn moved away from the south concourse.");

            // Procedural corridor plan: deterministic, door more frequent than
            // escalator, and never both on the same bay.
            var corridor = ScriptableObject.CreateInstance<ShoppingCorridorSettings>();
            try
            {
                corridor.Validate();
                Require(corridor.variations != null && corridor.variations.Length >= 3,
                    "Corridor needs at least three store variations.");
                Require(corridor.doorInterval < corridor.escalatorInterval,
                    "Corridor doors must be more frequent than escalators.");
                Require(corridor.specialInterval > corridor.escalatorInterval,
                    "Corridor specials must be rarer than escalators.");
                Require(corridor.upperFloor && corridor.UpperFloorY > corridor.ceilingHeight,
                    "Corridor second floor must sit above the ground ceiling.");
                Require(corridor.PoolSize >= corridor.chunksAhead + corridor.chunksBehind + 1,
                    "Corridor pool is too small for its streaming window.");
                int doors = 0, escalators = 0, specials = 0;
                int last = Mathf.Max(96, corridor.specialInterval * 4);
                for (int index = 0; index <= last; index++)
                {
                    var first = new ShoppingCorridorPlan(corridor, index);
                    var second = new ShoppingCorridorPlan(corridor, index);
                    Require(first.escalatorEast == second.escalatorEast &&
                        first.escalatorWest == second.escalatorWest &&
                        first.doorEast == second.doorEast && first.doorWest == second.doorWest &&
                        first.special == second.special &&
                        first.variationEast0 == second.variationEast0 &&
                        first.variationWest1 == second.variationWest1,
                        "Corridor plan is not deterministic at chunk " + index + ".");
                    bool special = index > 0 && index % corridor.specialInterval == 0;
                    bool escalator = !special && index > 0 && index % corridor.escalatorInterval == 0;
                    bool door = !special && !escalator && index > 0 && index % corridor.doorInterval == 0;
                    Require(first.IsSpecial == special, "Corridor special interval is wrong at chunk " + index + ".");
                    Require(first.HasEscalator == escalator, "Corridor escalator interval is wrong at chunk " + index + ".");
                    Require(first.HasDoor == door, "Corridor door interval is wrong at chunk " + index + ".");
                    if (special) specials++;
                    if (escalator) escalators++;
                    if (door) doors++;
                    if (special)
                        Require(first.special == ShoppingCorridorSpecial.Arcade ||
                            first.special == ShoppingCorridorSpecial.FoodCourt,
                            "A special segment has no arcade or food court at chunk " + index + ".");
                    for (int side = -1; side <= 1; side += 2)
                        Require(!(first.EscalatorOn(side) && first.DoorOn(side)),
                            "A corridor door overlaps an escalator at chunk " + index + ".");
                    var upperPlan = new ShoppingCorridorPlan(corridor, index, false);
                    Require(!upperPlan.HasDoor, "The second floor must not have doors at chunk " + index + ".");
                    Require(upperPlan.IsSpecial == special,
                        "The second floor must keep the same specials at chunk " + index + ".");
                }
                Require(doors > escalators, "Corridor doors are not visibly more frequent than escalators.");
                Require(escalators > specials, "Corridor specials are not rarer than escalators.");
                // A different set of intervals must change the plan without a
                // code edit; this is the configurable-frequency acceptance check.
                var alternate = ScriptableObject.CreateInstance<ShoppingCorridorSettings>();
                try
                {
                    alternate.doorInterval = 3;
                    alternate.escalatorInterval = 9;
                    alternate.Validate();
                    Require(new ShoppingCorridorPlan(alternate, 3).HasDoor !=
                        new ShoppingCorridorPlan(corridor, 3).HasDoor,
                        "Corridor plan ignores its configurable intervals.");
                }
                finally { UnityEngine.Object.DestroyImmediate(alternate); }

                // Cinema anomalies: configurable, deterministic, and derived from
                // seed + door identity. A chance of 1 is a useful test hook.
                Require(corridor.cinemaAnomalyChance >= 0f && corridor.cinemaAnomalyChance <= 1f,
                    "Cinema anomaly chance must be between 0 and 1.");
                Require(corridor.cinemaSlitWidth > .56f,
                    "Cinema slit is narrower than the player capsule.");
                Require(corridor.cinemaCrackVisibleDistance > 0f &&
                    corridor.cinemaCrackWidth > 0f && corridor.cinemaCrackHeight > 0f,
                    "Cinema crack parameters are invalid.");
                Require(corridor.cinemaTransitionLength >= 4f &&
                    corridor.cinemaTransitionWidth >= 1.6f,
                    "Cinema transition corridor is too small.");
                Require(corridor.cinemaNextPhase != null && corridor.cinemaNextPhase.IsValid,
                    "Cinema next phase is not configured.");
                Require(ShoppingCinemaFeeds.FeedCount >= 5, "Cinema needs at least five feed designs.");
                Require(ShoppingCorridorPlan.IsAnomaly(corridor, 40, 1) ==
                    ShoppingCorridorPlan.IsAnomaly(corridor, 40, 1),
                    "Cinema anomaly flag is not deterministic.");
                var cinemaTest = ScriptableObject.CreateInstance<ShoppingCorridorSettings>();
                try
                {
                    cinemaTest.cinemaAnomalyChance = 1f;
                    cinemaTest.Validate();
                    Require(ShoppingCorridorPlan.IsAnomaly(cinemaTest, 40, 1) &&
                        ShoppingCorridorPlan.IsAnomaly(cinemaTest, 41, -1),
                        "Cinema anomaly chance of 1 did not mark the doors.");
                    cinemaTest.cinemaAnomalyChance = 0f;
                    cinemaTest.Validate();
                    Require(!ShoppingCorridorPlan.IsAnomaly(cinemaTest, 40, 1) &&
                        !ShoppingCorridorPlan.IsAnomaly(cinemaTest, 41, -1),
                        "Cinema anomaly chance of 0 still marked a door.");
                    Require(ShoppingCorridorPlan.SecurityFeed(cinemaTest, 40, 1, 5) ==
                        ShoppingCorridorPlan.SecurityFeed(cinemaTest, 40, 1, 5),
                        "Cinema security feed selection is not deterministic.");
                    Require(ShoppingCorridorPlan.SecurityFeed(cinemaTest, 40, 1, 5) >= 0 &&
                        ShoppingCorridorPlan.SecurityFeed(cinemaTest, 40, 1, 5) < 5,
                        "Cinema security feed index is out of range.");
                }
                finally { UnityEngine.Object.DestroyImmediate(cinemaTest); }
            }
            finally { UnityEngine.Object.DestroyImmediate(corridor); }

            foreach (string shaderName in new[] { "Assets/Ermo/Resources/Ermo/MallSurface.shader",
                "Assets/Ermo/Resources/Ermo/MallNeon.shader",
                "Assets/Ermo/Resources/Ermo/MallCinema.shader" })
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderName);
                Require(shader != null, "Missing mall shader: " + shaderName);
                Require(!ShaderUtil.ShaderHasError(shader), "Shader has errors: " + shaderName);
            }
            Require(Resources.Load<Shader>("Ermo/MallSurface") != null, "Mall surface shader is not in Resources.");
            Require(Resources.Load<Shader>("Ermo/MallNeon") != null, "Mall neon shader is not in Resources.");
            Require(Resources.Load<Shader>("Ermo/MallCinema") != null, "Mall cinema shader is not in Resources.");
            bool listed = false;
            foreach (var scene in EditorBuildSettings.scenes)
                if (scene.path == ScenePath) listed = scene.enabled;
            Require(listed, "Shopping.unity is not enabled in the build settings.");
            Require(File.Exists(ScenePath), "Shopping.unity is missing.");
            Debug.Log("ERMO SHOPPING LAYOUT PASSED: 16 deterministic storefronts, one up / one down parallel escalators, mall shaders and build settings.");
        }

        // Batch entry point: rebuilds the scene, then runs the play-mode physics,
        // lighting, audio and presentation checks below.
        public static void RunBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor.");
            ShoppingSceneBuilder.Build();
            ValidateLayout();
            AssetDatabase.Refresh();
            EditorSettings.enterPlayModeOptionsEnabled = false;
            EditorSceneManager.OpenScene(ScenePath);
            Require(UnityEngine.Object.FindFirstObjectByType<ShoppingWorld>() != null,
                "Shopping scene lost its ShoppingWorld component.");
            Require(UnityEngine.Object.FindFirstObjectByType<ShoppingBootstrap>() != null,
                "Shopping scene lost its ShoppingBootstrap component.");
            var sceneWorld = UnityEngine.Object.FindFirstObjectByType<ShoppingWorld>();
            Require(sceneWorld.CorridorSettings != null,
                "Shopping scene has no corridor settings asset assigned.");
            var volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
            Require(volume != null && volume.gameObject.layer == 31 && volume.priority > 100f,
                "Shopping bloom volume must be on layer 31 above the Cyber-shot volume.");
            Require(volume.sharedProfile != null && volume.sharedProfile.TryGet<Bloom>(out var bloom) &&
                bloom.intensity.overrideState && bloom.intensity.value > .2f,
                "Shopping bloom profile has no active bloom override.");
            SessionState.SetBool(Key, true);
            SessionState.SetFloat(Key + ".started", (float)EditorApplication.timeSinceStartup);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            var world = ShoppingWorld.Instance;
            var walker = UnityEngine.Object.FindFirstObjectByType<FirstPersonWalker>();
            var display = UnityEngine.Object.FindFirstObjectByType<PixelDisplay>();
            if (!EditorApplication.isPlaying || world == null || !world.Ready || walker == null || display == null)
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Key + ".started", 0) > 240)
                    Finish("Timeout building the shopping scene.");
                return;
            }
            try
            {
                Physics.SyncTransforms();
                world.Validate();
                Require(world.StoreCount == 16, "Shopping did not build sixteen stores.");
                Require(world.LightCount >= 30 && world.SignCount >= 40,
                    "Shopping is missing lights or signs: " + world.LightCount + " / " + world.SignCount);
                // The mall carries illuminated sign cabinets only; no lettering
                // of any kind is allowed anywhere in the scene.
                Require(world.GetComponentsInChildren<TextMesh>(true).Length == 0 &&
                    world.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length == 0,
                    "Shopping must not place text in the scene.");

                // Spawn must be a clear, level piece of concourse.
                Vector3 spawn = world.Spawn;
                Require(FloorUnder(spawn + Vector3.up * 2.4f, 4f, out var floor), "Spawn has no floor.");
                Require(Mathf.Abs(floor.point.y - (world.FloorY + .0f)) < .12f,
                    "Spawn floor is not the concourse floor: " + floor.point.y.ToString("F2") + " on " +
                    floor.collider.name + " from " + spawn);
                bool blocked = false;
                foreach (var hit in Physics.OverlapCapsule(spawn + Vector3.up * .5f, spawn + Vector3.up * 1.55f, .3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (hit.GetComponent<CharacterController>() != null) continue;
                    blocked = true;
                }
                Require(!blocked, "Spawn is blocked.");

                // Upper gallery exists above the escalator landing.
                Vector3 upper = world.EscalatorUpper(0);
                Require(Physics.Raycast(upper + Vector3.up * 2f, Vector3.down, out var gallery, 3f),
                    "Upper escalator landing has no gallery floor.");
                Require(Mathf.Abs(gallery.point.y - world.UpperFloorY) < .2f, "Upper gallery is at the wrong height.");

                // Walk the real character controller up the first escalator.
                var controller = walker.GetComponent<CharacterController>();
                Require(controller != null, "Shopping player has no CharacterController.");
                walker.MenuOpen = true;
                typeof(FirstPersonWalker).GetField("wakeStartedAt",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(walker, Time.unscaledTime - 3f);
                var escalator = world.Layout.escalators[0];
                Vector3 start = world.transform.TransformPoint(escalator.lower) + Vector3.up * .15f;
                walker.SetTraversalPose(start + new Vector3(1.2f, 0f, 0f), 0f, 0f);
                Physics.SyncTransforms();
                for (int step = 0; step < 900 && walker.transform.position.y < world.UpperFloorY - .05f; step++)
                    walker.MoveCharacter(Vector3.left * 3.2f, 1f / 60f);
                Require(walker.transform.position.y > world.UpperFloorY - .15f,
                    "Escalator ramp is not walkable: " + walker.transform.position);
                for (int step = 0; step < 240; step++) walker.MoveCharacter(Vector3.left * 3f, 1f / 60f);
                Require(walker.Grounded && walker.transform.position.y > world.UpperFloorY - .2f,
                    "Upper gallery is not walkable after the escalator.");
                walker.MenuOpen = false;

                // Digital capture, audio and menu wiring.
                Require(display.ProcessedFrame != null && display.ProcessedFrame.width > 0, "Pixel display has no frame.");
                Require(display.OutputCamera != null && display.OutputCamera.cullingMask == 1 << 31,
                    "Display camera is missing or renders the world.");
                var audio = world.GetComponent<ShoppingAudio>();
                Require(audio != null && audio.Muzak != null && audio.Footsteps != null,
                    "Shopping audio was not initialised.");

                // Shared keyboard/gamepad bindings must stay inert when no input
                // is happening, so a controller-only session never drifts.
                Require(GameInput.Move() == Vector2.zero,
                    "GameInput reports movement without an active device.");
                Require(GameInput.LookDelta(1f / 60f) == Vector2.zero,
                    "GameInput reports look input without an active device.");
                Require(!GameInput.PausePressed() && !GameInput.CancelPressed() &&
                    !GameInput.SubmitPressed() && !GameInput.InteractPressed() &&
                    !GameInput.JumpPressed() && !GameInput.InfoPressed() &&
                    !GameInput.MenuUpPressed() && !GameInput.MenuDownPressed() &&
                    !GameInput.MenuLeftPressed() && !GameInput.MenuRightPressed() &&
                    !GameInput.MenuLeftHeld() && !GameInput.MenuRightHeld(),
                    "GameInput reports a button without an active device.");

                // Prompts must follow the device currently in use. Batch mode has
                // no devices, so the scheme is switched directly for the check.
                var schemeField = typeof(GameInput).GetField("scheme",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                Require(schemeField != null, "GameInput lost its control scheme field.");
                var previousScheme = schemeField.GetValue(null);
                schemeField.SetValue(null, ControlScheme.Gamepad);
                Require(GameInput.UsingGamepad && GameInput.InteractPrompt == "X" &&
                    GameInput.JumpPrompt == "A" && GameInput.PausePrompt == "Start" &&
                    GameInput.InfoPrompt == "Y" && GameInput.MenuPrompt == "Direcional",
                    "Gamepad prompts did not follow the controller.");
                schemeField.SetValue(null, ControlScheme.KeyboardMouse);
                Require(!GameInput.UsingGamepad && GameInput.InteractPrompt == "E" &&
                    GameInput.JumpPrompt == "Espaço" && GameInput.PausePrompt == "Esc" &&
                    GameInput.InfoPrompt == "H" && GameInput.MenuPrompt == "Setas",
                    "Keyboard prompts did not follow the keyboard.");
                schemeField.SetValue(null, previousScheme);
                var sources = world.GetComponentsInChildren<AudioSource>();
                int loops = 0;
                foreach (var source in sources)
                    if (source.loop && source.clip != null) loops++;
                Require(loops >= 5, "Shopping ambience is missing: " + loops + " looping beds.");
                Require(audio.Muzak.GetComponent<AudioLowPassFilter>() != null, "Muzak is not muffled.");
                audio.Volume = .35f;
                Require(Mathf.Abs(audio.Muzak.volume - ShoppingAudio.RadioLevel * .35f) < .02f,
                    "Menu volume does not reach the muzak.");
                Require(audio.Muzak.clip != null && audio.Muzak.clip.length > 60f,
                    "The imported shopping radio song is missing.");

                // Corridor: the mall's north wall is open, the fixed pool is
                // streaming, chunks far ahead have real floor, and the fog
                // appears only inside the corridor.
                var corridor = world.Corridor;
                Require(corridor != null && corridor.Ready, "Shopping corridor was not started.");
                corridor.Validate();
                Require(corridor.PoolSize == corridor.BuiltChunks, "Corridor pool changed size.");
                int window = corridor.Settings.chunksAhead + corridor.Settings.chunksBehind + 1;
                Require(corridor.ActiveChunks == window, "Corridor streaming window is incomplete.");
                Require(!Physics.Raycast(new Vector3(0f, 2.6f, 40f), Vector3.forward, out var portalBlocker, 20f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "The mall's north portal is blocked: " +
                    (portalBlocker.collider != null ? portalBlocker.collider.name : "unknown"));

                float chunk = corridor.Settings.chunkLength;
                Vector3 farFeet = world.transform.TransformPoint(new Vector3(0f, .05f,
                    ShoppingLayout.HalfLength + chunk * 30f + chunk * .5f));
                walker.transform.position = farFeet;
                Physics.SyncTransforms();
                corridor.Refresh();
                Require(corridor.CenterIndex == 30, "Corridor did not follow the walker: " + corridor.CenterIndex);
                Require(corridor.FirstIndex == 30 - corridor.Settings.chunksBehind,
                    "Corridor streamed the wrong window behind the walker.");
                Require(corridor.ActiveChunks == window, "Corridor lost chunks while streaming.");
                Require(FloorUnder(farFeet + Vector3.up * 2.4f, 4f, out var farFloor),
                    "Corridor far chunk has no floor.");
                Require(Mathf.Abs(farFloor.point.y - world.FloorY) < .12f,
                    "Corridor floor is at the wrong height: " + farFloor.point.y.ToString("F2"));
                int built = corridor.BuiltChunks;
                int recycled = corridor.Recycles;
                Require(recycled > 0, "Corridor never recycled a chunk on the way north.");

                walker.transform.position = farFeet + Vector3.forward * chunk * 10f;
                Physics.SyncTransforms();
                corridor.Refresh();
                Require(corridor.CenterIndex >= 40, "Corridor did not keep advancing.");
                Require(corridor.BuiltChunks == built, "Corridor created chunks instead of recycling them.");
                Require(corridor.Recycles >= recycled + 10, "Corridor did not recycle the chunks behind the walker.");
                Require(corridor.ActiveChunks == window, "Corridor accumulated or dropped chunks.");

                // Second floor: the same pool is streamed above, without doors.
                if (corridor.Settings.upperFloor)
                {
                    Require(corridor.BuiltUpperChunks == corridor.BuiltChunks,
                        "Corridor second floor pool does not mirror the ground pool.");
                    Require(corridor.ActiveUpperChunks == window,
                        "Corridor second floor streaming window is incomplete.");
                    float upperY = corridor.transform.position.y + corridor.Settings.UpperFloorY;
                    Vector3 upperFeet = corridor.transform.TransformPoint(new Vector3(0f,
                        corridor.Settings.UpperFloorY + 1.5f, chunk * 40.5f));
                    Require(FloorUnder(upperFeet, 4f, out var upperFloor),
                        "Corridor second floor has no slab.");
                    Require(Mathf.Abs(upperFloor.point.y - upperY) < .12f,
                        "Corridor second floor is at the wrong height: " +
                        upperFloor.point.y.ToString("F2"));
                    int upperDoors = 0;
                    foreach (var door in corridor.GetComponentsInChildren<ShoppingCorridorDoor>(true))
                        if (door.gameObject.activeInHierarchy && door.transform.position.y > upperY - .5f)
                            upperDoors++;
                    Require(upperDoors == 0, "The second floor activated doors: " + upperDoors);
                }

                // Interactive doors: one per side on every planned door chunk.
                int plannedDoors = 0;
                for (int index = corridor.FirstIndex; index <= corridor.LastIndex; index++)
                    if (new ShoppingCorridorPlan(corridor.Settings, index).HasDoor) plannedDoors += 2;
                var gateDoors = corridor.GetComponentsInChildren<ShoppingCorridorDoor>(false);
                Require(gateDoors.Length == plannedDoors,
                    "Interactive doors do not match the plan: " + gateDoors.Length + " / " + plannedDoors);
                Require(gateDoors.Length > 0, "Corridor streamed no interactive doors.");
                var gate = gateDoors[0];
                gate.Toggle();
                gate.Tick(1.2f);
                Require(gate.IsOpen, "Interactive door did not open.");
                // With the leaf open, the camera must see a lit service passage
                // instead of a black end plane.
                Vector3 doorEye = gate.transform.TransformPoint(
                    new Vector3(corridor.Settings.halfWidth - 2.4f, 1.7f, 0f));
                Vector3 doorTarget = gate.transform.TransformPoint(
                    new Vector3(corridor.Settings.OuterWallX - .2f, 1.35f, 0f));
                Capture(doorEye, doorTarget, "Logs/ErmoShoppingDoorPassage.png");
                gate.Toggle();
                gate.Tick(1.2f);
                Require(!gate.IsOpen, "Interactive door did not close.");
                Require(walker.GetComponent<ShoppingCorridorUse>() != null,
                    "The walker has no corridor interaction component.");

                // Shared L corridor and placeholder cinema, built once and far
                // from the streamed corridor.
                Require(corridor.Backstage != null && corridor.Backstage.Ready &&
                    corridor.Backstage.VariantCount == 2,
                    "Shopping backstage was not built with both L variants.");
                var entry = corridor.Backstage.EntryFor(32, 1);
                Require(Mathf.Abs(entry.position.z - corridor.transform.position.z) > 1000f,
                    "Backstage was not placed away from the corridor.");
                Require(FloorUnder(entry.position + Vector3.up * 1.5f, 3f, out var backstageFloor),
                    "Backstage entry has no floor.");
                Require(Mathf.Abs(backstageFloor.point.y - entry.position.y) < .25f,
                    "Backstage floor is at the wrong height: " +
                    backstageFloor.point.y.ToString("F2"));
                int screens = 0, exits = 0, arcades = 0, foodCourts = 0;
                foreach (var item in corridor.GetComponentsInChildren<Transform>(true))
                {
                    if (item.name == "Tela do cinema") screens++;
                    else if (item.name == "Saída do backstage") exits++;
                    else if (item.name == "Fliperama") arcades++;
                    else if (item.name == "Praça de alimentação") foodCourts++;
                }
                Require(screens == 2, "Backstage is missing its two cinema screens: " + screens);
                Require(exits == 2, "Backstage is missing its single entry/exit door per variant: " + exits);
                int totalChunks = corridor.BuiltChunks + corridor.BuiltUpperChunks;
                Require(arcades == totalChunks, "Special arcade modules do not match the pool: " + arcades);
                Require(foodCourts == totalChunks, "Special food-court modules do not match the pool: " + foodCourts);

                // Cinema rooms: both L variants share the built geometry, but each
                // door reconfigures the one it enters. Normal rooms are sealed and
                // show a clean feed; anomalous rooms glitch, open the slit and
                // start the transition corridor preload.
                var cinemaRoom = corridor.Backstage.RoomFor(corridor.Backstage.LastVariant);
                Require(corridor.Backstage.SecurityFeeds != null &&
                    corridor.Backstage.SecurityFeeds.Length >= 5,
                    "Cinema has fewer than five security feeds: " +
                    (corridor.Backstage.SecurityFeeds != null ? corridor.Backstage.SecurityFeeds.Length : 0));
                Require(cinemaRoom != null && cinemaRoom.Screen != null &&
                    cinemaRoom.Transition != null,
                    "Cinema room is missing its screen or transition corridor.");
                Require(cinemaRoom.Transition.HasGate, "Cinema transition corridor has no preload gate.");
                Require(cinemaRoom.Transition.Destination != null &&
                    cinemaRoom.Transition.Destination.IsValid,
                    "Cinema transition corridor has no valid next phase.");
                // The seats are physical: the player must not walk through them.
                Collider seatProbe = null;
                int solidSeats = 0;
                foreach (var seatCollider in cinemaRoom.GetComponentsInChildren<Collider>(true))
                {
                    if (seatCollider.gameObject.name != "Poltrona do cinema" || seatCollider.isTrigger)
                        continue;
                    solidSeats++;
                    if (seatProbe == null) seatProbe = seatCollider;
                }
                Require(solidSeats >= 24, "Cinema seats are not solid: " + solidSeats + " colliders.");
                Physics.SyncTransforms();
                Vector3 seatTop = seatProbe.bounds.center + Vector3.up * 2f;
                Require(Physics.Raycast(seatTop, Vector3.down, out var seatHit, 3f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    seatHit.collider == seatProbe,
                    "Cinema seat collider does not block the player.");

                // Debug entry must be able to force the anomalous room without
                // changing the deterministic variant/feed selection.
                corridor.Backstage.EntryFor(32, 1, true);
                var debugRoom = corridor.Backstage.RoomFor(corridor.Backstage.LastVariant);
                Require(debugRoom != null && debugRoom.IsAnomaly,
                    "Debug entry did not force an anomalous cinema.");

                cinemaRoom.Configure(32, 1, false, 0);
                Physics.SyncTransforms();
                Require(!cinemaRoom.IsAnomaly && cinemaRoom.PlugActive,
                    "A normal cinema did not keep its wall plug.");
                Require(cinemaRoom.Screen.Material.GetFloat("_Glitch") < .5f,
                    "A normal cinema screen is glitching.");
                Vector3 slitCenter = cinemaRoom.SlitCenter;
                Vector3 outward = cinemaRoom.OutwardWorld;
                Vector3 slitOrigin = slitCenter - outward * 1.4f;
                Require(Physics.Raycast(slitOrigin, outward, out var plugHit, 2.8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "A normal cinema screen can be crossed.");
                Require(plugHit.collider.name.Contains("Bloqueio"),
                    "The normal cinema barrier is not the wall plug: " + plugHit.collider.name);

                cinemaRoom.Configure(32, 1, true, 0);
                Physics.SyncTransforms();
                Require(cinemaRoom.IsAnomaly && !cinemaRoom.PlugActive,
                    "An anomalous cinema kept its wall plug.");
                Require(cinemaRoom.Screen.Material.GetFloat("_Glitch") > .5f,
                    "An anomalous cinema screen is not glitching.");
                Require(!Physics.Raycast(slitOrigin, outward, 2.8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                    "The anomalous slit is still blocked.");

                // Crack reveal is a distance effect: visible up close, gone far away.
                walker.transform.position = cinemaRoom.ScreenPoint + cinemaRoom.TowardCinema * .9f;
                Physics.SyncTransforms();
                cinemaRoom.Screen.Refresh();
                Require(cinemaRoom.Screen.CrackReveal > .5f,
                    "The anomalous crack is not revealed up close: " +
                    cinemaRoom.Screen.CrackReveal.ToString("F2"));
                walker.transform.position = cinemaRoom.ScreenPoint + cinemaRoom.TowardCinema * 12f;
                cinemaRoom.Screen.Refresh();
                Require(cinemaRoom.Screen.CrackReveal < .05f,
                    "The anomalous crack is visible from too far away: " +
                    cinemaRoom.Screen.CrackReveal.ToString("F2"));

                // Behind the slit there must be real floor: the transition corridor.
                Vector3 transitionFeet = slitCenter + outward * 3f;
                transitionFeet.y = cinemaRoom.CinemaFloorWorldY + .05f;
                Require(FloorUnder(transitionFeet + Vector3.up * 1.5f, 2.5f, out var transitionFloor),
                    "The transition corridor behind the slit has no floor.");
                Require(Mathf.Abs(transitionFloor.point.y - transitionFeet.y) < .2f,
                    "The transition corridor floor is at the wrong height: " +
                    transitionFloor.point.y.ToString("F2"));

                cinemaRoom.Configure(32, 1, false, 0);
                Vector3 cinemaEye = cinemaRoom.ScreenPoint + cinemaRoom.TowardCinema * 5.2f;
                cinemaEye.y = cinemaRoom.CinemaFloorWorldY + 1.65f;
                Capture(cinemaEye, cinemaRoom.ScreenPoint, "Logs/ErmoShoppingCinema.png");

                cinemaRoom.Configure(32, 1, true, 0);
                walker.transform.position = cinemaRoom.ScreenPoint + cinemaRoom.TowardCinema * .9f;
                Physics.SyncTransforms();
                cinemaRoom.Screen.Refresh();
                Vector3 anomalyEye = cinemaRoom.ScreenPoint + cinemaRoom.TowardCinema * 2.6f;
                anomalyEye.y = cinemaRoom.CinemaFloorWorldY + 1.65f;
                Capture(anomalyEye, cinemaRoom.ScreenPoint, "Logs/ErmoShoppingCinemaAnomaly.png");
                cinemaRoom.Configure(32, 1, false, 0);

                // The way back must be usable from normal play: aim at the entry
                // door OR simply stand near it looking its way. Each variant has
                // exactly one door, shared by entry and exit.
                foreach (var backExit in cinemaRoom.GetComponentsInChildren<ShoppingBackstageExit>(true))
                {
                    var exitCollider = backExit.GetComponent<Collider>();
                    Require(exitCollider != null, "Backstage exit has no collider.");
                    Vector3 exitCenter = exitCollider.bounds.center;
                    Vector3 facing = backExit.Facing;
                    facing.y = 0f;
                    if (facing.sqrMagnitude < .001f) facing = Vector3.forward;
                    facing.Normalize();
                    Vector3 probeEye = exitCenter + facing * 1.5f;
                    probeEye.y = cinemaRoom.CinemaFloorWorldY + 1.65f;
                    walker.transform.position = new Vector3(probeEye.x,
                        cinemaRoom.CinemaFloorWorldY + .05f, probeEye.z);
                    Physics.SyncTransforms();
                    Vector3 probeDir = (exitCenter - probeEye).normalized;
                    Require(Physics.Raycast(probeEye, probeDir, out var exitHit, 2.8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                        exitHit.collider.GetComponentInParent<ShoppingBackstageExit>() != null,
                        "Backstage exit is not reachable by the interaction ray.");
                    Require(corridor.NearestExit(probeEye, probeDir, 2.8f) != null,
                        "Backstage exit is not found by the proximity fallback.");
                }

                // The rarest segment must be present in this window and carry a
                // full set piece rather than a door or escalator.
                int specialIndex = -1;
                for (int index = corridor.FirstIndex; index <= corridor.LastIndex; index++)
                    if (new ShoppingCorridorPlan(corridor.Settings, index).IsSpecial)
                    {
                        specialIndex = index;
                        break;
                    }
                Require(specialIndex >= 0, "No special segment in the streamed window.");
                var specialPlan = new ShoppingCorridorPlan(corridor.Settings, specialIndex);
                Require(specialPlan.special == ShoppingCorridorSpecial.Arcade ||
                    specialPlan.special == ShoppingCorridorSpecial.FoodCourt,
                    "Special segment has no set piece.");

                Vector3 specialEye = corridor.transform.TransformPoint(new Vector3(0f, 1.7f,
                    (specialIndex + .5f) * chunk));
                Capture(specialEye, specialEye + corridor.transform.forward * 42f + Vector3.up * 1.2f,
                    "Logs/ErmoShoppingCorridorSpecial.png");
                Vector3 upperEye = corridor.transform.TransformPoint(new Vector3(0f,
                    corridor.Settings.UpperFloorY + 1.7f, chunk * 40.5f));
                Capture(upperEye, upperEye + corridor.transform.forward * 55f + Vector3.up * .8f,
                    "Logs/ErmoShoppingCorridorUpper.png");
                Vector3 backEye = entry.position + Vector3.up * 1.6f;
                Vector3 backForward = Quaternion.Euler(0f, entry.yaw, 0f) * Vector3.forward;
                Capture(backEye, backEye + backForward * 9f, "Logs/ErmoShoppingBackstage.png");
                // Look back at the single entry/exit door from inside the room.
                Vector3 backDoorEye = entry.position + Vector3.up * 1.66f + backForward * 1.8f;
                Vector3 backDoorTarget = entry.position + Vector3.up * 1.08f - backForward * .9f;
                Capture(backDoorEye, backDoorTarget, "Logs/ErmoShoppingBackstageDoor.png");

                Vector3 inside = world.transform.TransformPoint(new Vector3(0f, .05f,
                    ShoppingLayout.HalfLength + chunk * 6f + chunk * .5f));
                walker.transform.position = inside;
                Physics.SyncTransforms();
                corridor.Refresh();
                Require(RenderSettings.fog, "Corridor fog was not enabled inside the corridor.");
                Capture(inside + Vector3.up * 1.75f, inside + Vector3.forward * 60f + Vector3.up * 2.4f,
                    "Logs/ErmoShoppingCorridor.png");

                walker.transform.position = spawn + Vector3.up * .05f;
                walker.SetTraversalPose(spawn + Vector3.up * .05f, 0f, 0f);
                Physics.SyncTransforms();
                corridor.Refresh();
                Require(!RenderSettings.fog, "Corridor fog leaked back into the mall.");

                foreach (string resource in new[] { "Ermo/MallSurface", "Ermo/MallNeon", "Ermo/MallCinema" })
                {
                    var shader = Resources.Load<Shader>(resource);
                    Require(shader != null, "Missing mall shader " + resource + " in the player build.");
                    foreach (var message in ShaderUtil.GetShaderMessages(shader))
                        Require(message.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,
                            message.message);
                }

                walker.transform.position = spawn + Vector3.up * .05f;
                walker.SetTraversalPose(spawn + Vector3.up * .05f, 0f, 0f);
                Physics.SyncTransforms();
                // Rendering in batch mode needs a real device; if one is not
                // available the captures are skipped with a warning instead of
                // failing the whole layout test.
                Capture(new Vector3(0f, 1.7f, -37.5f), new Vector3(0f, 3.0f, 0f), "Logs/ErmoShoppingEntrance.png");
                Capture(new Vector3(9f, 1.8f, -26f), new Vector3(-4f, 3.2f, -2f), "Logs/ErmoShoppingAtrium.png");
                Capture(new Vector3(0f, 1.7f, 26.5f), new Vector3(0f, 3.6f, 43f), "Logs/ErmoShoppingArcade.png");
                Capture(new Vector3(-2.6f, 6.5f, 29.2f), new Vector3(0f, 5.0f, 43.5f), "Logs/ErmoShoppingFoodCourt.png");

                // Debug shortcut: it must stop in the corridor, in front of a
                // real anomalous door, and leave the leaf opening. It must not
                // teleport into the cinema room or the shared backstage.
                walker.SetTraversalPose(spawn + Vector3.up * .05f, 0f, 0f);
                Physics.SyncTransforms();
                corridor.Refresh();
                corridor.DebugEnterCinema();
                Physics.SyncTransforms();
                Require(!corridor.InBackstage, "Debug shortcut entered the cinema instead of stopping at its door.");
                int debugIndex = corridor.DebugDoorIndex;
                int debugSide = corridor.DebugDoorSide;
                Require(debugIndex > 0 && (debugSide == 1 || debugSide == -1),
                    "Debug shortcut did not select a corridor door.");
                Require(ShoppingCorridorPlan.IsAnomaly(corridor.Settings, debugIndex, debugSide),
                    "Debug shortcut selected a normal cinema door.");
                Require(corridor.CenterIndex == debugIndex,
                    "Debug shortcut did not stream the door segment: " + corridor.CenterIndex + " / " + debugIndex);
                Vector3 debugLocal = corridor.transform.InverseTransformPoint(walker.transform.position);
                Require(Mathf.Abs(debugLocal.z - (debugIndex + .5f) * chunk) < .1f,
                    "Debug shortcut stopped away from the door segment.");
                Require(Mathf.Abs(Mathf.Abs(debugLocal.x) -
                    (corridor.Settings.halfWidth - .85f)) < .06f,
                    "Debug shortcut stopped outside the corridor aisle: " + debugLocal.x.ToString("F2"));
                var debugDoor = corridor.DoorAt(debugIndex, debugSide);
                Require(debugDoor != null, "Debug shortcut door is not streamed.");
                debugDoor.Tick(1.2f);
                Require(debugDoor.IsOpen, "Debug shortcut did not open the anomalous door.");

                Debug.Log("ERMO SHOPPING PASSED: layout, spawn, escalator climb, upper gallery, display camera, muffled muzak, ambience, bloom volume, cinema rooms and procedural corridor streaming.");
                Finish(null);
            }
            catch (Exception error) { Finish(error.ToString()); }
        }

        private static void Capture(Vector3 position, Vector3 target, string path)
        {
            var go = new GameObject("Shopping test camera", typeof(Camera));
            var camera = go.GetComponent<Camera>();
            go.transform.position = position;
            go.transform.LookAt(target);
            camera.nearClipPlane = .07f;
            camera.farClipPlane = 220f;
            camera.fieldOfView = 62f;
            var captureData = camera.GetUniversalAdditionalCameraData();
            captureData.renderPostProcessing = true;
            // The player's Cyber-shot volume (grain, motion blur, exposure) also
            // covers a free camera; keep only the mall's own bloom so the
            // capture shows the geometry, not the player's last-frame blur.
            captureData.volumeLayerMask = 1 << 31;
            var rt = new RenderTexture(1280, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.Create();
            var image = new Texture2D(1280, 960, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
            // A capture camera has no previous pose, so motion blur would smear
            // the whole frame with garbage motion vectors. That blur comes from
            // the pipeline's default profile as well as from the player's
            // Cyber-shot volume, so the capture adds a high-priority neutral
            // volume that cancels blur, grain and vignette for itself only.
            var cyberShot = SilenceCyberShotVolume();
            var neutral = NeutralVolume();            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                // URP does not render through Camera.Render(); a render request is
                // the supported way to draw a camera into a target texture and it
                // keeps the frame in sync with the physics scene of this frame.
                // Manual render requests do not refresh URP's volume stack the
                // way a normal camera does, so resolve it for the capture camera
                // explicitly; otherwise the player's last stack (with its
                // Cyber-shot motion blur) leaks into the still frame.
                VolumeManager.instance.Update(go.transform, captureData.volumeLayerMask);
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                Require(RenderPipeline.SupportsRenderRequest(camera, request),
                    "URP does not support manual render requests; captures are impossible.");
                camera.SubmitRenderRequest(request);
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Logs");
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            catch (Exception error)
            {
                Debug.LogWarning("ERMO SHOPPING: could not capture " + path + " — " + error.Message);
            }
            finally
            {
                RenderTexture.active = previous;
                rt.Release();
                ShaderUtil.allowAsyncCompilation = asyncCompilation;
                if (cyberShot != null) cyberShot.enabled = true;
                DestroyNeutralVolume(neutral);
                UnityEngine.Object.Destroy(rt);
                UnityEngine.Object.Destroy(image);
                UnityEngine.Object.Destroy(go);
            }
        }

        // A global volume on the mall's layer, above the mall bloom (200) and
        // the Cyber-shot volume (100), that pins the effects the captures must
        // not inherit from the player: motion blur, grain and vignette.
        private static Volume NeutralVolume()
        {
            var go = new GameObject("Capture neutral volume") { layer = 31 };
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1000f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var blur = profile.Add<MotionBlur>(true);
            blur.mode.Override(MotionBlurMode.CameraAndObjects);
            blur.quality.Override(MotionBlurQuality.Low);
            blur.intensity.Override(0f);
            profile.Add<FilmGrain>(true).intensity.Override(0f);
            profile.Add<Vignette>(true).intensity.Override(0f);
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.None);
            profile.Add<WhiteBalance>(true).temperature.Override(0f);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(0f);
            grade.contrast.Override(0f);
            grade.saturation.Override(0f);
            volume.sharedProfile = profile;
            volume.gameObject.hideFlags = HideFlags.HideAndDontSave;
            return volume;
        }

        private static void DestroyNeutralVolume(Volume volume)
        {
            if (volume == null) return;
            var profile = volume.sharedProfile;
            if (profile != null)
            {
                foreach (var component in profile.components)
                    if (component != null) UnityEngine.Object.Destroy(component);
                UnityEngine.Object.Destroy(profile);
            }
            UnityEngine.Object.Destroy(volume.gameObject);
        }

        // The capture camera shares the mall's volume layer with the player's
        // Cyber-shot volume. Its motion blur has no valid history on a camera
        // that was just created, so the whole volume is switched off for the
        // capture and restored afterwards.
        private static Volume SilenceCyberShotVolume()
        {
            foreach (var volume in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (volume == null || !volume.enabled) continue;
                if (!volume.gameObject.name.StartsWith("Cyber-shot")) continue;
                volume.enabled = false;
                return volume;
            }
            return null;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        // The player's own controller stands on the spawn point; it must not be
        // mistaken for the floor or an obstacle during the checks.
        private static bool FloorUnder(Vector3 origin, float distance, out RaycastHit hit)
        {
            hit = default;
            float best = float.MaxValue;
            foreach (var candidate in Physics.RaycastAll(origin, Vector3.down, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (candidate.collider.GetComponent<CharacterController>() != null) continue;
                if (candidate.distance >= best) continue;
                best = candidate.distance;
                hit = candidate;
            }
            return best < float.MaxValue;
        }

        private static void Finish(string error)
        {
            SessionState.SetBool(Key, false);
            EditorApplication.update -= Tick;
            if (error != null) Debug.LogError("ERMO SHOPPING FAILED: " + error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
