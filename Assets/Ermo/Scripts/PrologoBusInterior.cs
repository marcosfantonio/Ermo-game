using System.Collections.Generic;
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
        private Transform keepsakesRoot;
        private readonly List<UnityEngine.Object> keepsakeOwned = new List<UnityEngine.Object>();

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

        // Epilogue keepsakes left on the seat beside seat 14: six photos of
        // the phases and the used ticket to ERMOS. Built only when the final
        // bus ride needs them, so the prologue cabin stays untouched.
        public void ShowKeepsakes(EstacaoAssets art)
        {
            if (art == null || propsRoot == null) return;
            if (keepsakesRoot == null) BuildKeepsakes(art);
            if (keepsakesRoot != null) keepsakesRoot.gameObject.SetActive(true);
        }

        private void BuildKeepsakes(EstacaoAssets art)
        {
            keepsakesRoot = new GameObject("Lembranças no banco").transform;
            keepsakesRoot.SetParent(propsRoot, false);
            var mesh = KeepsakeQuad();
            keepsakeOwned.Add(mesh);

            // The top of each print points toward the aisle (+X) so the
            // seated passenger reads them by turning to the right.
            AddKeepsake(art, mesh, "Foto — Prólogo", "foto_prologo",
                new Vector3(-.80f, 1.734f, -.33f), .125f, .156f, -5f);
            AddKeepsake(art, mesh, "Foto — Sítios", "foto_sitios",
                new Vector3(-.80f, 1.734f, -.19f), .125f, .156f, 2f);
            AddKeepsake(art, mesh, "Foto — Balneário", "foto_balneario",
                new Vector3(-.80f, 1.734f, -.05f), .125f, .156f, -3f);
            AddKeepsake(art, mesh, "Foto — Shopping", "foto_shopping",
                new Vector3(-.62f, 1.734f, -.33f), .125f, .156f, 4f);
            AddKeepsake(art, mesh, "Foto — Atacarejo", "foto_atacarejo",
                new Vector3(-.62f, 1.734f, -.19f), .125f, .156f, -3f);
            AddKeepsake(art, mesh, "Foto — Escola", "foto_escola",
                new Vector3(-.62f, 1.734f, -.05f), .125f, .156f, 5f);
            AddKeepsake(art, mesh, "Passagem usada — ERMOS", "passagem_ermos",
                new Vector3(-.945f, 1.738f, -.19f), .25f, .094f, 5f, .34f);

            // A small reading lamp lifts the prints out of the dark cabin.
            var lampObject = new GameObject("Luz das lembranças");
            lampObject.transform.SetParent(keepsakesRoot, false);
            lampObject.transform.localPosition = new Vector3(-.72f, 2.5f, -.18f);
            var lamp = lampObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, .88f, .68f);
            lamp.intensity = .55f;
            lamp.range = 2.1f;
            lamp.shadows = LightShadows.None;

            AddRearLamps(art);
        }

        private void AddKeepsake(EstacaoAssets art, Mesh mesh, string name, string resource,
            Vector3 localCenter, float width, float height, float yaw, float emission = .26f)
        {
            var texture = Resources.Load<Texture2D>("Ermo/Despertar/" + resource);
            if (texture == null)
            {
                Debug.LogWarning("Despertar: textura ausente em Resources/Ermo/Despertar/" + resource);
                return;
            }
            var material = new Material(art.Base.LitShader) { name = name };
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", .02f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Cull", 0f);
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", new Color(emission, emission, emission));
            material.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.RealtimeEmissive;
            keepsakeOwned.Add(material);

            var print = new GameObject(name);
            print.transform.SetParent(keepsakesRoot, false);
            print.transform.localPosition = localCenter;
            print.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            print.transform.localScale = new Vector3(height, 1f, width);
            print.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = print.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Mesh KeepsakeQuad()
        {
            var mesh = new Mesh { name = "Quad de lembrança" };
            mesh.vertices = new[]
            {
                new Vector3(-.5f, 0f, .5f), new Vector3(-.5f, 0f, -.5f),
                new Vector3(.5f, 0f, -.5f), new Vector3(.5f, 0f, .5f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Tail lamps stay readable from the roadside once the epilogue cuts
        // outside to watch the coach leave in the dark.
        private void AddRearLamps(EstacaoAssets art)
        {
            if (busRoot == null) return;
            var material = new Material(art.Base.LitShader) { name = "Lanterna traseira acesa" };
            material.SetColor("_BaseColor", new Color(.45f, .04f, .025f));
            material.SetFloat("_Smoothness", .2f);
            material.SetFloat("_Cull", 2f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(1f, .10f, .05f) * 3.2f);
            material.globalIlluminationFlags = UnityEngine.MaterialGlobalIlluminationFlags.RealtimeEmissive;
            keepsakeOwned.Add(material);
            for (int side = -1; side <= 1; side += 2)
                LocalBox("Lanterna traseira", propsRoot, new Vector3(side * 1.22f, 1.17f, -5.43f),
                    new Vector3(.34f, .14f, .05f), material);
        }

        private void OnDestroy()
        {
            foreach (var item in keepsakeOwned) if (item != null) Destroy(item);
            keepsakeOwned.Clear();
            FirstPersonWalker.LockCursor(false);
        }
    }
}
