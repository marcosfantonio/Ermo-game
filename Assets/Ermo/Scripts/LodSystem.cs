using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Central distance LOD driver, attached next to the gameplay camera. It
    // swaps registered objects to their low-poly proxy when they leave the
    // detail radius, hides small details earlier and drops everything past the
    // active render/fog horizon. Thresholds follow the graphics preset so the
    // lower presets also keep their reduced draw distance cheap.
    public sealed class LodSystem : MonoBehaviour
    {
        private const float UpdateInterval = .12f;
        private const float MinMoveCheckInterval = .03f;
        private const float MoveDistance = .35f;
        private const float MoveAngle = 4f;

        private Camera view;
        private float nextUpdate;
        private float nextMoveCheck;
        private Vector3 lastPosition;
        private Quaternion lastRotation = Quaternion.identity;
        private float lastFov = -1f;
        private bool hasState;

        public void Initialize(Camera eye)
        {
            view = eye;
            hasState = false;
            nextUpdate = 0f;
            nextMoveCheck = 0f;
        }

        private void LateUpdate()
        {
            if (view == null) return;
            float now = Time.unscaledTime;
            if (!hasState || now >= nextUpdate || (now >= nextMoveCheck && CameraMoved()))
            {
                nextUpdate = now + UpdateInterval;
                nextMoveCheck = now + MinMoveCheckInterval;
                Evaluate();
            }
        }

        private bool CameraMoved()
        {
            Transform t = view.transform;
            if ((t.position - lastPosition).sqrMagnitude > MoveDistance * MoveDistance) return true;
            if (Quaternion.Angle(lastRotation, t.rotation) > MoveAngle) return true;
            return Mathf.Abs(view.fieldOfView - lastFov) > .1f;
        }

        private void Evaluate()
        {
            if (!view.isActiveAndEnabled) return;
            Transform t = view.transform;
            Vector3 eye = t.position;
            lastPosition = eye;
            lastRotation = t.rotation;
            lastFov = view.fieldOfView;
            hasState = true;

            float maxVisible = view.farClipPlane > 0f ? view.farClipPlane : float.MaxValue;
            if (RenderSettings.fog && RenderSettings.fogMode == FogMode.Linear)
                maxVisible = Mathf.Min(maxVisible, Mathf.Max(1f, RenderSettings.fogEndDistance) * 1.02f);
            ErmoLod.EvaluateAll(eye, GraphicsPresets.LodDistanceScale, maxVisible);
        }
    }

    // Per-object LOD state. Near / far renderers are swapped by distance;
    // detail renderers (wires, small props, sector furniture) disappear at a
    // shorter radius. ObjectCulling is notified whenever renderer visibility
    // changes so it can rebuild its spatial groups immediately.
    public sealed class ErmoLod : MonoBehaviour
    {
        private static readonly List<ErmoLod> active = new List<ErmoLod>();

        private Renderer[] nearRenderers = new Renderer[0];
        private Renderer[] farRenderers = new Renderer[0];
        private Renderer[] detailRenderers = new Renderer[0];
        private bool[] nearInitial = new bool[0];
        private bool[] detailInitial = new bool[0];
        private float simplifyDistance;
        private float detailDistance;
        private float hideDistance;
        private Vector3 localCenter;
        private Vector3 localExtents;
        private bool configured;
        private bool registered;
        private bool hasApplied;
        private bool appliedNear;
        private bool appliedFar;
        private bool appliedDetail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        public static void EvaluateAll(Vector3 eye, float scale, float maxVisible)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var lod = active[i];
                if (lod == null)
                {
                    active.RemoveAt(i);
                    continue;
                }
                lod.Evaluate(eye, scale, maxVisible);
            }
        }

        internal static void Attach(GameObject owner, Renderer[] near, Renderer[] far, Renderer[] details,
            float simplify, float detailRadius, float hideRadius, Vector3 center, Vector3 extents)
        {
            if (!Application.isPlaying || owner == null) return;
            var lod = owner.GetComponent<ErmoLod>();
            if (lod == null) lod = owner.AddComponent<ErmoLod>();
            lod.Setup(near, far, details, simplify, detailRadius, hideRadius, center, extents);
        }

        internal static void AttachDetail(GameObject owner, Renderer[] details, float detailRadius,
            Vector3 center, Vector3 extents)
        {
            if (!Application.isPlaying || owner == null || details == null || details.Length == 0) return;
            Attach(owner, null, null, details, 0f, detailRadius, 0f, center, extents);
        }

        private void Setup(Renderer[] near, Renderer[] far, Renderer[] details,
            float simplify, float detailRadius, float hideRadius, Vector3 center, Vector3 extents)
        {
            var nearList = new List<Renderer>();
            var nearFlags = new List<bool>();
            if (near != null)
            {
                for (int i = 0; i < near.Length; i++)
                {
                    var renderer = near[i];
                    if (renderer == null || !renderer.enabled) continue;
                    nearList.Add(renderer);
                    nearFlags.Add(true);
                }
            }
            var farList = new List<Renderer>();
            if (far != null)
            {
                for (int i = 0; i < far.Length; i++)
                {
                    var renderer = far[i];
                    if (renderer == null) continue;
                    renderer.enabled = false;
                    farList.Add(renderer);
                }
            }
            var detailList = new List<Renderer>();
            var detailFlags = new List<bool>();
            if (details != null)
            {
                for (int i = 0; i < details.Length; i++)
                {
                    var renderer = details[i];
                    if (renderer == null || !renderer.enabled) continue;
                    detailList.Add(renderer);
                    detailFlags.Add(true);
                }
            }

            nearRenderers = nearList.ToArray();
            nearInitial = nearFlags.ToArray();
            farRenderers = farList.ToArray();
            detailRenderers = detailList.ToArray();
            detailInitial = detailFlags.ToArray();
            simplifyDistance = Mathf.Max(0f, simplify);
            detailDistance = Mathf.Max(0f, detailRadius);
            hideDistance = Mathf.Max(0f, hideRadius);
            localCenter = center;
            localExtents = extents;
            configured = true;
            hasApplied = false;
        }

        private void OnEnable()
        {
            if (registered) return;
            registered = true;
            active.Add(this);
            hasApplied = false;
        }

        private void OnDisable()
        {
            if (!registered) return;
            registered = false;
            active.Remove(this);
        }

        private void OnDestroy()
        {
            if (!registered) return;
            registered = false;
            active.Remove(this);
        }

        private void Evaluate(Vector3 eye, float scale, float maxVisible)
        {
            if (!configured) return;
            float distance = DistanceTo(eye);
            float simplify = simplifyDistance > 0f ? simplifyDistance * scale : 0f;
            float detailRadius = detailDistance > 0f ? detailDistance * scale : 0f;
            float hide = hideDistance > 0f ? hideDistance * scale : 0f;
            bool outside = distance >= maxVisible || (hide > 0f && distance >= hide);
            bool nearVisible = !outside && (simplify <= 0f || distance < simplify);
            bool farVisible = !outside && simplify > 0f && distance >= simplify && farRenderers.Length > 0;
            bool detailVisible = nearVisible && (detailRadius <= 0f || distance < detailRadius);
            if (hasApplied && nearVisible == appliedNear && farVisible == appliedFar && detailVisible == appliedDetail)
                return;

            bool changed = false;
            for (int i = 0; i < nearRenderers.Length; i++)
            {
                var renderer = nearRenderers[i];
                if (renderer == null) continue;
                bool enable = nearVisible && nearInitial[i];
                if (renderer.enabled != enable) { renderer.enabled = enable; changed = true; }
            }
            for (int i = 0; i < farRenderers.Length; i++)
            {
                var renderer = farRenderers[i];
                if (renderer == null) continue;
                if (renderer.enabled != farVisible) { renderer.enabled = farVisible; changed = true; }
            }
            for (int i = 0; i < detailRenderers.Length; i++)
            {
                var renderer = detailRenderers[i];
                if (renderer == null) continue;
                bool enable = detailVisible && detailInitial[i];
                if (renderer.enabled != enable) { renderer.enabled = enable; changed = true; }
            }

            appliedNear = nearVisible;
            appliedFar = farVisible;
            appliedDetail = detailVisible;
            hasApplied = true;
            if (changed) ObjectCulling.RequestRescan();
        }

        private float DistanceTo(Vector3 eye)
        {
            if (localExtents.sqrMagnitude <= .000001f)
                return Vector3.Distance(eye, transform.TransformPoint(localCenter));
            Vector3 local = transform.InverseTransformPoint(eye) - localCenter;
            float dx = Mathf.Max(0f, Mathf.Abs(local.x) - localExtents.x);
            float dy = Mathf.Max(0f, Mathf.Abs(local.y) - localExtents.y);
            float dz = Mathf.Max(0f, Mathf.Abs(local.z) - localExtents.z);
            Vector3 scale = transform.lossyScale;
            float factor = Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            return Mathf.Sqrt(dx * dx + dy * dy + dz * dz) * factor;
        }
    }

    // Destroys per-sector proxy meshes together with the sector that owns
    // them, so streaming Atacarejo sectors never leaks runtime meshes.
    public sealed class LodProxyCleanup : MonoBehaviour
    {
        public Mesh[] meshes;
        public MeshRenderer[] proxies;

        private void OnDestroy()
        {
            if (meshes == null) return;
            for (int i = 0; i < meshes.Length; i++)
                if (meshes[i] != null) Destroy(meshes[i]);
            meshes = null;
        }
    }

    // Builds shared low-poly proxy meshes and wires them into ErmoLod. Proxies
    // keep the silhouette and the phase materials, but drop textures details,
    // interior geometry and tiny parts that do not read at a distance.
    internal static class LodProxy
    {
        private static Mesh treeMesh;
        private static Mesh cactusMesh;
        private static Mesh poleMesh;
        private static readonly Dictionary<string, Mesh> houseMeshes = new Dictionary<string, Mesh>();

        public static void AttachDetail(GameObject owner, Renderer[] details, float detailRadius,
            Vector3 center, Vector3 extents)
        {
            ErmoLod.AttachDetail(owner, details, detailRadius, center, extents);
        }

        // Combines a set of structural boxes (in owner-local space) into one
        // low-poly proxy per material and swaps the whole sector to it when
        // the sector is far from the camera.
        public static void AttachBoxes(GameObject owner, List<Bounds> localBounds, List<Material> materials,
            float simplifyDistance, Vector3 center, Vector3 extents)
        {
            if (!Application.isPlaying || owner == null || localBounds == null || materials == null ||
                localBounds.Count == 0 || localBounds.Count != materials.Count) return;
            var sources = owner.GetComponentsInChildren<Renderer>(true);
            if (sources.Length == 0) return;
            var groups = new Dictionary<Material, List<Bounds>>();
            for (int i = 0; i < localBounds.Count; i++)
            {
                Material material = materials[i];
                if (material == null) continue;
                if (!groups.TryGetValue(material, out var list))
                {
                    list = new List<Bounds>();
                    groups.Add(material, list);
                }
                list.Add(localBounds[i]);
            }
            if (groups.Count == 0) return;
            var proxies = new List<MeshRenderer>();
            var meshes = new List<Mesh>();
            int index = 0;
            foreach (var pair in groups)
            {
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                foreach (Bounds box in pair.Value)
                {
                    if (box.size.sqrMagnitude <= .00001f) continue;
                    Vector3 min = box.min, max = box.max;
                    if (max.x - min.x < .02f) { min.x -= .01f; max.x += .01f; }
                    if (max.y - min.y < .02f) { min.y -= .01f; max.y += .01f; }
                    if (max.z - min.z < .02f) { min.z -= .01f; max.z += .01f; }
                    AddBox(vertices, triangles, min, max);
                }
                if (vertices.Count == 0) continue;
                Mesh mesh = BuildMesh("LOD sector proxy " + index, vertices, new[] { triangles });
                if (mesh == null) continue;
                meshes.Add(mesh);
                proxies.Add(CreateProxy(owner.transform, "LOD sector proxy " + index, mesh,
                    new[] { pair.Key }, false));
                index++;
            }
            if (proxies.Count == 0)
            {
                for (int i = 0; i < meshes.Count; i++)
                    if (meshes[i] != null) Object.Destroy(meshes[i]);
                return;
            }
            var cleanup = owner.AddComponent<LodProxyCleanup>();
            cleanup.meshes = meshes.ToArray();
            cleanup.proxies = proxies.ToArray();
            ErmoLod.Attach(owner, sources, proxies.ToArray(), null, simplifyDistance, 0f, 0f,
                center, extents);
        }

        public static void AttachTree(GameObject instance, Material bark, Material leaf, bool shadows, float simplifyDistance)
        {
            if (!Application.isPlaying || instance == null) return;
            var sources = instance.GetComponentsInChildren<Renderer>(true);
            if (sources.Length == 0) return;
            Bounds bounds = LocalBounds(instance.transform, sources);
            if (treeMesh == null) treeMesh = BuildTreeMesh(bounds);
            if (treeMesh == null) return;
            var proxy = CreateProxy(instance.transform, "LOD tree proxy", treeMesh,
                new[] { bark, leaf }, shadows);
            ErmoLod.Attach(instance, sources, new[] { proxy }, null, simplifyDistance, 0f, 0f,
                Vector3.zero, Vector3.zero);
        }

        public static void AttachCactus(GameObject instance, Material body, bool shadows, float simplifyDistance)
        {
            if (!Application.isPlaying || instance == null) return;
            var sources = instance.GetComponentsInChildren<Renderer>(true);
            if (sources.Length == 0) return;
            Bounds bounds = LocalBounds(instance.transform, sources);
            if (cactusMesh == null) cactusMesh = BuildCactusMesh(bounds);
            if (cactusMesh == null) return;
            var proxy = CreateProxy(instance.transform, "LOD cactus proxy", cactusMesh,
                new[] { body }, shadows);
            ErmoLod.Attach(instance, sources, new[] { proxy }, null, simplifyDistance, 0f, 0f,
                Vector3.zero, Vector3.zero);
        }

        public static void AttachPole(GameObject instance, Material concrete, bool shadows, float simplifyDistance)
        {
            if (!Application.isPlaying || instance == null) return;
            var sources = instance.GetComponentsInChildren<Renderer>(true);
            if (sources.Length == 0) return;
            Bounds bounds = LocalBounds(instance.transform, sources);
            if (poleMesh == null) poleMesh = BuildPoleMesh(bounds);
            if (poleMesh == null) return;
            var proxy = CreateProxy(instance.transform, "LOD pole proxy", poleMesh,
                new[] { concrete }, shadows);
            ErmoLod.Attach(instance, sources, new[] { proxy }, null, simplifyDistance, 0f, 0f,
                Vector3.zero, Vector3.zero);
        }

        public static void AttachCistern(GameObject owner, Renderer[] sourceRenderers,
            Material concrete, Material metal, float simplifyDistance)
        {
            if (!Application.isPlaying || owner == null || sourceRenderers == null || sourceRenderers.Length == 0) return;
            Bounds bounds = LocalBounds(owner.transform, sourceRenderers);
            if (bounds.size.y < .1f) return;
            string key = "cistern|" + HouseKey(bounds);
            if (!houseMeshes.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = BuildCisternMesh(bounds);
                if (mesh == null) return;
                houseMeshes[key] = mesh;
            }
            var proxy = CreateProxy(owner.transform, "LOD cistern proxy", mesh,
                new[] { concrete, metal }, false);
            ErmoLod.Attach(owner, sourceRenderers, new[] { proxy }, null, simplifyDistance, 0f, 0f,
                bounds.center, bounds.extents);
        }

        public static void AttachHouse(GameObject owner, Renderer[] sourceRenderers,
            Material walls, Material roof, float simplifyDistance)
        {
            if (!Application.isPlaying || owner == null || sourceRenderers == null || sourceRenderers.Length == 0) return;
            Bounds bounds = LocalBounds(owner.transform, sourceRenderers);
            if (bounds.size.y < .1f) return;
            string key = HouseKey(bounds);
            if (!houseMeshes.TryGetValue(key, out Mesh mesh) || mesh == null)
            {
                mesh = BuildHouseMesh(bounds);
                if (mesh == null) return;
                houseMeshes[key] = mesh;
            }
            bool shadows = false;
            for (int i = 0; i < sourceRenderers.Length; i++)
            {
                var renderer = sourceRenderers[i];
                if (renderer != null && renderer.shadowCastingMode != ShadowCastingMode.Off)
                {
                    shadows = true;
                    break;
                }
            }
            var proxy = CreateProxy(owner.transform, "LOD house proxy", mesh,
                new[] { walls, roof }, shadows);
            ErmoLod.Attach(owner, sourceRenderers, new[] { proxy }, null, simplifyDistance, 0f, 0f,
                bounds.center, bounds.extents);
        }

        private static MeshRenderer CreateProxy(Transform parent, string name, Mesh mesh,
            Material[] materials, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.enabled = false;
            return renderer;
        }

        private static Bounds LocalBounds(Transform root, Renderer[] renderers)
        {
            bool hasBounds = false;
            Bounds result = default;
            Matrix4x4 worldToLocal = root.worldToLocalMatrix;
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer == null || !renderer.enabled) continue;
                Bounds world = renderer.bounds;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 corner = world.center + Vector3.Scale(world.extents, new Vector3(
                        (c & 1) == 0 ? -1f : 1f,
                        (c & 2) == 0 ? -1f : 1f,
                        (c & 4) == 0 ? -1f : 1f));
                    Vector3 local = worldToLocal.MultiplyPoint3x4(corner);
                    if (!hasBounds) { result = new Bounds(local, Vector3.zero); hasBounds = true; }
                    else result.Encapsulate(local);
                }
            }
            return result;
        }

        private static string HouseKey(Bounds b)
        {
            return Mathf.RoundToInt(b.min.x * 50f) + ":" + Mathf.RoundToInt(b.min.y * 50f) + ":" +
                   Mathf.RoundToInt(b.min.z * 50f) + ":" + Mathf.RoundToInt(b.max.x * 50f) + ":" +
                   Mathf.RoundToInt(b.max.y * 50f) + ":" + Mathf.RoundToInt(b.max.z * 50f);
        }

        // ---------------- proxy mesh builders ----------------

        private static Mesh BuildTreeMesh(Bounds b)
        {
            float height = Mathf.Max(b.size.y, .5f);
            float width = Mathf.Max(b.size.x, .5f);
            float depth = Mathf.Max(b.size.z, .5f);
            var vertices = new List<Vector3>();
            var trunk = new List<int>();
            var canopy = new List<int>();
            float trunkHeight = height * .58f;
            float radius = Mathf.Max(.07f, Mathf.Min(width, depth) * .055f);
            AddPrism(vertices, trunk, new Vector3(b.center.x, b.min.y, b.center.z),
                radius, radius * .55f, trunkHeight, 4, false);
            Vector3 crown = new Vector3(b.center.x, b.min.y + height * .66f, b.center.z);
            AddBlob(vertices, canopy, crown, new Vector3(width * .32f, height * .22f, depth * .32f));
            Vector3 top = new Vector3(
                b.center.x + width * .13f,
                b.min.y + height * .83f,
                b.center.z + depth * .07f);
            AddBlob(vertices, canopy, top, new Vector3(width * .22f, height * .16f, depth * .22f));
            return BuildMesh("LOD tree proxy", vertices, new[] { trunk, canopy });
        }

        private static Mesh BuildCactusMesh(Bounds b)
        {
            float height = Mathf.Max(b.size.y, .5f);
            float width = Mathf.Max(b.size.x, .5f);
            float depth = Mathf.Max(b.size.z, .5f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float radius = Mathf.Max(.07f, Mathf.Min(width, depth) * .15f);
            AddPrism(vertices, triangles, new Vector3(b.center.x, b.min.y, b.center.z),
                radius, radius * .88f, height, 4, true);
            float armHeight = height * .42f;
            float armBottom = b.min.y + height * .36f;
            float armRadius = radius * .56f;
            for (int side = -1; side <= 1; side += 2)
            {
                AddPrism(vertices, triangles,
                    new Vector3(b.center.x + side * width * .20f, armBottom, b.center.z),
                    armRadius, armRadius * .9f, armHeight, 4, true);
            }
            return BuildMesh("LOD cactus proxy", vertices, new[] { triangles });
        }

        private static Mesh BuildPoleMesh(Bounds b)
        {
            float height = Mathf.Max(b.size.y, 1f);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float radius = Mathf.Clamp(height * .018f, .08f, .18f);
            AddPrism(vertices, triangles, new Vector3(b.center.x, b.min.y, b.center.z),
                radius, radius * .72f, height, 4, false);
            float armY = b.min.y + height * .84f;
            float thickness = Mathf.Max(.08f, height * .012f);
            float along = Mathf.Max(b.size.x, b.size.z) * .9f;
            if (b.size.x >= b.size.z)
                AddBox(vertices, triangles,
                    new Vector3(b.center.x - along * .5f, armY - thickness * .5f, b.center.z - thickness * .5f),
                    new Vector3(b.center.x + along * .5f, armY + thickness * .5f, b.center.z + thickness * .5f));
            else
                AddBox(vertices, triangles,
                    new Vector3(b.center.x - thickness * .5f, armY - thickness * .5f, b.center.z - along * .5f),
                    new Vector3(b.center.x + thickness * .5f, armY + thickness * .5f, b.center.z + along * .5f));
            return BuildMesh("LOD pole proxy", vertices, new[] { triangles });
        }

        private static Mesh BuildCisternMesh(Bounds b)
        {
            float height = b.size.y;
            if (height < .1f) return null;
            float radius = Mathf.Max(.3f, Mathf.Min(b.size.x, b.size.z) * .46f);
            float wallsTop = Mathf.Lerp(b.min.y, b.max.y, .80f);
            var vertices = new List<Vector3>();
            var concrete = new List<int>();
            var metal = new List<int>();
            AddPrism(vertices, concrete, new Vector3(b.center.x, b.min.y, b.center.z),
                radius, radius * .76f, Mathf.Max(.05f, wallsTop - b.min.y), 8, true);
            float hatchWidth = Mathf.Max(.25f, Mathf.Min(b.size.x, b.size.z) * .28f);
            float hatchHeight = Mathf.Max(.08f, b.max.y - wallsTop);
            AddBox(vertices, metal,
                new Vector3(b.center.x - hatchWidth * .5f, wallsTop, b.center.z - hatchWidth * .5f),
                new Vector3(b.center.x + hatchWidth * .5f, wallsTop + hatchHeight, b.center.z + hatchWidth * .5f));
            return BuildMesh("LOD cistern proxy", vertices, new[] { concrete, metal });
        }

        private static Mesh BuildHouseMesh(Bounds b)
        {
            float height = b.size.y;
            if (height < .1f) return null;
            float wallsTop = Mathf.Lerp(b.min.y, b.max.y, .70f);
            var vertices = new List<Vector3>();
            var walls = new List<int>();
            var roof = new List<int>();
            AddBox(vertices, walls, new Vector3(b.min.x, b.min.y, b.min.z),
                new Vector3(b.max.x, wallsTop, b.max.z));

            bool ridgeAlongZ = b.size.z >= b.size.x;
            if (ridgeAlongZ)
            {
                float ridgeX = b.center.x;
                Vector3 leftA = new Vector3(b.min.x, wallsTop, b.min.z);
                Vector3 leftB = new Vector3(ridgeX, b.max.y, b.min.z);
                Vector3 leftC = new Vector3(ridgeX, b.max.y, b.max.z);
                Vector3 leftD = new Vector3(b.min.x, wallsTop, b.max.z);
                AddQuad(vertices, roof, leftA, leftB, leftC, leftD, new Vector3(-1f, .5f, 0f));
                Vector3 rightA = new Vector3(b.max.x, wallsTop, b.min.z);
                Vector3 rightB = new Vector3(b.max.x, wallsTop, b.max.z);
                Vector3 rightC = new Vector3(ridgeX, b.max.y, b.max.z);
                Vector3 rightD = new Vector3(ridgeX, b.max.y, b.min.z);
                AddQuad(vertices, roof, rightA, rightB, rightC, rightD, new Vector3(1f, .5f, 0f));
                AddTri(vertices, walls, new Vector3(b.min.x, wallsTop, b.min.z),
                    new Vector3(b.max.x, wallsTop, b.min.z), new Vector3(ridgeX, b.max.y, b.min.z),
                    new Vector3(0f, .3f, -1f));
                AddTri(vertices, walls, new Vector3(b.max.x, wallsTop, b.max.z),
                    new Vector3(b.min.x, wallsTop, b.max.z), new Vector3(ridgeX, b.max.y, b.max.z),
                    new Vector3(0f, .3f, 1f));
            }
            else
            {
                float ridgeZ = b.center.z;
                Vector3 frontA = new Vector3(b.min.x, wallsTop, b.min.z);
                Vector3 frontB = new Vector3(b.max.x, wallsTop, b.min.z);
                Vector3 frontC = new Vector3(b.max.x, b.max.y, ridgeZ);
                Vector3 frontD = new Vector3(b.min.x, b.max.y, ridgeZ);
                AddQuad(vertices, roof, frontA, frontB, frontC, frontD, new Vector3(0f, .5f, -1f));
                Vector3 backA = new Vector3(b.max.x, wallsTop, b.max.z);
                Vector3 backB = new Vector3(b.min.x, wallsTop, b.max.z);
                Vector3 backC = new Vector3(b.min.x, b.max.y, ridgeZ);
                Vector3 backD = new Vector3(b.max.x, b.max.y, ridgeZ);
                AddQuad(vertices, roof, backA, backB, backC, backD, new Vector3(0f, .5f, 1f));
                AddTri(vertices, walls, new Vector3(b.min.x, wallsTop, b.min.z),
                    new Vector3(b.min.x, wallsTop, b.max.z), new Vector3(b.min.x, b.max.y, ridgeZ),
                    new Vector3(-1f, .3f, 0f));
                AddTri(vertices, walls, new Vector3(b.max.x, wallsTop, b.max.z),
                    new Vector3(b.max.x, wallsTop, b.min.z), new Vector3(b.max.x, b.max.y, ridgeZ),
                    new Vector3(1f, .3f, 0f));
            }
            return BuildMesh("LOD house proxy", vertices, new[] { walls, roof });
        }

        private static Mesh BuildMesh(string name, List<Vector3> vertices, List<int>[] submeshes)
        {
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            var uv = new Vector2[vertices.Count];
            var colors = new Color[vertices.Count];
            for (int i = 0; i < vertices.Count; i++)
            {
                uv[i] = new Vector2(.5f, .5f);
                colors[i] = Color.white;
            }
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.subMeshCount = submeshes.Length;
            for (int i = 0; i < submeshes.Length; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddPrism(List<Vector3> vertices, List<int> triangles, Vector3 baseCenter,
            float bottomRadius, float topRadius, float height, int sides, bool capTop)
        {
            if (height <= .001f) return;
            Vector3 topCenter = baseCenter + Vector3.up * height;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                Vector3 d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = baseCenter + d0 * bottomRadius;
                Vector3 b1 = baseCenter + d1 * bottomRadius;
                Vector3 t0 = topCenter + d0 * topRadius;
                Vector3 t1 = topCenter + d1 * topRadius;
                Vector3 outward = (d0 + d1).normalized;
                AddQuad(vertices, triangles, b0, t0, t1, b1, outward);
                if (capTop) AddTri(vertices, triangles, topCenter, t0, t1, Vector3.up);
            }
        }

        private static void AddBlob(List<Vector3> vertices, List<int> triangles, Vector3 center, Vector3 radius)
        {
            const int sides = 6;
            Vector3 top = center + Vector3.up * radius.y;
            Vector3 bottom = center - Vector3.up * radius.y;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0) * radius.x, 0f, Mathf.Sin(a0) * radius.z);
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1) * radius.x, 0f, Mathf.Sin(a1) * radius.z);
                AddTri(vertices, triangles, top, p0, p1, ((top + p0 + p1) / 3f) - center);
                AddTri(vertices, triangles, bottom, p1, p0, ((bottom + p0 + p1) / 3f) - center);
            }
        }

        private static void AddBox(List<Vector3> vertices, List<int> triangles, Vector3 min, Vector3 max)
        {
            Vector3 a = new Vector3(min.x, min.y, min.z);
            Vector3 b = new Vector3(max.x, min.y, min.z);
            Vector3 c = new Vector3(max.x, max.y, min.z);
            Vector3 d = new Vector3(min.x, max.y, min.z);
            Vector3 e = new Vector3(min.x, min.y, max.z);
            Vector3 f = new Vector3(max.x, min.y, max.z);
            Vector3 g = new Vector3(max.x, max.y, max.z);
            Vector3 h = new Vector3(min.x, max.y, max.z);
            AddQuad(vertices, triangles, a, b, c, d, Vector3.back);
            AddQuad(vertices, triangles, f, e, h, g, Vector3.forward);
            AddQuad(vertices, triangles, e, a, d, h, Vector3.left);
            AddQuad(vertices, triangles, b, f, g, c, Vector3.right);
            AddQuad(vertices, triangles, d, c, g, h, Vector3.up);
            AddQuad(vertices, triangles, e, f, b, a, Vector3.down);
        }

        private static void AddQuad(List<Vector3> vertices, List<int> triangles,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                Vector3 swap = b; b = d; d = swap;
            }
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        private static void AddTri(List<Vector3> vertices, List<int> triangles,
            Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
            {
                Vector3 swap = b; b = c; c = swap;
            }
            int i = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }
    }
}
