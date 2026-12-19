using UnityEngine;

namespace Ermo
{
    public sealed class ChunkMeshes : MonoBehaviour
    {
        private Texture2D drivewayMask;

        public void SetDrivewayMask(Texture2D mask)
        {
            drivewayMask = mask;
        }

        private void OnDestroy()
        {
            if (drivewayMask != null)
            {
                if (Application.isPlaying) Destroy(drivewayMask);
                else DestroyImmediate(drivewayMask);
                drivewayMask = null;
            }
            foreach (var filter in GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || (mesh.name != "Meadow terrain" && mesh.name != "Pitched roof"
                    && !mesh.name.StartsWith("Water tower ") && !mesh.name.StartsWith("Cistern ") && !mesh.name.StartsWith("Ermo "))) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
        }
    }
}
