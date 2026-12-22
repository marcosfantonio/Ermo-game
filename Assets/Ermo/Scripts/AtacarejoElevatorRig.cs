using UnityEngine;

namespace Ermo
{
    // Shared geometry for every elevator in the market: the two elevators of
    // the false-exit dock and the one hidden at the back of cold room 13.
    // Local space: origin at the centre of the facade on the floor, front
    // faces -Z, the doors sit at z ~ 0.055 and the cab goes toward +Z.
    public sealed class AtacarejoElevatorRig : MonoBehaviour
    {
        public const float OpeningHalf = 1f;
        public const float FacadeDepth = .14f;
        public const float FacadeHeight = 2.8f;
        public const float HeaderBottom = 2.16f;
        public const float DoorWidth = 1f;
        public const float DoorHeight = 2.14f;
        public const float DoorSlide = 1f;
        public const float CabFront = .14f;
        public const float CabBack = 1.89f;
        public const float CabCeiling = 2.22f;
        public const float FloorTop = .02f;
        public const float DockWingWidth = .32f;
        public const float ColdRoomWingWidth = 1.15f;
        // Positive local Z runs from the facade into the cab. The special
        // elevator digs a dark shaft down through the market floor.
        public const float ShaftHalfWidth = 1.16f;
        public const float ShaftFront = 0f;
        public const float ShaftBack = 2.04f;
        public const float TunnelDepth = 104f;
        public const float FallDropDistance = TunnelDepth - .1f;
        public const float ImpactBrakeDistance = 10f;
        public const float FreeFallDistance = FallDropDistance - ImpactBrakeDistance;
        public const float FallGravity = 11.5f;

        static Mesh cube, cylinder;
        static readonly Color EmergencyEmission = new Color(2.0f, .04f, .025f);

        public float WingWidth { get; private set; }
        public Transform CabVisual { get; private set; }
        public Transform LeftDoor { get; private set; }
        public Transform RightDoor { get; private set; }
        public Vector3 LeftClosed { get; private set; }
        public Vector3 RightClosed { get; private set; }
        public Renderer Indicator { get; private set; }
        public Renderer CabinLamp { get; private set; }
        public Light CabinLight { get; private set; }
        public float CabinIntensity { get; private set; }
        public Color PanelEmission { get; private set; }
        Material panelMaterial;
        public ElevatorButton ExternalButton { get; private set; }
        public ElevatorButton InternalButton { get; private set; }
        public AtacarejoElevator Elevator { get; private set; }
        public Transform TunnelRoot { get; private set; }
        public bool HasEmergencyLighting => emergencyLights != null && emergencyLights.Length > 0;
        Light[] emergencyLights;
        float[] emergencyIntensities;
        Material emergencyLampMaterial;

        public static AtacarejoElevatorRig Build(Transform parent, Vector3 localPosition, float yaw,
            float wingWidth, AtacarejoElevator.Mode mode, AtacarejoKit kit)
        {
            var go = new GameObject(mode == AtacarejoElevator.Mode.SchoolDescent
                ? "Elevador — entrada de funcionários"
                : "Elevador da antessala");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var rig = go.AddComponent<AtacarejoElevatorRig>();
            rig.WingWidth = Mathf.Max(.05f, wingWidth);
            rig.BuildGeometry(kit, mode);
            var elevator = go.AddComponent<AtacarejoElevator>();
            rig.Elevator = elevator;
            elevator.Configure(rig, mode);
            if (rig.ExternalButton != null) rig.ExternalButton.Elevator = elevator;
            if (rig.InternalButton != null) rig.InternalButton.Elevator = elevator;
            return rig;
        }

