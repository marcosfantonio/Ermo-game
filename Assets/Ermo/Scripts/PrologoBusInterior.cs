using UnityEngine;

namespace Ermo
{
    // Props for the imported ERMO bus. The model already carries its own
    // cabin — floor, side walls, ceiling, glass panes and the eight rows of
    // paired seats — so this class only adds what the model does not have: the
    // cabin lights and the passenger's backpack. Every prop is parented to the
    // placed coach, so the cabin works at any position and heading (the
    // prologue parks it diagonally in the 45-degree bay).
    // Onibus.obj is centred on the base, front +Z, doorway +X: the cabin floor
    // is at y = 1.284, the aisle on x = 0, the rows at z = 2.635, 1.625, 0.58,
    // -0.36, ... and the window seats at x = ±1.30. Seat 14 is the left-hand
    // window seat of the fourth row.
    public sealed class PrologoBusInterior : MonoBehaviour
    {
        public const float FloorY = 1.284f;
        public const float SeatLocalZ = -.36f;
        public const float WindowSeatLocalX = -1.30f;

        public Transform Root => busRoot;
        public Transform[] WheelPivots => wheelPivots;
        public Vector3 SeatFeet => LocalToWorld(new Vector3(WindowSeatLocalX, FloorY, SeatLocalZ));
        public Vector3 SeatEye => SeatFeet + Vector3.up * 1.12f;
        public Vector3 AisleSeat => LocalToWorld(new Vector3(0f, FloorY, SeatLocalZ));
        public Vector3 SeatPrompt => LocalToWorld(new Vector3(0f, FloorY + .6f, SeatLocalZ));
        public Vector3 StandFeet => LocalToWorld(new Vector3(0f, FloorY, 3.4f));

        private Transform busRoot;
        private Transform propsRoot;
        private Transform passengersRoot;
        private Transform[] wheelPivots;
        private GameObject backpack;

        private Vector3 LocalToWorld(Vector3 local) =>
            busRoot != null ? busRoot.TransformPoint(local) : local;

        public void Build(EstacaoAssets art, Transform coach)
        {
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;
            if (coach == null)
            {
                var frame = new GameObject("Quadro do ônibus").transform;
                frame.SetParent(transform, false);
                frame.position = PrologoWorld.BusCenter;
                frame.rotation = Quaternion.Euler(0f, PrologoWorld.BusYaw, 0f);
                coach = frame;
            }
            busRoot = coach;
            propsRoot = new GameObject("Props do interior").transform;
            propsRoot.SetParent(busRoot, false);
            BuildWheels(art);
            BuildCabinShell(art);

            // The imported cabin has no light fixtures, and its windows are
            // glass, so the interior carries its own two warm lamps.
            CabinLight(1.6f);
            CabinLight(-1.8f);

            // Backpack dropped in the aisle beside seat 14.
            Vector3 local = new Vector3(WindowSeatLocalX - .35f, FloorY + .25f, SeatLocalZ - .02f);
            backpack = LocalBox("Mochila no chão", propsRoot, local, new Vector3(.38f, .5f, .3f), art.Backpack);
            if (backpack != null)
            {
                var handle = LocalBox("Alça da mochila", backpack.transform, new Vector3(0f, .52f, 0f),
                    Vector3.one, art.BusDark);
                handle.transform.localScale = new Vector3(.06f / .38f, .14f / .5f, .24f / .3f);
                backpack.SetActive(false);
            }

            BuildQuintupleRow(art);
            BuildCabinTrim(art);
            passengersRoot = new GameObject("Passageiros").transform;
            passengersRoot.SetParent(propsRoot, false);
            PrologoPeople.BuildBusPassengers(passengersRoot, art);
        }

        public void HidePassengers()
        {
            if (passengersRoot != null) passengersRoot.gameObject.SetActive(false);
        }

