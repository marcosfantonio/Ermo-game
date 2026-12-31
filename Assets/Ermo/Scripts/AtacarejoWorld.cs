using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // The market itself: builds 32 m sectors around the player a few pieces
    // per frame, keeps a floating origin, sets the dark atmosphere, and owns
    // the hand-off to the next phase once the special elevator behind room 13
    // finishes its fall. The false-exit elevators only fake a ride and reopen
    // in place; LoopToVestibule remains available as the old trapping helper.
    // Sound lives in AtacarejoAudio, the PA in AtacarejoAnnouncer, flickering
    // in AtacarejoLights. Setup (player, spawn, next phase) in AtacarejoBootstrap.
    public sealed class AtacarejoWorld : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Atacarejo.unity";
        public const int ViewRadius = 3;
        const int MirrorRadius = 5;
        const float BuildBudgetSeconds = .008f;
        const int MinBuildSteps = 16;
        const float AheadDistance = 12f;
        const int RebaseSectors = 12;

        // The eye clears to the fog colour: an unbuilt gap or the end of a
        // corridor reads as distance, never sky, never a hole. The store is
        // meant to be readable now; the dark comes from sectors without power,
        // not from a black room. Like the Sítios, the gray fog is exponential
        // so it builds up softly with distance and dissolves the folded mirror
        // corridors without turning into a solid gray wall.
        public static readonly Color FogColor = new Color(.22f, .22f, .22f, 1f);
        public const float FogDensity = .0045f;
        static readonly Color Ambient = new Color(.24f, .25f, .26f);
        const float FillIntensity = .75f;
        static readonly Color LoopFade = new Color(.012f, .014f, .011f);
        static readonly Color NextPhaseFade = new Color(.05f, .004f, .004f);

        sealed class Sector
        {
            public GameObject root;
            public IEnumerator<int> steps;
            public bool ready;
            public LodProxyCleanup proxy;
        }

        sealed class MirrorCell
        {
            public Transform root;
            public LodProxyCleanup cleanup;
            public Vector2Int source;
            public LodProxyCleanup sourceProxy;
            public bool populated;
        }

        [SerializeField] AtacarejoKit kit;

        readonly Dictionary<Vector2Int, Sector> sectors = new Dictionary<Vector2Int, Sector>();
        readonly List<Vector2Int> wanted = new List<Vector2Int>();
        readonly List<Vector2Int> mirrorOffsets = new List<Vector2Int>();
        readonly List<MirrorCell> mirrorCells = new List<MirrorCell>();
        Transform mirrorRoot;
        bool mirrorsDirty;
        GameObject environment;
        Sector building;
        Vector2Int originSector;
        Transform player;
        FirstPersonWalker walker;
        Vector3 arrivalLayout;
        Vector3 loopArrivalLayout;
        float arrivalYaw;
        bool freezerArrival;
        bool frigorificoRevealed;
        PhaseDestination nextPhase;
        AtacarejoAudio sound;
        AtacarejoAnnouncer announcer;
        Light fillLight;

        public static AtacarejoWorld Instance { get; private set; }
        public string Seed { get; private set; }
        public bool Started => player != null;
        public bool Looping { get; private set; }
        public bool Departing { get; private set; }
        public int Loops { get; private set; }
        public Vector2Int CurrentSector { get; private set; }
        public int LoadedSectorCount => sectors.Count;
        public Vector3 Arrival => LayoutToWorld(arrivalLayout);
        public Vector3 PlayerPosition => player != null ? player.position : Vector3.zero;
        public FirstPersonWalker Walker => walker;
        public Transform Player => player;
        public PhaseDestination NextPhase => nextPhase;
        public bool CanLeaveToNextPhase => Started && !Looping && !Departing && !PhaseTransition.Busy &&
            nextPhase != null && nextPhase.IsValid;
        public AtacarejoKit Kit => kit;
        public AtacarejoAudio Sound => sound;
        public AtacarejoAnnouncer Announcer => announcer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            sound = gameObject.AddComponent<AtacarejoAudio>();
            announcer = gameObject.AddComponent<AtacarejoAnnouncer>();
        }

        // Called once by AtacarejoBootstrap with the player and the phase settings.
        public void Begin(FirstPersonWalker player, WorldSettings settings, Vector3 arrival, float yaw, PhaseDestination next, Vector3 loopArrival, bool freezerArrival)
        {
            walker = player;
            arrivalLayout = arrival;
            loopArrivalLayout = loopArrival;
            arrivalYaw = yaw;
            nextPhase = next;
            this.freezerArrival = freezerArrival;
            Generate(GameSession.ResolveSeed(settings != null ? settings.seed : "ermo-001"));
            GameSession.Remember(Seed, ScenePath);
            this.player = player.transform;
            ApplyAtmosphere(player.View);
            player.SetSlidePose(Arrival, arrivalYaw, 30f, 1.12f);
            Physics.SyncTransforms();
            if (freezerArrival)
            {
                var portal = new GameObject("Freezer arrival portal");
                portal.transform.SetParent(transform,false);
                var freezer = portal.AddComponent<FreezerArrival>();
                freezer.Build(this, player, arrivalLayout, arrivalYaw);
            }
            sound.Begin(player, settings, announcer);
            announcer.Begin(this, player, () => sound.Volume);
        }

        // ---- Doors -----------------------------------------------------

        // The SAÍDA door. Customers do not get out that way.
        public bool LoopToVestibule()
        {
            if (!Started || Looping || PhaseTransition.Busy) return false;
            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                if (MultiplayerSession.IsClient)
                {
                    MultiplayerSession.RequestAction("atacarejoLoop");
                    return true;
                }
                MultiplayerSession.BroadcastAction("atacarejoLoop");
            }
            StartCoroutine(Loop());
            return true;
        }

        public void ApplyNetworkLoop(bool relay)
        {
            if (!Started || Looping || PhaseTransition.Busy) return;
            if (relay) MultiplayerSession.BroadcastAction("atacarejoLoop");
            StartCoroutine(Loop());
        }

        IEnumerator Loop()
        {
            Looping = true;
            announcer.Silence();
            walker.BeginTraversal(true);
            var fade = ScreenFade.Instance;
            Vector3 startPosition = walker.transform.position;
            float heading = walker.transform.eulerAngles.y;
            float startPitch = walker.LookPitch;

            // Passing out: the view drops and tilts while the screen closes.
            fade.StartCoroutine(fade.To(1f, 1.35f, LoopFade));
            const float slump = 1.15f;
            for (float t = 0f; t < slump; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / slump);
                float ease = u * u * (3f - 2f * u);
                walker.SetVortexPose(startPosition, heading,
                    Mathf.Lerp(startPitch, 22f, ease),
                    Mathf.Lerp(0f, 48f, ease),
                    Mathf.Lerp(1.65f, .42f, ease));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(.55f);

            BuildAround(loopArrivalLayout);
            Physics.SyncTransforms();
            Vector3 spawn = SafeWakePoint(walker, LayoutToWorld(loopArrivalLayout));
            walker.SetVortexPose(spawn, 0f, 16f, 42f, .42f);
            Physics.SyncTransforms();
            sound.ResetFeet();
            announcer.AnnounceLoop(Loops);
            Loops++;

            // Waking up at the vestibule: the eyes open and the head levels.
            fade.StartCoroutine(fade.To(0f, 1.5f, LoopFade));
            const float wake = 1.55f;
            for (float t = 0f; t < wake; t += Time.deltaTime)
            {
                float u = Mathf.Clamp01(t / wake);
                float ease = u * u * (3f - 2f * u);
                walker.SetVortexPose(spawn, 0f,
                    Mathf.Lerp(16f, -3f, ease),
                    Mathf.Lerp(42f, 0f, ease),
                    Mathf.Lerp(.42f, 1.65f, ease));
                yield return null;
            }
            walker.EndTraversal();
            yield return new WaitForSecondsRealtime(.25f);
            Looping = false;
        }

        // Called by the special elevator when the screen is already black:
        // only now the market is hidden and handed to PhaseTransition.
        public void HandOffToNextPhase()
        {
            if (Departing) return;
            Departing = true;
            announcer.LowChime();
            sound.StopAll();
            if (environment != null) environment.SetActive(false);
            AtacarejoLights.Clear();
        }

        // A loop wake must never place the capsule inside a shelf or prop left
        // by the rebuilt vestibule. Probe the spot and, if blocked, search
        // nearby in the same open vestibule area.
        static Vector3 SafeWakePoint(FirstPersonWalker player, Vector3 point)
        {
            if (WakeFree(player, point)) return point;
            for (int ring = 1; ring <= 6; ring++)
            for (int i = -ring; i <= ring; i++)
            for (int j = -ring; j <= ring; j++)
            {
                if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != ring) continue;
                Vector3 candidate = point + new Vector3(i * .45f, 0f, j * .45f);
                if (WakeFree(player, candidate)) return candidate;
            }
            return point;
        }

        static bool WakeFree(FirstPersonWalker player, Vector3 feet)
        {
            Vector3 bottom = feet + Vector3.up * .32f;
            Vector3 top = feet + Vector3.up * 1.5f;
            foreach (var hit in Physics.OverlapCapsule(bottom, top, .3f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit == null) continue;
                if (hit.transform == player.transform || hit.transform.IsChildOf(player.transform)) continue;
                return false;
            }
            return true;
        }

        // Rebuilds the environment after the Balneário arrival illusion ends,
        // restoring the racks and hall freezers the dark room had displaced.
        public void RefreshAfterIllusion()
        {
            if (string.IsNullOrEmpty(Seed)) return;
            Generate(Seed);
        }

        // Libera a sala 13/frigorífico e prepara os setores em volta do ponto
        // (usado pelo atalho de digitação).
        public void RevealFrigorifico(Vector3 layoutPoint)
        {
            if (MultiplayerSession.IsBlockedByActiveNetwork)
            {
                string payload = MultiplayerSession.EncodeVector(layoutPoint);
                if (MultiplayerSession.IsClient)
                {
                    MultiplayerSession.RequestAction("atacarejoReveal", payload);
                    ApplyNetworkReveal(payload, false);
                    return;
                }
                MultiplayerSession.BroadcastAction("atacarejoReveal", payload);
            }
            ApplyNetworkReveal(MultiplayerSession.EncodeVector(layoutPoint), false);
        }

        public void ApplyNetworkReveal(string payload, bool relay)
        {
            if (relay) MultiplayerSession.BroadcastAction("atacarejoReveal", payload);
            if (!MultiplayerSession.DecodeVector(payload, out Vector3 point))
                point = player != null ? LayoutPosition(player.position) : arrivalLayout;
            frigorificoRevealed = true;
            if (!Started || string.IsNullOrEmpty(Seed)) return;
            BuildAround(point);
            Physics.SyncTransforms();
        }

        // ---- Plan coordinates --------------------------------------------

        // Market plan coordinates (the ones AtacarejoLayout uses) for a world
        // point, independent of the floating origin, and back.
        public Vector3 LayoutPosition(Vector3 world) => transform.InverseTransformPoint(world) + Offset(originSector);
        public Vector3 LayoutToWorld(Vector3 layout) => transform.TransformPoint(layout - Offset(originSector));
        public bool IsSectorReady(Vector2Int cell) => sectors.TryGetValue(cell, out var sector) && sector.ready;

        static Vector3 Offset(Vector2Int cell) => new Vector3(cell.x * AtacarejoLayout.SectorSize, 0f, cell.y * AtacarejoLayout.SectorSize);

        // ---- Atmosphere --------------------------------------------------

        void ApplyAtmosphere(Camera eye)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Ambient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = FogDensity;
            // Played on its own, the scene would still reflect and be lit by
            // Unity's default blue sky. Reflections come from the dark instead.
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = DarkCubemap();
            DynamicGI.UpdateEnvironment();
            if (eye == null) return;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = FogColor;
        }

        static Cubemap darkCubemap;

        static Cubemap DarkCubemap()
        {
            if (darkCubemap != null) return darkCubemap;
            darkCubemap = new Cubemap(4, TextureFormat.RGBA32, false) { name = "Reflexo escuro do mercado" };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = FogColor;
            foreach (CubemapFace face in System.Enum.GetValues(typeof(CubemapFace)))
                if (face != CubemapFace.Unknown) darkCubemap.SetPixels(pixels, face);
            darkCubemap.Apply();
            return darkCubemap;
        }

        // Only a whisper of directional light: the ceiling would shadow it
        // anyway. The fixtures do the real lighting, but this keeps the aisles
        // readable between them.
        static Light CreateFillLight(Transform parent)
        {
            var go = new GameObject("Luz geral fraca");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(70f, -18f, 0f);
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(.96f, .98f, 1f);
            light.intensity = FillIntensity;
            light.shadows = LightShadows.None;
            return light;
        }

        // ---- Streaming ---------------------------------------------------

        void Generate(string seed)
        {
            if (environment != null) { environment.SetActive(false); Destroy(environment); }
            foreach (var sector in sectors.Values) Dispose(sector);
            sectors.Clear();
            wanted.Clear();
            building = null;
            AtacarejoLights.Clear();
            Seed = seed;
            originSector = Vector2Int.zero;
            frigorificoRevealed = freezerArrival;
            environment = new GameObject("Atacarejo / " + seed);
            environment.transform.SetParent(transform, false);
            fillLight = CreateFillLight(environment.transform);
            RenderSettings.sun = fillLight;
            AtacarejoLights.Suspended = false;
            RenderSettings.ambientLight = Ambient;
            BuildMirrorOffsets();
            mirrorRoot = new GameObject("Corredores espelhados — distância").transform;
            mirrorRoot.SetParent(environment.transform, false);
            mirrorCells.Clear();
            mirrorsDirty = true;
            BuildAround(arrivalLayout);
        }

        void BuildMirrorOffsets()
        {
            mirrorOffsets.Clear();
            for (int x = -MirrorRadius; x <= MirrorRadius; x++)
            for (int z = -MirrorRadius; z <= MirrorRadius; z++)
            {
                if (x * x + z * z > MirrorRadius * MirrorRadius) continue;
                if (Mathf.Abs(x) <= ViewRadius && Mathf.Abs(z) <= ViewRadius) continue;
                mirrorOffsets.Add(new Vector2Int(x, z));
            }
        }

        // Finishes the sector holding this plan point and its neighbours now
        // (on arrival, and while the screen is dark after a loop).
        void BuildAround(Vector3 layout)
        {
            var cell = AtacarejoLayout.SectorOf(layout.x, layout.z);
            RefreshWanted(cell);
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
                CompleteNow(cell + new Vector2Int(x, z));
        }

        Sector BeginSector(Vector2Int coordinate)
        {
            var sector = new Sector { root = new GameObject("Setor " + coordinate) };
            sector.root.transform.SetParent(environment.transform, false);
            sector.root.transform.localPosition = Offset(coordinate - originSector);
            sector.root.SetActive(false);
            var plan = new AtacarejoLayout(Seed, coordinate);
            sector.steps = new AtacarejoBuilder(sector.root.transform, plan, kit, freezerArrival).BuildSteps().GetEnumerator();
            sectors.Add(coordinate, sector);
            return sector;
        }

        void CompleteNow(Vector2Int coordinate)
        {
            if (!sectors.TryGetValue(coordinate, out var sector)) sector = BeginSector(coordinate);
            if (sector.ready) return;
            while (sector.steps.MoveNext()) { }
            Finish(sector);
            if (building == sector) building = null;
        }

        void Finish(Sector sector)
        {
            sector.steps.Dispose();
            sector.steps = null;
            sector.ready = true;
            sector.root.SetActive(true);
            sector.proxy = sector.root.GetComponent<LodProxyCleanup>();
            mirrorsDirty = true;
        }

        void Update()
        {
            if (!Started || Departing) return;
            TickStreaming();
            AtacarejoLights.Tick(Time.time, sound.Volume, player.position);
        }

        void TickStreaming()
        {
            Vector3 feet = transform.InverseTransformPoint(player.position);
            Vector2Int local = AtacarejoLayout.SectorOf(feet.x, feet.z);
            Vector2Int cell = originSector + local;
            bool unlocked = false;
            if (!frigorificoRevealed &&
                !(MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsClient))
            {
                Vector3 layout = LayoutPosition(player.position);
                float dx = layout.x - arrivalLayout.x, dz = layout.z - arrivalLayout.z;
                if (freezerArrival || AtacarejoLayout.IsFrigorificoArea(Seed, cell) ||
                    dx * dx + dz * dz >= AtacarejoLayout.FrigorificoMinDistance * AtacarejoLayout.FrigorificoMinDistance)
                {
                    frigorificoRevealed = true;
                    unlocked = true;
                    if (MultiplayerSession.IsBlockedByActiveNetwork && MultiplayerSession.IsHost)
                        MultiplayerSession.BroadcastAction("atacarejoReveal",
                            MultiplayerSession.EncodeVector(layout));
                }
            }
            if (cell != CurrentSector || unlocked) RefreshWanted(cell);
            CompleteNow(cell);
            FinishAhead(feet, cell);
            if (Mathf.Abs(local.x) > RebaseSectors || Mathf.Abs(local.y) > RebaseSectors) Rebase(local);

            float deadline = Time.realtimeSinceStartup + BuildBudgetSeconds;
            int steps = 0;
            while (steps < MinBuildSteps || Time.realtimeSinceStartup < deadline)
            {
                while (building == null && wanted.Count > 0)
                {
                    Vector2Int next = wanted[0];
                    wanted.RemoveAt(0);
                    if (!sectors.ContainsKey(next)) building = BeginSector(next);
                }
                if (building == null) break;
                if (building.steps.MoveNext()) { steps++; continue; }
                Finish(building);
                building = null;
            }
            if (mirrorsDirty) RefreshMirrors();
        }

        // A sector the player can reach within 12 m is finished now, floor
        // and all, corners included, so no edge is ever walked into empty.
        void FinishAhead(Vector3 feet, Vector2Int cell)
        {
            float dx = feet.x - (cell.x - originSector.x) * AtacarejoLayout.SectorSize;
            float dz = feet.z - (cell.y - originSector.y) * AtacarejoLayout.SectorSize;
            float edge = AtacarejoLayout.Half;
            int x0 = dx + edge < AheadDistance ? -1 : 0, x1 = edge - dx < AheadDistance ? 1 : 0;
            int z0 = dz + edge < AheadDistance ? -1 : 0, z1 = edge - dz < AheadDistance ? 1 : 0;
            for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (x != 0 || z != 0) CompleteNow(cell + new Vector2Int(x, z));
        }

        void RefreshWanted(Vector2Int center)
        {
            CurrentSector = center;
            wanted.Clear();
            var far = new List<Vector2Int>();
            foreach (var key in sectors.Keys)
                if (Mathf.Abs(key.x - center.x) > ViewRadius || Mathf.Abs(key.y - center.y) > ViewRadius) far.Add(key);
            foreach (var key in far)
            {
                if (building == sectors[key]) building = null;
                Dispose(sectors[key]);
                sectors.Remove(key);
            }
            for (int x = -ViewRadius; x <= ViewRadius; x++)
            for (int z = -ViewRadius; z <= ViewRadius; z++)
            {
                var cell = center + new Vector2Int(x, z);
                if (!frigorificoRevealed && cell != center &&
                    AtacarejoLayout.IsFrigorificoArea(Seed, cell)) continue;
                if (!sectors.ContainsKey(cell)) wanted.Add(cell);
            }
            wanted.Sort((a, b) => (a - center).sqrMagnitude.CompareTo((b - center).sqrMagnitude));
            mirrorsDirty = true;
        }

        // Keeps coordinates small on long walks: shifts the market back under
        // the player instead of letting positions grow.
        void Rebase(Vector2Int delta)
        {
            Vector3 shift = Offset(delta);
            Vector3 worldShift = -transform.TransformVector(shift);
            var controller = player.GetComponent<CharacterController>();
            bool collision = controller != null && controller.enabled;
            if (collision) controller.enabled = false;
            player.position += worldShift;
            foreach (var sector in sectors.Values) sector.root.transform.localPosition -= shift;
            originSector += delta;
            var bikeWalker = walker != null ? walker : (player != null ? player.GetComponent<FirstPersonWalker>() : null);
            if (bikeWalker != null && bikeWalker.Motorbike != null) bikeWalker.Motorbike.ShiftWorld(worldShift);
            if (collision) controller.enabled = true;
            sound.ResetFeet();
            mirrorsDirty = true;
            Physics.SyncTransforms();
        }

        // The loaded 7x7 sectors are the real, walkable market. Beyond them,
        // folded copies of the outer sectors fill the view to fog distance so
        // every corridor reads as infinite without building more sectors.
        int FoldAxis(int n, out int sign)
        {
            int period = 4 * ViewRadius + 2;
            int m = n % period;
            if (m < 0) m += period;
            if (m <= ViewRadius) { sign = 1; return m; }
            if (m <= 3 * ViewRadius + 1) { sign = -1; return 2 * ViewRadius + 1 - m; }
            sign = 1;
            return m - period;
        }

        MirrorCell EnsureMirrorCell(int index)
        {
            while (mirrorCells.Count <= index)
            {
                var root = new GameObject("Espelho " + mirrorCells.Count).transform;
                root.SetParent(mirrorRoot, false);
                var cell = new MirrorCell
                {
                    root = root,
                    cleanup = root.gameObject.AddComponent<LodProxyCleanup>()
                };
                root.gameObject.SetActive(false);
                mirrorCells.Add(cell);
            }
            return mirrorCells[index];
        }

        void RefreshMirrors()
        {
            mirrorsDirty = false;
            if (mirrorRoot == null) return;
            if (mirrorOffsets.Count == 0) BuildMirrorOffsets();
            for (int i = 0; i < mirrorOffsets.Count; i++)
            {
                Vector2Int offset = mirrorOffsets[i];
                int fx = FoldAxis(offset.x, out int sx);
                int fz = FoldAxis(offset.y, out int sz);
                Vector2Int target = CurrentSector + offset;
                Vector2Int sourceCell = CurrentSector + new Vector2Int(fx, fz);
                MirrorCell cell = EnsureMirrorCell(i);
                cell.root.localPosition = Offset(target - originSector);
                bool ready = sectors.TryGetValue(sourceCell, out var sector) && sector.ready &&
                    sector.proxy != null && sector.proxy.proxies != null && sector.proxy.proxies.Length > 0;
                if (!ready)
                {
                    if (cell.root.gameObject.activeSelf) cell.root.gameObject.SetActive(false);
                    cell.sourceProxy = null;
                    cell.populated = false;
                    continue;
                }
                if (!cell.root.gameObject.activeSelf) cell.root.gameObject.SetActive(true);
                if (!cell.populated || cell.source != sourceCell || cell.sourceProxy != sector.proxy)
                    RebuildMirrorCell(cell, sourceCell, sector.proxy, sx, sz);
            }
        }

        void RebuildMirrorCell(MirrorCell cell, Vector2Int sourceCell, LodProxyCleanup sourceProxy, int sx, int sz)
        {
            for (int i = cell.root.childCount - 1; i >= 0; i--)
            {
                var child = cell.root.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            if (cell.cleanup.meshes != null)
                for (int i = 0; i < cell.cleanup.meshes.Length; i++)
                    if (cell.cleanup.meshes[i] != null) Destroy(cell.cleanup.meshes[i]);
            cell.cleanup.meshes = null;

            var meshes = new List<Mesh>();
            var proxies = sourceProxy.proxies;
            for (int i = 0; i < proxies.Length; i++)
            {
                var proxy = proxies[i];
                if (proxy == null || proxy.sharedMaterial == null) continue;
                var sourceFilter = proxy.GetComponent<MeshFilter>();
                if (sourceFilter == null || sourceFilter.sharedMesh == null) continue;
                Mesh mirrored = MirrorMesh(sourceFilter.sharedMesh, sx, sz);
                if (mirrored == null) continue;
                meshes.Add(mirrored);
                var go = new GameObject("Espelho / " + proxy.sharedMaterial.name);
                go.transform.SetParent(cell.root, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.AddComponent<MeshFilter>().sharedMesh = mirrored;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = proxy.sharedMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
            cell.cleanup.meshes = meshes.ToArray();
            cell.source = sourceCell;
            cell.sourceProxy = sourceProxy;
            cell.populated = true;
        }

        static Mesh MirrorMesh(Mesh source, int sx, int sz)
        {
            if (source == null) return null;
            var vertices = source.vertices;
            var triangles = source.triangles;
            if (vertices == null || vertices.Length == 0 || triangles == null || triangles.Length == 0)
                return null;
            var normals = source.normals;
            var uv = source.uv;
            var colors = source.colors;
            var mirrored = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                mirrored[i] = new Vector3(vertices[i].x * sx, vertices[i].y, vertices[i].z * sz);
            var mesh = new Mesh { name = "LOD sector mirror" };
            if (vertices.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(mirrored);
            if (normals != null && normals.Length == vertices.Length)
            {
                var flippedNormals = new Vector3[normals.Length];
                for (int i = 0; i < normals.Length; i++)
                    flippedNormals[i] = new Vector3(normals[i].x * sx, normals[i].y, normals[i].z * sz);
                mesh.SetNormals(flippedNormals);
            }
            if (uv != null && uv.Length == vertices.Length) mesh.SetUVs(0, uv);
            if (colors != null && colors.Length == vertices.Length) mesh.SetColors(colors);
            if (sx * sz < 0)
            {
                var flipped = new int[triangles.Length];
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    flipped[i] = triangles[i];
                    flipped[i + 1] = triangles[i + 2];
                    flipped[i + 2] = triangles[i + 1];
                }
                triangles = flipped;
            }
            mesh.SetTriangles(triangles, 0);
            if (normals == null || normals.Length != vertices.Length) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Dispose(Sector sector)
        {
            sector.steps?.Dispose();
            if (sector.root != null) { sector.root.SetActive(false); Destroy(sector.root); }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            AtacarejoLights.Suspended = false;
            AtacarejoLights.Clear();
            foreach (var sector in sectors.Values) Dispose(sector);
        }
    }
}
