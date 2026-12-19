using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Owns the 1985 mall. Everything is built in Awake, before the scene's
    // bootstrap runs, so the player can be spawned on a finished floor.
    [DefaultExecutionOrder(-200)]
    public sealed class ShoppingWorld : MonoBehaviour
    {
        public const string ScenePath = "Assets/Ermo/Scenes/Shopping.unity";
        public static ShoppingWorld Instance { get; private set; }

        [SerializeField] private string seed = ShoppingLayout.DefaultSeed;
        [SerializeField] private ShoppingCorridorSettings corridorSettings;

        public ShoppingLayout Layout { get; private set; }
        public ShoppingCorridorWorld Corridor { get; private set; }
        public ShoppingCorridorSettings CorridorSettings
        {
            get => corridorSettings;
            set => corridorSettings = value;
        }
        public string Seed => Layout != null ? Layout.seedText : seed;
        public Vector3 Spawn => Layout != null
            ? transform.TransformPoint(Layout.spawn)
            : transform.TransformPoint(ShoppingLayout.DefaultSpawn);
        public float FloorY => transform.position.y + ShoppingLayout.GroundY;
        public float UpperFloorY => transform.position.y + ShoppingLayout.UpperY;
        public bool Ready => Layout != null && geometry != null;
        public int LightCount { get; private set; }
        public int SignCount { get; private set; }
        public int StoreCount => Layout != null ? Layout.stores.Count : 0;
        public int GroupCount => geometryRoot != null ? geometryRoot.childCount : 0;

        private const float EscalatorSpeed = 2.2f;
        private readonly List<Object> owned = new List<Object>();
        private ShoppingGeometry geometry;
        private MallFlicker flicker;
        private Transform geometryRoot;
        private FirstPersonWalker walker;

        public void Build()
        {
            if (Layout != null) return;
            string fallback = string.IsNullOrWhiteSpace(seed) ? ShoppingLayout.DefaultSeed : seed;
            Layout = new ShoppingLayout(GameSession.ResolveSeed(fallback));
            Layout.Validate();
            var root = new GameObject("Shopping geometry");
            root.transform.SetParent(transform, false);
            geometryRoot = root.transform;
            // The mall's north wall opens at the corridor's exact walkable width
            // and height, so the portal and the first chunk share one seam.
            float portalHalfWidth = corridorSettings != null
                ? corridorSettings.halfWidth : ShoppingCorridorSettings.DefaultHalfWidth;
            float portalHeight = corridorSettings != null
                ? corridorSettings.ceilingHeight : ShoppingCorridorSettings.DefaultCeilingHeight;
            geometry = new ShoppingGeometry(geometryRoot, Layout, owned, portalHalfWidth, portalHeight);
            geometry.Build();
            LightCount = geometry.LightCount;
            SignCount = geometry.SignCount;
            flicker = root.AddComponent<MallFlicker>();
            flicker.Initialize(geometry);
        }

        // Called once by ShoppingBootstrap after the player rig exists. The
        // corridor root sits on the mall's north wall; the component streams a
        // fixed pool of prebuilt chunks around the walker from there.
        public void StartCorridor(FirstPersonWalker player)
        {
            if (player != null) walker = player;
            if (Corridor != null || player == null) return;
            var config = corridorSettings;
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<ShoppingCorridorSettings>();
                config.name = "Shopping corridor (runtime)";
                config.seed = Seed;
                config.Validate();
                owned.Add(config);
            }
            else if (!string.Equals((config.seed ?? "").Trim(), Seed, System.StringComparison.Ordinal))
            {
                config = Instantiate(config);
                config.name = corridorSettings.name + " (" + Seed + ")";
                config.seed = Seed;
                config.Validate();
                owned.Add(config);
            }
            else
            {
                config.Validate();
            }
            var root = new GameObject("Shopping corridor");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, 0f, ShoppingLayout.HalfLength);
            Corridor = root.AddComponent<ShoppingCorridorWorld>();
            Corridor.Initialize(player, config);
        }

        // The mall's escalators really carry the rider: one flight lifts from
        // the ground floor to the west gallery, the other lowers it back.
        private void Update()
        {
            if (walker == null) return;
            Vector3 push = Vector3.zero;
            if (Layout != null && !walker.MenuOpen && !walker.InputLocked && !walker.TraversalActive &&
                walker.Grounded && !PhaseTransition.Busy)
            {
                Vector3 feet = walker.transform.position;
                foreach (var escalator in Layout.escalators)
                {
                    Vector3 lower = transform.TransformPoint(escalator.lower);
                    Vector3 upper = transform.TransformPoint(escalator.upper);
                    Vector3 delta = upper - lower;
                    Vector3 flat = new Vector3(delta.x, 0f, delta.z);
                    float run = flat.magnitude;
                    if (run < .01f) continue;
                    Vector3 forward = flat / run;
                    Vector3 rel = feet - lower;
                    float along = Vector3.Dot(rel, forward);
                    if (along < .5f || along > run - .5f) continue;
                    float lateral = Mathf.Abs(rel.x * forward.z - rel.z * forward.x);
                    if (lateral > escalator.width * .5f + .12f) continue;
                    float surfaceY = lower.y + (upper.y - lower.y) * (along / run);
                    if (feet.y < surfaceY - .35f || feet.y > surfaceY + .75f) continue;
                    Vector3 slope = delta.normalized;
                    push = (escalator.down ? -slope : slope) * EscalatorSpeed;
                    break;
                }
            }
            walker.PlatformVelocity = push;
        }

        // Debug shortcut (the typed "cinema" code): move the player to the
        // nearest anomalous cinema door, in the corridor, without entering the
        // room. Walking through the open door is still the normal way in and out.
        public void DebugEnterAnomalousCinema()
        {
            if (Corridor == null)
            {
                Debug.LogWarning("ERMO DEBUG: o corredor ainda não foi iniciado.");
                return;
            }
            Corridor.DebugEnterCinema();
        }

        public void Validate()
        {
            if (!Ready) throw new System.InvalidOperationException("Shopping world was not built.");
            Layout.Validate();
            if (StoreCount != 16) throw new System.InvalidOperationException("Shopping must expose sixteen storefronts.");
            if (LightCount < 20) throw new System.InvalidOperationException("Shopping lighting is incomplete.");
            if (SignCount < 20) throw new System.InvalidOperationException("Shopping signage is incomplete.");
            Vector3 feet = Spawn + Vector3.up * .1f;
            var overlaps = Physics.OverlapCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.5f, .3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var blockers = new List<string>();
            foreach (var hit in overlaps)
            {
                // The walker itself stands on the spawn point by the time the
                // bootstrap validates; its own controller is not an obstacle.
                if (hit.GetComponent<CharacterController>() != null) continue;
                blockers.Add(hit.name + " at " + hit.bounds.center.ToString("F2"));
            }
            if (blockers.Count > 0)
                throw new System.InvalidOperationException("Shopping spawn is blocked by geometry: " +
                    string.Join(" | ", blockers));
            if (!Physics.Raycast(Spawn + Vector3.up * 2.4f, Vector3.down, out var floor, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                throw new System.InvalidOperationException("Shopping spawn has no floor.");
            // Standing on the spawn point puts the walker's own controller above
            // the concourse; ignore it and use the first real floor below.
            if (floor.collider.GetComponent<CharacterController>() != null)
            {
                var hits = Physics.RaycastAll(Spawn + Vector3.up * 2.4f, Vector3.down, 4f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool found = false;
                foreach (var hit in hits)
                {
                    if (hit.collider.GetComponent<CharacterController>() != null) continue;
                    if (found && hit.distance >= floor.distance) continue;
                    floor = hit;
                    found = true;
                }
                if (!found) throw new System.InvalidOperationException("Shopping spawn has no floor under the player.");
            }
            if (floor.point.y < -1f || floor.point.y > .5f)
                throw new System.InvalidOperationException("Shopping spawn floor is at the wrong height: " +
                    floor.point.y.ToString("F2") + " on " + floor.collider.name);
            if (Corridor != null) Corridor.Validate();
        }

        public Vector3 EscalatorUpper(int index)
        {
            if (Layout == null || index < 0 || index >= Layout.escalators.Count) return Spawn;
            return transform.TransformPoint(Layout.escalators[index].upper);
        }

        private void Awake()
        {
            Instance = this;
            Build();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var resource in owned)
                if (resource != null) Destroy(resource);
            owned.Clear();
            geometry = null;
            Corridor = null;
            Layout = null;
        }
    }
}
