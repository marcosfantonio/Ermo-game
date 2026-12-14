using System;
using UnityEngine;

namespace Ermo
{
    // The prologue road is a scrolling diorama: the bus stays still and the
    // rural strip slides past outside the windows. This keeps the daylight
    // scenery exactly authored (asphalt, fences, poles, whitewashed houses,
    // trees) and gives the sequence precise control over the repeated
    // pole / house / tree that appears after the heavy blink.
    public sealed class PrologoRoad : MonoBehaviour
    {
        public const float SegmentLength = 64f;
        public const int SegmentCount = 8;
        private const float StartZ = -256f;
        private const float RoadX = -7f;

        public bool RepeatMode { get; private set; }
        public float Speed => speed;
        public float Distance { get; private set; }

        private sealed class Segment
        {
            public Transform root;
            public GameObject varied;
            public GameObject trio;
        }

        private Segment[] segments;
        private EstacaoAssets art;
        private float speed, targetSpeed;
        private bool visible;
        private static GameObject houseModel;
        private static bool houseModelLoaded;

        public void Build(EstacaoAssets assets, RodoviariaSignage signs)
        {
            art = assets;
            transform.position = Vector3.zero;
            segments = new Segment[SegmentCount];
            for (int i = 0; i < SegmentCount; i++)
            {
                var segment = new Segment();
                var root = new GameObject("Trecho " + i);
                root.transform.SetParent(transform, false);
                root.transform.position = new Vector3(0f, 0f, StartZ + i * SegmentLength);
                segment.root = root.transform;

                BuildCommon(segment, i);

                var varied = new GameObject("Cenário variado");
                varied.transform.SetParent(segment.root, false);
                segment.varied = varied;
                BuildVaried(segment, i, signs);

                var trio = new GameObject("Repetição — poste, casa, árvore");
                trio.transform.SetParent(segment.root, false);
                segment.trio = trio;
                BuildTrio(segment);

                trio.SetActive(false);
                segments[i] = segment;
            }
        }

        private Vector3 World(Segment segment, float x, float y, float z) =>
            new Vector3(x, y, segment.root.position.z + z);

        // ---------------- shared, always-present strip ----------------

        private void BuildCommon(Segment segment, int index)
        {
            var parent = segment.root;
            var grass = art.Tiled(art.Grass, "road grass", 190, 64, 7);
            var asphalt = art.Tiled(art.RoadAsphalt, "road asphalt", 9, 64, 3);
            Box("Campo", parent, World(segment, 0f, -.25f, 32f), new Vector3(190f, .2f, 64f), grass, false, false);
            Box("Asfalto", parent, World(segment, RoadX, .02f, 32f), new Vector3(9f, .09f, 64f), asphalt, false, false);
            Box("Acostamento esquerdo", parent, World(segment, -12.4f, .02f, 32f),
                new Vector3(1.8f, .06f, 64f), art.RoadShoulder, false, false);
            Box("Acostamento direito", parent, World(segment, -1.6f, .02f, 32f),
                new Vector3(1.8f, .06f, 64f), art.RoadShoulder, false, false);
            Box("Faixa esquerda", parent, World(segment, -11.35f, .075f, 32f),
                new Vector3(.12f, .02f, 64f), art.RoadLine, false, false);
            Box("Faixa direita", parent, World(segment, -2.65f, .075f, 32f),
                new Vector3(.12f, .02f, 64f), art.RoadLine, false, false);
            for (float z = 3f; z < 64f; z += 8f)
                Box("Faixa central", parent, World(segment, RoadX, .08f, z),
                    new Vector3(.14f, .02f, 3.6f), art.RoadCenter, false, false);

            // Wire fences follow the whole road on both sides.
            for (float z = 0f; z <= 64f; z += 8f)
            {
                Box("Poste da cerca", parent, World(segment, -13.9f, .52f, z),
                    new Vector3(.09f, 1.05f, .09f), art.Fence, false, false);
                Box("Poste da cerca", parent, World(segment, 1.8f, .52f, z),
                    new Vector3(.09f, 1.05f, .09f), art.Fence, false, false);
            }
            for (int wire = 0; wire < 2; wire++)
            {
                float y = wire == 0 ? .92f : .56f;
                Box("Arame esquerdo", parent, World(segment, -13.9f, y, 32f),
                    new Vector3(.025f, .025f, 64f), art.Wire, false, false);
                Box("Arame direito", parent, World(segment, 1.8f, y, 32f),
                    new Vector3(.025f, .025f, 64f), art.Wire, false, false);
            }

            // Power poles, crossarms, insulators and the two long wires.
            for (float z = 8f; z < 64f; z += 30f)
            {
                Box("Poste de luz", parent, World(segment, -15.8f, 4.1f, z),
                    new Vector3(.24f, 8.2f, .24f), art.Pole, false, false);
                Box("Cruzeta", parent, World(segment, -15.8f, 7.85f, z),
                    new Vector3(2.2f, .12f, .12f), art.Pole, false, false);
                for (int k = -1; k <= 1; k++)
                    Box("Isolador", parent, World(segment, -15.8f + k * .8f, 8.02f, z),
                        new Vector3(.09f, .2f, .09f), art.WhitePaint, false, false);
            }
            Box("Fio esquerdo", parent, World(segment, -16.6f, 7.8f, 32f),
                new Vector3(.025f, .025f, 64f), art.Wire, false, false);
            Box("Fio direito", parent, World(segment, -15f, 7.8f, 32f),
                new Vector3(.025f, .025f, 64f), art.Wire, false, false);

            // Distant soft hills, kept low enough to stay under the haze.
            Hill(parent, segment, -78f, 30f, new Vector3(95f, 17f, 46f), .5f);
            Hill(parent, segment, 82f, 20f, new Vector3(90f, 14f, 52f), .35f);
            Hill(parent, segment, -120f, 70f, new Vector3(120f, 22f, 70f), .7f);
        }

