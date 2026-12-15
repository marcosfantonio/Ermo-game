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

            // The FBX importer stores its axis conversion (a 270° X rotation)
            // on the model root when the file has a single mesh. Yaw and scale
            // therefore live on a wrapper, so the imported rotation is kept and
            // the tree stays upright instead of lying flat on the ground.
            var root = new GameObject("Algaroba");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPosition;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            var instance = Object.Instantiate(prefab, root.transform, false);
            instance.name = "Modelo";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localScale = Vector3.one;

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
                var capsule = root.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 1.5f, 0f);
                capsule.height = 3f;
                capsule.radius = .28f;
            }
            return root;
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
