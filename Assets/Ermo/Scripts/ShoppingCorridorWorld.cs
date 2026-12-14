using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Streams the procedural corridor north of the mall. The corridor is a
    // separate object from the mall: generation (ShoppingCorridorPlan), module
    // presentation (ShoppingCorridorBuilder) and player movement (FirstPersonWalker)
    // do not know about each other. This class only decides which chunk indices
    // should exist around the player and recycles a fixed pool to satisfy them.
    [DefaultExecutionOrder(50)]
    public sealed class ShoppingCorridorWorld : MonoBehaviour
    {
        private readonly List<ShoppingCorridorBuilder.Chunk> free = new List<ShoppingCorridorBuilder.Chunk>();
        private readonly Dictionary<int, ShoppingCorridorBuilder.Chunk> active =
            new Dictionary<int, ShoppingCorridorBuilder.Chunk>();
        private readonly List<ShoppingCorridorBuilder.Chunk> freeUpper = new List<ShoppingCorridorBuilder.Chunk>();
        private readonly Dictionary<int, ShoppingCorridorBuilder.Chunk> activeUpper =
            new Dictionary<int, ShoppingCorridorBuilder.Chunk>();
        private readonly List<int> stale = new List<int>();
        private readonly List<Object> owned = new List<Object>();

        private ShoppingCorridorSettings settings;
        private FirstPersonWalker walker;
        private ShoppingCorridorBuilder builder;
        private ShoppingBackstage backstage;
        private ShoppingCorridorUse use;
        private GameObject northCurtain, southCurtain, northUpperCurtain, southUpperCurtain;

        private bool restoreFog;
        private FogMode restoreFogMode;
        private Color restoreFogColor;
        private float restoreFogDensity;
        private bool fogOn;

        private bool inBackstage;
        private bool transitioning;
        private Vector3 exitPosition;
        private float exitYaw;

        public bool Ready { get; private set; }
        // Last door picked by the debug shortcut, exposed for validation and
        // for anyone following the console log.
        public int DebugDoorIndex { get; private set; } = -1;
        public int DebugDoorSide { get; private set; }
        public ShoppingCorridorSettings Settings => settings;
        public FirstPersonWalker Walker => walker;
        public int BuiltChunks { get; private set; }
        public int BuiltUpperChunks { get; private set; }
        public int ActiveChunks => active.Count;
        public int ActiveUpperChunks => activeUpper.Count;
        public int PoolSize => free.Count + active.Count;
        public int UpperPoolSize => freeUpper.Count + activeUpper.Count;
        public int Recycles { get; private set; }
        public int UpperRecycles { get; private set; }
        public int FirstIndex { get; private set; }
        public int LastIndex { get; private set; }
        public int CenterIndex { get; private set; }
        public bool UpperFloorBuilt => settings != null && settings.upperFloor && BuiltUpperChunks > 0;
        public bool InBackstage => inBackstage;
        public bool Transitioning => transitioning;
        public bool CanEnterDoor => Ready && !inBackstage && !transitioning;
        public ShoppingBackstage Backstage => backstage;
        public ShoppingCorridorDoor DoorAt(int index, int side)
            => active.TryGetValue(index, out var chunk) ? chunk.ActiveDoor(side) : null;
        public ShoppingBackstageExit NearestExit(Vector3 from, Vector3 forward, float maxDistance)
            => backstage != null ? backstage.NearestExit(from, forward, maxDistance) : null;
        public int ActiveLights => (ActiveChunks + ActiveUpperChunks) * Mathf.Max(1,
            Mathf.CeilToInt(settings != null ? settings.chunkLength / settings.lightSpacing : 1f));

        // Called by ShoppingWorld after the player rig exists. The corridor root
        // is already positioned at the mall's north wall; all chunk coordinates
        // below are local to it, so chunk 0 starts exactly at the portal.
        public void Initialize(FirstPersonWalker player, ShoppingCorridorSettings config)
        {
            if (Ready) return;
            if (player == null) throw new System.InvalidOperationException("Corridor needs a player walker.");
            if (config == null) throw new System.InvalidOperationException("Corridor needs its settings asset.");
            walker = player;
            settings = config;
            settings.Validate();

            builder = new ShoppingCorridorBuilder(transform, settings, owned);
            int capacity = settings.PoolSize;
            for (int i = 0; i < capacity; i++)
                free.Add(builder.BuildChunk("Corridor chunk " + (i + 1)));
            BuiltChunks = free.Count;
            if (settings.upperFloor)
            {
                for (int i = 0; i < capacity; i++)
                    freeUpper.Add(builder.BuildChunk("Corridor upper chunk " + (i + 1), true));
                BuiltUpperChunks = freeUpper.Count;
            }
            northCurtain = builder.BuildCurtain("Corridor north haze");
            southCurtain = builder.BuildCurtain("Corridor south haze");
            if (settings.upperFloor)
            {
                northUpperCurtain = builder.BuildCurtain("Corridor upper north haze", settings.UpperFloorY);
                southUpperCurtain = builder.BuildCurtain("Corridor upper south haze", settings.UpperFloorY);
            }

            backstage = gameObject.AddComponent<ShoppingBackstage>();
            backstage.Build(transform, settings);
            backstage.Bind(this);

            use = walker.gameObject.AddComponent<ShoppingCorridorUse>();
            use.Initialize(walker, this);

            CaptureFog();
            Ready = true;
            RecycleTo(CenterFor(LocalZ()), true);
            ApplyFog(ShouldFog(LocalZ()));
        }

        // Public so the batch validation can force a streaming pass after it
        // teleports the walker; normal play only needs Update.
        public void Refresh()
        {
            if (!Ready) return;
            RecycleTo(CenterFor(LocalZ()), false);
            ApplyFog(ShouldFog(LocalZ()));
        }

        private void Update()
        {
            if (!Ready) return;
            // The backstage and the fade transitions live far from the corridor.
            // Streaming stops so the fixed pool never recycles around them.
            if (inBackstage || transitioning) return;
            float localZ = LocalZ();
            int center = CenterFor(localZ);
            if (center != CenterIndex || NeedsFill()) RecycleTo(center, false);
            ApplyFog(ShouldFog(localZ));
        }

        // ---------------------------------------------------------------- doors

        public void EnterBackstage(ShoppingCorridorDoor door)
        {
            if (!CanEnterDoor || door == null || backstage == null) return;
            transitioning = true;
            exitPosition = door.FrontPoint;
            exitYaw = door.FrontYaw;
            StartCoroutine(EnterRoutine(door.Index, door.Side));
        }

        // Debug-only shortcut used by the typed "cinema" code and the editor
        // menu. It finds the nearest real anomalous door (or starts at the
        // given segment and side) and places the player in the corridor facing
        // it; the room itself is only entered through the normal threshold
        // trigger. Passing index 0 starts the search at the player's current
        // segment.
        public void DebugEnterCinema(int index = 0, int side = 0, bool anomaly = true)
        {
            if (!Ready || inBackstage || transitioning || walker == null || backstage == null) return;
            int start = index > 0 ? index : CenterFor(LocalZ());
            if (!FindCinemaDoor(start, side, anomaly, out int doorIndex, out int doorSide))
            {
                Debug.LogWarning("ERMO DEBUG: nenhuma porta de cinema " +
                    (anomaly ? "anômala" : "normal") + " foi encontrada a partir do segmento " + start + ".");
                return;
            }
            // Same spot the shared backstage door returns to, but facing the
            // door so the opening service passage is visible. The streamed
            // window is recentred before the player can move again.
            float z = (doorIndex + .5f) * settings.chunkLength;
            Vector3 pose = transform.TransformPoint(new Vector3(
                doorSide * (settings.halfWidth - .85f), .05f, z));
            float yaw = transform.eulerAngles.y + (doorSide > 0 ? 90f : -90f);
            walker.SetSlidePose(pose, yaw, -3f, 1.65f);
            RecycleTo(CenterFor(LocalZ()), true);
            ApplyFog(ShouldFog(LocalZ()));
            Physics.SyncTransforms();
            var door = DoorAt(doorIndex, doorSide);
            if (door != null) door.Open();
            DebugDoorIndex = doorIndex;
            DebugDoorSide = doorSide;
            Debug.Log("ERMO DEBUG: porta do cinema " + (anomaly ? "anômalo" : "normal") +
                " no segmento " + doorIndex + "/" + doorSide + ".");
        }

        private bool FindCinemaDoor(int startIndex, int side, bool anomaly,
            out int doorIndex, out int doorSide)
        {
            doorIndex = -1;
            int wantedSide = side >= 0 ? 1 : -1;
            doorSide = side != 0 ? wantedSide : 1;
            int first = Mathf.Max(2, startIndex);
            // The default chance leaves the first match a few segments away;
            // the cap only keeps a misconfigured chance of 0 from scanning the
            // corridor forever.
            const int searchLimit = 240;
            for (int candidate = first; candidate < first + searchLimit; candidate++)
            {
                var plan = new ShoppingCorridorPlan(settings, candidate);
                if (!plan.HasDoor) continue;
                if (side != 0)
                {
                    if (!plan.DoorOn(wantedSide)) continue;
                    if (ShoppingCorridorPlan.IsAnomaly(settings, candidate, wantedSide) != anomaly) continue;
                    doorIndex = candidate;
                    doorSide = wantedSide;
                    return true;
                }
                for (int s = 1; s >= -1; s -= 2)
                {
                    if (!plan.DoorOn(s)) continue;
                    if (ShoppingCorridorPlan.IsAnomaly(settings, candidate, s) != anomaly) continue;
                    doorIndex = candidate;
                    doorSide = s;
                    return true;
                }
            }
            return false;
        }

        private IEnumerator EnterRoutine(int index, int side, bool forceAnomaly = false)
        {
            var fade = ScreenFade.Instance;
            yield return fade.To(1f, .26f, new Color(.02f, .015f, .02f));
            var pose = backstage.EntryFor(index, side, forceAnomaly);
            walker.SetSlidePose(pose.position, pose.yaw, -3f, 1.65f);
            inBackstage = true;
            // The service corridor is allowed its own heavier haze.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = settings.fogColor;
            RenderSettings.fogDensity = settings.fogDensity;
            Physics.SyncTransforms();
            yield return fade.To(0f, .34f);
            transitioning = false;
        }

        public void ExitBackstage()
        {
            if (!inBackstage || transitioning || walker == null) return;
            transitioning = true;
            StartCoroutine(ExitRoutine());
        }

        private IEnumerator ExitRoutine()
        {
            yield return ScreenFade.Instance.To(1f, .24f, new Color(.02f, .015f, .02f));
            walker.SetSlidePose(exitPosition + Vector3.up * .05f, exitYaw, -3f, 1.65f);
            inBackstage = false;
            RecycleTo(CenterFor(LocalZ()), true);
            ApplyFog(ShouldFog(LocalZ()));
            yield return ScreenFade.Instance.To(0f, .32f);
            transitioning = false;
        }

        // ------------------------------------------------------------ streaming

        private float LocalZ()
            => walker != null ? transform.InverseTransformPoint(walker.transform.position).z : 0f;

        private int CenterFor(float localZ)
            => Mathf.FloorToInt(localZ / Mathf.Max(.01f, settings.chunkLength));

        private bool NeedsFill()
        {
            int wanted = settings.chunksAhead + settings.chunksBehind + 1;
            if (active.Count < Mathf.Min(settings.PoolSize, wanted)) return true;
            if (settings.upperFloor &&
                activeUpper.Count < Mathf.Min(settings.PoolSize, wanted)) return true;
            return false;
        }

        private void RecycleTo(int center, bool immediate)
        {
            CenterIndex = center;
            int count = settings.chunksAhead + settings.chunksBehind + 1;
            FirstIndex = Mathf.Max(0, center - settings.chunksBehind);
            LastIndex = FirstIndex + count - 1;

            RecyclePool(active, free, FirstIndex, LastIndex, false);
            if (settings.upperFloor)
                RecyclePool(activeUpper, freeUpper, FirstIndex, LastIndex, true);

            PlaceCurtains();
            if (immediate) Physics.SyncTransforms();
        }

        private void RecyclePool(Dictionary<int, ShoppingCorridorBuilder.Chunk> pool,
            List<ShoppingCorridorBuilder.Chunk> spare, int first, int last, bool upper)
        {
            stale.Clear();
            foreach (var pair in pool)
                if (pair.Key < first || pair.Key > last) stale.Add(pair.Key);
            for (int i = 0; i < stale.Count; i++)
            {
                var chunk = pool[stale[i]];
                pool.Remove(stale[i]);
                chunk.SetActive(false);
                spare.Add(chunk);
            }

            for (int index = first; index <= last; index++)
            {
                if (pool.ContainsKey(index)) continue;
                if (spare.Count == 0) break; // the pool is sized for the whole window
                int lastSlot = spare.Count - 1;
                var chunk = spare[lastSlot];
                spare.RemoveAt(lastSlot);
                if (chunk.Assigned)
                {
                    if (upper) UpperRecycles++;
                    else Recycles++;
                }
                builder.Configure(chunk, index);
                chunk.BindDoors(this);
                pool.Add(index, chunk);
                chunk.SetActive(true);
            }
        }

        private void PlaceCurtains()
        {
            float length = settings.chunkLength;
            if (northCurtain != null)
            {
                northCurtain.transform.localPosition = new Vector3(0f,
                    settings.ceilingHeight * .5f, (LastIndex + 1) * length - .02f);
                northCurtain.SetActive(true);
                // At index zero the mall's north wall already closes the south
                // end; any further back would put a dark plane across the portal.
                southCurtain.transform.localPosition = new Vector3(0f,
                    settings.ceilingHeight * .5f, FirstIndex * length + .02f);
                southCurtain.SetActive(FirstIndex > 0);
            }
            if (northUpperCurtain != null)
            {
                northUpperCurtain.transform.localPosition = new Vector3(0f,
                    settings.UpperFloorY + settings.ceilingHeight * .5f,
                    (LastIndex + 1) * length - .02f);
                northUpperCurtain.SetActive(true);
                southUpperCurtain.transform.localPosition = new Vector3(0f,
                    settings.UpperFloorY + settings.ceilingHeight * .5f,
                    FirstIndex * length + .02f);
                southUpperCurtain.SetActive(FirstIndex > 0);
            }
        }

        // ------------------------------------------------------------- atmosphere

        private void CaptureFog()
        {
            restoreFog = RenderSettings.fog;
            restoreFogMode = RenderSettings.fogMode;
            restoreFogColor = RenderSettings.fogColor;
            restoreFogDensity = RenderSettings.fogDensity;
        }

        // Hysteresis: fog switches on as the walker crosses the portal and stays
        // on until it is a couple of metres back inside the mall.
        private bool ShouldFog(float localZ)
        {
            if (!settings.fogInCorridor) return false;
            return fogOn ? localZ > -1.5f : localZ > .75f;
        }

        private void ApplyFog(bool inside)
        {
            if (!settings.fogInCorridor)
            {
                RenderSettings.fog = false;
                fogOn = false;
                return;
            }
            if (inside)
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogColor = settings.fogColor;
                RenderSettings.fogDensity = settings.fogDensity;
            }
            else
            {
                RenderSettings.fog = restoreFog;
                RenderSettings.fogMode = restoreFogMode;
                RenderSettings.fogColor = restoreFogColor;
                RenderSettings.fogDensity = restoreFogDensity;
            }
            fogOn = inside;
        }

        // ------------------------------------------------------------- validation

        public void Validate()
        {
            if (!Ready) throw new System.InvalidOperationException("Shopping corridor was not built.");
            settings.Validate();
            if (BuiltChunks != settings.PoolSize)
                throw new System.InvalidOperationException("Shopping corridor pool changed size: " +
                    BuiltChunks + " built, expected " + settings.PoolSize + ".");
            int wanted = Mathf.Min(settings.PoolSize, settings.chunksAhead + settings.chunksBehind + 1);
            if (active.Count != wanted)
                throw new System.InvalidOperationException("Shopping corridor has " + active.Count +
                    " active chunks, expected " + wanted + ".");
            if (settings.upperFloor)
            {
                if (BuiltUpperChunks != settings.PoolSize)
                    throw new System.InvalidOperationException("Shopping upper floor pool changed size: " +
                        BuiltUpperChunks + " built, expected " + settings.PoolSize + ".");
                if (activeUpper.Count != wanted)
                    throw new System.InvalidOperationException("Shopping upper floor has " + activeUpper.Count +
                        " active chunks, expected " + wanted + ".");
            }
            if (FirstIndex < 0)
                throw new System.InvalidOperationException("Shopping corridor streamed behind the mall.");
            if (backstage == null || !backstage.Ready || backstage.VariantCount != 2)
                throw new System.InvalidOperationException("Shopping backstage was not built with both L variants.");
            for (int index = FirstIndex; index <= LastIndex; index++)
            {
                if (!active.ContainsKey(index))
                    throw new System.InvalidOperationException("Shopping corridor is missing chunk " + index + ".");
                if (settings.upperFloor && !activeUpper.ContainsKey(index))
                    throw new System.InvalidOperationException("Shopping upper floor is missing chunk " + index + ".");
                var first = new ShoppingCorridorPlan(settings, index);
                var second = new ShoppingCorridorPlan(settings, index);
                if (first.escalatorEast != second.escalatorEast || first.doorEast != second.doorEast ||
                    first.special != second.special ||
                    first.variationEast0 != second.variationEast0 || first.variationWest1 != second.variationWest1)
                    throw new System.InvalidOperationException("Shopping corridor is not deterministic at chunk " + index + ".");
                if (first.IsSpecial && (first.HasEscalator || first.HasDoor))
                    throw new System.InvalidOperationException("A special segment also carries a door or escalator at chunk " + index + ".");
                for (int side = -1; side <= 1; side += 2)
                {
                    if (first.EscalatorOn(side) && first.DoorOn(side))
                        throw new System.InvalidOperationException("A door overlaps an escalator at chunk " + index + ".");
                }
                var upper = new ShoppingCorridorPlan(settings, index, false);
                if (upper.HasDoor)
                    throw new System.InvalidOperationException("The upper floor cannot have doors at chunk " + index + ".");
            }
            if (settings.specialInterval <= settings.escalatorInterval)
                throw new System.InvalidOperationException("Specials must be rarer than escalators.");
            if (settings.variations == null || settings.variations.Length < 3)
                throw new System.InvalidOperationException("Shopping corridor needs at least three store variations.");
            if (GetComponentsInChildren<TextMesh>(true).Length != 0 ||
                GetComponentsInChildren<UnityEngine.UI.Text>(true).Length != 0)
                throw new System.InvalidOperationException("Shopping corridor must not place text in the scene.");
        }

        private void OnDestroy()
        {
            if (settings != null && settings.fogInCorridor)
            {
                RenderSettings.fog = restoreFog;
                RenderSettings.fogMode = restoreFogMode;
                RenderSettings.fogColor = restoreFogColor;
                RenderSettings.fogDensity = restoreFogDensity;
            }
            foreach (var resource in owned)
                if (resource != null)
                {
                    if (Application.isPlaying) Destroy(resource);
                    else DestroyImmediate(resource);
                }
            owned.Clear();
            active.Clear();
            free.Clear();
            activeUpper.Clear();
            freeUpper.Clear();
            Ready = false;
        }
    }
}