        void BuildGeometry(AtacarejoKit kit, AtacarejoElevator.Mode mode)
        {
            if (cube == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }
            if (cylinder == null)
            {
                var temp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cylinder = temp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(temp);
            }

            Material template = kit != null && kit.parede != null
                ? kit.parede.GetComponentInChildren<Renderer>().sharedMaterial
                : null;
            var steel = Paint(template, new Color(.26f, .28f, .29f), .45f);
            var steelLight = Paint(template, new Color(.42f, .45f, .46f), .45f);
            var concreteDark = Paint(template, new Color(.24f, .26f, .26f), .20f);
            var floor = Paint(template, new Color(.29f, .31f, .30f), .25f);
            var ceiling = Paint(template, new Color(.20f, .21f, .20f), .10f);
            bool special = mode == AtacarejoElevator.Mode.SchoolDescent;
            var cabWall = special ? Paint(template, new Color(.045f, .05f, .052f), .12f) : concreteDark;
            var cabFloor = special ? Paint(template, new Color(.055f, .06f, .06f), .18f) : floor;
            var cabCeiling = special ? Paint(template, new Color(.028f, .03f, .032f), .06f) : ceiling;
            var panel = Paint(template, new Color(.86f, .90f, .78f), .15f, new Color(.70f, .78f, .56f));
            panelMaterial = panel;
            PanelEmission = new Color(.70f, .78f, .56f);
            var indicatorMaterial = Paint(template, new Color(.86f, .90f, .78f), .15f, new Color(1f, .42f, .12f));
            var signBoard = Paint(template, new Color(.10f, .12f, .13f), .25f);
            var letters = Paint(template, new Color(.95f, .93f, .88f), .2f, new Color(.95f, .93f, .88f));

            float wing = WingWidth;
            float headerHeight = FacadeHeight - HeaderBottom;

            // Static facade: the two side wings and the header close the wall
            // around the 2 m opening and hide the pocketed door leaves.
            Box(transform, "Asa esquerda do elevador",
                new Vector3(-(OpeningHalf + wing * .5f), FacadeHeight * .5f, FacadeDepth * .5f),
                new Vector3(wing, FacadeHeight, FacadeDepth), steel, true);
            Box(transform, "Asa direita do elevador",
                new Vector3(OpeningHalf + wing * .5f, FacadeHeight * .5f, FacadeDepth * .5f),
                new Vector3(wing, FacadeHeight, FacadeDepth), steel, true);
            Box(transform, "Cabeçalho do elevador",
                new Vector3(0f, HeaderBottom + headerHeight * .5f, FacadeDepth * .5f),
                new Vector3(OpeningHalf * 2f, headerHeight, FacadeDepth), steel, true);

            LeftClosed = new Vector3(-DoorWidth * .5f, FloorTop + DoorHeight * .5f, .055f);
            RightClosed = new Vector3(DoorWidth * .5f, FloorTop + DoorHeight * .5f, .055f);
            LeftDoor = Box(transform, "Porta esquerda do elevador", LeftClosed,
                new Vector3(DoorWidth, DoorHeight, .06f), steelLight, true).transform;
            RightDoor = Box(transform, "Porta direita do elevador", RightClosed,
                new Vector3(DoorWidth, DoorHeight, .06f), steelLight, true).transform;
            Box(transform, "Soleira do elevador",
                new Vector3(0f, FloorTop + .005f, .02f),
                new Vector3(OpeningHalf * 2f, .02f, .16f), steel, false);

            var indicator = Box(transform, "Indicador do elevador",
                new Vector3(0f, 2.27f, -.015f), new Vector3(.48f, .09f, .03f), indicatorMaterial, false);
            Indicator = indicator.GetComponent<Renderer>();
            BuildSign(transform, "TÉRREO", new Vector3(0f, 2.55f, -.0125f), 1.05f, signBoard, letters);

            float panelX = 1f + Mathf.Min(wing * .5f, .35f);
            Box(transform, "Painel externo do elevador",
                new Vector3(panelX, 1.3f, -.035f), new Vector3(.18f, .34f, .07f), steelLight, false);
            Box(transform, "Luz do botão externo",
                new Vector3(panelX, 1.32f, -.075f), new Vector3(.075f, .09f, .02f), panel, false);
            var externalCollider = ColliderBox(transform, "Botão externo do elevador",
                new Vector3(panelX, 1.3f, -.06f), new Vector3(.55f, .75f, .55f));
            ExternalButton = externalCollider.AddComponent<ElevatorButton>();
            ExternalButton.Inside = false;

            var cab = new GameObject("Cabine do elevador").transform;
            cab.SetParent(transform, false);
            CabVisual = cab;

            Box(cab, "Piso do elevador",
                new Vector3(0f, FloorTop - .053f, .97f), new Vector3(2.2f, .10f, 1.94f), cabFloor, true);
            Box(cab, "Lateral esquerda do elevador",
                new Vector3(-1.05f, 1.16f, 1.04f), new Vector3(.10f, 2.32f, 1.80f), cabWall, true);
            Box(cab, "Lateral direita do elevador",
                new Vector3(1.05f, 1.16f, 1.04f), new Vector3(.10f, 2.32f, 1.80f), cabWall, true);
            Box(cab, "Fundo do elevador",
                new Vector3(0f, 1.16f, 1.94f), new Vector3(2.20f, 2.32f, .10f), cabWall, true);
            Box(cab, "Forro do elevador",
                new Vector3(0f, 2.27f, 1.04f), new Vector3(2.20f, .10f, 1.80f), cabCeiling, true);

            // Internal panel on the right side wall, never on the doors or the
            // back wall: a tall plate with eight round buttons in two columns
            // of four sticking out into the cab, so the view stays clear after
            // pressing E.
            const float sideX = .975f, sideFaceX = .95f, panelY = 1.25f, panelZ = 1.02f;
            Box(cab, "Painel interno do elevador",
                new Vector3(sideX, panelY, panelZ), new Vector3(.05f, .70f, .36f), steelLight, false);
            float[] roundY = { -.24f, -.08f, .08f, .24f };
            float[] roundZ = { -.075f, .075f };
            int round = 0;
            foreach (float oy in roundY)
            foreach (float oz in roundZ)
            {
                Cylinder(cab, "Botão redondo " + (++round),
                    new Vector3(sideFaceX - .02f, panelY + oy, panelZ + oz), .034f, .04f, panel);
            }
            var internalCollider = ColliderBox(cab, "Botão interno do elevador",
                new Vector3(sideFaceX, panelY, panelZ), new Vector3(.55f, .95f, .60f));
            InternalButton = internalCollider.AddComponent<ElevatorButton>();
            InternalButton.Inside = true;

            var cabinLamp = Box(cab, "Luminária do elevador",
                new Vector3(0f, 2.212f, 1.02f), new Vector3(.68f, .025f, .26f), panel, false);
            CabinLamp = cabinLamp.GetComponent<Renderer>();

            var lightObject = new GameObject("Luz interna do elevador");
            lightObject.transform.SetParent(cab, false);
            lightObject.transform.localPosition = new Vector3(0f, 2.06f, 1.02f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(.62f, .72f, .66f);
            light.intensity = special ? 1.55f : .8f;
            light.range = special ? 3.4f : 3.2f;
            light.shadows = LightShadows.None;
            CabinLight = light;
            CabinIntensity = light.intensity;

            if (special)
            {
                BuildSpecialShaft(template);
                BuildEmergencyLighting(cab, template);
            }
        }

        void BuildSpecialShaft(Material template)
        {
            var shaft = new GameObject("Túnel escuro do elevador").transform;
            shaft.SetParent(transform, false);
            TunnelRoot = shaft;
            var wallMaterial = Paint(template, new Color(.023f, .025f, .027f), .06f);
            var ribMaterial = Paint(template, new Color(.05f, .047f, .046f), .16f);
            const float wall = .16f;
            // Stop the shaft walls just below the floor slab's underside: a
            // face flush with y = 0 would z-fight against the replacement
            // floor slabs around the hole.
            const float wallTop = -.09f;
            float h = TunnelDepth;
            float height = TunnelDepth + wallTop;
            float cy = (wallTop - TunnelDepth) * .5f;
            float innerW = ShaftHalfWidth * 2f;
            float innerD = ShaftBack - ShaftFront;
            float cz = (ShaftFront + ShaftBack) * .5f;

            Box(shaft, "Parede esquerda do túnel",
                new Vector3(-(ShaftHalfWidth + wall * .5f), cy, cz),
                new Vector3(wall, height, innerD + wall * 2f), wallMaterial, false);
            Box(shaft, "Parede direita do túnel",
                new Vector3(ShaftHalfWidth + wall * .5f, cy, cz),
                new Vector3(wall, height, innerD + wall * 2f), wallMaterial, false);
            Box(shaft, "Parede da frente do túnel",
                new Vector3(0f, cy, ShaftFront - wall * .5f),
                new Vector3(innerW + wall * 2f, height, wall), wallMaterial, false);
            Box(shaft, "Parede do fundo do túnel",
                new Vector3(0f, cy, ShaftBack + wall * .5f),
                new Vector3(innerW + wall * 2f, height, wall), wallMaterial, false);
            Box(shaft, "Fundo do túnel",
                new Vector3(0f, -TunnelDepth - .1f, cz),
                new Vector3(innerW + wall * 2f, .2f, innerD + wall * 2f), wallMaterial, false);

            // Concrete rings every few metres give the dark shaft a readable
            // sense of speed while the cab drops past them.
            const float ribStep = 4f, ribHeight = .12f, ribDepth = .04f;
            for (float y = -2f; y > -h + 1f; y -= ribStep)
            {
                Box(shaft, "Anel esquerdo do túnel",
                    new Vector3(-ShaftHalfWidth + ribDepth * .5f, y, cz),
                    new Vector3(ribDepth, ribHeight, innerD), ribMaterial, false);
                Box(shaft, "Anel direito do túnel",
                    new Vector3(ShaftHalfWidth - ribDepth * .5f, y, cz),
                    new Vector3(ribDepth, ribHeight, innerD), ribMaterial, false);
                Box(shaft, "Anel frontal do túnel",
                    new Vector3(0f, y, ShaftFront + ribDepth * .5f),
                    new Vector3(innerW, ribHeight, ribDepth), ribMaterial, false);
                Box(shaft, "Anel dos fundos do túnel",
                    new Vector3(0f, y, ShaftBack - ribDepth * .5f),
                    new Vector3(innerW, ribHeight, ribDepth), ribMaterial, false);
            }
        }

        void BuildEmergencyLighting(Transform cab, Material template)
        {
            emergencyLampMaterial = Paint(template, new Color(.22f, .025f, .025f), .20f, Color.black);
            Box(cab, "Luminária de emergência esquerda",
                new Vector3(-.985f, 2.02f, .58f), new Vector3(.045f, .12f, .28f), emergencyLampMaterial, false);
            Box(cab, "Luminária de emergência direita",
                new Vector3(.985f, 2.02f, 1.46f), new Vector3(.045f, .12f, .28f), emergencyLampMaterial, false);

            emergencyLights = new Light[2];
            emergencyIntensities = new[] { 3.40f, 3.00f };
            emergencyLights[0] = EmergencyLight(cab, new Vector3(-.72f, 1.98f, .62f), 3.40f, 4.6f);
            emergencyLights[1] = EmergencyLight(cab, new Vector3(.72f, 1.98f, 1.42f), 3.00f, 4.2f);
            SetEmergencyLighting(false, 0f);
        }

        static Light EmergencyLight(Transform parent, Vector3 position, float intensity, float range)
        {
            var go = new GameObject("Luz de emergência vermelha");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .055f, .035f);
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        public void SetEmergencyLighting(bool on, float level = 1f)
        {
            if (emergencyLights != null)
            {
                for (int i = 0; i < emergencyLights.Length; i++)
                {
                    var light = emergencyLights[i];
                    if (light == null) continue;
                    light.enabled = on;
                    light.intensity = on ? emergencyIntensities[i] * Mathf.Clamp01(level) : 0f;
                }
            }
            if (emergencyLampMaterial == null) return;
            if (on)
            {
                emergencyLampMaterial.EnableKeyword("_EMISSION");
                emergencyLampMaterial.SetColor("_EmissionColor", EmergencyEmission * Mathf.Clamp01(level));
            }
            else
            {
                emergencyLampMaterial.SetColor("_EmissionColor", Color.black);
                emergencyLampMaterial.DisableKeyword("_EMISSION");
            }
        }

        public void SetPanelEmission(Color color)
        {
            if (panelMaterial == null) return;
            panelMaterial.SetColor("_EmissionColor", color);
        }

        public void RestorePanelEmission() => SetPanelEmission(PanelEmission);

        static void BuildSign(Transform parent, string text, Vector3 position, float width,
            Material board, Material inkPaint)
        {
            Mesh mesh = ArialSign.Build(text, width);
            Material labelMaterial = inkPaint;
            float height;
            if (mesh != null)
            {
                height = mesh.bounds.size.y + .12f;
                labelMaterial = ArialSign.Ink(inkPaint);
            }
            else
            {
                int columns = PixelLetters.Columns(text);
                float pixel = width / Mathf.Max(1, columns);
                mesh = PixelLetters.Build(text, pixel);
                height = PixelLetters.Rows * pixel + .12f;
            }
            Box(parent, "Placa " + text, position, new Vector3(width + .16f, height, .025f), board, false);
            var label = new GameObject("Letreiro " + text);
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position + new Vector3(0f, 0f, -.0175f);
            label.transform.localRotation = Quaternion.identity;
            label.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = label.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = labelMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material Paint(Material template, Color color, float smoothness, Color emission = default)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = template != null ? new Material(template) : new Material(shader);
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_MainTex", null);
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

        static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale,
            Material material, bool collider)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        static GameObject Cylinder(Transform parent, string name, Vector3 position,
            float radius, float depth, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            // Unity's cylinder runs along Y; turn it to stick out of the cab's
            // right wall, toward -X.
            go.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            go.transform.localScale = new Vector3(radius * 2f, depth * .5f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = cylinder;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static GameObject ColliderBox(Transform parent, string name, Vector3 position, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.identity;
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return go;
        }
    }
}
