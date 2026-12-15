using UnityEngine;

namespace Ermo
{
    // A door that looks like a way out of the market. Added by AtacarejoBuilder.
    //   BackToVestibule: the "SAÍDA" at the end of the lit row. A trap: the
    //                    screen goes dark and the player is back at the arrival.
    //   NextPhase:       the staff entrance at the back of the meat locker,
    //                    behind cold room 13. The only real way out. Its leaf
    //                    is hinged and swings away from the player before the
    //                    corridor to the next phase takes over.
    public sealed class AtacarejoExitDoor : MonoBehaviour
    {
        public enum Leads { BackToVestibule, NextPhase }

        const float OpenAngle = 100f;
        const float OpenSpeed = 140f;

        Transform hinge;
        GameObject exteriorCover;
        float angle, target;
        bool opening, opened;

        public Leads Destination { get; set; } = Leads.BackToVestibule;
        public bool IsOpening => opening;
        public bool IsOpen => opened;
        public Transform Hinge => hinge;
        public Vector3 LayoutPosition { get; set; }
        public ColdDoor RoomDoor { get; set; }
        public void SetExteriorCover(GameObject cover) => exteriorCover = cover;

        public string Prompt => opening || opened
            ? null
            : (Destination == Leads.NextPhase ? "Aperte E para entrar" : "Aperte E para sair");

        public bool Use()
        {
            var market = AtacarejoWorld.Instance;
            if (market == null) return false;
            if (Destination != Leads.NextPhase)
            {
                if (opening || opened || market.Looping || market.Departing || PhaseTransition.Busy) return false;
                if (hinge == null) return market.LoopToVestibule();
                BeginOpen(market);
                return true;
            }
            if (opening || opened || !market.CanLeaveToNextPhase) return false;
            // The staff door is one-way: only usable from inside room 13,
            // never through the back covered by the store-side wall.
            if (transform.InverseTransformPoint(market.PlayerPosition).x <.05f) return false;
            if (!market.OpenStaffDoor(LayoutPosition)) return false;
            if (RoomDoor != null) RoomDoor.CloseAndLock();
            if (hinge == null) { opened = true; return true; }
            BeginOpen(market);
            return true;
        }

        // Replaces the whole-door prefab mesh by a static frame plus a hinged
        // leaf, keeping the root collider that the E raycast hits.
        public void BuildHingedDoor(float width = 1.6f)
        {
            var renderer = GetComponent<Renderer>();
            Material source = renderer != null ? renderer.sharedMaterial : null;
            if (renderer != null) renderer.enabled = false;
            Material frame = Tint(source, new Color(.24f, .27f, .30f));
            Material leaf = Tint(source, new Color(.27f, .31f, .35f));
            Material metal = Tint(source, new Color(.62f, .65f, .67f));

            float half = width * .5f;
            float leafWidth = width - .26f;
            float hingeZ = half - .12f;
            Part("Marco superior", new Vector3(0f, 2.28f, 0f), new Vector3(.14f, .24f, width), frame);
            Part("Marco esquerdo", new Vector3(0f, 1.2f, -(half - .06f)), new Vector3(.14f, 2.16f, .12f), frame);
            Part("Marco direito", new Vector3(0f, 1.2f, half - .06f), new Vector3(.14f, 2.16f, .12f), frame);

            hinge = new GameObject(Destination == Leads.NextPhase
                ? "Dobradiça — entrada de funcionários"
                : "Dobradiça — saída").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(0f, 0f, hingeZ);
            Part(Destination == Leads.NextPhase ? "Folha da entrada de funcionários" : "Folha da saída",
                new Vector3(0f, 1.08f, -hingeZ), new Vector3(.09f, 2.1f, leafWidth), leaf, hinge);
            Part("Maçaneta", new Vector3(.07f, 1.05f, -width + .42f),
                new Vector3(.04f, .035f, .12f), metal, hinge);
        }

        void BeginOpen(AtacarejoWorld market)
        {
            opening = true;
            if (exteriorCover != null) exteriorCover.SetActive(false);
            var blocker = GetComponent<Collider>();
            if (blocker != null) blocker.enabled = false;
            Vector3 local = hinge.InverseTransformPoint(market.PlayerPosition);
            target = local.x >= 0f ? OpenAngle : -OpenAngle;
            market.Sound.PlayDoor("door_open", .9f);
        }

        void Update()
        {
            if (!opening || hinge == null) return;
            angle = Mathf.MoveTowards(angle, target, OpenSpeed * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
            if (!Mathf.Approximately(angle, target)) return;
            opening = false;
            opened = true;
        }

        GameObject Part(string name, Vector3 position, Vector3 scale, Material material, Transform parent = null)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) { collider.enabled = false; Destroy(collider); }
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Material Tint(Material source, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = source != null ? new Material(source) : new Material(shader);
            material.SetColor("_BaseColor", color);
            material.SetColor("_Color", color);
            material.enableInstancing = true;
            return material;
        }
    }
}
