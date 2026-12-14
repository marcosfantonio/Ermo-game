using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // The staff door at the back of the meat locker opens into a school
    // corridor built right behind it, in the same space as the market. The
    // player sees the closed green door from the locker, can walk back to the
    // Atacarejo freely, or move forward: the green door opens on approach and,
    // after a stretch of walking, the lights go out and the preloaded Escola
    // wakes the player. The market stays active until the dark handoff.
    public sealed class AtacarejoCorridor : MonoBehaviour
    {
        public const float Width = 3.2f;
        public const float Height = 3.0f;
        public const float Length = AtacarejoLayout.CorridorLength;
        public const float BlackoutDistance = 20f;
        const float GreenDoorZ = 2f;
        const float GreenDoorHalfWidth = .6f;
        const float GreenDoorHeight = 2.16f;
        const float GreenDoorOpenAngle = 105f;
        const float GreenDoorOpenSpeed = 150f;
        const float PortalZ = .16f;
        const float CorridorStartZ = .1f;
        const float PortalHalfWidth = .8f;
        const float PortalHeight = 2.4f;
        const float LampStart = 1f;
        const float LampSpacing = 4.5f;
        const float LampStagger = .07f;
        const float LampFade = .2f;
        const float HalfWidth = Width * .5f;
        const float WainscotHeight = 1f;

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
        bool loadFinished;
        bool blackoutStarted;
        bool activated;
        bool inside;
        Vector3 layoutAnchor;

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
            Vector3 local = transform.InverseTransformPoint(walker.transform.position);
            bool nowInside = local.z > .25f && local.z < Length;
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
            if (local.z < BlackoutDistance) return;
            blackoutStarted = true;
            StartCoroutine(BlackoutRoutine());
        }

        bool greenDoorOpened;

        IEnumerator BlackoutRoutine()
        {
            float maxDelay = lamps.Count > 0 ? (lamps.Count - 1) * LampStagger : 0f;
            float clock = 0f;
            while (clock < maxDelay + LampFade)
            {
                clock += Time.deltaTime;
                for (int i = 0; i < lamps.Count; i++)
                {
                    float delay = (lamps.Count - 1 - i) * LampStagger;
                    float progress = Mathf.Clamp01((clock - delay) / LampFade);
                    ApplyLamp(lamps[i], 1f - progress);
                }
                yield return null;
            }
            foreach (var lamp in lamps) ApplyLamp(lamp, 0f);

            while (!loadFinished) yield return null;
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

        // ---- Building ----------------------------------------------------

        void BuildCorridor()
        {
            // Everything starts at the market wall's east face so the school
            // walls never poke through the locker/cold room walls.
            float startZ = CorridorStartZ;
            float endZ = Length + .12f;
            float span = endZ - startZ;
            float centerZ = (startZ + endZ) * .5f;

            // Floor sits 2 cm above the market slab so both never z-fight at
            // the doorway; the character controller steps that tiny lip.
            Box("Piso", new Vector3(0f, -.03f, centerZ), new Vector3(Width + .24f, .1f, span), materials.floorBase);
            Box("Forro", new Vector3(0f, Height + .05f, centerZ), new Vector3(Width + .24f, .1f, span), materials.ceiling);
            Box("Parede do fundo", new Vector3(0f, Height * .5f, Length + .12f), new Vector3(Width + .24f, Height, .24f), materials.wall);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (HalfWidth + .06f);
                Box("Azulejo inferior", new Vector3(x, WainscotHeight * .5f, centerZ),
                    new Vector3(.12f, WainscotHeight, span), materials.wainscot);
                Box("Parede superior", new Vector3(x, (Height + WainscotHeight) * .5f, centerZ),
                    new Vector3(.12f, Height - WainscotHeight, span), materials.wall);
                Box("Rodapé", new Vector3(side * (HalfWidth - .015f), .07f, centerZ),
                    new Vector3(.03f, .14f, span), materials.baseboard, false);
            }

            BuildPortalWall();
            BuildFloorTiles();
            BuildDoors();
            BuildGreenDoor();
            BuildHooks();
            BuildLamps();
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
            int rows = Mathf.CeilToInt((Length - CorridorStartZ) / tileLength);
            for (int row = 0; row < rows; row++)
            {
                float z0 = CorridorStartZ + row * tileLength;
                float z1 = Mathf.Min(Length, z0 + tileLength);
                float z = (z0 + z1) * .5f;
                float depth = Mathf.Max(.1f, z1 - z0 - .02f);
                for (int col = 0; col < 2; col++)
                {
                    float x = col == 0 ? -tileWidth * .5f : tileWidth * .5f;
                    Material tile = (row + col) % 2 == 0 ? materials.tileA : materials.tileB;
                    Box("Ladrilho", new Vector3(x, .021f, z), new Vector3(tileWidth - .02f, .002f, depth), tile, false);
                }
            }
        }

        void BuildDoors()
        {
            for (float z = 6.5f; z < Length - 2f; z += 8f)
            {
                AddDoor(-1, z + 1.7f);
                AddDoor(1, z);
            }
        }

        void AddDoor(int side, float z)
        {
            float face = side * HalfWidth;
            Box("Marco da porta", new Vector3(face - side * .03f, 1.1f, z),
                new Vector3(.04f, 2.2f, 1.12f), materials.doorFrame, false);
            Box("Porta da sala", new Vector3(face - side * .08f, 1.05f, z),
                new Vector3(.04f, 2.1f, .96f), materials.door, false);
            Box("Vidro da porta", new Vector3(face - side * .108f, 1.62f, z),
                new Vector3(.012f, .52f, .42f), materials.wainscot, false);
            Box("Maçaneta", new Vector3(face - side * .115f, 1.04f, z + .32f),
                new Vector3(.04f, .035f, .11f), materials.metal, false);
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
            for (float z = LampStart; z < Length - 1f; z += LampSpacing)
            {
                var panel = Box("Luminária", new Vector3(0f, Height - .03f, z),
                    new Vector3(.36f, .05f, 1.25f), materials.panel, false);
                var lampObject = new GameObject("Luz da luminária");
                lampObject.transform.SetParent(transform, false);
                lampObject.transform.localPosition = new Vector3(0f, Height - .25f, z);
                var light = lampObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = new Color(.83f, .95f, .82f);
                light.intensity = 6f;
                light.range = 9.5f;
                light.shadows = LightShadows.None;
                var lamp = new Lamp
                {
                    light = light,
                    panel = panel.GetComponent<Renderer>(),
                    intensity = light.intensity,
                    glow = new Color(.86f, 1.04f, .84f)
                };
                lamps.Add(lamp);
                ApplyLamp(lamp, 1f);
            }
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
                panel = Paint(template, new Color(.92f, .96f, .90f), .10f, new Color(.86f, 1.04f, .84f))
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
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }
    }
}
