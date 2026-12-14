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
        float angle, target;
        bool opening, opened;

        public Leads Destination { get; set; } = Leads.BackToVestibule;
        public bool IsOpening => opening;
        public bool IsOpen => opened;
        public Transform Hinge => hinge;

        public string Prompt => Destination == Leads.NextPhase
            ? (opening || opened ? null : "Aperte E para entrar")
            : "Aperte E para sair";

        public bool Use()
        {
            var market = AtacarejoWorld.Instance;
            if (market == null) return false;
            if (Destination != Leads.NextPhase) return market.LoopToVestibule();
            if (opening || opened || !market.CanLeaveToNextPhase) return false;
            if (!market.OpenStaffDoor()) return false;
            if (hinge == null) { opened = true; return true; }
            BeginOpen(market);
            return true;
        }

        // Replaces the whole-door prefab mesh by a static frame plus a hinged
        // leaf, keeping the root collider that the E raycast hits.
        public void BuildHingedDoor()
        {
            var renderer = GetComponent<Renderer>();
            Material source = renderer != null ? renderer.sharedMaterial : null;
            if (renderer != null) renderer.enabled = false;
            Material frame = Tint(source, new Color(.24f, .27f, .30f));
            Material leaf = Tint(source, new Color(.27f, .31f, .35f));
            Material metal = Tint(source, new Color(.62f, .65f, .67f));

            Part("Marco superior", new Vector3(0f, 2.28f, 0f), new Vector3(.14f, .24f, 1.6f), frame);
            Part("Marco esquerdo", new Vector3(0f, 1.2f, -.74f), new Vector3(.14f, 2.16f, .12f), frame);
            Part("Marco direito", new Vector3(0f, 1.2f, .74f), new Vector3(.14f, 2.16f, .12f), frame);

            hinge = new GameObject("Dobradiça — entrada de funcionários").transform;
            hinge.SetParent(transform, false);
            hinge.localPosition = new Vector3(0f, 0f, .68f);
            Part("Folha da entrada de funcionários", new Vector3(0f, 1.08f, -.68f),
                new Vector3(.09f, 2.1f, 1.34f), leaf, hinge);
            Part("Maçaneta da entrada de funcionários", new Vector3(.07f, 1.05f, -1.18f),
                new Vector3(.04f, .035f, .12f), metal, hinge);
        }

        void BeginOpen(AtacarejoWorld market)
        {
            opening = true;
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
            return material;
        }
    }
}