        private void Hill(Transform parent, Segment segment, float x, float z, Vector3 scale, float shade)
        {
            var go = Primitive(PrimitiveType.Sphere, "Morro", parent,
                World(segment, x, -6f, z), scale, art.HillGrass, false);
            if (go == null) return;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        // ---------------- varied scenery ----------------

        private void BuildVaried(Segment segment, int index, RodoviariaSignage signs)
        {
            var parent = segment.varied.transform;
            var random = new System.Random(index * 977 + 31);
            float jitter = (float)random.NextDouble();

            if (index != 5)
                House(parent, World(segment, -24f - jitter * 3f, 0f, 12f + jitter * 26f), 0f, 1f);
            if (index % 2 == 0)
                House(parent, World(segment, 17f, 0f, 20f + jitter * 30f), 180f, .9f);

            int trees = 2 + random.Next(0, 3);
            for (int i = 0; i < trees; i++)
            {
                float side = random.NextDouble() < .62 ? -1f : 1f;
                float x = side < 0 ? -22f - (float)random.NextDouble() * 22f
                                   : 8f + (float)random.NextDouble() * 26f;
                float z = 3f + (float)random.NextDouble() * 58f;
                float scale = .7f + (float)random.NextDouble() * .7f;
                Tree(parent, World(segment, x, 0f, z), scale);
            }

            if (index == 2 || index == 6)
                WaterTower(parent, World(segment, -31f, 0f, 34f));

            if (index == 2)
            {
                Box("Poste da placa", parent, World(segment, -13.2f, 1.1f, 49f),
                    new Vector3(.09f, 2.2f, .09f), art.SignalMetal, false, false);
                signs.PlateWidth(parent, "Placa ERMO", "ERMO\n120 KM",
                    World(segment, -13.2f, 2.35f, 49f), Vector3.right, 1.9f,
                    new Color(.90f, .91f, .84f), new Color(.10f, .20f, .32f));
            }
        }

        // ---------------- the repeated trio ----------------

        private void BuildTrio(Segment segment)
        {
            var parent = segment.trio.transform;
            // Identical in every segment, so the loop is unmistakable.
            Box("Poste da repetição", parent, World(segment, -15.6f, 4.1f, 10f),
                new Vector3(.24f, 8.2f, .24f), art.Pole, false, false);
            Box("Cruzeta da repetição", parent, World(segment, -15.6f, 7.85f, 10f),
                new Vector3(2.2f, .12f, .12f), art.Pole, false, false);
            House(parent, World(segment, -24f, 0f, 28f), 0f, 1f);
            Tree(parent, World(segment, -18.5f, 0f, 40f), 1.05f);
            Tree(parent, World(segment, -21f, 0f, 18f), .75f);
        }

        // ---------------- prop builders ----------------

        private void House(Transform parent, Vector3 origin, float yaw, float scale)
        {
            if (!houseModelLoaded)
            {
                houseModel = Resources.Load<GameObject>("Ermo/casa_alpende_1");
                houseModelLoaded = true;
            }

            var root = new GameObject("Casa");
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * (.45f * scale);
            if (houseModel == null)
            {
                Debug.LogWarning("Prólogo: modelo casa_alpende_1 ausente em Resources/Ermo.");
                return;
            }

            var instance = UnityEngine.Object.Instantiate(houseModel, root.transform, false);
            instance.name = "Casa Alpende 1";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            // The veranda and its roof stick out past the body on one side;
            // the bounds tell which, so the porch faces the road after the
            // importer has mirrored the model whichever way it does.
            var bounds = WorldBounds(renderers);
            if (root.transform.InverseTransformPoint(bounds.center).x < -.5f)
                instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            var wall = art.Tiled(art.HouseWall, "road house wall", 6, 3, 3);
            var roof = art.Tiled(art.HouseRoof, "road house roof", 6.5f, 3, 2);
            bounds = WorldBounds(renderers);
            float span = Mathf.Max(.01f, bounds.size.y);
            foreach (var renderer in renderers)
            {
                float height = (renderer.bounds.center.y - bounds.min.y) / span;
                renderer.sharedMaterial = height > .62f ? roof : wall;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }
        }

        private static Bounds WorldBounds(Renderer[] renderers)
        {
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private void Tree(Transform parent, Vector3 origin, float scale)
        {
            var root = new GameObject("Árvore");
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            root.transform.localScale = Vector3.one * scale;

            LocalPrimitive(PrimitiveType.Cylinder, "Tronco", root.transform,
                new Vector3(0f, 1.15f, 0f), new Vector3(.26f, 1.15f, .26f), art.TreeTrunk, false);
            LocalPrimitive(PrimitiveType.Sphere, "Copa", root.transform,
                new Vector3(0f, 2.85f, 0f), new Vector3(2.6f, 2f, 2.6f), art.TreeLeaf, false);
            LocalPrimitive(PrimitiveType.Sphere, "Copa", root.transform,
                new Vector3(.55f, 3.55f, .25f), new Vector3(1.7f, 1.5f, 1.7f), art.TreeLeaf, false);
            LocalPrimitive(PrimitiveType.Sphere, "Copa", root.transform,
                new Vector3(-.5f, 3.25f, -.3f), new Vector3(1.5f, 1.3f, 1.5f), art.TreeLeaf, false);
        }

        private void WaterTower(Transform parent, Vector3 origin)
        {
            var root = new GameObject("Caixa d'água");
            root.transform.SetParent(parent, false);
            root.transform.position = origin;
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    LocalBox("Perna", root.transform, new Vector3(x * 1.1f, 2.4f, z * 1.1f),
                        new Vector3(.12f, 4.8f, .12f), art.WaterTower, false, false);
            LocalBox("Tanque", root.transform, new Vector3(0f, 5.4f, 0f), new Vector3(3.2f, 2.2f, 3.2f),
                art.WaterTower, false, false);
            LocalBox("Tampa", root.transform, new Vector3(0f, 6.55f, 0f), new Vector3(3.4f, .2f, 3.4f),
                art.DarkMetal, false, false);
        }

        // ---------------- primitives ----------------

        private GameObject Box(string name, Transform parent, Vector3 worldCenter, Vector3 size,
            Material material, bool collider, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 worldCenter,
            Vector3 scale, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject LocalBox(string name, Transform parent, Vector3 localCenter, Vector3 size,
            Material material, bool collider, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        private GameObject LocalPrimitive(PrimitiveType type, string name, Transform parent, Vector3 localCenter,
            Vector3 scale, Material material, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        // ---------------- playback ----------------

        public void SetVisible(bool value)
        {
            visible = value;
            gameObject.SetActive(value);
        }

        public void SetSpeed(float metersPerSecond) => targetSpeed = Mathf.Max(0f, metersPerSecond);

        // Já em movimento desde o primeiro frame visível (despertar final).
        public void SnapSpeed(float metersPerSecond)
        {
            targetSpeed = speed = Mathf.Max(0f, metersPerSecond);
        }

        public void EnterRepeat()
        {
            if (RepeatMode) return;
            RepeatMode = true;
            targetSpeed = 22f;
            for (int i = 0; i < segments.Length; i++)
            {
                segments[i].varied.SetActive(false);
                segments[i].trio.SetActive(true);
            }
        }

        // A short, impossible jump of the whole strip. Used once on the blink,
        // so the repeated scenery arrives without a visible cut.
        public void Jolt(float meters)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                var position = segments[i].root.position;
                position.z += meters;
                segments[i].root.position = position;
            }
            Distance += Mathf.Abs(meters);
        }

        private void Update()
        {
            if (!visible || segments == null) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            speed = Mathf.MoveTowards(speed, targetSpeed, dt * 7f);
            if (speed <= .0001f) return;
            float move = speed * dt;
            Distance += move;
            for (int i = 0; i < segments.Length; i++)
            {
                var position = segments[i].root.position;
                position.z -= move;
                if (position.z < StartZ - SegmentLength) position.z += SegmentCount * SegmentLength;
                segments[i].root.position = position;
            }
        }
    }
}
