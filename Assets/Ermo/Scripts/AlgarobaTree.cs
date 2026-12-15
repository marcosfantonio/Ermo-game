using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Shared authored algaroba (mesquite) used by the prologue and Sítios
    // trees. The FBX lives under Resources so the same instantiated tree works
    // in player builds. Its flat bark/leaf colours are applied by material name.
    public static class AlgarobaTree
    {
        public const string ResourcePath = "Ermo/Algaroba/algaroba_texturizada";
        private static GameObject template;
        private static bool loaded;

        public static bool Available
        {
            get
            {
                Load();
                return template != null;
            }
        }

        public static GameObject Create(Transform parent, Vector3 localPosition, float scale, float yaw,
            Material bark, Material leaf, Material pod, bool shadows, bool collision)
        {
            var prefab = Load();
            if (prefab == null) return null;

            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = "Algaroba";
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;

            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                    if (name.Contains("casca")) materials[i] = bark;
                    else if (name.Contains("folha")) materials[i] = leaf;
                    else if (name.Contains("vagem")) materials[i] = pod;
                    else if (materials.Length == 3)
                        materials[i] = i == 0 ? bark : (i == 1 ? leaf : pod);
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }

            LodProxy.AttachTree(instance, bark, leaf, shadows, 320f);

            if (collision)
            {
                var capsule = instance.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 1.5f, 0f);
                capsule.height = 3f;
                capsule.radius = .28f;
            }
            return instance;
        }

        private static GameObject Load()
        {
            if (loaded) return template;
            loaded = true;
            template = Resources.Load<GameObject>(ResourcePath);
            if (template == null)
                Debug.LogWarning("Algaroba: modelo ausente em Resources/" + ResourcePath);
            return template;
        }
    }
}
