using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Ermo
{
    // The school itself: builds 24 m chunks around the player a few tiles per
    // frame, keeps a floating origin and sets the dark green atmosphere. The
    // layout is a pure function of the grid, so walking back rebuilds exactly
    // the same corridors. It also roda o sino, a sala bagunçada e o final.
    public sealed class SchoolWorld : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Escola.unity";
        public const int ViewRadius = 4;
        const float BuildBudgetSeconds = .008f;
        const int MinBuildSteps = 8;
        const float AheadDistance = 10f;
        const int RebaseChunks = 4;

        // The eye clears to this colour and the dense fog closes on it: an
        // unbuilt gap reads as the dark far end, never as sky or a hole.
        public static readonly Color Darkness = new Color(.006f, .010f, .008f, 1f);
        // Cobre o último anel de chunks carregados (e o farClip da câmera,
        // que também limita o ObjectCulling).
        public const float RenderDistance = (ViewRadius + 1) * SchoolLayout.ChunkSize;
        // Névoa exponencial escura e densa, no estilo dos Sítios, fechando o
        // horizonte antes do limite do streaming.
        public const float FogDensity = .044f;
        // Só os chunks perto do jogador ganham luzes reais, mobília, sinos e
        // colisores. A casca distante usa materiais autoiluminados, então as
        // salas continuam acesas à distância sem estourar o limite de luzes.
        public const int DetailRadiusChunks = 2;
        static readonly Color Ambient = new Color(.012f, .016f, .014f);

        sealed class Chunk
        {
            public GameObject root;
            public SchoolBuilder builder;
            public IEnumerator<int> steps;
            public bool ready;
            public Collider[] shellColliders;
            public bool shellCollidersOn;
            public readonly List<GameObject> detailObjects = new List<GameObject>();
            public IEnumerator<int> detailSteps;
            public bool detailsReady;
            public bool detailsActive;
        }

        [SerializeField] SchoolKit kit;
        [SerializeField] bool useSeedStyle = true;
        [SerializeField] SchoolLayout.Style style = SchoolLayout.Style.A;
        [Range(0f, 1.5f)] [SerializeField] float shiftIntensity = 1f;
        // Além do sino, a sala especial pode nascer quando o jogador entra
        // num chunk novo durante a exploração normal. A flag existe para o
        // teste de Play Mode isolar a sequência determinística.
        bool specialFromChunks = true;

        // Etapa 3: a sala bagunçada aparece entre 2 e 4 badaladas. O sino
        // automático continua sendo o único relógio; não há acionador manual.
        public const int SpecialPityBells = 4;
        public const float SpecialBaseChance = 4f;
        public const float SpecialChancePerVisit = 2f;
        public const float SpecialChanceStep = 30f;

        // Rota da exploração: começa em 2% por chunk novo e sobe 0,5% a cada 5
        // chunks sem sala, até 15%. Continua limitada a uma sala a cada dois
        // sinos e só depois do primeiro sino, então não substitui o sino.
        public const float SpecialChunkChance = 2f;
        public const float SpecialChunkChanceStep = .5f;
        public const int SpecialChunkStepChunks = 5;
        public const float SpecialChunkChanceMax = 15f;
        public const int SpecialChunkMinRing = 1;
        public const int SpecialChunkCooldownBells = 2;
        // Uma sala que o jogador não visita desaparece depois de duas
        // badaladas para não ficar perdida num canto do mapa para sempre.
        public const int SpecialRoomLifetimeBells = 2;

        readonly Dictionary<Vector2Int, Chunk> chunks = new Dictionary<Vector2Int, Chunk>();
        readonly List<Vector2Int> wanted = new List<Vector2Int>();
        GameObject environment;
        Chunk building;
        Vector2Int originChunk;
        Transform player;
        Vector3 arrivalLayout;
        float arrivalYaw;
        int ring;
        float nextRingAt;
        bool ringPaused;
        float ringPausedAt;
        bool rebuildPending;
        float rebuildAt;
        string notice;
        float noticeUntil;


        PhaseDestination nextPhase;
        int visits;
        bool specialActive;
        bool specialEntered;
        bool finaleActive;
        int bellsSinceFound;
        float specialChance;
        bool specialSpawning = true;
        int lastChunkSpecialRing = -1;
        int chunksSinceChunkSpecial;
        int specialSpawnRing = -1;
        SchoolLayout.SpecialPlan specialPlan;
        Vector2Int specialRoomChunk;
        Vector2Int specialDoorChunk;

        [System.Serializable]
        public sealed class NetworkState
        {
            public int ring;
            public int visits;
            public int bellsSinceFound;
            public int specialSpawnRing;
            public int lastChunkSpecialRing;
            public int chunksSinceChunkSpecial;
            public float specialChance;
            public bool specialActive;
            public bool specialEntered;
            public bool specialSpawning;
            public bool planActive;
            public int planBlockX;
            public int planBlockZ;
            public int planSide;
            public int planVisit;
            public int planYaw;
            public int planCorridorYaw;
            public bool planMarlon;
            public Vector3 planDoor;
        }

        public static SchoolWorld Instance { get; private set; }
        public string Seed { get; private set; }
        public bool Started => player != null;
        public Vector2Int CurrentChunk { get; private set; }
        public int LoadedChunkCount => chunks.Count;
        public SchoolLayout.Style Style => CurrentStyle;
        public Vector3 Arrival => LayoutToWorld(arrivalLayout);
        public int Ring => ring;
        public bool RingPaused => ringPaused;
        public float NextRingIn => Mathf.Max(0f, nextRingAt - (ringPaused ? ringPausedAt : Time.time));
        public int BellCount => SchoolBell.All.Count;
        // Tempo gasto no último rebuild do sino, medido no frame do generate.
        public float LastRebuildMilliseconds { get; private set; }
        public bool RebuildPending => rebuildPending;
        // Interação e F5 ficam bloqueados enquanto a realidade se ajeita.
        public bool Busy => rebuildPending || SchoolShift.Active || finaleActive;

        public PhaseDestination NextPhase => nextPhase;
        public int Visits => visits;
        public bool SpecialActive => specialActive;
        public bool SpecialEntered => specialEntered;
        public bool FinaleActive => finaleActive;
        public int BellsSinceFound => bellsSinceFound;
        public float SpecialChance => specialChance;
        public int ChunksSinceChunkSpecial => chunksSinceChunkSpecial;
        public float ChunkSpecialChance => SpecialChunkChanceAt(chunksSinceChunkSpecial);
        public int SpecialRoomBellsLeft => specialSpawnRing < 0 ? 0 :
            Mathf.Max(0, SpecialRoomLifetimeBells - (ring - specialSpawnRing));
        public Transform Player => player;
        public SchoolLayout.SpecialPlan SpecialPlan => specialPlan;

        public static float SpecialChanceAt(int completedVisits, int bells) =>
            Mathf.Min(100f, SpecialBaseChance + completedVisits * SpecialChancePerVisit +
                             Mathf.Max(0, bells - 1) * SpecialChanceStep);

        public static bool SpecialForcedAt(int bells) => bells >= SpecialPityBells;

        // A rampa conta os chunks tentados desde a última sala encontrada pela
        // exploração. Os cinco primeiros ficam em 2%; o sexto já entra em 3%.
        public static float SpecialChunkChanceAt(int chunks) =>
            Mathf.Min(SpecialChunkChanceMax,
                SpecialChunkChance + SpecialChunkChanceStep *
                ((Mathf.Max(0, chunks - 1)) / SpecialChunkStepChunks));

        // Regra pura usada pelo HUD e pelos testes: a exploração só pode
        // revelar a sala depois do primeiro sino e precisa esperar o
        // cooldown desde a última sala que nasceu por chunk.
        public static bool ChunkSpecialAllowedAt(int bells, int lastSpecialRing) =>
            bells >= SpecialChunkMinRing &&
            (lastSpecialRing < 0 || bells - lastSpecialRing >= SpecialChunkCooldownBells);

        // A sala some quando o número de badaladas desde o aparecimento chega
        // ao limite. Uma sala já visitada não expira: nesse caso specialActive
        // já é falso.
        public static bool SpecialRoomExpiredAt(int spawnRing, int currentRing, bool entered) =>
            !entered && spawnRing >= 0 && currentRing - spawnRing >= SpecialRoomLifetimeBells;

        SchoolLayout.Style CurrentStyle
        {
            get { return useSeedStyle && Seed != null ? SchoolLayout.StyleOf(Seed) : style; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        // Called once by SchoolBootstrap with the player and the phase settings.
        public void Begin(FirstPersonWalker player, WorldSettings settings, Vector3 arrival, float yaw,
                          PhaseDestination next = null)
        {
            arrivalLayout = arrival;
            arrivalYaw = yaw;
            nextPhase = next ?? new PhaseDestination();
            Seed = GameSession.ResolveSeed(settings != null ? settings.seed : "ermo-001");
            ring = 0;
            visits = 0;
            specialActive = false;
            specialEntered = false;
            finaleActive = false;
            specialPlan = default;
            specialRoomChunk = default;
            specialDoorChunk = default;
            bellsSinceFound = 0;
            specialChance = SpecialChanceAt(0, 1);
            specialSpawning = true;
            lastChunkSpecialRing = -1;
            chunksSinceChunkSpecial = 0;
            specialSpawnRing = -1;
            SchoolGuide.End();
            SchoolShift.Reset();
            rebuildPending = false;
            LastRebuildMilliseconds = 0f;
            nextRingAt = Time.time + SchoolLayout.BellInterval(Seed, 0);
            Generate(Seed, arrivalLayout);
            GameSession.Remember(Seed, ScenePath);
            this.player = player.transform;
            var footsteps = player.GetComponent<SchoolFootsteps>();
            if (footsteps == null) footsteps = player.gameObject.AddComponent<SchoolFootsteps>();
            footsteps.Begin(player, settings);
            var lightAudio = GetComponent<SchoolLightAudio>();
            if (lightAudio == null) lightAudio = gameObject.AddComponent<SchoolLightAudio>();
            lightAudio.Begin(player, settings);
            player.SetWorldViewRange(RenderDistance);
            ApplyAtmosphere(player.View);
            player.SetSlidePose(Arrival, arrivalYaw, 30f, 1.12f);
            Physics.SyncTransforms();
        }

        // ---- Atmosphere --------------------------------------------------

        void ApplyAtmosphere(Camera eye)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = Darkness;
            RenderSettings.fogDensity = FogDensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = DarkCubemap();
            DynamicGI.UpdateEnvironment();
            if (eye == null) return;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Darkness;
            eye.farClipPlane = RenderDistance;
        }

        static Cubemap darkCubemap;

        static Cubemap DarkCubemap()
        {
            if (darkCubemap != null) return darkCubemap;
            darkCubemap = new Cubemap(4, TextureFormat.RGBA32, false) { name = "Reflexo escuro da escola" };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Darkness;
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
                if (face != CubemapFace.Unknown) darkCubemap.SetPixels(pixels, face);
            darkCubemap.Apply();
            return darkCubemap;
        }

        // Only a whisper of directional light: the ceiling would shadow it
        // anyway. The fluorescents do the real lighting.
        static Light CreateFillLight(Transform parent)
        {
            var go = new GameObject("Luz geral fraca");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(70f, -18f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.68f, .78f, .64f);
            light.intensity = .008f;
            light.shadows = LightShadows.None;
            return light;
        }

        // ---- Streaming ---------------------------------------------------

        void Generate(string seed, Vector3 focus)
        {
            if (environment != null) { environment.SetActive(false); Destroy(environment); }
            foreach (var chunk in chunks.Values) Dispose(chunk);
            chunks.Clear();
            wanted.Clear();
            building = null;
            Seed = seed;
            environment = new GameObject("Escola / " + seed);
            environment.transform.SetParent(transform, false);
            RenderSettings.sun = CreateFillLight(environment.transform);
            BuildAround(focus);
        }

        // Finishes the chunk holding this plan point and its neighbours now,
        // plus the corridor cross (both axes, both signs) so the view opens
        // onto built corridors in every direction, even with the random yaw
        // of the lying arrival.
        void BuildAround(Vector3 layout)
        {
            var chunk = SchoolLayout.ChunkOf(layout.x, layout.z);
            RefreshWanted(chunk);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                CompleteShellNow(chunk + new Vector2Int(x, z));
            for (int sign = -1; sign <= 1; sign += 2)
            {
                for (int step = 2; step <= ViewRadius; step++)
                {
                    CompleteShellNow(chunk + new Vector2Int(sign * step, 0));
                    CompleteShellNow(chunk + new Vector2Int(0, sign * step));
                }
            }
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                CompleteDetailsNow(chunk + new Vector2Int(x, z));
        }

        Chunk BeginChunk(Vector2Int coordinate)
        {
            var chunk = new Chunk { root = new GameObject("Setor " + coordinate) };
            chunk.root.transform.SetParent(environment.transform, false);
            chunk.root.transform.localPosition = Offset(coordinate - originChunk);
            chunk.root.SetActive(false);
            var plan = new SchoolLayout(Seed, coordinate, CurrentStyle, ring, specialPlan);
            chunk.builder = new SchoolBuilder(chunk.root.transform, plan, kit, Seed);
            chunk.steps = chunk.builder.BuildShellSteps().GetEnumerator();
            chunks.Add(coordinate, chunk);
            return chunk;
        }

        void CompleteShellNow(Vector2Int coordinate)
        {
            if (!chunks.TryGetValue(coordinate, out var chunk)) chunk = BeginChunk(coordinate);
            if (!chunk.ready)
            {
                while (chunk.steps.MoveNext()) { }
                Finish(chunk);
            }
            if (building == chunk) building = null;
        }

        void CompleteDetailsNow(Vector2Int coordinate)
        {
            if (!chunks.TryGetValue(coordinate, out var chunk) || !chunk.ready) return;
            if (!chunk.detailsReady)
            {
                if (chunk.detailSteps == null)
                {
                    chunk.detailSteps = chunk.builder.BuildDetailSteps(chunk.detailObjects).GetEnumerator();
                    chunk.detailsActive = true;
                }
                while (chunk.detailSteps.MoveNext()) { }
                chunk.detailSteps.Dispose();
                chunk.detailSteps = null;
                chunk.detailsReady = true;
                chunk.detailsActive = true;
                SetShellColliders(chunk, true);
            }
        }

        static void Finish(Chunk chunk)
        {
            chunk.steps.Dispose();
            chunk.steps = null;
            chunk.ready = true;
            chunk.root.SetActive(true);
            chunk.shellColliders = chunk.root.GetComponentsInChildren<Collider>(true);
            chunk.shellCollidersOn = true;
        }

        static void SetShellColliders(Chunk chunk, bool enabled)
        {
            if (chunk.shellColliders == null || chunk.shellCollidersOn == enabled) return;
            chunk.shellCollidersOn = enabled;
            for (int i = 0; i < chunk.shellColliders.Length; i++)
            {
                var collider = chunk.shellColliders[i];
                if (collider != null) collider.enabled = enabled;
            }
        }

        static void SetChunkDetailsActive(Chunk chunk, bool active)
        {
            chunk.detailsActive = active;
            for (int i = 0; i < chunk.detailObjects.Count; i++)
            {
                var go = chunk.detailObjects[i];
                if (go != null && go.activeSelf != active) go.SetActive(active);
            }
            SetShellColliders(chunk, active);
        }

        void Update()
        {
            if (!Started) return;
            SchoolShift.Tick();
            if (finaleActive) return;
            if (rebuildPending && Time.time >= rebuildAt) RebuildNow();
            TickStreaming();
            CheckSpecialEntry();
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f5Key.wasPressedThisFrame && !TryRing() && !Busy)
                Notice("Sino pausado: volte para o meio do corredor.");

            // Congela o contador enquanto o jogador está numa sala ou no vão
            // de uma porta; ao voltar, devolve o tempo parado e dá 1,5 s de
            // folga antes do próximo toque.
            bool safe = CanRing();
            if (!safe)
            {
                if (!ringPaused) { ringPaused = true; ringPausedAt = Time.time; }
            }
            else if (ringPaused)
            {
                ringPaused = false;
                nextRingAt += Time.time - ringPausedAt;
                if (nextRingAt < Time.time + 1.5f) nextRingAt = Time.time + 1.5f;
            }
            if (!ringPaused && Time.time >= nextRingAt &&
                !(MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient))
                TryRing();
        }

        // O sino só toca com o jogador no miolo de um corredor. Salas,
        // paredes e vãos de porta ficam fora da faixa; como o corredor é
        // imutável, o piso debaixo dele continua lá depois da redistribuição.
        public bool CanRing()
        {
            if (player == null) return false;
            return SchoolLayout.IsCorridorInterior(LayoutPosition(player.position));
        }

        // Caminho seguro usado pelo F5, pelo relógio e pelos testes.
        public bool TryRing()
        {
            if (!Started || Busy || !CanRing()) return false;
            if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient)
            {
                MultiplayerSession.RequestAction("schoolRing");
                return true;
            }
            RingNow();
            return true;
        }

        public bool HostRingRequested()
        {
            if (!Started || Busy) return false;
            RingNow();
            return true;
        }

        public string CaptureNetworkState()
        {
            var state = new NetworkState
            {
                ring = ring,
                visits = visits,
                bellsSinceFound = bellsSinceFound,
                specialSpawnRing = specialSpawnRing,
                lastChunkSpecialRing = lastChunkSpecialRing,
                chunksSinceChunkSpecial = chunksSinceChunkSpecial,
                specialChance = specialChance,
                specialActive = specialActive,
                specialEntered = specialEntered,
                specialSpawning = specialSpawning,
                planActive = specialPlan.Active,
                planBlockX = specialPlan.BlockX,
                planBlockZ = specialPlan.BlockZ,
                planSide = specialPlan.Side,
                planVisit = specialPlan.Visit,
                planYaw = specialPlan.Yaw,
                planCorridorYaw = specialPlan.CorridorYaw,
                planMarlon = specialPlan.Marlon,
                planDoor = specialPlan.Door
            };
            return JsonUtility.ToJson(state);
        }

        public void BroadcastNetworkState()
        {
            if (!MultiplayerSession.IsBlockedByActiveNetwork || !MultiplayerSession.IsHost) return;
            MultiplayerSession.BroadcastAction("schoolState", CaptureNetworkState());
        }

        public void ApplyNetworkState(string json)
        {
            if (!Started || string.IsNullOrEmpty(json)) return;
            NetworkState state;
            try { state = JsonUtility.FromJson<NetworkState>(json); }
            catch { return; }
            if (state == null) return;

            SchoolLayout.SpecialPlan oldPlan = specialPlan;
            int oldRing = ring;
            bool oldEntered = specialEntered;

            ring = state.ring;
            visits = state.visits;
            bellsSinceFound = state.bellsSinceFound;
            specialSpawnRing = state.specialSpawnRing;
            lastChunkSpecialRing = state.lastChunkSpecialRing;
            chunksSinceChunkSpecial = state.chunksSinceChunkSpecial;
            specialChance = state.specialChance;
            specialActive = state.specialActive;
            specialEntered = state.specialEntered;
            specialSpawning = state.specialSpawning;
            bool hadPlan = oldPlan.Active;
            specialPlan = state.planActive
                ? new SchoolLayout.SpecialPlan(true, state.planBlockX, state.planBlockZ,
                    state.planSide, state.planVisit, state.planDoor, state.planYaw,
                    state.planCorridorYaw, state.planMarlon)
                : default;
            if (specialPlan.Active) SetSpecialChunks(specialPlan);
            else
            {
                specialRoomChunk = default;
                specialDoorChunk = default;
            }
            if (specialEntered && !oldEntered && SchoolSpecialRoom.Current != null)
                SchoolSpecialRoom.Current.MarkEntered();

            bool planChanged = hadPlan != specialPlan.Active ||
                (specialPlan.Active &&
                 (oldPlan.BlockX != specialPlan.BlockX || oldPlan.BlockZ != specialPlan.BlockZ ||
                  oldPlan.Side != specialPlan.Side || oldPlan.Visit != specialPlan.Visit ||
                  oldPlan.Yaw != specialPlan.Yaw || oldPlan.CorridorYaw != specialPlan.CorridorYaw ||
                  oldPlan.Marlon != specialPlan.Marlon || oldPlan.Door != specialPlan.Door));
            bool ringChanged = oldRing != ring;
            nextRingAt = Time.time + SchoolLayout.BellInterval(Seed, ring);
            ringPaused = false;

            if (ringChanged)
            {
                foreach (var door in SchoolDoor.All) door.CloseImmediate();
                if (player != null)
                {
                    SchoolShift.Begin(shiftIntensity);
                    SchoolShiftAudio.Play(player.position);
                    foreach (var bell in SchoolBell.All)
                        if (Vector3.Distance(bell.transform.position, player.position) < 90f)
                            SchoolBellAudio.Ring(bell.transform.position);
                }
                rebuildAt = Time.time + SchoolShift.RebuildDelay;
                rebuildPending = true;
            }
            else if (planChanged)
            {
                RebuildForNetworkPlan(oldPlan);
            }
        }

        void RebuildForNetworkPlan(SchoolLayout.SpecialPlan oldPlan)
        {
            var affected = new HashSet<Vector2Int>();
            void AddNeighborhood(Vector2Int center)
            {
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    affected.Add(center + new Vector2Int(x, z));
            }
            void AddPlan(SchoolLayout.SpecialPlan plan)
            {
                if (!plan.Active) return;
                AddNeighborhood(SchoolLayout.ChunkOfBlock(plan.BlockX, plan.BlockZ));
                Vector2Int cell = SchoolLayout.DoorCell(plan.Door, plan.Yaw);
                AddNeighborhood(SchoolLayout.ChunkOf(cell.x * SchoolLayout.Tile, cell.y * SchoolLayout.Tile));
                for (int side = 0; side < 4; side++)
                {
                    Vector3 door = SchoolLayout.BlockDoor(plan.BlockX, plan.BlockZ, side, out int yaw, out _);
                    Vector2Int c = SchoolLayout.DoorCell(door, yaw);
                    AddNeighborhood(SchoolLayout.ChunkOf(c.x * SchoolLayout.Tile, c.y * SchoolLayout.Tile));
                }
            }
            AddPlan(oldPlan);
            AddPlan(specialPlan);
            affected.Add(CurrentChunk);
            foreach (var coordinate in affected)
                if (chunks.ContainsKey(coordinate)) RebuildChunk(coordinate);
            UpdateDetailTiers(CurrentChunk);
            if (specialPlan.Active)
            {
                CompleteDetailsNow(specialRoomChunk);
                CompleteDetailsNow(specialDoorChunk);
            }
            CompleteDetailsNow(CurrentChunk);
            Physics.SyncTransforms();
        }

        // O sino toca agora, mas a reconstrução espera o dropout escuro subir.
        // Assim o frame longo acontece com a tela já escura, e não no instante
        // do toque. As portas fecham juntas para ninguém ficar dentro de um vão
        // quando os blocos mudarem.
        void RingNow()
        {
            ring++;
            ringPaused = false;
            if (specialActive && specialPlan.Marlon)
            {
                specialActive = false;
                specialEntered = false;
                specialPlan = default;
                specialRoomChunk = default;
                specialDoorChunk = default;
                specialSpawnRing = -1;
                SchoolGuide.End();
            }
            else ExpireSpecialRoomIfNeeded();
            nextRingAt = Time.time + SchoolLayout.BellInterval(Seed, ring);
            RollSpecialRoom();
            foreach (var door in SchoolDoor.All) door.CloseImmediate();
            SchoolShift.Begin(shiftIntensity);
            SchoolShiftAudio.Play(player.position);
            rebuildAt = Time.time + SchoolShift.RebuildDelay;
            rebuildPending = true;
            foreach (var bell in SchoolBell.All)
                if (Vector3.Distance(bell.transform.position, player.position) < 90f)
                    SchoolBellAudio.Ring(bell.transform.position);
            Debug.Log($"[Escola] Sino {ring}: deslocamento iniciado.");
            BroadcastNetworkState();
        }

        // ---- Sala bagunçada (Etapa 3) ------------------------------------

        // Se o jogador viu a porta mas não entrou, a sala desaparece depois de
        // algumas badaladas. Assim o sorteio volta a valer e ela pode nascer
        // em outro lugar, em vez de ficar perdida para sempre.
        void ExpireSpecialRoomIfNeeded()
        {
            if (!specialActive || specialEntered) return;
            if (!SpecialRoomExpiredAt(specialSpawnRing, ring, false)) return;
            Debug.Log($"[Escola] Sala bagunçada {specialPlan.Visit}/3 não foi visitada " +
                      $"em {SpecialRoomLifetimeBells} sinos; desaparecendo.");
            specialActive = false;
            specialPlan = default;
            specialRoomChunk = default;
            specialDoorChunk = default;
            specialSpawnRing = -1;
            SchoolGuide.End();
        }

        // Sorteia a sala a cada badalada. O alvo é aparecer entre 2 e 4
        // badaladas: 4%, 34%, 64% e garantia na quarta. As visitas seguintes
        // começam um pouco mais altas (6% e 8%).
        void RollSpecialRoom()
        {
            if (!specialSpawning) return;
            if (visits >= 3 || finaleActive || specialActive) return;
            bellsSinceFound++;
            specialChance = SpecialChanceAt(visits, bellsSinceFound);
            bool force = SpecialForcedAt(bellsSinceFound);
            if (force) specialChance = 100f;
            uint roll = WorldHash.Of(Seed + "/escola/bagunçada/" + ring + "/" + visits + "/" +
                                     bellsSinceFound);
            bool appear = force || roll % 100u < (uint)Mathf.RoundToInt(specialChance);
            if (!appear)
            {
                specialPlan = default;
                return;
            }
            if (!TryChooseSpecialPlan(out var plan))
            {
                specialPlan = default;
                Debug.LogWarning("[Escola] Sala bagunçada sorteada, mas nenhum bloco livre no chunk.");
                return;
            }
            ActivateSpecialPlan(plan);
            Debug.Log($"[Escola] Sala bagunçada {plan.Visit}/3 no bloco " +
                      $"{plan.BlockX},{plan.BlockZ} (lado {plan.Side}, badalada {bellsSinceFound}).");
        }

        // A rota da exploração só sorteia quando o jogador cruza para um chunk
        // novo. Se já existe uma sala ativa (ou uma instância recém-visitada
        // ainda carregada), nenhuma outra nasce.
        void RollSpecialFromChunk(bool force = false)
        {
            if (player == null) return;
            RollSpecialFromChunk(force, CurrentChunk, LayoutPosition(player.position), true);
        }

        void RollSpecialFromChunk(bool force, Vector2Int chunk, Vector3 here, bool useHostCorridor)
        {
            if (!force && (!specialSpawning || !specialFromChunks)) return;
            if (!Started || specialActive || finaleActive || visits >= 3) return;
            if (SchoolSpecialRoom.Current != null) return;
            bool corridor = useHostCorridor ? CanRing() : SchoolLayout.IsCorridorInterior(here);
            if (!corridor) return;
            if (!force && !ChunkSpecialAllowedAt(ring, lastChunkSpecialRing)) return;

            chunksSinceChunkSpecial++;
            float chance = SpecialChunkChanceAt(chunksSinceChunkSpecial);
            if (!force)
            {
                uint roll = WorldHash.Of(Seed + "/escola/bagunçada/chunk/" +
                                         chunk.x + "," + chunk.y + "/" +
                                         visits + "/" + ring + "/" + chunksSinceChunkSpecial);
                if (roll % 100u >= (uint)Mathf.RoundToInt(chance)) return;
            }

            if (!TryChooseSpecialPlan(chunk, here, false, out var plan))
            {
                Debug.LogWarning("[Escola] Sala bagunçada sorteada no chunk " + chunk +
                                 ", mas nenhum bloco livre.");
                return;
            }
            ActivateSpecialPlan(plan);
            lastChunkSpecialRing = ring;
            chunksSinceChunkSpecial = 0;
            RebuildLoadedChunks();
            BroadcastNetworkState();
            Debug.Log($"[Escola] Sala bagunçada {plan.Visit}/3 surgiu explorando o chunk " +
                      $"{chunk} no bloco {plan.BlockX},{plan.BlockZ} " +
                      $"(lado {plan.Side}, {chance:F1}% por chunk).");
        }

        // A client crossing into a new chunk asks the host to roll the room
        // there, so the magical room never exists on only one of the screens.
        public void HostChunkRollRequested(string payload)
        {
            if (!Started || Busy || string.IsNullOrEmpty(payload)) return;
            string[] parts = payload.Split(';');
            if (parts.Length != 5) return;
            if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cx) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cz) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) ||
                !float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
                return;
            RollSpecialFromChunk(false, new Vector2Int(cx, cz), new Vector3(x, y, z), false);
        }

        void ActivateSpecialPlan(SchoolLayout.SpecialPlan plan)
        {
            specialPlan = plan;
            specialActive = true;
            specialEntered = false;
            specialSpawnRing = ring;
            SetSpecialChunks(plan);
        }

        // Escolhe um bloco do chunk atual. Portas de salas normais que caírem
        // no mesmo tile são descartadas pelo SchoolLayout; ainda assim,
        // prefere blocos fechados para a sala "nascer" de uma parede.
        bool TryChooseSpecialPlan(out SchoolLayout.SpecialPlan plan)
        {
            if (player == null) { plan = default; return false; }
            Vector3 here = LayoutPosition(player.position);
            return TryChooseSpecialPlan(SchoolLayout.ChunkOf(here.x, here.z), out plan);
        }

        bool TryChooseSpecialPlan(Vector2Int chunk, out SchoolLayout.SpecialPlan plan) =>
            TryChooseSpecialPlan(chunk, out plan, false);

        bool TryChooseSpecialPlan(Vector2Int chunk, out SchoolLayout.SpecialPlan plan, bool marlon) =>
            TryChooseSpecialPlan(chunk, player != null ? LayoutPosition(player.position) : Vector3.zero,
                marlon, out plan);

        bool TryChooseSpecialPlan(Vector2Int chunk, Vector3 here, bool marlon,
            out SchoolLayout.SpecialPlan plan)
        {
            plan = default;
            if (!marlon && visits >= 3) return false;
            var normalByChunk = new Dictionary<Vector2Int, SchoolLayout>();

            SchoolLayout Normal(Vector2Int c)
            {
                if (!normalByChunk.TryGetValue(c, out var p))
                {
                    p = new SchoolLayout(Seed, c, CurrentStyle, ring);
                    normalByChunk.Add(c, p);
                }
                return p;
            }

            bool NormalDoor(Vector2Int cell)
            {
                var c = SchoolLayout.ChunkOf(cell.x * SchoolLayout.Tile, cell.y * SchoolLayout.Tile);
                foreach (var item in Normal(c).Items)
                    if (item.Door &&
                        SchoolLayout.CellOf(item.World.x, item.World.z) == cell) return true;
                return false;
            }

            int firstBx = Mathf.FloorToInt((chunk.x * SchoolLayout.ChunkSize - 2f) /
                                           SchoolLayout.ModuleSize);
            int lastBx = Mathf.FloorToInt((chunk.x * SchoolLayout.ChunkSize +
                                           SchoolLayout.ChunkSize - 2f) / SchoolLayout.ModuleSize);
            int firstBz = Mathf.FloorToInt((chunk.y * SchoolLayout.ChunkSize - 2f) /
                                           SchoolLayout.ModuleSize);
            int lastBz = Mathf.FloorToInt((chunk.y * SchoolLayout.ChunkSize +
                                           SchoolLayout.ChunkSize - 2f) / SchoolLayout.ModuleSize);
            bool found = false;
            int bestScore = int.MaxValue;
            uint bestTie = uint.MaxValue;
            int bestBx = 0, bestBz = 0, bestSide = 0, bestYaw = 0, bestCorridorYaw = 0;
            Vector3 bestDoor = default;
            Vector2 player2 = new Vector2(here.x, here.z);

            for (int bx = firstBx; bx <= lastBx; bx++)
            for (int bz = firstBz; bz <= lastBz; bz++)
            {
                if (SchoolLayout.ChunkOfBlock(bx, bz) != chunk) continue;
                for (int side = 0; side < 4; side++)
                {
                    Vector3 door = SchoolLayout.BlockDoor(bx, bz, side,
                                                         out int yaw, out int corridorYaw);
                    Vector2Int cell = SchoolLayout.DoorCell(door, yaw);
                    if (!SchoolLayout.IsOpen(cell.x, cell.y) ||
                        SchoolLayout.IsCrossing(cell.x, cell.y)) continue;

                    bool occupied = false;
                    for (int other = 0; other < 4; other++)
                    {
                        Vector3 otherDoor = SchoolLayout.BlockDoor(bx, bz, other, out int otherYaw, out _);
                        if (NormalDoor(SchoolLayout.DoorCell(otherDoor, otherYaw)))
                        {
                            occupied = true;
                            break;
                        }
                    }

                    Vector3 anchor = SchoolLayout.DoorAnchor(door, yaw);
                    float distance = Vector2.Distance(player2, new Vector2(anchor.x, anchor.z));
                    int score = (occupied ? 1000 : 0) + Mathf.RoundToInt(distance * 10f);
                    uint tie = WorldHash.Of(Seed + ":especial:" + ring + ":" + visits + ":" +
                                            bx + ":" + bz + ":" + side);
                    if (found && (score > bestScore || score == bestScore && tie >= bestTie)) continue;
                    found = true;
                    bestScore = score;
                    bestTie = tie;
                    bestBx = bx; bestBz = bz; bestSide = side;
                    bestYaw = yaw; bestCorridorYaw = corridorYaw; bestDoor = door;
                }
            }

            if (!found) return false;
            plan = new SchoolLayout.SpecialPlan(true, bestBx, bestBz, bestSide,
                                                marlon ? 0 : Mathf.Min(visits + 1, 3),
                                                bestDoor, bestYaw, bestCorridorYaw, marlon);
            return true;
        }

        void SetSpecialChunks(SchoolLayout.SpecialPlan plan)
        {
            specialRoomChunk = SchoolLayout.ChunkOfBlock(plan.BlockX, plan.BlockZ);
            Vector2Int cell = SchoolLayout.DoorCell(plan.Door, plan.Yaw);
            specialDoorChunk = SchoolLayout.ChunkOf(cell.x * SchoolLayout.Tile,
                                                    cell.y * SchoolLayout.Tile);
        }

        // A sala pode cair num chunk que já foi construído enquanto o jogador
        // se aproximava. Reconstruímos todos os chunks carregados: assim os
        // vizinhos também aplicam a reserva dos quatro lados do bloco e nenhum
        // deles mantém uma porta antiga para dentro da sala especial.
        void RebuildLoadedChunks()
        {
            if (!specialPlan.Active) return;
            // A reserva da sala especial só muda os chunks do bloco e das
            // portas reservadas (mais a vizinhança, que compartilha a emenda);
            // com o raio maior não vale reconstruir o mapa inteiro.
            var affected = new HashSet<Vector2Int>();
            void AddNeighborhood(Vector2Int center)
            {
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    affected.Add(center + new Vector2Int(x, z));
            }
            AddNeighborhood(SchoolLayout.ChunkOfBlock(specialPlan.BlockX, specialPlan.BlockZ));
            AddNeighborhood(specialDoorChunk);
            for (int side = 0; side < 4; side++)
            {
                Vector3 door = SchoolLayout.BlockDoor(specialPlan.BlockX, specialPlan.BlockZ,
                                                      side, out int yaw, out _);
                Vector2Int cell = SchoolLayout.DoorCell(door, yaw);
                AddNeighborhood(SchoolLayout.ChunkOf(cell.x * SchoolLayout.Tile,
                                                     cell.y * SchoolLayout.Tile));
            }
            foreach (var coordinate in affected)
                if (chunks.ContainsKey(coordinate)) RebuildChunk(coordinate);
            UpdateDetailTiers(CurrentChunk);
            CompleteDetailsNow(specialRoomChunk);
            CompleteDetailsNow(specialDoorChunk);
            CompleteDetailsNow(CurrentChunk);
            Physics.SyncTransforms();
        }

        void RebuildChunk(Vector2Int coordinate)
        {
            if (!chunks.TryGetValue(coordinate, out var chunk)) return;
            if (building == chunk) building = null;
            Dispose(chunk);
            chunks.Remove(coordinate);
            CompleteShellNow(coordinate);
        }

        // Laboratório de jogos: sala especial do atalho digitado "marlon".
        // Substitui a sala ativa e reconstrói os chunks carregados para a
        // planta aplicar a reserva do bloco e da porta.
        public bool SpawnMarlonRoom()
        {
            if (!Started || Busy || finaleActive) return false;
            if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient)
            {
                MultiplayerSession.RequestAction("schoolMarlon");
                return true;
            }
            if (!TryChooseSpecialPlan(CurrentChunk, out var plan, true))
            {
                Debug.LogWarning("[Escola] Laboratório de jogos: nenhum bloco livre no chunk atual.");
                return false;
            }
            specialPlan = plan;
            specialActive = true;
            specialEntered = false;
            specialSpawnRing = ring;
            SetSpecialChunks(plan);
            Generate(Seed, LayoutPosition(player.position));
            EnsureSafe();
            CompleteDetailsNow(specialRoomChunk);
            CompleteDetailsNow(specialDoorChunk);
            Debug.Log($"[Escola] Laboratório de jogos surgiu no bloco {plan.BlockX},{plan.BlockZ} " +
                      $"lado {plan.Side}.");
            BroadcastNetworkState();
            return true;
        }

        // Atalho digitado "sino": faz nascer a sala bagunçada já no terceiro
        // estado. Entrar nela dispara o final e chama a próxima fase.
        public bool SpawnFinalSpecialRoom()
        {
            if (!Started || Busy || finaleActive || visits >= 3) return false;
            if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient)
            {
                MultiplayerSession.RequestAction("schoolSino");
                return true;
            }
            int previousVisits = visits;
            visits = 2;
            if (!TryChooseSpecialPlan(out var plan))
            {
                visits = previousVisits;
                return false;
            }
            specialActive = true;
            specialEntered = false;
            specialPlan = plan;
            specialSpawnRing = ring;
            SetSpecialChunks(plan);
            specialChance = 100f;
            bellsSinceFound = 0;
            Generate(Seed, LayoutPosition(player.position));
            EnsureSafe();
            Physics.SyncTransforms();
            Debug.Log($"[Escola] Atalho 'sino': sala bagunçada 3/3 no bloco " +
                      $"{plan.BlockX},{plan.BlockZ} lado {plan.Side}.");
            BroadcastNetworkState();
            return true;
        }

        // Usado pelos testes de Play Mode para chegar direto aos três estados
        // sem esperar o sino. O jogador nunca chama isto.
        public bool DebugSpawnSpecialRoom()
        {
            if (!Started || visits >= 3 || finaleActive || specialActive) return false;
            if (!TryChooseSpecialPlan(out var plan)) return false;
            ActivateSpecialPlan(plan);
            specialChance = 100f;
            bellsSinceFound = 0;
            Generate(Seed, LayoutPosition(player.position));
            EnsureSafe();
            Debug.Log($"[Escola] Depuração: sala bagunçada {plan.Visit}/3 no bloco " +
                      $"{plan.BlockX},{plan.BlockZ} lado {plan.Side}.");
            BroadcastNetworkState();
            return true;
        }

        // Caminho de teste da rota da exploração: força o sorteio do chunk
        // atual e respeita a regra de nunca existir duas salas ao mesmo tempo.
        public bool DebugSpawnSpecialFromChunk()
        {
            if (!Started || visits >= 3 || finaleActive || specialActive) return false;
            if (SchoolSpecialRoom.Current != null) return false;
            if (!TryChooseSpecialPlan(CurrentChunk, out var plan)) return false;
            ActivateSpecialPlan(plan);
            lastChunkSpecialRing = ring;
            chunksSinceChunkSpecial = 0;
            RebuildLoadedChunks();
            specialChance = 100f;
            bellsSinceFound = 0;
            Debug.Log($"[Escola] Depuração: sala bagunçada {plan.Visit}/3 pela exploração, " +
                      $"bloco {plan.BlockX},{plan.BlockZ} lado {plan.Side}.");
            BroadcastNetworkState();
            return true;
        }

        public void DebugSetSpecialSpawning(bool enabled) => specialSpawning = enabled;

        void CheckSpecialEntry()
        {
            if (!specialActive || specialEntered || Busy || player == null) return;
            // A sala é sempre a sala_A (8 x 8 m); a porta fica na origem local.
            Vector3 here = LayoutPosition(player.position);
            Vector3 local = Quaternion.Euler(0f, -specialPlan.Yaw, 0f) * (here - specialPlan.Door);
            bool inside = local.x > 1.05f && local.x < 7.55f &&
                          local.z > -5.55f && local.z < 1.55f;
            if (inside) EnterSpecialRoom();
        }

        public void HostRoomEnterRequested()
        {
            if (!Started) return;
            if (!specialActive || specialEntered) { BroadcastNetworkState(); return; }
            EnterSpecialRoom();
        }

        void EnterSpecialRoom()
        {
            if (!specialActive || specialEntered || finaleActive) return;
            if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient)
            {
                specialEntered = true;
                MultiplayerSession.RequestAction("schoolRoomEnter");
                if (SchoolSpecialRoom.Current != null) SchoolSpecialRoom.Current.MarkEntered();
                SchoolGuide.End();
                return;
            }
            if (specialPlan.Marlon)
            {
                specialEntered = true;
                specialActive = false;
                specialPlan = default;
                specialRoomChunk = default;
                specialDoorChunk = default;
                specialSpawnRing = -1;
                if (SchoolMarlonRoom.Current != null) SchoolMarlonRoom.Current.MarkEntered();
                SchoolGuide.End();
                Debug.Log("[Escola] Laboratório de jogos visitado.");
                BroadcastNetworkState();
                return;
            }
            specialEntered = true;
            specialActive = false;
            specialPlan = default;
            specialSpawnRing = -1;
            visits++;
            if (SchoolSpecialRoom.Current != null) SchoolSpecialRoom.Current.MarkEntered();
            SchoolGuide.End();
            Debug.Log($"[Escola] Sala bagunçada: visita {visits}/3.");
            if (visits >= 3)
            {
                BroadcastNetworkState();
                StartCoroutine(Finale());
                return;
            }
            bellsSinceFound = 0;
            specialChance = SpecialChanceAt(visits, 1);
            BroadcastNetworkState();
        }

        IEnumerator Finale()
        {
            finaleActive = true;
            var walker = player != null ? player.GetComponent<FirstPersonWalker>() : null;
            if (walker != null) walker.InputLocked = true;
            SchoolGuide.End();
            SchoolShift.Begin(1.5f, 3.4f);
            SchoolShiftAudio.Play(player.position);

            // Enquanto o sino bate e a tela torce, as pernas cedem: o jogador
            // tomba de lado no chão da sala e fica ali até o fade da transição.
            Vector3 fallFrom = walker != null ? walker.transform.position : Vector3.zero;
            Vector3 fallTo = fallFrom;
            float fallYaw = walker != null ? walker.transform.eulerAngles.y : 0f;
            float fallPitch = walker != null ? walker.LookPitch : -3f;
            if (walker != null)
            {
                Quaternion heading = Quaternion.Euler(0f, fallYaw, 0f);
                fallTo += heading * Vector3.right * .38f + heading * Vector3.forward * .24f;
            }

            const float fallDuration = 2.8f;
            const float bellInterval = .44f;
            int bell = 0;
            float elapsed = 0f;
            while (elapsed < 3.2f)
            {
                elapsed += Time.deltaTime;
                if (bell < 5 && elapsed >= bell * bellInterval)
                {
                    SchoolBellAudio.Ring(player.position, .55f, .74f + bell * .018f);
                    bell++;
                }
                if (walker != null)
                {
                    float t = Mathf.Clamp01(elapsed / fallDuration);
                    float body = Mathf.SmoothStep(0f, 1f, t);
                    float eye = Mathf.Lerp(1.65f, .2f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .9f, t)));
                    float roll = Mathf.Lerp(0f, 78f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .95f, t)));
                    float pitch = Mathf.Lerp(fallPitch, 10f, body);
                    walker.SetVortexPose(Vector3.Lerp(fallFrom, fallTo, body), fallYaw, pitch, roll, eye);
                }
                yield return null;
            }

            if (!PhaseTransition.Go(nextPhase, Color.black))
            {
                Debug.LogError("Escola: não foi possível carregar a próxima fase: " +
                               (nextPhase != null ? nextPhase.ToString() : "null"));
                if (walker != null)
                {
                    walker.Teleport(fallFrom, fallYaw);
                    walker.InputLocked = false;
                }
                finaleActive = false;
                // Deixa a terceira visita acontecer de novo quando a próxima
                // cena estiver configurada, em vez de travar a fase.
                visits = 2;
                bellsSinceFound = 0;
                specialChance = SpecialChanceAt(visits, 1);
            }
        }

        void RebuildNow()
        {
            rebuildPending = false;
            float started = Time.realtimeSinceStartup;
            Generate(Seed, LayoutPosition(player.position));
            EnsureSafe();
            LastRebuildMilliseconds = (Time.realtimeSinceStartup - started) * 1000f;
            Debug.Log($"[Escola] Sino {ring}: rebuild {LastRebuildMilliseconds:F0} ms.");
        }

        // Rede de segurança para um toque forçado (build antigo ou teletransporte):
        // se a reconstrução pegou o jogador dentro de um bloco ou abaixo do piso,
        // devolve-o ao eixo do corredor mais próximo.
        void EnsureSafe()
        {
            Vector3 feet = LayoutPosition(player.position);
            bool insideBlock = SchoolLayout.DistanceToCorridorAxis(feet.x, feet.z) > 1.55f;
            if (feet.y > -1f && !insideBlock) return;

            float half = SchoolLayout.ModuleSize * .5f;
            float dx = Mathf.Abs(Mathf.Repeat(feet.x + half, SchoolLayout.ModuleSize) - half);
            float dz = Mathf.Abs(Mathf.Repeat(feet.z + half, SchoolLayout.ModuleSize) - half);
            Vector3 target = dx <= dz
                ? new Vector3(Mathf.Round(feet.x / SchoolLayout.ModuleSize) * SchoolLayout.ModuleSize, .1f, feet.z)
                : new Vector3(feet.x, .1f, Mathf.Round(feet.z / SchoolLayout.ModuleSize) * SchoolLayout.ModuleSize);

            var controller = player.GetComponent<CharacterController>();
            bool collision = controller != null && controller.enabled;
            if (collision) controller.enabled = false;
            player.position = LayoutToWorld(target);
            if (collision) controller.enabled = true;
            Physics.SyncTransforms();
            Debug.LogWarning($"[Escola] Sino {ring}: jogador estava fora do corredor ({feet:F2}); reposicionado.");
        }

        void Notice(string text)
        {
            notice = text;
            noticeUntil = Time.time + 2.5f;
        }

        void TickStreaming()
        {
            Vector3 feet = transform.InverseTransformPoint(player.position);
            Vector2Int local = SchoolLayout.ChunkOf(feet.x, feet.z);
            Vector2Int chunk = originChunk + local;
            bool enteredChunk = chunk != CurrentChunk;
            if (enteredChunk) { RefreshWanted(chunk); CompleteSightline(chunk); }
            // A exploração normal também pode revelar a sala especial. O
            // sorteio só acontece na troca de chunk e fica bloqueado durante o
            // rebuild do sino para não duplicar a chance do mesmo toque.
            if (enteredChunk && !Busy)
            {
                if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient)
                {
                    Vector3 here = LayoutPosition(player.position);
                    string payload = chunk.x.ToString(CultureInfo.InvariantCulture) + ";" +
                        chunk.y.ToString(CultureInfo.InvariantCulture) + ";" +
                        MultiplayerSession.EncodeVector(here);
                    MultiplayerSession.RequestAction("schoolChunkRoll", payload);
                }
                else RollSpecialFromChunk();
            }
            CompleteShellNow(chunk);
            FinishAhead(feet, chunk);
            if (Mathf.Abs(local.x) > RebaseChunks || Mathf.Abs(local.y) > RebaseChunks) Rebase(local);

            UpdateDetailTiers(chunk);
            SortWanted(chunk);
            float deadline = Time.realtimeSinceStartup + BuildBudgetSeconds;
            int steps = 0;
            while (steps < MinBuildSteps || Time.realtimeSinceStartup < deadline)
            {
                Chunk details = NextDetailChunk(chunk);
                if (details != null)
                {
                    if (details.detailSteps.MoveNext()) { steps++; continue; }
                    details.detailSteps.Dispose();
                    details.detailSteps = null;
                    details.detailsReady = true;
                    details.detailsActive = true;
                    continue;
                }
                while (building == null && wanted.Count > 0)
                {
                    Vector2Int next = wanted[0];
                    wanted.RemoveAt(0);
                    if (!chunks.ContainsKey(next)) building = BeginChunk(next);
                }
                if (building == null) break;
                if (building.steps.MoveNext()) { steps++; continue; }
                Finish(building);
                building = null;
            }
        }

        // Mantém a linha do corredor à frente já em casca ao cruzar um chunk.
        void CompleteSightline(Vector2Int center)
        {
            Vector2 forward = ViewForward();
            Vector2Int dir = Mathf.Abs(forward.x) > Mathf.Abs(forward.y)
                ? new Vector2Int(forward.x >= 0f ? 1 : -1, 0)
                : new Vector2Int(0, forward.y >= 0f ? 1 : -1);
            for (int step = 1; step <= ViewRadius; step++)
                CompleteShellNow(center + dir * step);
        }

        float DetailRadius()
        {
            return Mathf.Max(1.5f, DetailRadiusChunks * GraphicsPresets.LodDistanceScale);
        }

        bool WantsDetails(Vector2Int coordinate, Vector2Int center, float radiusSqr)
        {
            if (specialActive &&
                (coordinate == specialRoomChunk || coordinate == specialDoorChunk)) return true;
            float dx = coordinate.x - center.x, dz = coordinate.y - center.y;
            return dx * dx + dz * dz <= radiusSqr;
        }

        void UpdateDetailTiers(Vector2Int center)
        {
            float radius = DetailRadius();
            float radiusSqr = radius * radius;
            foreach (var pair in chunks)
            {
                var chunk = pair.Value;
                if (!chunk.ready) continue;
                bool want = WantsDetails(pair.Key, center, radiusSqr);
                if (chunk.detailsReady)
                {
                    if (chunk.detailsActive != want) SetChunkDetailsActive(chunk, want);
                }
                else if (chunk.detailSteps != null)
                {
                    if (chunk.detailsActive != want) SetChunkDetailsActive(chunk, want);
                }
                else if (want)
                {
                    chunk.detailSteps = chunk.builder.BuildDetailSteps(chunk.detailObjects).GetEnumerator();
                    chunk.detailsActive = true;
                    SetShellColliders(chunk, true);
                }
                else if (chunk.detailsActive || chunk.shellCollidersOn)
                {
                    SetChunkDetailsActive(chunk, false);
                }
            }
        }

        Chunk NextDetailChunk(Vector2Int center)
        {
            Chunk best = null;
            float bestDistance = float.MaxValue;
            foreach (var pair in chunks)
            {
                var chunk = pair.Value;
                if (!chunk.ready || chunk.detailsReady || chunk.detailSteps == null ||
                    !chunk.detailsActive) continue;
                float dx = pair.Key.x - center.x, dz = pair.Key.y - center.y;
                float distance = dx * dx + dz * dz;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = chunk;
            }
            return best;
        }

        // A chunk the player can reach within 10 m is finished now, floor and
        // all, so no corridor edge is ever walked into empty.
        void FinishAhead(Vector3 feet, Vector2Int chunk)
        {
            float dx = feet.x - (chunk.x - originChunk.x) * SchoolLayout.ChunkSize;
            float dz = feet.z - (chunk.y - originChunk.y) * SchoolLayout.ChunkSize;
            int x0 = dx + SchoolLayout.HalfChunk < AheadDistance ? -1 : 0;
            int x1 = SchoolLayout.HalfChunk - dx < AheadDistance ? 1 : 0;
            int z0 = dz + SchoolLayout.HalfChunk < AheadDistance ? -1 : 0;
            int z1 = SchoolLayout.HalfChunk - dz < AheadDistance ? 1 : 0;
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (x != 0 || z != 0) CompleteShellNow(chunk + new Vector2Int(x, z));
        }

        void RefreshWanted(Vector2Int center)
        {
            CurrentChunk = center;
            wanted.Clear();
            var far = new List<Vector2Int>();
            foreach (var key in chunks.Keys)
            {
                bool pinned = specialActive &&
                              (key == specialRoomChunk || key == specialDoorChunk);
                if (!pinned &&
                    (key - center).sqrMagnitude > ViewRadius * ViewRadius) far.Add(key);
            }
            foreach (var key in far)
            {
                if (building == chunks[key]) building = null;
                Dispose(chunks[key]);
                chunks.Remove(key);
            }
            for (int x = -ViewRadius; x <= ViewRadius; x++)
            for (int z = -ViewRadius; z <= ViewRadius; z++)
            {
                if (x * x + z * z > ViewRadius * ViewRadius) continue;
                var key = center + new Vector2Int(x, z);
                if (!chunks.ContainsKey(key)) wanted.Add(key);
            }
            SortWanted(center);
        }

        Vector2 ViewForward()
        {
            Vector3 world = player != null
                ? player.forward
                : Quaternion.Euler(0f, arrivalYaw, 0f) * Vector3.forward;
            world.y = 0f;
            if (world.sqrMagnitude < .0001f) world = Vector3.forward;
            Vector3 local = transform.InverseTransformDirection(world);
            local.y = 0f;
            if (local.sqrMagnitude < .0001f) return Vector2.up;
            local.Normalize();
            return new Vector2(local.x, local.z);
        }

        // O corredor à frente da câmera é construído primeiro; o que está
        // atrás ou fora do cone de visão espera a vez. Assim o limite do
        // streaming não aparece como um buraco preto ao abrir a fase.
        float StreamScore(Vector2Int key, Vector2Int center, Vector2 forward)
        {
            Vector2 offset = new Vector2(key.x - center.x, key.y - center.y);
            float distance = offset.magnitude;
            if (distance < .001f) return -1f;
            float ahead = Vector2.Dot(offset / distance, forward);
            float lateral = Mathf.Abs(offset.x * forward.y - offset.y * forward.x);
            float score = distance + lateral * 2f;
            if (ahead < 0f) score += ViewRadius;
            else if (ahead < .5f) score += 2f;
            return score;
        }

        void SortWanted(Vector2Int center)
        {
            if (wanted.Count < 2) return;
            Vector2 forward = ViewForward();
            wanted.Sort((a, b) =>
            {
                float sa = StreamScore(a, center, forward);
                float sb = StreamScore(b, center, forward);
                if (sa != sb) return sa.CompareTo(sb);
                return (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude);
            });
        }

        // Keeps coordinates small on long walks: shifts the school back under
        // the player instead of letting positions grow.
        void Rebase(Vector2Int delta)
        {
            Vector3 shift = Offset(delta);
            var controller = player.GetComponent<CharacterController>();
            bool collision = controller != null && controller.enabled;
            if (collision) controller.enabled = false;
            player.position -= transform.TransformVector(shift);
            foreach (var chunk in chunks.Values) chunk.root.transform.localPosition -= shift;
            originChunk += delta;
            if (collision) controller.enabled = true;
            Physics.SyncTransforms();
        }

        static void Dispose(Chunk chunk)
        {
            chunk.steps?.Dispose();
            chunk.detailSteps?.Dispose();
            chunk.steps = null;
            chunk.detailSteps = null;
            if (chunk.root != null) { chunk.root.SetActive(false); Destroy(chunk.root); }
        }

        // ---- Plan coordinates --------------------------------------------

        public static Vector3 Offset(Vector2Int chunk) =>
            new Vector3(chunk.x * SchoolLayout.ChunkSize, 0f, chunk.y * SchoolLayout.ChunkSize);

        public Vector3 LayoutPosition(Vector3 world) => transform.InverseTransformPoint(world) + Offset(originChunk);
        public Vector3 LayoutToWorld(Vector3 layout) => transform.TransformPoint(layout - Offset(originChunk));
        public bool IsChunkReady(Vector2Int chunk) => chunks.TryGetValue(chunk, out var ready) && ready.ready;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            SchoolGuide.End();
            SchoolShift.Reset();
            foreach (var chunk in chunks.Values) Dispose(chunk);
            chunks.Clear();
        }
    }
}
