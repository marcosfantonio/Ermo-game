using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // The prologue is one continuous place: the station apron opens onto an
    // exit ramp, which joins a single long straight road through plains and
    // tree lines to the final viewpoint. The bus itself drives this route; the
    // scenery never scrolls, loops, hides or swaps.
    public sealed class PrologoRoad : MonoBehaviour
    {
        public const float CorridorX = 10f;
        public const float StraightStartZ = 88f;
        public const float EndZ = 1700f;
        private const float BayLength = 14f;
        private const float CurveControl = 10f;

        public float Speed => speed;
        public float Distance => distance;
        public float TotalLength => totalLength;
        public bool AtEnd => totalLength > 0f && distance >= totalLength - .05f;
        public Vector3 EndPoint => new Vector3(CorridorX, 0f, EndZ);

        private Transform busRoot;
        private EstacaoAssets art;
        private Vector3 pathStart, bayEnd, curveP1, curveP2, curveEnd;
        private float curveLength, totalLength, distance, speed, targetSpeed;
        private bool braking;
        private float brakeDeceleration = 80f;

        public void Build(EstacaoAssets assets, RodoviariaSignage signs, Transform bus, Vector3 start, float startYaw)
        {
            art = assets;
            busRoot = bus;
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;

            Vector3 dir = Quaternion.Euler(0f, startYaw, 0f) * Vector3.forward;
            pathStart = start;
            bayEnd = start + dir * BayLength;
            curveEnd = new Vector3(CorridorX, 0f, StraightStartZ);
            curveP1 = bayEnd + dir * CurveControl;
            curveP2 = curveEnd - Vector3.forward * CurveControl;
            curveLength = 0f;
            Vector3 previous = curveP1;
            for (int i = 1; i <= 40; i++)
            {
                Vector3 point = Bezier(i / 40f);
                curveLength += Vector3.Distance(previous, point);
                previous = point;
            }
            totalLength = BayLength + curveLength + (EndZ - StraightStartZ);

            if (busRoot != null)
            {
                busRoot.position = pathStart;
                busRoot.rotation = Quaternion.Euler(0f, startYaw, 0f);
            }

            BuildCorridor();
        }

        private Vector3 Bezier(float t)
        {
            float u = 1f - t;
            return u * u * u * bayEnd + 3f * u * u * t * curveP1 + 3f * u * t * t * curveP2 + t * t * t * curveEnd;
        }

        private Vector3 BezierTangent(float t)
        {
            float u = 1f - t;
            return 3f * u * u * (curveP1 - bayEnd) + 6f * u * t * (curveP2 - curveP1) + 3f * t * t * (curveEnd - curveP2);
        }

        private void Evaluate(float d, out Vector3 position, out float yaw)
        {
            if (d <= BayLength)
            {
                position = pathStart + (bayEnd - pathStart) * (d / BayLength);
                Vector3 flat = bayEnd - pathStart;
                yaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                return;
            }
            if (d <= BayLength + curveLength)
            {
                float t = Mathf.Clamp01((d - BayLength) / Mathf.Max(.001f, curveLength));
                position = Bezier(t);
                Vector3 tangent = BezierTangent(t);
                yaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
                return;
            }
            position = new Vector3(CorridorX, 0f, StraightStartZ + (d - BayLength - curveLength));
            yaw = 0f;
        }

        // ---------------- the physical terminal exit and corridor ----------------

        private void BuildRoadSurface(float roadEnd)
        {
            const int curveSteps = 28;
            const float tile = 3f;
            var centers = new List<Vector3>();
            var rights = new List<Vector3>();
            var arcs = new List<float>();
            var halves = new List<float>();
            var shoulders = new List<float>();
            Vector3 previous = Vector3.zero;
            float arc = 0f;
            for (int i = 0; i <= curveSteps; i++)
            {
                float t = i / (float)curveSteps;
                Vector3 tangent = BezierTangent(t);
                tangent.y = 0f;
                AddRoadSample(centers, rights, arcs, halves, shoulders, Bezier(t), tangent,
                    Mathf.Lerp(3.6f, 4.5f, t), Mathf.Lerp(.9f, 1.8f, t),
                    ref previous, ref arc, i > 0);
            }
            for (float z = StraightStartZ + 12f; ; z += 12f)
            {
                if (z > roadEnd) z = roadEnd;
                AddRoadSample(centers, rights, arcs, halves, shoulders,
                    new Vector3(CorridorX, 0f, z), Vector3.forward, 4.5f, 1.8f,
                    ref previous, ref arc, true);
                if (z >= roadEnd) break;
            }

            int count = centers.Count;
            var inner = new List<float>(count);
            var outer = new List<float>(count);
            for (int i = 0; i < count; i++) { inner.Add(-halves[i]); outer.Add(halves[i]); }
            CreateRibbon("Asfalto da rampa e rodovia", centers, rights, arcs, inner, outer,
                .06f, art.RoadAsphalt, tile, true);

            inner.Clear(); outer.Clear();
            for (int i = 0; i < count; i++) { inner.Add(-halves[i] - shoulders[i]); outer.Add(-halves[i]); }
            CreateRibbon("Acostamento esquerdo da rampa", centers, rights, arcs, inner, outer,
                .055f, art.RoadShoulder, tile, false);

            inner.Clear(); outer.Clear();
            for (int i = 0; i < count; i++) { inner.Add(halves[i]); outer.Add(halves[i] + shoulders[i]); }
            CreateRibbon("Acostamento direito da rampa", centers, rights, arcs, inner, outer,
                .055f, art.RoadShoulder, tile, false);

            inner.Clear(); outer.Clear();
            for (int i = 0; i < count; i++)
            {
                float line = halves[i] - .25f;
                inner.Add(-line - .065f); outer.Add(-line + .065f);
            }
            CreateRibbon("Faixa esquerda da rampa", centers, rights, arcs, inner, outer,
                .068f, art.RoadLine, tile, false);

            inner.Clear(); outer.Clear();
            for (int i = 0; i < count; i++)
            {
                float line = halves[i] - .25f;
                inner.Add(line - .065f); outer.Add(line + .065f);
            }
            CreateRibbon("Faixa direita da rampa", centers, rights, arcs, inner, outer,
                .068f, art.RoadLine, tile, false);

            for (float d = BayLength + 3f; d < totalLength + 14f; d += 9f)
            {
                Evaluate(d, out Vector3 center, out float yaw);
                MakeBox("Faixa central da rodovia", center + Vector3.up * .068f,
                    new Vector3(.15f, .02f, 3.8f), art.RoadCenter,
                    Quaternion.Euler(0f, yaw, 0f), false, false);
            }
        }

        private void AddRoadSample(List<Vector3> centers, List<Vector3> rights, List<float> arcs,
            List<float> halves, List<float> shoulders, Vector3 center, Vector3 tangent,
            float halfWidth, float shoulderWidth, ref Vector3 previous, ref float arc, bool hasPrevious)
        {
            tangent.y = 0f;
            if (tangent.sqrMagnitude < .0001f) tangent = Vector3.forward;
            tangent.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            if (hasPrevious) arc += Vector3.Distance(previous, center);
            centers.Add(center);
            rights.Add(right);
            arcs.Add(arc);
            halves.Add(halfWidth);
            shoulders.Add(shoulderWidth);
            previous = center;
        }

        private GameObject CreateRibbon(string name, List<Vector3> centers, List<Vector3> rights,
            List<float> arcs, List<float> offsetA, List<float> offsetB, float y,
            Material material, float tile, bool textured)
        {
            int count = centers.Count;
            var vertices = new Vector3[count * 2];
            var normals = new Vector3[count * 2];
            var uvs = new Vector2[count * 2];
            var triangles = new int[Mathf.Max(0, count - 1) * 6];
            for (int i = 0; i < count; i++)
            {
                Vector3 a = centers[i] + rights[i] * offsetA[i];
                Vector3 b = centers[i] + rights[i] * offsetB[i];
                a.y = y; b.y = y;
                int v = i * 2;
                vertices[v] = a; vertices[v + 1] = b;
                normals[v] = Vector3.up; normals[v + 1] = Vector3.up;
                if (textured)
                {
                    uvs[v] = new Vector2(0f, arcs[i] / tile);
                    uvs[v + 1] = new Vector2(Mathf.Abs(offsetB[i] - offsetA[i]) / tile, arcs[i] / tile);
                }
                else
                {
                    uvs[v] = new Vector2(0f, arcs[i] / tile);
                    uvs[v + 1] = new Vector2(1f, arcs[i] / tile);
                }
                if (i >= count - 1) continue;
                int next = (i + 1) * 2;
                int t = i * 6;
                triangles[t] = v; triangles[t + 1] = next; triangles[t + 2] = next + 1;
                triangles[t + 3] = v; triangles[t + 4] = next + 1; triangles[t + 5] = v + 1;
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            return go;
        }

        private void BuildCorridor()
        {
            float roadEnd = EndZ + 18f;
            BuildRoadSurface(roadEnd);

            // Plains around the corridor, flush with the terminal's terrain
            // (the terminal ground ends at z = 210) and reaching the new end.
            float fieldStart = 210f;
            float fieldEnd = roadEnd + 60f;
            float fieldWidth = 900f;
            var grass = art.Tiled(art.Grass, "corridor ground", fieldWidth, fieldEnd - fieldStart, 7f);
            MakeBox("Campo do corredor", new Vector3(CorridorX, -.25f, (fieldStart + fieldEnd) * .5f),
                new Vector3(fieldWidth, .2f, fieldEnd - fieldStart), grass, Quaternion.identity, false, false);

            // Fill the terminal lot around the road when the epilogue hides
            // the station, so the coach windows do not show a void beside the
            // asphalt. In the prologue the station ground (.15 top) covers it.
            const float exitGroundStart = -12f;
            float exitGroundEnd = fieldStart + 4f;
            var exitGrass = art.Tiled(art.Grass, "epilogue ground", fieldWidth, exitGroundEnd - exitGroundStart, 7f);
            MakeBox("Campo da saída do epílogo",
                new Vector3(CorridorX, -.26f, (exitGroundStart + exitGroundEnd) * .5f),
                new Vector3(fieldWidth, .2f, exitGroundEnd - exitGroundStart),
                exitGrass, Quaternion.identity, false, false);

            // Vegetation is scattered organically, denser near the road and
            // thinning out toward the fogged edges, instead of regular rows.
            // It starts where the corridor ground begins (z = 210) so no tree
            // ever lands inside the terminal lot.
            ScatterVegetation(transform, art, CorridorX, 1f, 18f, fieldWidth * .5f,
                fieldStart, roadEnd, 320, 10f, VegetationSeed(art, 17), .05f);
            ScatterVegetation(transform, art, CorridorX, -1f, 18f, fieldWidth * .5f,
                fieldStart, roadEnd, 320, 10f, VegetationSeed(art, 29), .05f);
            // Mandacarus line the road itself in a loose band.
            ScatterVegetation(transform, art, CorridorX, 1f, 18f, 110f,
                fieldStart, roadEnd, 55, 13f, VegetationSeed(art, 53), 1f);
            ScatterVegetation(transform, art, CorridorX, -1f, 18f, 110f,
                fieldStart, roadEnd, 55, 13f, VegetationSeed(art, 61), 1f);

            // Concrete poles alternate sides along the straight.
            int poleCount = Mathf.CeilToInt((roadEnd - 100f) / 39f);
            for (int i = 0; i < poleCount; i++)
            {
                float z = 100f + i * 39f;
                float x = CorridorX + (i % 2 == 0 ? -7.3f : 7.3f);
                if (PosteConcreto.Create(transform, new Vector3(x, 0f, z), 1f, 0f,
                        art.Pole, art.Metal, art.Dark, false, false) == null)
                {
                    MakeBox("Poste do corredor", new Vector3(x, 3.9f, z),
                        new Vector3(.24f, 7.8f, .24f), art.WhitePaint, Quaternion.identity, false, false);
                    MakeBox("Cruzeta do poste", new Vector3(x, 7.55f, z),
                        new Vector3(1.9f, .12f, .12f), art.WhitePaint, Quaternion.identity, false, false);
                    MakeBox("Topo do poste", new Vector3(x, 7.86f, z),
                        new Vector3(.32f, .12f, .32f), art.WhitePaint, Quaternion.identity, false, false);
                }
            }

            // Mountain ranges: low sides all along and a tall wall at the end.
            int hillRows = Mathf.CeilToInt((EndZ + 230f - 190f) / 210f);
            for (int i = 0; i < hillRows; i++)
            {
                float z = 190f + i * 210f;
                float width = 100f + (i % 3) * 6f;
                CreateHill(transform, art,
                    new Vector3(CorridorX - 320f - (i % 2) * 14f, -7f - (i % 3), z),
                    new Vector3(width, 27f + (i % 4) * 4f, 85f + (i % 3) * 4f));
                CreateHill(transform, art,
                    new Vector3(CorridorX + 322f + (i % 2) * 12f, -7f, z + 30f),
                    new Vector3(width + 3f, 26f + (i % 3) * 5f, 88f));
            }
            CreateHill(transform, art, new Vector3(CorridorX - 62f, -6f, EndZ + 34f), new Vector3(105f, 32f, 68f));
            CreateHill(transform, art, new Vector3(CorridorX + 2f, -8f, EndZ + 68f), new Vector3(150f, 44f, 88f));
            CreateHill(transform, art, new Vector3(CorridorX + 66f, -6f, EndZ + 36f), new Vector3(105f, 33f, 68f));
            CreateHill(transform, art, new Vector3(CorridorX - 42f, -6f, EndZ + 6f), new Vector3(68f, 22f, 52f));
            CreateHill(transform, art, new Vector3(CorridorX + 46f, -6f, EndZ + 8f), new Vector3(70f, 23f, 52f));
        }

        private GameObject MakeBox(string name, Vector3 center, Vector3 size, Material material,
            Quaternion rotation, bool collider, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.position = center;
            go.transform.rotation = rotation;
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

        // ---------------- shared vegetation vocabulary ----------------

        // Deterministic organic scatter. Trees cluster toward `nearOffset`
        // from the road/building and thin out to `farOffset`, with a minimum
        // spacing so nothing overlaps and a sparse share of mandacaru.
        public static int VegetationSeed(EstacaoAssets art, int salt)
        {
            string runSeed = art != null && art.Settings != null ? art.Settings.seed : null;
            if (string.IsNullOrWhiteSpace(runSeed)) return salt;
            return (int)(WorldHash.Of(runSeed + "/prologo-vegetacao/" + salt) % 100003u);
        }

        public static void ScatterVegetation(Transform parent, EstacaoAssets art, float centerX, float side,
            float nearOffset, float farOffset, float zStart, float zEnd, int count, float minSpacing, int seed,
            float cactusChance = .12f)
        {
            var placed = new List<Vector3>();
            int attempts = count * 24;
            for (int i = 0; i < attempts && placed.Count < count; i++)
            {
                float u = Hash(i * 2 + 1, seed);
                float v = Hash(i * 2 + 2, seed + 1013);
                float offset = nearOffset + Mathf.Pow(u, 1.7f) * (farOffset - nearOffset);
                float x = centerX + side * offset;
                float z = Mathf.Lerp(zStart, zEnd, v);
                var position = new Vector3(x, -.15f, z);

                // A non-finite sample would leave the model at the parent's
                // origin, planting a tree in the middle of the terminal.
                if (float.IsNaN(position.x) || float.IsInfinity(position.x) ||
                    float.IsNaN(position.z) || float.IsInfinity(position.z)) continue;

                // Never let vegetation intrude on the terminal footprint.
                if (Mathf.Abs(position.x) < 46f && position.z < 205f) continue;

                bool tooClose = false;
                float spacing2 = minSpacing * minSpacing;
                for (int p = 0; p < placed.Count; p++)
                {
                    float dx = placed[p].x - position.x;
                    float dz = placed[p].z - position.z;
                    if (dx * dx + dz * dz < spacing2) { tooClose = true; break; }
                }
                if (tooClose) continue;
                placed.Add(position);

                float yaw = Hash(i + 7, seed + 77) * 360f;
                float scale = 1.15f + Hash(i + 13, seed + 311) * .75f;
                if (Hash(i + 19, seed + 907) < cactusChance)
                    CreateCactus(parent, art, position, scale * .85f, yaw);
                else
                    CreateTree(parent, art, position, scale);
            }
        }

        private static float Hash(int a, int b)
        {
            float value = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
            // Mathf.Floor can round a large negative product up, leaving a
            // small negative fraction; Mathf.Pow of that is NaN and the tree
            // would stay at the parent's origin instead of being placed.
            return Mathf.Repeat(value, 1f);
        }

        public static GameObject CreateCactus(Transform parent, EstacaoAssets art, Vector3 localPosition,
            float scale, float yaw)
        {
            var model = MandacaruCactus.Create(parent, localPosition, scale, yaw,
                art.MandacaruBark, art.MandacaruBody, art.MandacaruSpine,
                art.MandacaruFlower, art.MandacaruFruit, false, false);
            if (model != null) return model;
            return CreateTree(parent, art, localPosition, scale * .7f);
        }

        public static GameObject CreateTree(Transform parent, EstacaoAssets art, Vector3 localPosition,
            float scale, bool shadows = false)
        {
            float yaw = Mathf.Repeat(Mathf.Sin(localPosition.x*12.9898f+localPosition.z*78.233f)*43758.5453f,1f)*360f;
            var model = AlgarobaTree.Create(parent, localPosition, scale, yaw,
                art.AlgarobaBark, art.AlgarobaLeaf, art.AlgarobaPod, shadows, false);
            if (model != null) return model;

            var root = new GameObject("Árvore").transform;
            root.SetParent(parent, false);
            root.localPosition = localPosition;
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one * scale;

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Tronco";
            trunk.transform.SetParent(root, false);
            trunk.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            trunk.transform.localScale = new Vector3(.28f, 1.5f, .28f);
            Apply(trunk, art.TreeTrunk, shadows, false);
            Sphere(root, "Copa", new Vector3(0f, 3.7f, 0f), new Vector3(3.4f, 2.5f, 3.4f), art.TreeLeaf, shadows);
            Sphere(root, "Copa", new Vector3(.6f, 4.5f, .3f), new Vector3(2.1f, 1.8f, 2.1f), art.TreeLeaf, shadows);
            return root.gameObject;
        }

        public static GameObject CreateHill(Transform parent, EstacaoAssets art, Vector3 localPosition, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Serra";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            Apply(go, art.HillGrass, false, false);
            return go;
        }

        private static void Sphere(Transform parent, string name, Vector3 localPosition, Vector3 localScale,
            Material material, bool shadows)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            Apply(go, material, shadows, false);
        }

        private static void Apply(GameObject go, Material material, bool shadows, bool receive)
        {
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = receive;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
        }

        // ---------------- driving ----------------

        public void SetVisible(bool value)
        {
            gameObject.SetActive(value);
        }

        public void SetSpeed(float metersPerSecond) => targetSpeed = Mathf.Max(0f, metersPerSecond);

        // Já em movimento desde o primeiro frame visível (despertar final).
        public void SnapSpeed(float metersPerSecond)
        {
            targetSpeed = speed = Mathf.Max(0f, metersPerSecond);
        }

        // Controlled stop used by the crash at the end of the prologue.
        public void Brake(float deceleration = 80f)
        {
            targetSpeed = 0f;
            braking = true;
            brakeDeceleration = Mathf.Max(.1f, deceleration);
        }

        // A short, impossible jolt used by the dream, if ever needed.
        public void Jolt(float meters)
        {
            if (busRoot == null) return;
            distance = Mathf.Clamp(distance + meters, 0f, totalLength);
            ApplyPose();
        }

        private void ApplyPose()
        {
            if (busRoot == null) return;
            Evaluate(distance, out Vector3 position, out float yaw);
            busRoot.position = position;
            busRoot.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void Update()
        {
            if (busRoot == null || totalLength <= 0f) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            if (distance >= totalLength)
            {
                speed = 0f;
                targetSpeed = 0f;
                return;
            }
            speed = Mathf.MoveTowards(speed, targetSpeed, dt * (braking ? brakeDeceleration : 4.5f));
            if (speed <= .0001f) return;
            distance += speed * dt;
            if (distance >= totalLength)
            {
                distance = totalLength;
                speed = 0f;
                targetSpeed = 0f;
            }
            ApplyPose();
        }
    }
}