        // Visible wheels on both axles: dark tire, metal rim and hub plus a
        // fixed dark wheel-arch disc on the body side. They sit just outside
        // the imported skirt, which otherwise hides the original tyre mesh.
        private void BuildWheels(EstacaoAssets art)
        {
            Material tire = art.Lit("Pneu do ônibus", new Color(.13f, .14f, .15f), null, .14f);
            Material rim = art.Lit("Aro da roda", new Color(.72f, .75f, .78f), null, .55f, .65f);
            Material hub = art.Lit("Cubo da roda", new Color(.24f, .26f, .28f), null, .45f, .5f);
            Material well = art.Lit("Caixa de roda", new Color(.03f, .035f, .04f), null, .05f);
            float[] axles = { -2.28f, 2.80f };
            wheelPivots = new Transform[4];
            int index = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int a = 0; a < axles.Length; a++)
                {
                    float z = axles[a];
                    // Dark arch painted over the body side.
                    var arch = WheelPrimitive("Caixa de roda", busRoot, well,
                        new Vector3(side * 1.695f, .54f, z), Quaternion.Euler(0f, 0f, 90f),
                        new Vector3(1.18f, .012f, 1.18f));
                    arch.transform.SetParent(busRoot, true);

                    var pivot = new GameObject((side < 0 ? "Roda esquerda " : "Roda direita ") + a)
                        .transform;
                    pivot.SetParent(busRoot, false);
                    pivot.localPosition = new Vector3(side * 1.59f, .54f, z);
                    pivot.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    WheelPrimitive("Pneu", pivot, tire, Vector3.zero, Quaternion.identity,
                        new Vector3(.98f, .18f, .98f));
                    float outerY = -side * .185f;
                    WheelPrimitive("Aro", pivot, rim, new Vector3(0f, outerY, 0f), Quaternion.identity,
                        new Vector3(.62f, .024f, .62f));
                    WheelPrimitive("Cubo", pivot, hub, new Vector3(0f, outerY + Mathf.Sign(outerY) * .025f, 0f),
                        Quaternion.identity, new Vector3(.26f, .03f, .26f));
                    wheelPivots[index++] = pivot;
                }
            }
        }

        private GameObject WheelPrimitive(string name, Transform parent, Material material,
            Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            go.transform.localScale = localScale;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        // The imported shell is single-sided: from inside it disappears. These
        // textured liner panels supply the real cabin surfaces (rubber floor,
        // plastic walls, ribbed ceiling, window frames and rear bulkhead).
        private void BuildCabinShell(EstacaoAssets art)
        {
            Material wall = PrologoBusSkin.WallMaterial ?? art.BusShell;
            Material ceiling = PrologoBusSkin.CeilingMaterial ?? art.BusCeiling;
            Material floor = PrologoBusSkin.FloorMaterial ?? art.BusFloor;
            Material trim = PrologoBusSkin.TrimMaterial ?? art.BusDark;
            const float zFront = 4.88f, zBack = -5.28f;
            float length = zFront - zBack, centreZ = (zFront + zBack) * .5f;

            // One continuous liner: floor, ceiling and both bulkheads leave no
            // open seams for the single-sided exterior shell to show through.
            LocalBox("Piso interno", propsRoot, new Vector3(0f, FloorY - .04f, centreZ),
                new Vector3(3.24f, .08f, length), floor);
            LocalBox("Forro interno", propsRoot, new Vector3(0f, 3.12f, centreZ),
                new Vector3(3.24f, .06f, length), ceiling);
            LocalBox("Parede interna traseira", propsRoot, new Vector3(0f, 2.27f, zBack + .04f),
                new Vector3(3.24f, 1.99f, .08f), wall);
            LocalBox("Parede interna dianteira", propsRoot, new Vector3(0f, 2.27f, zFront - .04f),
                new Vector3(3.24f, 1.99f, .08f), wall);

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.60f;
                if (side < 0)
                {
                    LocalBox("Painel lateral inferior", propsRoot, new Vector3(x, 1.637f, centreZ),
                        new Vector3(.08f, .706f, length), wall);
                }
                else
                {
                    // Right side leaves the doorway well open between z=3.72 and the front.
                    float end = 3.72f, lowerLen = end - zBack;
                    LocalBox("Painel lateral inferior", propsRoot,
                        new Vector3(x, 1.637f, (end + zBack) * .5f),
                        new Vector3(.08f, .706f, lowerLen), wall);
                    LocalBox("Degrau da porta", propsRoot, new Vector3(1.32f, 1.325f, 4.34f),
                        new Vector3(.62f, .07f, 1.12f), trim);
                    LocalBox("Espelho da porta", propsRoot, new Vector3(1.58f, 2.27f, 4.42f),
                        new Vector3(.06f, 1.7f, 1.0f), trim);
                }
                LocalBox("Painel superior da janela", propsRoot, new Vector3(x, 3.02f, centreZ),
                    new Vector3(.08f, .18f, length), ceiling);
                LocalBox("Peitoril da janela", propsRoot, new Vector3(side * 1.575f, 1.995f, centreZ),
                    new Vector3(.14f, .075f, length), trim);
                LocalBox("Bagaço superior da janela", propsRoot, new Vector3(side * 1.575f, 2.94f, centreZ),
                    new Vector3(.14f, .09f, length), trim);
                for (float z = -4.75f; z <= 4.25f; z += 1.0f)
                {
                    if (side > 0 && z > 3.7f) continue;
                    LocalBox("Coluna da janela", propsRoot, new Vector3(side * 1.565f, 2.47f, z),
                        new Vector3(.11f, .96f, .12f), wall);
                }
            }
            LocalBox("Luminária interna esquerda", propsRoot, new Vector3(-.42f, 3.075f, -.3f),
                new Vector3(.12f, .025f, 5.8f), art.LightStrip);
            LocalBox("Luminária interna direita", propsRoot, new Vector3(.42f, 3.075f, -.3f),
                new Vector3(.12f, .025f, 5.8f), art.LightStrip);
        }

        // Handrails, luggage racks and gathered curtains give the cabin the
        // read of a real coach from the aisle and from seat 14.
        private void BuildCabinTrim(EstacaoAssets art)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rail.name = "Corrimão do corredor";
                rail.transform.SetParent(propsRoot, false);
                rail.transform.localPosition = new Vector3(side * .74f, 2.86f, -.4f);
                rail.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                rail.transform.localScale = new Vector3(.04f, 4.2f, .04f);
                var railRenderer = rail.GetComponent<MeshRenderer>();
                railRenderer.sharedMaterial = art.Metal;
                railRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Destroy(rail.GetComponent<Collider>());

                LocalBox("Bagageiro", propsRoot, new Vector3(side * 1.28f, 2.98f, -.4f),
                    new Vector3(.42f, .045f, 8.4f), art.DarkMetal);
                for (float z = -4.4f; z <= 3.6f; z += 1.1f)
                {
                    LocalBox("Cortina", propsRoot, new Vector3(side * 1.58f, 2.32f, z),
                        new Vector3(.035f, .82f, .15f), art.BusCurtain);
                    LocalBox("Suporte do bagageiro", propsRoot, new Vector3(side * 1.34f, 2.83f, z),
                        new Vector3(.035f, .27f, .04f), art.Metal);
                }
            }
        }

        private GameObject LocalBox(string name, Transform parent, Vector3 localCenter, Vector3 size,
            Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCenter;
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Destroy(go.GetComponent<Collider>());
            return go;
        }

        // The imported bus only has rows of paired seats. A five-seat bench fills
        // the free space behind the last row; it reuses the converted seat
        // materials (same texture and UVs as the pairs) and swaps the frame for
        // the bus's own metal so the row reads exactly like the other seats.
        private void BuildQuintupleRow(EstacaoAssets art)
        {
            var template = art.Base.Template("CadeiraQuintupla");
            if (template == null)
            {
                Debug.LogWarning("Prólogo: modelo CadeiraQuintupla ausente em Resources/Ermo/Rodoviaria/Modelos.");
                return;
            }
            var bench = Instantiate(template, propsRoot, false);
            bench.name = "Fileira de cinco lugares";
            bench.hideFlags = HideFlags.None;
            bench.transform.localPosition = new Vector3(0f, FloorY, -5.05f);
            bench.transform.localRotation = Quaternion.identity;
            bench.transform.localScale = Vector3.one;
            bench.SetActive(true);

            Material seatMaterial = PrologoBusSkin.SeatMaterial != null
                ? PrologoBusSkin.SeatMaterial
                : art.BusSeat;
            foreach (var renderer in bench.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                // The template calls most of the moulded shell "metal"; on the
                // coach this bench must read as the same blue fabric as the
                // paired rows, so every seat surface gets the bus fabric.
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = seatMaterial;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
        }

        private void CabinLight(float localZ)
        {
            var lightObject = new GameObject("Luz interna do ônibus");
            lightObject.transform.SetParent(propsRoot, false);
            lightObject.transform.localPosition = new Vector3(0f, FloorY + 1.35f, localZ);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, .93f, .78f);
            light.intensity = .18f;
            light.range = 5.5f;
            light.shadows = LightShadows.None;
        }

        public void SetVisible(bool visible)
        {
            if (propsRoot != null) propsRoot.gameObject.SetActive(visible);
        }

        public void ShowBackpack()
        {
            if (backpack != null) backpack.SetActive(true);
        }

        private void OnDestroy()
        {
            FirstPersonWalker.LockCursor(false);
        }
    }
}
