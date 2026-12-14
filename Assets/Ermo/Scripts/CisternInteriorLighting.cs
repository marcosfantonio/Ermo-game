using UnityEngine;

namespace Ermo
{
    // Same room-lighting terms used by the houses, but the cistern room is a
    // round volume: a box would classify the whole outer dome as dark. Only
    // surfaces inside the inner shell and facing it stay in shade.
    public sealed class CisternInteriorLighting : MonoBehaviour
    {
        private Material material;
        private Bounds room;
        private Vector4 cylinder;
        private Matrix4x4 lastMatrix;

        public Bounds RoomBounds => room;

        public void Initialize(Material wall, Bounds localRoom, Vector3 center, float radius, float rimY,
            bool waterLight = false, Vector3 waterLightLocal = default(Vector3), float waterLightRadius = 0f)
        {
            if (wall == null || wall.shader == null || wall.shader.name != "Ermo/Meadow") return;
            room = localRoom;
            cylinder = new Vector4(center.x, center.z, radius, rimY);
            material = new Material(wall) { name = wall.name + " — cistern interior" };
            material.SetFloat("_ErmoInteriorEnabled", 1);
            material.SetFloat("_ErmoInteriorRoof", 0);
            material.SetInteger("_ErmoPortalCount", 0);
            material.SetVector("_ErmoInteriorCylinder", cylinder);
            material.SetVector("_ErmoInteriorMin", new Vector4(center.x, room.min.y, center.z, 0));
            material.SetVector("_ErmoInteriorMax", new Vector4(center.x, room.max.y, center.z, 0));
            if (waterLight && waterLightRadius > .001f)
            {
                material.SetVector("_ErmoWaterLight", new Vector4(waterLightLocal.x, waterLightLocal.y, waterLightLocal.z, waterLightRadius));
                material.SetColor("_ErmoWaterLightColor", new Color(.34f, .86f, .95f, 1.15f));
            }

            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] != wall) continue;
                    slots[i] = material;
                    changed = true;
                }
                if (changed) renderer.sharedMaterials = slots;
            }
            Refresh(true);
        }

        private void LateUpdate() => Refresh(false);

        private void Refresh(bool force)
        {
            if (material == null) return;
            Matrix4x4 matrix = transform.worldToLocalMatrix;
            if (!force && matrix == lastMatrix) return;
            lastMatrix = matrix;
            material.SetMatrix("_ErmoInteriorWorldToLocal", matrix);
            material.SetVector("_ErmoInteriorMin", new Vector4(cylinder.x, room.min.y, cylinder.y, 0));
            material.SetVector("_ErmoInteriorMax", new Vector4(cylinder.x, room.max.y, cylinder.y, 0));
            material.SetVector("_ErmoInteriorCylinder", cylinder);
        }

        private void OnDestroy()
        {
            if (material == null) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }
    }
}
