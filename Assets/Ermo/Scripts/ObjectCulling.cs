using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Runtime object culling for the active phase. Renderers are grouped in
    // spatial cells and hidden with Renderer.forceRenderingOff when the whole
    // cell is outside the eye frustum, beyond the camera far plane, or fully
    // occluded by scene colliders. A small sphere around the camera stays
    // active for shadows/reflections. Colliders, scripts, lights and audio are
    // never touched, and renderer enabled state remains owned by gameplay.
    public sealed class ObjectCulling : MonoBehaviour
    {
        private const float CellSize = 24f;
        // Streamed worlds ask for a rescan when a sector changes; periodic
        // rescans are only a safety net for gameplay-spawned renderers.
        private const float RescanInterval = 2f;
        private const float MinRequestedRescanSpacing = .75f;
        private const float NearSafetyRadius = 32f;
        private const float FrustumPadding = 2f;

        // Occlusion sampling is budgeted per update so physics raycasts stay
        // bounded even in dense scenes.
        private const int MaxOcclusionTestsPerFrame = 3;
        private const int MaxOcclusionRechecksPerFrame = 4;
        private const float OcclusionRetestInterval = 2f;
        private const float OcclusionRecheckInterval = .25f;
        private const float OcclusionMoveDistance = 2f;
        private const float OcclusionMoveAngle = 15f;
        private const float OccludedRecheckDistance = .75f;
        private const float OccludedRecheckAngle = 8f;
        private const float RayMargin = .35f;
        private const int OccluderMask = ~((1 << 2) | (1 << 4) | (1 << 31));

        private sealed class Group
        {
            public Bounds bounds;
            public readonly List<Renderer> renderers = new List<Renderer>();
            public bool culled;
            public bool initialized;
            public bool inFrustum;
            public bool nearSafe;
            public bool occlusionEligible = true;
            public bool occlusionTested;
            public bool occluded;
            public float nextOcclusionTest;
            public float nextOcclusionRecheck;
            public Vector3 testPosition;
            public Quaternion testRotation;
        }

        private Camera view;
        private Transform viewer;
        private readonly Dictionary<Vector3Int, Group> cells = new Dictionary<Vector3Int, Group>();
        private readonly List<Group> groups = new List<Group>();
        private readonly Plane[] planes = new Plane[6];
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private float nextRescan;
        private float lastRescan;
        private float nextOcclusionTick;
        private Vector3 lastPosition;
        private Quaternion lastRotation;
        private float lastFov = -1f;
        private bool hasViewState;
        private int testCursor;
        private static bool rescanRequested;

        public int RendererCount { get; private set; }
        public int CulledGroupCount { get; private set; }

        public static void RequestRescan() => rescanRequested = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => rescanRequested = false;

        public void Initialize(Camera eye)
        {
            view = eye;
            viewer = view != null ? view.GetComponentInParent<FirstPersonWalker>()?.transform : null;
            if (viewer == null && view != null) viewer = view.transform.root;
            hasViewState = false;
            nextRescan = 0f;
            lastRescan = -999f;
            nextOcclusionTick = 0f;
        }

        private void LateUpdate()
        {
            if (view == null) return;
            float now = Time.unscaledTime;
            bool periodic = now >= nextRescan;
            bool requested = rescanRequested && now-lastRescan >= MinRequestedRescanSpacing;
            if (periodic || requested)
            {
                rescanRequested = false;
                lastRescan = now;
                nextRescan = now + Mathf.Max(RescanInterval, RendererCount * .00005f);
                RebuildGroups();
                hasViewState = false;
            }
            if (!hasViewState || CameraMoved() || now >= nextOcclusionTick)
            {
                nextOcclusionTick = now + .1f;
                UpdateVisibility();
            }
        }

        private bool CameraMoved()
        {
            Transform t = view.transform;
            if ((t.position - lastPosition).sqrMagnitude > .0004f) return true;
            if (Quaternion.Angle(lastRotation, t.rotation) > .25f) return true;
            return Mathf.Abs(view.fieldOfView - lastFov) > .05f;
        }

        private void UpdateVisibility()
        {
            float now = Time.unscaledTime;
            Transform t = view.transform;
            lastPosition = t.position;
            lastRotation = t.rotation;
            lastFov = view.fieldOfView;
            hasViewState = true;

            if (!view.isActiveAndEnabled)
            {
                RestoreAll();
                CulledGroupCount = 0;
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(view, planes);
            Vector3 eye = lastPosition;
            float maxDistance = view.farClipPlane;
            float nearSqr = NearSafetyRadius * NearSafetyRadius;
            float farSqr = maxDistance > 0f ? maxDistance * maxDistance : 0f;

            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                Bounds bounds = group.bounds;
                bounds.min -= Vector3.one * FrustumPadding;
                bounds.max += Vector3.one * FrustumPadding;
                float sqrDistance = bounds.SqrDistance(eye);

                bool visible;
                if (farSqr > 0f && sqrDistance > farSqr) visible = false;
                else if (sqrDistance <= nearSqr) visible = true;
                else visible = GeometryUtility.TestPlanesAABB(planes, bounds);

                group.inFrustum = visible;
                group.nearSafe = sqrDistance <= nearSqr;
                if (group.nearSafe)
                {
                    group.occluded = false;
                    group.occlusionTested = false;
                }
                bool hide = !visible || (!group.nearSafe && group.occlusionEligible && group.occluded);
                if (!group.initialized || group.culled != hide)
                {
                    group.initialized = true;
                    SetGroupCulled(group, hide);
                }
            }

            UpdateOcclusion(now, eye, t.rotation);
            int culled = 0;
            for (int i = 0; i < groups.Count; i++)
                if (groups[i].culled) culled++;
            CulledGroupCount = culled;
        }

        private void UpdateOcclusion(float now, Vector3 eye, Quaternion rotation)
        {
            int count = groups.Count;
            if (count == 0) return;
            int fullBudget = MaxOcclusionTestsPerFrame;
            int recheckBudget = MaxOcclusionRechecksPerFrame;
            int index = testCursor % count;

            for (int visits = 0; visits < count && (fullBudget > 0 || recheckBudget > 0); visits++)
            {
                var group = groups[index];
                index++;
                if (index >= count) index = 0;
                if (!group.inFrustum || group.nearSafe || !group.occlusionEligible) continue;

                if (group.occluded)
                {
                    bool moved = MovedSince(group, eye, rotation, OccludedRecheckDistance, OccludedRecheckAngle);
                    if (recheckBudget > 0 && (moved || now >= group.nextOcclusionRecheck))
                    {
                        recheckBudget--;
                        group.testPosition = eye;
                        group.testRotation = rotation;
                        group.nextOcclusionRecheck = now + OcclusionRecheckInterval;
                        if (!IsOccluded(group, eye))
                        {
                            group.occluded = false;
                            group.occlusionTested = true;
                            group.nextOcclusionTest = now + OcclusionRetestInterval;
                            SetGroupCulled(group, false);
                        }
                    }
                }
                else
                {
                    bool due = !group.occlusionTested || now >= group.nextOcclusionTest ||
                        MovedSince(group, eye, rotation, OcclusionMoveDistance, OcclusionMoveAngle);
                    if (due && fullBudget > 0)
                    {
                        fullBudget--;
                        group.occlusionTested = true;
                        group.testPosition = eye;
                        group.testRotation = rotation;
                        group.nextOcclusionTest = now + OcclusionRetestInterval;
                        bool occluded = IsOccluded(group, eye);
                        group.occluded = occluded;
                        if (occluded) group.nextOcclusionRecheck = now + OcclusionRecheckInterval;
                        SetGroupCulled(group, occluded);
                    }
                }
            }
            testCursor = index;
        }

        private static bool MovedSince(Group group, Vector3 eye, Quaternion rotation, float distance, float angle)
        {
            if ((group.testPosition - eye).sqrMagnitude > distance * distance) return true;
            return Quaternion.Angle(group.testRotation, rotation) > angle;
        }

        private bool IsOccluded(Group group, Vector3 eye)
        {
            Bounds bounds = group.bounds;
            Vector3 center = bounds.center;
            Vector3 extents = bounds.extents;

            // Center and the eight corners of the group bounds. If a single
            // sample is unobstructed, the group stays visible.
            if (!IsSampleBlocked(group, eye, center)) return false;
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                    {
                        var point = new Vector3(
                            center.x + x * extents.x,
                            center.y + y * extents.y,
                            center.z + z * extents.z);
                        if (!IsSampleBlocked(group, eye, point)) return false;
                    }
            return true;
        }

        private bool IsSampleBlocked(Group group, Vector3 eye, Vector3 point)
        {
            Vector3 delta = point - eye;
            float distance = delta.magnitude;
            if (distance <= NearSafetyRadius) return false;
            float maxDistance = distance - RayMargin;
            if (maxDistance <= .5f) return false;
            Vector3 direction = delta / distance;
            int count = Physics.RaycastNonAlloc(eye, direction, hits, maxDistance,
                OccluderMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (collider == null) continue;
                if (hits[i].distance < RayMargin) continue;
                if (viewer != null && collider.transform.IsChildOf(viewer)) continue;
                if (BelongsToGroup(group, collider)) continue;
                if (!IsOpaqueOccluder(collider)) continue;
                return true;
            }
            return false;
        }

        private static bool BelongsToGroup(Group group, Collider collider)
        {
            Transform candidate = collider.transform;
            for (int i = 0; i < group.renderers.Count; i++)
            {
                var renderer = group.renderers[i];
                if (renderer == null) continue;
                Transform target = renderer.transform;
                if (candidate == target || candidate.IsChildOf(target) || target.IsChildOf(candidate))
                    return true;
            }
            return false;
        }

        private static bool IsOpaqueOccluder(Collider collider)
        {
            var renderer = collider.GetComponentInParent<Renderer>();
            if (renderer == null) return true;
            var materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0) return true;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material != null && material.renderQueue >= 2500) return false;
            }
            return true;
        }

        private void RebuildGroups()
        {
            RestoreAll();
            groups.Clear();
            cells.Clear();
            testCursor = 0;

            var renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int count = 0;
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    renderer.forceRenderingOff) continue;

                Bounds bounds = renderer.bounds;
                Group group;
                Vector3 size = bounds.size;
                if (size.x > CellSize || size.y > CellSize || size.z > CellSize)
                {
                    // Large combined meshes (batched sectors, terrain, long
                    // walls) are too coarse for a 9-point occlusion test and
                    // may own colliders on separate objects; keep frustum-only.
                    group = new Group { bounds = bounds, occlusionEligible = false };
                    groups.Add(group);
                }
                else
                {
                    var key = new Vector3Int(
                        Mathf.FloorToInt(bounds.center.x / CellSize),
                        Mathf.FloorToInt(bounds.center.y / CellSize),
                        Mathf.FloorToInt(bounds.center.z / CellSize));
                    if (!cells.TryGetValue(key, out group))
                    {
                        group = new Group { bounds = bounds };
                        cells.Add(key, group);
                        groups.Add(group);
                    }
                    else group.bounds.Encapsulate(bounds);
                }
                group.renderers.Add(renderer);
                count++;
            }
            // Cells holding several props span whole aisles and racks: their
            // 9-point bounds test gives false occlusions, hiding visible
            // shelves and lamps until the player is close. Only compact groups
            // are eligible for occlusion; the rest stay frustum-culled.
            for (int i = 0; i < groups.Count; i++)
            {
                var group = groups[i];
                if (!group.occlusionEligible) continue;
                Vector3 size = group.bounds.size;
                if (group.renderers.Count > 4 || size.x > 8f || size.y > 8f || size.z > 8f)
                    group.occlusionEligible = false;
            }
            RendererCount = count;
            CulledGroupCount = 0;
        }

        private static void SetGroupCulled(Group group, bool culled)
        {
            group.culled = culled;
            for (int i = 0; i < group.renderers.Count; i++)
            {
                var renderer = group.renderers[i];
                if (renderer != null) renderer.forceRenderingOff = culled;
            }
        }

        private void RestoreAll()
        {
            for (int i = 0; i < groups.Count; i++)
                if (groups[i].culled) SetGroupCulled(groups[i], false);
        }

        private void OnDisable() => RestoreAll();
        private void OnDestroy() => RestoreAll();
    }
}
