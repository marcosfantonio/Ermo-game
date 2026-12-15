using UnityEngine;

namespace Ermo
{
    // Props for the imported ERMO bus. The model already carries its own
    // cabin, seats, textures and wheels, so this class only adds the cabin
    // lights, the passenger's backpack and the seated passengers. Every prop
    // is parented to the placed coach, so the cabin works at any position and
    // heading (the prologue parks it diagonally in the 45-degree bay).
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
        public Vector3 SeatFeet => LocalToWorld(new Vector3(WindowSeatLocalX, FloorY, SeatLocalZ));
        public Vector3 SeatEye => SeatFeet + Vector3.up * 1.12f;
        public Vector3 AisleSeat => LocalToWorld(new Vector3(0f, FloorY, SeatLocalZ));
        public Vector3 SeatPrompt => LocalToWorld(new Vector3(0f, FloorY + .6f, SeatLocalZ));
        public Vector3 StandFeet => LocalToWorld(new Vector3(0f, FloorY, 3.4f));

        private Transform busRoot;
        private Transform propsRoot;
        private Transform passengersRoot;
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

            passengersRoot = new GameObject("Passageiros").transform;
            passengersRoot.SetParent(propsRoot, false);
            PrologoPeople.BuildBusPassengers(passengersRoot, art);
            PrologoPeople.BuildBusDriverInside(passengersRoot, art);
        }

        public void HidePassengers()
        {
            if (passengersRoot != null) passengersRoot.gameObject.SetActive(false);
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
