using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Ermo
{
    public sealed class WaterWorld : MonoBehaviour
    {
        [SerializeField] WorldSettings settings;
        [SerializeField] Shader lensShader;

        public const string ScenePath = "Assets/Ermo/Scenes/Balneario.unity";
        public const int MaxViewRadius = 2;
        public int ViewRadius => GraphicsPresets.Current == GraphicsPreset.Ermos ? 2 : 1;
        public float MaxHorizon => GraphicsPresets.Current == GraphicsPreset.Ermos ? 280f
            : GraphicsPresets.Current == GraphicsPreset.Medio ? 205f : 170f;
        public float ViewRange => MaxHorizon+40f;
        public static WaterWorld Instance { get; private set; }
        public Vector3 Arrival => transform.TransformPoint(new Vector3(-originSector.x*BalnearioLayout.SectorSize,-.55f,-originSector.y*BalnearioLayout.SectorSize));
        public float SurfaceY => transform.position.y;
        public Material Sky { get; private set; }
        public BalnearioLayout Layout { get; private set; }
        public string Seed { get; private set; }
        public int LoadedSectorCount => sectors.Count;
        public int SectorRevision { get; private set; }
        public Vector2Int CurrentSector { get; private set; }
        private sealed class Sector
        {
            public GameObject root;
            public BalnearioLayout layout;
            public readonly List<Object> resources = new List<Object>();
            public IEnumerator<int> steps;
            public bool ready;
        }
        private readonly Dictionary<Vector2Int,Sector> sectors = new Dictionary<Vector2Int,Sector>();
        private readonly List<Vector2Int> wanted = new List<Vector2Int>();
        private readonly List<Vector2Int> remove = new List<Vector2Int>();
        private readonly List<Object> paletteResources = new List<Object>();
        private readonly Dictionary<string,Material> palette = new Dictionary<string,Material>();
        private GameObject environment;
        private Light sun;
        private Transform player;
        private FirstPersonWalker walker;
        private WorldSettings standaloneSettings;
        private CyberShotProfile standaloneProfile;
        private bool ownsStandalonePlayer;
        private Sector building;
        private Vector2Int originSector;
        private bool visible;
        private AudioClip waterfallClip;
        // Keep sector construction cheap enough not to drop a frame while walking.
        private const float GenerationBudgetSeconds = .002f;
        private static string requestedSeed;
        private static AudioClip requestedWaterfall;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Instance = null; requestedSeed = null; requestedWaterfall = null; }
        public static void RequestSeed(string seed, AudioClip waterfall = null)
        {
            requestedSeed = seed; requestedWaterfall = waterfall;
            // A new rural run always prepares origin again, even when the seed is unchanged.
            if (Instance != null) { Instance.waterfallClip = waterfall; Instance.Generate(seed); }
        }
        private void Awake()
        {
            waterfallClip = requestedWaterfall != null
                ? requestedWaterfall
                : settings != null ? settings.waterfallClip : null;
            var activeScene = SceneManager.GetActiveScene();
            bool noWalker = FindAnyObjectByType<FirstPersonWalker>() == null;
            // "Carregar" can open Balneário as a standalone last phase. It has
            // no player rig of its own in the scene, so build one here. The
            // additive crossing from Sítios already carries the player and
            // never has RequestedPhase pointing at this scene.
            bool standaloneRequest = GameSession.IsRequestedPhase(ScenePath) &&
                activeScene.path == ScenePath && noWalker &&
                settings != null && lensShader != null;
            if (!standaloneRequest && !Application.isBatchMode &&
                activeScene.path == ScenePath && SceneManager.sceneCount == 1 && noWalker)
            {
                Debug.Log("Ermo: balneário aberto isoladamente; iniciando o jogo pelos Sítios.");
                StartCoroutine(BootSitios());
                return;
            }
            string fallback = !string.IsNullOrWhiteSpace(requestedSeed)
                ? requestedSeed
                : settings != null && !string.IsNullOrWhiteSpace(settings.seed)
                    ? settings.seed : "ermo-001";
            Generate(GameSession.ResolveSeed(fallback));
            Instance = this;
            if (standaloneRequest)
            {
                ActivateEnvironment();
                BuildStandalonePlayer();
            }
        }

        // Same rig as the other phases, in the water-world state so the player
        // can walk, swim, sit and use the Balneário from the first frame.
        private void BuildStandalonePlayer()
        {
            standaloneSettings = Instantiate(settings);
            standaloneProfile = CyberShotProfile.CreateGameplayProfile();
            standaloneProfile.ApplyTo(standaloneSettings);
            standaloneSettings.seed = Seed;
            standaloneSettings.chunkSize = 96;
            standaloneSettings.viewDistance = 2;
            standaloneSettings.fieldOfView = 62f;
            standaloneSettings.captureFourThree = true;
            standaloneSettings.audioVolume = 1f;
            standaloneSettings.renderHeight = 480;
            GraphicsPresets.Apply(standaloneSettings);

            var rig = new GameObject("Player and digital capture rig");
            var body = new GameObject("Walker");
            body.transform.SetParent(rig.transform, false);
            body.AddComponent<CharacterController>();
            var player = body.AddComponent<FirstPersonWalker>();
            player.Initialize(standaloneSettings);
            player.SetSlidePose(Arrival, 0f, -3f, 1.65f);
            PauseMenu.Attach(body, player, "B A L N E Á R I O");
            var passage = rig.AddComponent<WaterPassage>();
            passage.Initialize(player, null, standaloneSettings);
            var display = rig.AddComponent<PixelDisplay>();
            display.Initialize(player.View, standaloneSettings, lensShader);
            passage.BeginInWaterWorld();
            Follow(player.transform);
            Physics.SyncTransforms();
            ownsStandalonePlayer = true;
        }
        private void OnEnable() { GraphicsPresets.Changed += OnGraphicsChanged; }
        private void OnDisable() { GraphicsPresets.Changed -= OnGraphicsChanged; }
        private void OnGraphicsChanged()
        {
            if (environment == null) return;
            if (!visible) { ApplyViewRange(); return; }
            RefreshWanted(CurrentSector);
            UpdateHorizon();
            ApplyViewRange();
        }
        private static System.Collections.IEnumerator BootSitios()
        {
            // The current scene must finish activating before it can be replaced.
            yield return null;
            SceneManager.LoadScene(PhaseDestination.SitioScene);
        }
        private void Generate(string seed)
        {
            if (environment != null) { environment.SetActive(false); Destroy(environment); }
            ReleaseResources();
            Seed = seed; player = null; walker = null; visible = false; originSector = Vector2Int.zero; CurrentSector = Vector2Int.zero;
            environment = new GameObject("Endless balneario / "+seed); environment.transform.SetParent(transform,false);
            environment.SetActive(false);
            var reflections = new GameObject("Local water reflections",typeof(BalnearioReflections));
            reflections.transform.SetParent(environment.transform,false);
            Sky = new Material(Resources.Load<Shader>("Ermo/Water/WaterSky")); paletteResources.Add(Sky);
            var light = new GameObject("Balneario bright midday sun",typeof(Light)); light.transform.SetParent(environment.transform,false);
            sun = light.GetComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft;
            sun.color = new Color(1f,.95f,.83f); sun.intensity = 1.75f; sun.shadowStrength = .78f;
            light.transform.rotation = Quaternion.Euler(48,-34,0);
            // Only arrival is synchronous. The surrounding ring warms up during the rural preload.
            Complete(BeginSector(Vector2Int.zero)); Layout = sectors[Vector2Int.zero].layout;
            RefreshWanted(Vector2Int.zero); SetShaderOrigin();
        }
        private Sector BeginSector(Vector2Int coordinate)
        {
            var sector = new Sector { root = new GameObject("Aquatic sector "+coordinate), layout = new BalnearioLayout(Seed,coordinate) };
            sector.root.transform.SetParent(environment.transform,false);
            sector.root.transform.localPosition = Offset(coordinate-originSector);
            sector.root.SetActive(false);
            sector.steps = new BalnearioGeometry(sector.root.transform,sector.layout,sector.resources,palette,paletteResources,waterfallClip).BuildSteps().GetEnumerator();
            sectors.Add(coordinate,sector); return sector;
        }
        private static Vector3 Offset(Vector2Int cell) => new Vector3(cell.x*BalnearioLayout.SectorSize,0,cell.y*BalnearioLayout.SectorSize);
        private void Complete(Sector sector)
        {
            while (sector.steps.MoveNext()) { }
            FinishSector(sector);
        }
        private void FinishSector(Sector sector)
        {
            sector.steps.Dispose(); sector.steps = null; sector.ready = true; sector.root.SetActive(true);
            SectorRevision++;
            ObjectCulling.RequestRescan();
        }
        private void Update() => TickStreaming();
        public void TickStreaming()
        {
            if (environment == null) return;
            if (visible && player != null)
            {
                Vector3 feet = transform.InverseTransformPoint(player.position);
                Vector2Int local = BalnearioLayout.Coordinate(new Vector2(feet.x,feet.z));
                Vector2Int cell = originSector+local;
                if (cell != CurrentSector) RefreshWanted(cell);
                // A teleport or exceptionally fast move must never outrun ground collision.
                if (!sectors.TryGetValue(cell,out var current)) Complete(BeginSector(cell));
                else if (!current.ready) { Complete(current); if (building == current) building = null; }
                if (Mathf.Abs(local.x) > 8 || Mathf.Abs(local.y) > 8) Rebase(local);
            }
            if (building == null && wanted.Count > 0)
            {
                Vector2Int next = wanted[0]; wanted.RemoveAt(0);
                if (!sectors.ContainsKey(next)) building = BeginSector(next);
            }
            // Bounded work per frame; hidden preloading also advances this generator.
            if (building != null)
            {
                float deadline = Time.realtimeSinceStartup+GenerationBudgetSeconds;
                do
                {
                    if (!building.steps.MoveNext())
                    {
                        var finished = building; building = null; FinishSector(finished);
                        break;
                    }
                }
                while (Time.realtimeSinceStartup < deadline);
            }
            UpdateHorizon();
        }
        private void RefreshWanted(Vector2Int center)
        {
            CurrentSector = center; wanted.Clear(); remove.Clear();
            int radius = ViewRadius;
            foreach (var pair in sectors)
                if (!InRange(pair.Key,center,radius)) remove.Add(pair.Key);
            foreach (Vector2Int key in remove)
            {
                if (building == sectors[key]) building = null;
                Dispose(sectors[key]); sectors.Remove(key);
            }
            wanted.RemoveAll(key => sectors.ContainsKey(key));
            for (int x = -radius; x <= radius; x++) for (int z = -radius; z <= radius; z++)
            {
                var cell = center+new Vector2Int(x,z);
                if (!sectors.ContainsKey(cell) && !wanted.Contains(cell)) wanted.Add(cell);
            }
            wanted.Sort((a,b) => (a-center).sqrMagnitude.CompareTo((b-center).sqrMagnitude));
        }
        private static bool InRange(Vector2Int a, Vector2Int b, int radius) =>
            Mathf.Abs(a.x-b.x) <= radius && Mathf.Abs(a.y-b.y) <= radius;
        public void Follow(Transform target)
        {
            player = target;
            walker = player != null ? player.GetComponent<FirstPersonWalker>() : null;
            ApplyViewRange();
        }
        private void ApplyViewRange()
        {
            if (walker == null) return;
            walker.SetWorldViewRange(visible ? ViewRange : 0f);
        }
        public Vector2Int LogicalCell(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            return originSector+BalnearioLayout.Coordinate(new Vector2(local.x,local.z));
        }
        // Cells whose interior can be within `margin` of a world point. Used to
        // avoid scanning furniture from every loaded sector each frame.
        public void NearbyCells(Vector3 worldPoint, float margin, List<Vector2Int> into)
        {
            into.Clear();
            const float size = BalnearioLayout.SectorSize, half = BalnearioLayout.HalfSector;
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            Vector2 logical = new Vector2(local.x,local.z)+new Vector2(originSector.x,originSector.y)*size;
            Vector2Int cell = BalnearioLayout.Coordinate(logical);
            float localX = logical.x-(cell.x*size-half);
            float localZ = logical.y-(cell.y*size-half);
            int minX = localX < margin ? -1 : 0, maxX = localX > size-margin ? 1 : 0;
            int minZ = localZ < margin ? -1 : 0, maxZ = localZ > size-margin ? 1 : 0;
            for (int x = minX; x <= maxX; x++) for (int z = minZ; z <= maxZ; z++)
                into.Add(cell+new Vector2Int(x,z));
        }
        // Explicit safety hook used by the isolated physics test / debug teleports.
        public void EnsureSector(Vector2Int coordinate)
        {
            RefreshWanted(coordinate);
            if (!sectors.TryGetValue(coordinate,out var sector)) Complete(BeginSector(coordinate));
            else if (!sector.ready) { Complete(sector); if (building == sector) building = null; }
        }
        public bool HasSector(Vector2Int coordinate) => sectors.TryGetValue(coordinate,out var sector) && sector.ready;
        public Transform GetSectorRoot(Vector2Int coordinate) =>
            sectors.TryGetValue(coordinate,out var sector) ? sector.root.transform : null;
        public Vector3 LogicalPosition(Vector3 worldPoint)
        {
            Vector3 local = transform.InverseTransformPoint(worldPoint);
            return local + Offset(originSector);
        }

        public Vector3 LogicalToWorld(Vector3 logicalPoint)
        {
            return transform.TransformPoint(logicalPoint - Offset(originSector));
        }

        public bool Visible => visible;
        public void SetVisible(bool value)
        {
            visible = value;
            if (environment != null) environment.SetActive(value);
            ApplyViewRange();
        }
        public bool IsWater(Vector3 worldFeet)
        {
            Vector3 feet = transform.InverseTransformPoint(worldFeet);
            Vector2Int local = BalnearioLayout.Coordinate(new Vector2(feet.x,feet.z));
            Vector2Int cell = local+originSector;
            return sectors.TryGetValue(cell,out var sector) && sector.ready && sector.layout.IsWater(feet-Offset(local));
        }
        public bool TryGetPoolWater(Vector3 worldPoint, out float surface, out float floor)
        {
            surface = floor = 0;
            if (!visible) return false;
            Vector3 point = transform.InverseTransformPoint(worldPoint);
            Vector2Int local = BalnearioLayout.Coordinate(new Vector2(point.x,point.z));
            if (!sectors.TryGetValue(local+originSector,out var sector) || !sector.ready) return false;
            point -= Offset(local);
            foreach (var pool in sector.layout.pools)
            {
                Vector2 localPoint = new Vector2(point.x,point.z);
                float poolFloor = pool.FloorAt(localPoint);
                if (!pool.Contains(localPoint) || point.y < poolFloor-.2f || point.y > pool.Surface+.1f) continue;
                surface = transform.TransformPoint(new Vector3(0,pool.Surface,0)).y;
                floor = transform.TransformPoint(new Vector3(0,poolFloor,0)).y;
                return true;
            }
            return false;
        }
        public void ActivateEnvironment()
        {
            SetVisible(true); RenderSettings.skybox = Sky; RenderSettings.sun = sun;
            // Saturated clear-sky holiday: bright turquoise horizon, less grey haze.
            RenderSettings.fog = true; RenderSettings.fogColor = new Color(.63f,.85f,.96f);
            RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = .0027f;
            RenderSettings.reflectionIntensity = 1.05f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.72f,.85f,.97f)*.78f;
            Shader.SetGlobalVector("_ErmoSunDirection", -sun.transform.forward);
            UpdateHorizon();
            GameSession.Remember(Seed, ScenePath);
        }
        private void UpdateHorizon()
        {
            Vector3 feet = player != null ? transform.InverseTransformPoint(player.position) : Vector3.zero;
            float distance = float.MaxValue;
            int radius = ViewRadius;
            for (int x = -radius-1; x <= radius+1; x++) for (int z = -radius-1; z <= radius+1; z++)
            {
                var cell = CurrentSector+new Vector2Int(x,z);
                if (HasSector(cell)) continue;
                Vector3 center = Offset(cell-originSector);
                float dx = Mathf.Max(0,Mathf.Abs(feet.x-center.x)-BalnearioLayout.HalfSector);
                float dz = Mathf.Max(0,Mathf.Abs(feet.z-center.z)-BalnearioLayout.HalfSector);
                distance = Mathf.Min(distance,Mathf.Sqrt(dx*dx+dz*dz));
            }
            float end = Mathf.Clamp(distance-10,25,MaxHorizon);
            Shader.SetGlobalVector("_BalnearioHorizon",new Vector4(Mathf.Min(95,end*.55f),end,0,0));
        }
        private void Rebase(Vector2Int delta)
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
            Physics.SyncTransforms(); SetShaderOrigin();
        }
        private void SetShaderOrigin() => Shader.SetGlobalVector("_BalnearioWorldOffset",new Vector4(originSector.x*BalnearioLayout.SectorSize,originSector.y*BalnearioLayout.SectorSize,0,0));
        private void Dispose(Sector sector)
        {
            sector.steps?.Dispose();
            if (sector.root != null) { sector.root.SetActive(false); Destroy(sector.root); }
            foreach (var resource in sector.resources) if (resource != null) Destroy(resource);
            SectorRevision++;
            ObjectCulling.RequestRescan();
        }
        private void ReleaseResources()
        {
            foreach (var sector in sectors.Values) Dispose(sector);
            sectors.Clear(); wanted.Clear(); building = null;
            foreach (var resource in paletteResources) if (resource != null) Destroy(resource);
            paletteResources.Clear(); palette.Clear();
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (standaloneSettings != null)
            {
                GraphicsPresets.Forget(standaloneSettings);
                Destroy(standaloneSettings);
            }
            if (standaloneProfile != null) Destroy(standaloneProfile);
            if (ownsStandalonePlayer) FirstPersonWalker.LockCursor(false);
            ReleaseResources();
        }
    }
}
