using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // The staff door at the back of room 13 opens straight into a school
    // corridor built inside a reserved square behind it. The corridor coils
    // inward as a square spiral and ends at the centre, where the screen fades
    // out and the preloaded Escola wakes the player lying on its floor.
    public sealed class AtacarejoCorridor : MonoBehaviour
    {
        public const float Width = 3.2f;
        public const float Height = 3.0f;
        public const float Length = AtacarejoLayout.CorridorSize;
        const float Side = AtacarejoLayout.CorridorSize;
        const float Spacing = 4f;
        const float GreenDoorZ = 2f;
        const float GreenDoorHalfWidth = .6f;
        const float GreenDoorHeight = 2.16f;
        const float GreenDoorOpenAngle = 105f;
        const float GreenDoorOpenSpeed = 150f;
        const float PortalZ = .16f;
        const float CorridorStartZ = .1f;
        const float PortalHalfWidth = .8f;
        const float PortalHeight = 2.4f;
        // The entrance stretch stays completely dark; weak lamps only begin
        // after it, spaced far apart.
        const float DarkStartDistance = 9f;
        const float LampSpacing = 4.5f;
        const float EndTrigger = 1.15f;
        const float HalfWidth = Width * .5f;
        const float WainscotHeight = 1f;
        const float WallThickness = .12f;
        const float WallOffset = HalfWidth + WallThickness * .5f;
        const float FloorHalf = HalfWidth + WallThickness;

        struct Leg
        {
            public Vector2 start, end, dir, left;
            public float startDistance, length;
        }

        struct Lamp
        {
            public Light light;
            public Renderer panel;
            public float intensity;
            public Color glow;
        }

        sealed class Materials
        {
            public Material wall, wainscot, baseboard, ceiling, floorBase, tileA, tileB;
            public Material door, doorFrame, metal, panel;
        }

        readonly List<Leg> legs = new List<Leg>();
        readonly List<Lamp> lamps = new List<Lamp>();
        MaterialPropertyBlock emission;
        FirstPersonWalker walker;
        AtacarejoWorld market;
        PhaseDestination destination;
        Materials materials;
        AsyncOperation load;
        Transform greenHinge;
        GameObject greenBlocker;
        float greenAngle;
        bool greenOpening;
        bool greenDoorOpened;
        bool loadFinished;
        bool blackoutStarted;
        bool activated;
        bool inside;
        Vector3 layoutAnchor;
        float pathLength;
        Vector2 endPoint;

        public Vector3 LayoutAnchor => layoutAnchor;
        public bool BlackoutStarted => blackoutStarted;
        public bool LoadFinished => loadFinished;
        public bool Activated => activated;
        public bool GreenDoorOpening => greenOpening;
        public float PreloadProgress => load != null ? Mathf.Clamp01(load.progress / .9f) : 0f;

        public void Build(AtacarejoWorld world, FirstPersonWalker player, PhaseDestination next, Vector3 anchor)
        {
            walker = player;
            market = world;
            destination = next;
            layoutAnchor = anchor;
            PlaceAtLayout();
            materials = CreateMaterials(world);
            BuildCorridor();
            LoadPreload();
        }

        void PlaceAtLayout()
        {
            if (market == null) return;
            transform.position = market.LayoutToWorld(layoutAnchor);
            transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        }

        void LateUpdate() => PlaceAtLayout();

        void LoadPreload()
        {
            if (destination != null && destination.IsValid)
                load = PhaseTransition.Preload(destination);
            StartCoroutine(WaitForPreload());
        }

        IEnumerator WaitForPreload()
        {
            if (load == null)
            {
                Debug.LogWarning("Atacarejo: não foi possível pré-carregar " +
                    (destination != null ? destination.scenePath : "a próxima fase") + ".");
                loadFinished = true;
                yield break;
            }
            while (load.progress < .89f) yield return null;
            loadFinished = true;
        }

        void Update()
        {
            if (walker == null || market == null) return;
            Vector3 local3 = transform.InverseTransformPoint(walker.transform.position);
            Vector2 local = new Vector2(local3.x, local3.z);
            bool nowInside = local3.z > .25f && InsideSpiral(local);
            if (nowInside != inside)
            {
                inside = nowInside;
                market.SetCorridorMode(inside);
            }
            if (!greenOpening && !greenDoorOpened && nowInside)
            {
                greenOpening = true;
                if (greenBlocker != null) greenBlocker.SetActive(false);
                market.Sound.PlayDoor("door_open", .9f);
            }
            if (greenOpening && greenHinge != null)
            {
                greenAngle = Mathf.MoveTowards(greenAngle, -GreenDoorOpenAngle, GreenDoorOpenSpeed * Time.deltaTime);
                greenHinge.localRotation = Quaternion.Euler(0f, greenAngle, 0f);
                if (Mathf.Approximately(greenAngle, -GreenDoorOpenAngle))
                {
                    greenOpening = false;
                    greenDoorOpened = true;
                }
            }
            if (blackoutStarted || activated) return;
            if (Vector2.Distance(local, endPoint) > EndTrigger) return;
            blackoutStarted = true;
            StartCoroutine(FinishRoutine());
        }

        IEnumerator FinishRoutine()
        {
            if (walker != null) walker.InputLocked = true;
            var fade = ScreenFade.Instance;
            yield return fade.To(1f, 1.4f, Color.black);
            while (!loadFinished) yield return null;

            if (destination != null && destination.scenePath == SchoolWorld.ScenePath)
                SchoolBootstrap.RequestLyingArrival();

            activated = true;
            market.HandOffToNextPhase();
            if (!PhaseTransition.Busy)
            {
                bool started = load != null &&
                    PhaseTransition.ActivatePreloaded(load, destination, Color.black);
                if (!started && !PhaseTransition.Busy)
                    PhaseTransition.Go(destination, Color.black);
            }
        }

        void ApplyLamp(Lamp lamp, float level)
        {
            if (lamp.light != null)
            {
                lamp.light.intensity = lamp.intensity * level;
                lamp.light.enabled = level > .01f;
            }
            if (lamp.panel == null) return;
            if (emission == null) emission = new MaterialPropertyBlock();
            emission.SetColor("_EmissionColor", lamp.glow * level);
            lamp.panel.SetPropertyBlock(emission);
        }

        // ---- Spiral path -------------------------------------------------

        void BuildPath()
        {
            legs.Clear();
            Vector2[] dirs =
            {
                new Vector2(0f, 1f), new Vector2(-1f, 0f),
                new Vector2(0f, -1f), new Vector2(1f, 0f)
            };
            Vector2 p = new Vector2(0f, CorridorStartZ);
            float distance = 0f;
            for (int i = 0; ; i++)
            {
                float length = Side - (i / 2) * Spacing;
                if (length <= .01f) break;
                Vector2 dir = dirs[i % 4];
                Vector2 next = p + dir * length;
                legs.Add(new Leg
                {
                    start = p, end = next, dir = dir,
                    left = new Vector2(-dir.y, dir.x),
                    startDistance = distance, length = length
                });
                distance += length;
                p = next;
            }
            pathLength = distance;
            endPoint = p;
        }

        Vector2 SamplePath(float distance, out Vector2 dir)
        {
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                if (distance <= leg.startDistance + leg.length || i == legs.Count - 1)
                {
                    dir = leg.dir;
                    return leg.start + leg.dir * (distance - leg.startDistance);
                }
            }
            dir = legs.Count > 0 ? legs[legs.Count - 1].dir : Vector2.up;
            return endPoint;
        }

        bool InsideSpiral(Vector2 point)
        {
            foreach (var leg in legs)
            {
                Vector2 rel = point - leg.start;
                float along = Vector2.Dot(rel, leg.dir);
                if (along < -HalfWidth || along > leg.length + HalfWidth) continue;
                float lateral = Vector2.Dot(rel, leg.left);
                if (Mathf.Abs(lateral) <= HalfWidth) return true;
            }
            return false;
        }

        // ---- Building ----------------------------------------------------

        void BuildCorridor()
        {
            BuildPath();
            BuildShell();
            BuildWalls();
            BuildEndCap();
            BuildPortalWall();
            BuildFloorTiles();
            BuildDoors();
            BuildGreenDoor();
            BuildHooks();
            BuildLamps();
        }

        void BuildShell()
        {
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                float back = i == 0 ? 0f : FloorHalf;
                float forward = i == legs.Count - 1 ? .2f : FloorHalf;
                float span = leg.length + back + forward;
                Vector2 center = leg.start + leg.dir * ((forward - back) * .5f + leg.length * .5f);
                float offset = i * .00012f;
                LegBox("Piso", center, leg.dir, span, Width + .24f, -.03f + offset, .1f, materials.floorBase);
                LegBox("Forro", center, leg.dir, span, Width + .24f, Height + .05f + offset, .1f, materials.ceiling);
            }
        }

        void BuildWalls()
        {
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                Vector2 prevLeft = i > 0 ? legs[i - 1].left : leg.left;
                Vector2 nextLeft = i < legs.Count - 1 ? legs[i + 1].left : leg.left;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 a = leg.start + leg.left * (side * WallOffset);
                    Vector2 b = leg.end + leg.left * (side * WallOffset);
                    if (i > 0) a += prevLeft * (side * WallOffset);
                    if (i < legs.Count - 1) b += nextLeft * (side * WallOffset);
                    Vector2 center = (a + b) * .5f;
                    float length = Vector2.Distance(a, b);
                    LegBox("Azulejo inferior", center, leg.dir, length, WallThickness,
                        WainscotHeight * .5f, WainscotHeight, materials.wainscot);
                    LegBox("Parede superior", center, leg.dir, length, WallThickness,
                        (Height + WainscotHeight) * .5f, Height - WainscotHeight, materials.wall);

                    Vector2 inward = -leg.left * (side * (WallOffset - (HalfWidth - .015f)));
                    LegBox("Rodapé", center + inward, leg.dir, length, .03f, .07f, .14f, materials.baseboard, false);
                }
            }
        }

        void BuildEndCap()
        {
            if (legs.Count == 0) return;
            Leg last = legs[legs.Count - 1];
            Vector2 center = endPoint + last.dir * (WallThickness * .5f);
            float width = Width + WallThickness * 2f;
            LegBox("Azulejo do fundo", center, last.left, width, WallThickness,
                WainscotHeight * .5f, WainscotHeight, materials.wainscot);
            LegBox("Parede do fundo", center, last.left, width, WallThickness,
                (Height + WainscotHeight) * .5f, Height - WainscotHeight, materials.wall);
        }

        // Inner face of the staff doorway: the opening matches the 1.6 x 2.4 m
        // door, closing the rest of the corridor's back wall.
        void BuildPortalWall()
        {
            float sideWidth = HalfWidth - PortalHalfWidth;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (PortalHalfWidth + sideWidth * .5f);
                Box("Azulejo da entrada", new Vector3(x, WainscotHeight * .5f, PortalZ),
                    new Vector3(sideWidth, WainscotHeight, .12f), materials.wainscot);
                Box("Parede da entrada", new Vector3(x, (Height + WainscotHeight) * .5f, PortalZ),
                    new Vector3(sideWidth, Height - WainscotHeight, .12f), materials.wall);
            }
            Box("Verga da entrada", new Vector3(0f, (PortalHeight + Height) * .5f, PortalZ),
                new Vector3(PortalHalfWidth * 2f, Height - PortalHeight, .12f), materials.wall);
        }

        void BuildGreenDoor()
        {
            float z = GreenDoorZ;
            float sideWidth = HalfWidth - GreenDoorHalfWidth;
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (GreenDoorHalfWidth + sideWidth * .5f);
                Box("Azulejo da divisória", new Vector3(x, WainscotHeight * .5f, z),
                    new Vector3(sideWidth, WainscotHeight, .16f), materials.wainscot);
                Box("Parede da divisória", new Vector3(x, (Height + WainscotHeight) * .5f, z),
                    new Vector3(sideWidth, Height - WainscotHeight, .16f), materials.wall);
            }
            Box("Verga da divisória", new Vector3(0f, (GreenDoorHeight + Height) * .5f, z),
                new Vector3(GreenDoorHalfWidth * 2f, Height - GreenDoorHeight, .16f), materials.wall);

            float frameZ = z - .13f;
            Box("Marco superior da porta verde", new Vector3(0f, GreenDoorHeight + .06f, frameZ),
                new Vector3(1.4f, .12f, .08f), materials.baseboard, false);
            Box("Marco esquerdo da porta verde", new Vector3(-GreenDoorHalfWidth - .05f, GreenDoorHeight * .5f, frameZ),
                new Vector3(.1f, GreenDoorHeight, .08f), materials.baseboard, false);
            Box("Marco direito da porta verde", new Vector3(GreenDoorHalfWidth + .05f, GreenDoorHeight * .5f, frameZ),
                new Vector3(.1f, GreenDoorHeight, .08f), materials.baseboard, false);

            greenHinge = new GameObject("Dobradiça da porta verde").transform;
            greenHinge.SetParent(transform, false);
            greenHinge.localPosition = new Vector3(-GreenDoorHalfWidth + .02f, 0f, z);
            var leaf = Box("Porta verde", Vector3.zero, Vector3.one, materials.door, false);
            leaf.transform.SetParent(greenHinge, false);
            leaf.transform.localPosition = new Vector3(.58f, 1.08f, 0f);
            leaf.transform.localScale = new Vector3(1.14f, 2.1f, .06f);
            var handle = Box("Maçaneta da porta verde", Vector3.zero, Vector3.one, materials.metal, false);
            handle.transform.SetParent(greenHinge, false);
            handle.transform.localPosition = new Vector3(1f, 1.04f, -.055f);
            handle.transform.localScale = new Vector3(.04f, .18f, .04f);

            greenBlocker = new GameObject("Bloqueio da porta verde");
            greenBlocker.transform.SetParent(transform, false);
            greenBlocker.transform.localPosition = new Vector3(0f, GreenDoorHeight * .5f, z);
            greenBlocker.AddComponent<BoxCollider>().size =
                new Vector3(GreenDoorHalfWidth * 2f, GreenDoorHeight, .2f);
        }

        void BuildFloorTiles()
        {
            const float tileWidth = 1.6f;
            const float tileLength = 2f;
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                int rows = Mathf.CeilToInt(leg.length / tileLength);
                for (int row = 0; row < rows; row++)
                {
                    float z0 = row * tileLength;
                    float z1 = Mathf.Min(leg.length, z0 + tileLength);
                    float depth = z1 - z0 - .02f;
                    if (depth < .05f) continue;
                    float along = (z0 + z1) * .5f;
                    for (int col = 0; col < 2; col++)
                    {
                        float lateral = col == 0 ? -tileWidth * .5f : tileWidth * .5f;
                        Vector2 center = leg.start + leg.dir * along + leg.left * lateral;
                        Material tile = (row + col) % 2 == 0 ? materials.tileA : materials.tileB;
                        LegBox("Ladrilho", center, leg.dir, depth, tileWidth - .02f,
                            .021f + i * .00004f, .002f, tile, false);
                    }
                }
            }
        }

        void BuildDoors()
        {
            for (int i = 0; i < legs.Count; i++)
            {
                Leg leg = legs[i];
                if (leg.length < 7f) continue;
                int side = i % 2 == 0 ? -1 : 1;
                float along = leg.length * .5f;
                AddDoor(side, leg, along);
            }
        }

        void AddDoor(int side, Leg leg, float along)
        {
            Vector2 framePos = leg.start + leg.dir * along + leg.left * (side * (HalfWidth - .03f));
            LegBox("Marco da porta", framePos, leg.dir, 1.12f, .04f, 1.1f, 2.2f, materials.doorFrame, false);
            Vector2 doorPos = leg.start + leg.dir * along + leg.left * (side * (HalfWidth - .08f));
            LegBox("Porta da sala", doorPos, leg.dir, .96f, .04f, 1.05f, 2.1f, materials.door, false);
            Vector2 glassPos = leg.start + leg.dir * along + leg.left * (side * (HalfWidth - .108f));
            LegBox("Vidro da porta", glassPos, leg.dir, .42f, .012f, 1.62f, .52f, materials.wainscot, false);
            Vector2 handlePos = leg.start + leg.dir * (along + .32f) + leg.left * (side * (HalfWidth - .115f));
            LegBox("Maçaneta", handlePos, leg.dir, .11f, .04f, 1.04f, .035f, materials.metal, false);
        }

        void BuildHooks()
        {
            float x = -HalfWidth + .035f;
            Box("Cabideiro", new Vector3(x, 1.55f, 3.4f),
                new Vector3(.04f, .12f, 1.75f), materials.door, false);
            for (int i = 0; i < 5; i++)
            {
                float z = 2.72f + i * .34f;
                Box("Gancho", new Vector3(x + .085f, 1.55f, z),
                    new Vector3(.12f, .025f, .025f), materials.metal, false);
            }
        }

        void BuildLamps()
        {
            for (float distance = DarkStartDistance; distance < pathLength - 1.5f; distance += LampSpacing)
            {
                Vector2 point = SamplePath(distance, out Vector2 dir);
                bool alongZ = Mathf.Abs(dir.y) > .5f;
                Vector3 panelSize = alongZ ? new Vector3(.36f, .05f, 1.25f) : new Vector3(1.25f, .05f, .36f);
                var panel = Box("Luminária", new Vector3(point.x, Height - .03f, point.y),
                    panelSize, materials.panel, false);
                var lampObject = new GameObject("Luz da luminária");
                lampObject.transform.SetParent(transform, false);
                lampObject.transform.localPosition = new Vector3(point.x, Height - .25f, point.y);
                var light = lampObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(.83f, .95f, .82f);
                // Extremely weak pools: the corridor stays mostly dark.
                light.intensity = .22f;
                light.range = 4.2f;
                light.shadows = LightShadows.None;
                var lamp = new Lamp
                {
                    light = light,
                    panel = panel.GetComponent<Renderer>(),
                    intensity = light.intensity,
                    glow = new Color(.035f, .045f, .04f)
                };
                lamps.Add(lamp);
                ApplyLamp(lamp, 1f);
            }
        }

        GameObject LegBox(string name, Vector2 center, Vector2 dir, float length, float width,
            float yCenter, float height, Material material, bool solid = true)
        {
            bool alongZ = Mathf.Abs(dir.y) > .5f;
            Vector3 size = alongZ ? new Vector3(width, height, length) : new Vector3(length, height, width);
            return Box(name, new Vector3(center.x, yCenter, center.y), size, material, solid);
        }

        GameObject Box(string name, Vector3 position, Vector3 size, Material material, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (!solid)
            {
                var collider = go.GetComponent<Collider>();
                if (collider != null) { collider.enabled = false; Destroy(collider); }
            }
            return go;
        }

        Materials CreateMaterials(AtacarejoWorld world)
        {
            var template = world != null && world.Kit != null && world.Kit.parede != null
                ? world.Kit.parede.GetComponentInChildren<Renderer>()?.sharedMaterial
                : null;
            return new Materials
            {
                wall = Paint(template, new Color(.84f, .84f, .77f), .15f),
                wainscot = Paint(template, new Color(.18f, .49f, .31f), .25f),
                baseboard = Paint(template, new Color(.11f, .31f, .19f), .30f),
                ceiling = Paint(template, new Color(.80f, .80f, .75f), .10f),
                floorBase = Paint(template, new Color(.42f, .41f, .36f), .20f),
                tileA = Paint(template, new Color(.77f, .75f, .66f), .35f),
                tileB = Paint(template, new Color(.67f, .66f, .58f), .35f),
                door = Paint(template, new Color(.13f, .40f, .24f), .35f),
                doorFrame = Paint(template, new Color(.72f, .71f, .63f), .20f),
                metal = Paint(template, new Color(.65f, .68f, .69f), .65f),
                panel = Paint(template, new Color(.92f, .96f, .90f), .10f, new Color(.04f, .05f, .045f))
            };
        }

        static Material Paint(Material template, Color color, float smoothness, Color emission = default)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = template != null ? new Material(template) : new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }
    }
}
