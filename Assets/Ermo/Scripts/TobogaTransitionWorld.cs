using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Separate cloud/sea transition scene. It builds the open giant slide,
    // the cloud skybox, the immense sea and its dark vortex procedurally and
    // hands the actual descent/dive/current to TobogaTransitionRide.
    public sealed class TobogaTransitionWorld : MonoBehaviour
    {
        public const float DescentStartSeconds = 20f;
        [SerializeField] WorldSettings settings;
        [SerializeField] Shader lensShader;
        [SerializeField] AudioClip descentClip;

        sealed class MeshBuilder
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            public readonly List<int> triangles = new List<int>();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }

        Transform environment, geometryRoot, vortexRoot;
        GameObject splashRing;
        ParticleSystem splashParticles;
        AudioSource wind;
        Light sunLight;
        TobogaTransitionRide ride;
        WorldSettings runtimeSettings;
        CyberShotProfile runtimeProfile;
        GameObject directRig;
        bool ownsDirectPlayer;
        bool active;
        bool geometryBuilt;

        readonly List<Vector3> localPath = new List<Vector3>();
        Vector3 localVortexCenter, localSlideEnd;
        float localSeaY;
        Vector3[] path;
        float seaY;
        Vector3 vortexCenter;
        Vector3 splashPosition;
        float splashTime;
        Material skyMaterial, seaMaterial, seaBackdropMaterial, vortexMaterial, abyssFogMaterial, vortexFoam,
            troughTeal, troughCoral, troughJoint, troughInterior, supportMetal, waterFlow;

        public Vector3[] Path => path;
        public float SeaY => seaY;
        public Vector3 VortexCenter => vortexCenter;
        public AudioSource Wind => wind;
        public float BaseFieldOfView => settings != null ? settings.fieldOfView : 62f;
        public float AudioVolume => settings != null ? settings.audioVolume : 1f;
        public AudioClip FlumeClip => settings != null && settings.waterfallClip != null
            ? settings.waterfallClip : Resources.Load<AudioClip>("Ermo/Audio/cachoeira");
        public bool Active => active;

        void Awake()
        {
            if (descentClip == null) descentClip = Resources.Load<AudioClip>("Ermo/Audio/descendo");
            Build();
            if (!TobogaTransitionFlow.HandoffPending) Activate();
            else environment.gameObject.SetActive(false);
        }

        void Start()
        {
            if (TobogaTransitionFlow.HandoffPending) return;
            if (FindAnyObjectByType<FirstPersonWalker>() != null) return;
            StartDirectPreview();
        }

        void Build()
        {
            environment = new GameObject("Toboga cloud passage environment").transform;
            environment.SetParent(transform, false);
            geometryRoot = new GameObject("Open giant flume and sea").transform;
            geometryRoot.SetParent(environment, false);

            troughTeal = TobogaPalette.Get("Tubo turquesa");
            troughCoral = TobogaPalette.Get("Tubo coral");
            troughJoint = TobogaPalette.Get("Tubo borda");
            troughInterior = TobogaPalette.Get("Tubo interior");
            supportMetal = TobogaPalette.Get("Aco");
            vortexFoam = Material("Vortex foam", new Color(.78f, .90f, .93f), true);

            BuildWind();
            BuildLightAndSky();
            BuildSplash();

            ride = gameObject.AddComponent<TobogaTransitionRide>();
            ride.Configure(this);
        }

        Material Material(string name, Color color, bool twoSided)
        {
            var shader = Resources.Load<Shader>("Ermo/BalnearioSurface");
            if (shader == null) shader = Shader.Find("Ermo/Balneario Surface");
            var mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Cull", twoSided ? 0f : 2f);
            return mat;
        }

        void BuildLocalPath(Vector3 entryDirection, Vector3 entryCurvature)
        {
            localPath.Clear();
            const int count = 221;
            const float length = 460f;
            Vector3 startDir = entryDirection.sqrMagnitude > .0001f
                ? entryDirection.normalized
                : new Vector3(0f, Mathf.Sin(-38f * Mathf.Deg2Rad), Mathf.Cos(-38f * Mathf.Deg2Rad));
            float yaw0 = Mathf.Atan2(startDir.x, startDir.z);
            float pitch0Deg = Mathf.Asin(Mathf.Clamp(startDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float straightPitchDeg = Mathf.Clamp(Mathf.Min(-54f, pitch0Deg), -68f, -48f);
            Vector3 straightDir = DirectionAt(yaw0 * Mathf.Rad2Deg, straightPitchDeg);

            // Match the incoming curvature at the join, but clamp it so a tight
            // authored spiral never becomes a loop in the sky.
            Vector3 curvature = Vector3.ProjectOnPlane(entryCurvature, startDir);
            float maxCurvature = .12f;
            if (curvature.magnitude > maxCurvature)
                curvature = curvature.normalized * maxCurvature;

            const float curveLength = 32f;
            const float verticalStart = .82f;
            var raw = new List<Vector3>(360);
            raw.Add(Vector3.zero);
            // Quintic Hermite: matches position, tangent and curvature at the
            // park handoff, and ends with tangent straightDir and zero curvature.
            Vector3 p0 = Vector3.zero;
            Vector3 p1 = p0 + straightDir * curveLength;
            Vector3 m0 = startDir * curveLength;
            Vector3 m1 = straightDir * curveLength;
            Vector3 a0 = curvature * (curveLength * curveLength);
            Vector3 a1 = Vector3.zero;
            const int curveSteps = 80;
            Vector3 lastCurvePoint = p0;
            float curveArc = 0f;
            for (int i = 1; i <= curveSteps; i++)
            {
                float t = i / (float)curveSteps;
                float t2 = t * t, t3 = t2 * t, t4 = t3 * t, t5 = t4 * t;
                float h0 = 1f - 10f * t3 + 15f * t4 - 6f * t5;
                float h1 = t - 6f * t3 + 8f * t4 - 3f * t5;
                float h2 = .5f * t2 - 1.5f * t3 + 1.5f * t4 - .5f * t5;
                float h3 = 10f * t3 - 15f * t4 + 6f * t5;
                float h4 = -4f * t3 + 7f * t4 - 3f * t5;
                float h5 = .5f * t3 - t4 + .5f * t5;
                Vector3 point = p0 * h0 + m0 * h1 + a0 * h2 + p1 * h3 + m1 * h4 + a1 * h5;
                curveArc += Vector3.Distance(lastCurvePoint, point);
                lastCurvePoint = point;
                raw.Add(point);
            }

            float straightEndS = verticalStart * length;
            float straightTravel = Mathf.Max(0f, straightEndS - curveArc);
            int straightSteps = Mathf.Max(1, Mathf.CeilToInt(straightTravel / 2.1f));
            Vector3 straightStart = lastCurvePoint;
            for (int i = 1; i <= straightSteps; i++)
                raw.Add(straightStart + straightDir * (straightTravel * i / straightSteps));

            float verticalTravel = Mathf.Max(0f, length - curveArc - straightTravel);
            int verticalSteps = Mathf.Max(8, Mathf.CeilToInt(verticalTravel / 1.8f));
            Vector3 verticalStartPoint = raw[raw.Count - 1];
            float yawDeg = yaw0 * Mathf.Rad2Deg;
            float verticalPitch = straightPitchDeg;
            Vector3 p = verticalStartPoint;
            for (int i = 1; i <= verticalSteps; i++)
            {
                float u = i / (float)verticalSteps;
                float pitchDeg = Mathf.Lerp(verticalPitch, -86f,
                    Mathf.SmoothStep(0f, 1f, u));
                float yawDegAt = yawDeg;
                Vector3 dir = DirectionAt(yawDegAt, pitchDeg);
                p += dir * (verticalTravel / verticalSteps);
                raw.Add(p);
            }

            // Re-sample evenly by arc length so both meshes and ride speed are
            // regular regardless of the Hermite curve area.
            float[] rawDistances = new float[raw.Count];
            for (int i = 1; i < raw.Count; i++)
                rawDistances[i] = rawDistances[i - 1] + Vector3.Distance(raw[i - 1], raw[i]);
            float total = Mathf.Max(.01f, rawDistances[raw.Count - 1]);
            for (int i = 0; i < count; i++)
            {
                float target = total * i / (count - 1);
                int index = 1;
                while (index < raw.Count - 1 && rawDistances[index] < target) index++;
                float t = Mathf.InverseLerp(rawDistances[index - 1], rawDistances[index], target);
                localPath.Add(Vector3.Lerp(raw[index - 1], raw[index], t));
            }
            localSlideEnd = localPath[localPath.Count - 1];
            localSeaY = localSlideEnd.y - 52f;
            Vector3 forward = new Vector3(Mathf.Sin(yaw0), 0f, Mathf.Cos(yaw0));
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            localVortexCenter = localSlideEnd + forward * 1.5f;
            localVortexCenter.y = localSeaY;
        }

        static Vector3 DirectionAt(float yawDegrees, float pitchDegrees)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            float pitch = pitchDegrees * Mathf.Deg2Rad;
            return new Vector3(
                Mathf.Sin(yaw) * Mathf.Cos(pitch),
                Mathf.Sin(pitch),
                Mathf.Cos(yaw) * Mathf.Cos(pitch));
        }

        static Vector3 CrossSection(float radius, float angle, Vector3 right, Vector3 normal)
            => right * (Mathf.Cos(angle) * radius) - normal * (Mathf.Sin(angle) * radius);

        void BuildOpenTrough()
        {
            const int sides = 24;
            float start = -Mathf.PI * .14f;
            float openArc = Mathf.PI * 1.28f;
            float closedArc = Mathf.PI * 2f;
            float radius = TobogaPalette.TubeOuterRadius;
            float innerRadius = TobogaPalette.TubeInnerRadius;
            int last = localPath.Count - 1;
            int stride = sides + 1;
            float closedUntil = .17f, openBy = .32f;

            float ArcAt(int index)
            {
                float u = index / (float)last;
                float opening = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(closedUntil, openBy, u));
                return Mathf.Lerp(closedArc, openArc, opening);
            }

            var shellVerts = new List<Vector3>(localPath.Count * stride);
            var shellNormals = new List<Vector3>(shellVerts.Capacity);
            var innerVerts = new List<Vector3>(shellVerts.Capacity);
            var innerNormals = new List<Vector3>(shellVerts.Capacity);
            for (int i = 0; i < localPath.Count; i++)
            {
                Vector3 tangent = (localPath[Mathf.Min(i + 1, last)] - localPath[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                Vector3 normal = Vector3.Cross(tangent, right).normalized;
                float arc = ArcAt(i);
                for (int j = 0; j <= sides; j++)
                {
                    float a = start + (j / (float)sides) * arc;
                    Vector3 radial = right * Mathf.Cos(a) - normal * Mathf.Sin(a);
                    Vector3 direction = radial.normalized;
                    shellVerts.Add(localPath[i] + direction * radius);
                    shellNormals.Add(direction);
                    innerVerts.Add(localPath[i] + direction * innerRadius);
                    innerNormals.Add(-direction);
                }
            }
            var tealTris = new List<int>((localPath.Count - 1) * sides * 6);
            var coralTris = new List<int>(tealTris.Capacity);
            var innerTris = new List<int>(tealTris.Capacity);
            for (int i = 0; i < last; i++)
            {
                bool teal = (i / 5) % 2 == 0;
                var target = teal ? tealTris : coralTris;
                for (int j = 0; j < sides; j++)
                {
                    int a = i * stride + j, b = a + 1;
                    int c = (i + 1) * stride + j, d = c + 1;
                    target.AddRange(new[] { a, b, d, a, d, c });
                    innerTris.AddRange(new[] { a, b, d, a, d, c });
                }
            }
            MeshObjectWithNormals("Giant tube / closed-to-open shell", geometryRoot,
                shellVerts, shellNormals, new[] { tealTris, coralTris }, new[] { troughTeal, troughCoral });
            MeshObjectWithNormals("Giant tube / Tubo interior liner", geometryRoot,
                innerVerts, innerNormals, new[] { innerTris }, new[] { troughInterior });

            var joints = new MeshBuilder();
            for (int i = 5; i < localPath.Count; i += 5)
            {
                Vector3 b = localPath[i];
                Vector3 tb = (localPath[Mathf.Min(i + 1, last)] - localPath[i]).normalized;
                Vector3 rb = Vector3.Cross(Vector3.up, tb).normalized;
                Vector3 nb = Vector3.Cross(tb, rb).normalized;
                float arc = ArcAt(i);
                Vector3 bandEnd = b + tb * .22f;
                for (int j = 0; j < sides; j++)
                {
                    float a0 = start + (j / (float)sides) * arc;
                    float a1 = start + ((j + 1) / (float)sides) * arc;
                    joints.Quad(
                        b + CrossSection(radius + .035f, a0, rb, nb),
                        b + CrossSection(radius + .035f, a1, rb, nb),
                        bandEnd + CrossSection(radius + .035f, a1, rb, nb),
                        bandEnd + CrossSection(radius + .035f, a0, rb, nb));
                }
            }
            MeshObject("Giant tube / stripe joints", geometryRoot, joints, troughJoint);
        }

        void BuildSlideWaterFilm()
        {
            var shader = Resources.Load<Shader>("Ermo/Water/SlideWater");
            if (shader == null) shader = Shader.Find("Ermo/Slide Water");
            waterFlow = new Material(shader) { name = "Giant flume water film" };
            waterFlow.SetFloat("_FlowDirection", 1f);
            waterFlow.SetColor("_BaseColor", new Color(.015f, .48f, .68f));
            waterFlow.SetColor("_DepthColor", new Color(.005f, .20f, .36f));
            waterFlow.SetColor("_FoamColor", new Color(.86f, .95f, .99f));
            waterFlow.SetFloat("_Opacity", .62f);
            waterFlow.SetFloat("_FlowSpeed", 11f);
            var v = new List<Vector3>();
            var t = new List<int>();
            var uv = new List<Vector2>();
            float length = 0f;
            const int across = 6;
            for (int i = 0; i < localPath.Count; i++)
            {
                if (i > 0) length += Vector3.Distance(localPath[i - 1], localPath[i]);
                Vector3 forward = localPath[Mathf.Min(i + 1, localPath.Count - 1)] -
                    localPath[Mathf.Max(0, i - 1)];
                Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
                Vector3 upNormal = Vector3.Cross(forward.normalized, right).normalized;
                for (int j = 0; j <= across; j++)
                {
                    float x = (j / (float)across - .5f) * TobogaPalette.WaterFilmWidth;
                    float y = Mathf.Sqrt(Mathf.Max(.1f, TobogaPalette.WaterFilmRadius * TobogaPalette.WaterFilmRadius - x * x)) - .025f;
                    v.Add(localPath[i] + right * x - upNormal * y);
                    uv.Add(new Vector2(j / (float)across, length));
                    if (i > 0 && j > 0)
                    {
                        int n = v.Count - 1;
                        t.AddRange(new[] { n, n - 1, n - across - 2, n, n - across - 2, n - across - 1 });
                    }
                }
            }
            var mesh = new Mesh { name = "Giant flume running water" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.SetUVs(0, uv);
            var colors = new Color[v.Count];
            mesh.SetColors(colors);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("Running water down the giant flume", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(geometryRoot, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = waterFlow;
        }

        void BuildSlideSupports()
        {
            const int sides = 8;
            for (int i = 10; i < localPath.Count - 8; i += 14)
            {
                Vector3 p = localPath[i];
                Vector3 tangent = (localPath[i + 1] - localPath[i - 1]).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
                Vector3 normal = Vector3.Cross(tangent, right).normalized;
                float r = TobogaPalette.TubeOuterRadius + .22f;
                float arc = Mathf.PI * 1.15f;
                float start = -Mathf.PI * .075f;
                Vector3 previous = p + CrossSection(r, start, right, normal);
                for (int j = 1; j <= sides; j++)
                {
                    float a = start + (j / (float)sides) * arc;
                    Vector3 point = p + CrossSection(r, a, right, normal);
                    Wire("Giant tube support hoop", previous, point, .035f);
                    previous = point;
                }
                Vector3 bottom = p - normal * (r + .55f);
                Vector3 left = p + right * (r + .75f);
                Vector3 rightPoint = p - right * (r + .75f);
                Wire("Giant tube support brace", bottom, left, .028f);
                Wire("Giant tube support brace", bottom, rightPoint, .028f);
                Wire("Giant tube support beam", left, bottom + right * .02f + Vector3.down * .5f, .022f);
            }
        }

        void Wire(string name, Vector3 a, Vector3 b, float radius)
        {
            if ((b - a).sqrMagnitude < .0001f) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(geometryRoot, false);
            go.transform.localPosition = (a + b) * .5f;
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, (b - a).normalized);
            go.transform.localScale = new Vector3(radius * 2f, (b - a).magnitude * .5f, radius * 2f);
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = supportMetal;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void BuildSeaAndVortex()
        {
            // Same pool-water shader as the Balneário pools: clear, light-blue,
            // Fresnel-reflective and translucent against a pale deep backdrop.
            var seaShader = Resources.Load<Shader>("Ermo/Water/PoolWater");
            if (seaShader == null) seaShader = Shader.Find("Ermo/Pool Water");
            seaMaterial = new Material(seaShader) { name = "Giant crystal pool-blue sea" };
            seaMaterial.SetColor("_BaseColor", new Color(.20f, .76f, .90f));
            seaMaterial.SetColor("_DepthColor", new Color(.12f, .58f, .76f));
            seaMaterial.SetFloat("_WaveStrength", .075f);
            seaMaterial.SetFloat("_ReflectionFloor", .10f);
            seaBackdropMaterial = Material("Light crystalline sea backdrop",
                new Color(.24f, .79f, .92f), true);

            var shader = Resources.Load<Shader>("Ermo/Water/Water");
            if (shader == null) shader = Shader.Find("Ermo/Deep Water");
            vortexMaterial = new Material(shader) { name = "Dark vortex funnel" };
            vortexMaterial.SetColor("_BaseColor", new Color(.002f, .006f, .012f));
            vortexMaterial.SetColor("_DepthColor", new Color(.0005f, .0015f, .0035f));
            vortexMaterial.SetFloat("_WaveStrength", .055f);
            vortexMaterial.SetFloat("_ReflectionFloor", .010f);

            var fogShader = Resources.Load<Shader>("Ermo/Water/AbyssFog");
            if (fogShader == null) fogShader = Shader.Find("Ermo/Abyss Fog");
            abyssFogMaterial = new Material(fogShader) { name = "Vortex abyss fog" };
            abyssFogMaterial.SetColor("_Color", new Color(.003f, .007f, .014f));
            abyssFogMaterial.SetFloat("_Opacity", .78f);
            abyssFogMaterial.SetFloat("_Scale", .32f);
            abyssFogMaterial.SetFloat("_Scroll", .07f);

            const int seaSides = 96;
            var sea = new MeshBuilder();
            Vector3 seaCenter = new Vector3(localVortexCenter.x, localSeaY, localVortexCenter.z);
            for (int i = 0; i < seaSides; i++)
            {
                float a0 = i * Mathf.PI * 2f / seaSides;
                float a1 = (i + 1) * Mathf.PI * 2f / seaSides;
                int start = sea.vertices.Count;
                sea.vertices.Add(seaCenter);
                sea.vertices.Add(seaCenter + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 2800f);
                sea.vertices.Add(seaCenter + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 2800f);
                sea.triangles.AddRange(new[] { start, start + 1, start + 2 });
            }
            MeshObject("Giant sea to the horizon", geometryRoot, sea, seaMaterial);

            // Pale opaque bed under the pool-blue film keeps the sea light and
            // crystalline even where the transparent surface blends with sky.
            var bed = new MeshBuilder();
            Vector3 bedCenter = seaCenter + Vector3.down * .45f;
            for (int i = 0; i < seaSides; i++)
            {
                float a0 = i * Mathf.PI * 2f / seaSides;
                float a1 = (i + 1) * Mathf.PI * 2f / seaSides;
                int start = bed.vertices.Count;
                bed.vertices.Add(bedCenter);
                bed.vertices.Add(bedCenter + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 2800f);
                bed.vertices.Add(bedCenter + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 2800f);
                bed.triangles.AddRange(new[] { start, start + 1, start + 2 });
            }
            MeshObject("Crystalline sea bed", geometryRoot, bed, seaBackdropMaterial);

            vortexRoot = new GameObject("Dark vortex").transform;
            vortexRoot.SetParent(geometryRoot, false);
            vortexRoot.localPosition = new Vector3(localVortexCenter.x, localSeaY, localVortexCenter.z);

            const int rings = 22, sides = 56;
            var funnel = new MeshBuilder();
            for (int r = 0; r < rings; r++)
            {
                float u0 = r / (float)rings, u1 = (r + 1) / (float)rings;
                float radius0 = Mathf.Lerp(78f, 2.5f, u0 * u0);
                float radius1 = Mathf.Lerp(78f, 2.5f, u1 * u1);
                float y0 = -u0 * 74f, y1 = -u1 * 74f;
                float twist0 = u0 * 5.4f, twist1 = u1 * 5.4f;
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s * Mathf.PI * 2f / sides;
                    float a1 = (s + 1) * Mathf.PI * 2f / sides;
                    Vector3 p00 = new Vector3(Mathf.Cos(a0 + twist0) * radius0, y0, Mathf.Sin(a0 + twist0) * radius0);
                    Vector3 p01 = new Vector3(Mathf.Cos(a1 + twist0) * radius0, y0, Mathf.Sin(a1 + twist0) * radius0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a0 + twist1) * radius1, y1, Mathf.Sin(a0 + twist1) * radius1);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1 + twist1) * radius1, y1, Mathf.Sin(a1 + twist1) * radius1);
                    funnel.Quad(p00, p01, p11, p10);
                }
            }
            MeshObject("Dark whirlpool funnel", vortexRoot, funnel, vortexMaterial);

            // Deep dark shaft below the funnel: a real hole disappearing into
            // black fog rather than an exposed bottom.
            const int shaftRings = 16, shaftSides = 44;
            var shaft = new MeshBuilder();
            for (int r = 0; r < shaftRings; r++)
            {
                float u0 = r / (float)shaftRings, u1 = (r + 1) / (float)shaftRings;
                float radius0 = Mathf.Lerp(2.55f, 1.05f, u0);
                float radius1 = Mathf.Lerp(2.55f, 1.05f, u1);
                float y0 = -74f - u0 * 122f, y1 = -74f - u1 * 122f;
                float twist0 = u0 * 2.6f, twist1 = u1 * 2.6f;
                for (int s = 0; s < shaftSides; s++)
                {
                    float a0 = s * Mathf.PI * 2f / shaftSides;
                    float a1 = (s + 1) * Mathf.PI * 2f / shaftSides;
                    Vector3 p00 = new Vector3(Mathf.Cos(a0 + twist0) * radius0, y0, Mathf.Sin(a0 + twist0) * radius0);
                    Vector3 p01 = new Vector3(Mathf.Cos(a1 + twist0) * radius0, y0, Mathf.Sin(a1 + twist0) * radius0);
                    Vector3 p10 = new Vector3(Mathf.Cos(a0 + twist1) * radius1, y1, Mathf.Sin(a0 + twist1) * radius1);
                    Vector3 p11 = new Vector3(Mathf.Cos(a1 + twist1) * radius1, y1, Mathf.Sin(a1 + twist1) * radius1);
                    shaft.Quad(p00, p01, p11, p10);
                }
            }
            MeshObject("Dark abyss shaft", vortexRoot, shaft, vortexMaterial);
            var floorCap = new MeshBuilder();
            Vector3 capCenter = new Vector3(0f, -196f, 0f);
            for (int s = 0; s < 48; s++)
            {
                float a0 = s * Mathf.PI * 2f / 48f, a1 = (s + 1) * Mathf.PI * 2f / 48f;
                int start = floorCap.vertices.Count;
                floorCap.vertices.Add(capCenter);
                floorCap.vertices.Add(new Vector3(Mathf.Cos(a0) * 12f, -196f, Mathf.Sin(a0) * 12f));
                floorCap.vertices.Add(new Vector3(Mathf.Cos(a1) * 12f, -196f, Mathf.Sin(a1) * 12f));
                floorCap.triangles.AddRange(new[] { start, start + 1, start + 2 });
            }
            MeshObject("Abyss black floor", vortexRoot, floorCap, vortexMaterial);

            var abyssFog = new MeshBuilder();
            float[] fogRadii = { 46f, 30f, 18f, 9f, 4.5f };
            float[] fogTops = { -26f, -38f, -50f, -62f, -72f };
            float[] fogBottoms = { -202f, -206f, -210f, -214f, -218f };
            for (int layer = 0; layer < fogRadii.Length; layer++)
            {
                const int segments = 36, ringsFog = 10;
                float radius = fogRadii[layer], top = fogTops[layer], bottom = fogBottoms[layer];
                for (int r = 0; r < ringsFog; r++)
                {
                    float u0 = r / (float)ringsFog, u1 = (r + 1) / (float)ringsFog;
                    float y0 = Mathf.Lerp(top, bottom, u0), y1 = Mathf.Lerp(top, bottom, u1);
                    float r0 = radius * Mathf.Lerp(1.05f, .72f, u0);
                    float r1 = radius * Mathf.Lerp(1.05f, .72f, u1);
                    for (int s = 0; s < segments; s++)
                    {
                        float a0 = s * Mathf.PI * 2f / segments, a1 = (s + 1) * Mathf.PI * 2f / segments;
                        Vector3 p00 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                        Vector3 p01 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                        Vector3 p10 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                        Vector3 p11 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                        abyssFog.Quad(p00, p01, p11, p10);
                    }
                }
            }
            var fogObject = MeshObject("Abyss dark fog volume", vortexRoot, abyssFog, abyssFogMaterial);
            var fogRenderer = fogObject.GetComponent<MeshRenderer>();
            if (fogRenderer != null) fogRenderer.shadowCastingMode = ShadowCastingMode.Off;

            // Spiral foam bands around the funnel make the pull readable from
            // the top of the giant slide.
            for (int band = 0; band < 6; band++)
            {
                var ribbon = new MeshBuilder();
                float baseAngle = band * Mathf.PI * 2f / 6f;
                const int steps = 64;
                Vector3 prevLeft = Vector3.zero, prevRight = Vector3.zero;
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    float radius = Mathf.Lerp(75f, 3.2f, u * u);
                    float y = -u * 72f + .12f;
                    float angle = baseAngle + u * 5.4f;
                    Vector3 center = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                    Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                    float width = Mathf.Lerp(2.4f, .35f, u);
                    Vector3 left = center + tangent * width;
                    Vector3 right = center - tangent * width;
                    if (i > 0) ribbon.Quad(prevLeft, prevRight, right, left);
                    prevLeft = left; prevRight = right;
                }
                MeshObject("Spiral vortex foam " + (band + 1), vortexRoot, ribbon, vortexFoam);
            }

            var rim = new MeshBuilder();
            const int rimSides = 72;
            for (int i = 0; i < rimSides; i++)
            {
                float a0 = i * Mathf.PI * 2f / rimSides, a1 = (i + 1) * Mathf.PI * 2f / rimSides;
                float inner = 74.5f, outer = 79f;
                rim.Quad(
                    new Vector3(Mathf.Cos(a0) * inner, .15f, Mathf.Sin(a0) * inner),
                    new Vector3(Mathf.Cos(a1) * inner, .15f, Mathf.Sin(a1) * inner),
                    new Vector3(Mathf.Cos(a1) * outer, .15f, Mathf.Sin(a1) * outer),
                    new Vector3(Mathf.Cos(a0) * outer, .15f, Mathf.Sin(a0) * outer));
            }
            MeshObject("Vortex foam rim", vortexRoot, rim, vortexFoam);
        }

        void BuildWind()
        {
            var go = new GameObject("Descending wind", typeof(AudioSource));
            go.transform.SetParent(transform, false);
            wind = go.GetComponent<AudioSource>();
            wind.clip = descentClip;
            wind.time = DescentStartSeconds;
            wind.loop = true; wind.playOnAwake = false; wind.spatialBlend = 0f;
            wind.volume = 0f; wind.dopplerLevel = 0f;
        }

        void BuildLightAndSky()
        {
            var skyShader = Resources.Load<Shader>("Ermo/Water/CloudSeaSky");
            if (skyShader == null) skyShader = Shader.Find("Ermo/Cloud Sea Sky");
            if (skyShader == null) skyShader = Resources.Load<Shader>("Ermo/Water/WaterSky");
            skyMaterial = new Material(skyShader) { name = "Cloud sea skybox" };

            var sunObject = new GameObject("Cloud passage sun", typeof(Light));
            sunObject.transform.SetParent(environment, false);
            var sun = sunObject.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .95f, .84f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .72f;
            sunObject.transform.rotation = Quaternion.Euler(47f, -32f, 0f);
            sunLight = sun;
        }

        void BuildSplash()
        {
            var ring = new MeshBuilder();
            const int sides = 48;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                float inner = .55f, outer = .85f;
                ring.Quad(
                    new Vector3(Mathf.Cos(a0) * inner, 0f, Mathf.Sin(a0) * inner),
                    new Vector3(Mathf.Cos(a1) * inner, 0f, Mathf.Sin(a1) * inner),
                    new Vector3(Mathf.Cos(a1) * outer, 0f, Mathf.Sin(a1) * outer),
                    new Vector3(Mathf.Cos(a0) * outer, 0f, Mathf.Sin(a0) * outer));
            }
            splashRing = MeshObject("Vortex splash ring", environment, ring, vortexFoam);
            splashRing.SetActive(false);

            var particles = new GameObject("Vortex splash spray");
            particles.transform.SetParent(environment, false);
            splashParticles = particles.AddComponent<ParticleSystem>();
            var main = splashParticles.main;
            main.loop = false; main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.8f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 21f);
            main.startSize = new ParticleSystem.MinMaxCurve(.18f, .6f);
            main.gravityModifier = 1.25f;
            main.maxParticles = 360;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(.78f, .93f, 1f, .9f), new Color(1f, 1f, 1f, .96f));
            var emission = splashParticles.emission;
            emission.enabled = false;
            var shape = splashParticles.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 24f; shape.radius = .45f;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "Splash spray particles" };
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                    renderer.sharedMaterial = mat;
                }
            }
            particles.SetActive(false);
        }

        GameObject MeshObjectWithNormals(string name, Transform parent,
            List<Vector3> vertices, List<Vector3> normals, List<int>[] submeshes, Material[] materials)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount = submeshes.Length;
            for (int i = 0; i < submeshes.Length; i++) mesh.SetTriangles(submeshes[i], i);
            mesh.RecalculateBounds();
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        GameObject MeshObject(string name, Transform parent, MeshBuilder builder, Material material)
        {
            var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(builder.vertices);
            mesh.SetTriangles(builder.triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        public void Activate()
        {
            active = true;
            GameSession.RememberPhase(TobogaTransitionFlow.ScenePath);
            if (environment != null) environment.gameObject.SetActive(true);
            RenderSettings.skybox = skyMaterial;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.62f, .81f, .94f);
            RenderSettings.fogDensity = .00085f;
            RenderSettings.reflectionIntensity = .85f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.57f, .72f, .86f) * .78f;
            Shader.SetGlobalVector("_BalnearioHorizon", new Vector4(1600f, 2800f, 0f, 0f));
            Shader.SetGlobalVector("_BalnearioWorldOffset", Vector4.zero);
            Shader.SetGlobalFloat("_BalnearioReflectionReady", 0f);
            if (sunLight != null)
            {
                RenderSettings.sun = sunLight;
                Shader.SetGlobalVector("_ErmoSunDirection", -sunLight.transform.forward);
            }
        }

        public void BeginRide(FirstPersonWalker walker, float initialSpeed,
            Vector3 entryDirection, Vector3 entryCurvature, float entryLookPitch)
        {
            if (walker == null || ride == null) return;
            if (!geometryBuilt)
            {
                BuildLocalPath(entryDirection, entryCurvature);
                BuildOpenTrough();
                BuildSlideWaterFilm();
                BuildSlideSupports();
                BuildSeaAndVortex();
                geometryBuilt = true;
            }
            geometryRoot.localRotation = Quaternion.identity;
            path = new Vector3[localPath.Count];
            for (int i = 0; i < localPath.Count; i++) path[i] = geometryRoot.TransformPoint(localPath[i]);
            vortexCenter = geometryRoot.TransformPoint(localVortexCenter);
            seaY = vortexCenter.y;
            if (walker.View != null) walker.View.farClipPlane = Mathf.Max(walker.View.farClipPlane, 4200f);
            ride.Begin(this, walker, initialSpeed, entryDirection, entryCurvature, entryLookPitch);
        }

        public void PlaySplash(Vector3 position)
        {
            splashPosition = position;
            splashTime = 0f;
            if (splashRing != null)
            {
                splashRing.SetActive(true);
                splashRing.transform.position = position + Vector3.up * .15f;
                splashRing.transform.localRotation = Quaternion.identity;
                splashRing.transform.localScale = Vector3.one * .8f;
            }
            if (splashParticles != null)
            {
                splashParticles.transform.position = position + Vector3.up * .2f;
                splashParticles.transform.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                splashParticles.gameObject.SetActive(true);
                splashParticles.Emit(280);
            }
        }

        void Update()
        {
            if (vortexRoot != null && active)
                vortexRoot.Rotate(0f, 38f * Time.deltaTime, 0f, Space.Self);
            if (splashRing != null && splashRing.activeSelf)
            {
                splashTime += Time.deltaTime;
                float t = Mathf.Clamp01(splashTime / 1.45f);
                float ease = Mathf.Sqrt(t);
                splashRing.transform.position = splashPosition + Vector3.up * (.15f - ease * 1.4f);
                splashRing.transform.localScale = Vector3.one * Mathf.Lerp(.8f, 27f, ease);
                splashRing.transform.Rotate(0f, 50f * Time.deltaTime, 0f, Space.World);
                if (t >= 1f) splashRing.SetActive(false);
            }
        }

        void StartDirectPreview()
        {
            if (settings == null || lensShader == null)
            {
                Debug.LogWarning("TobogaTransicao: referências de settings/lensShader ausentes.");
                return;
            }
            runtimeSettings = Instantiate(settings);
            runtimeProfile = CyberShotProfile.CreateGameplayProfile();
            runtimeProfile.ApplyTo(runtimeSettings);
            runtimeSettings.seed = GameSession.ResolveSeed(settings.seed);
            GraphicsPresets.Apply(runtimeSettings);

            directRig = new GameObject("Player and digital capture rig — giant slide preview");
            var body = new GameObject("Walker");
            body.transform.SetParent(directRig.transform, false);
            body.AddComponent<CharacterController>();
            var player = body.AddComponent<FirstPersonWalker>();
            player.Initialize(runtimeSettings);
            var effects = directRig.AddComponent<WaterImmersionEffects>();
            effects.Initialize(runtimeSettings);
            directRig.AddComponent<TobogaTransitionAudio>().Initialize(FlumeClip, 0f, .42f);
            directRig.AddComponent<PixelDisplay>().Initialize(player.View, runtimeSettings, lensShader);
            PauseMenu.Attach(body, player, "T O B O G Ã");
            ownsDirectPlayer = true;
            GameSession.Remember(runtimeSettings.seed, TobogaTransitionFlow.ScenePath);
            Vector3 direction = new Vector3(0f,
                Mathf.Sin(-38f * Mathf.Deg2Rad), Mathf.Cos(-38f * Mathf.Deg2Rad));
            BeginRide(player, 12f, direction, Vector3.zero, -30f);
        }

        void OnDestroy()
        {
            if (ownsDirectPlayer) FirstPersonWalker.LockCursor(false);
            if (runtimeSettings != null)
            {
                GraphicsPresets.Forget(runtimeSettings);
                Destroy(runtimeSettings);
            }
            if (runtimeProfile != null) Destroy(runtimeProfile);
            if (skyMaterial != null) Destroy(skyMaterial);
            if (seaMaterial != null) Destroy(seaMaterial);
            if (seaBackdropMaterial != null) Destroy(seaBackdropMaterial);
            if (vortexMaterial != null) Destroy(vortexMaterial);
            if (abyssFogMaterial != null) Destroy(abyssFogMaterial);
            if (vortexFoam != null) Destroy(vortexFoam);
            if (waterFlow != null) Destroy(waterFlow);
        }
    }
}
