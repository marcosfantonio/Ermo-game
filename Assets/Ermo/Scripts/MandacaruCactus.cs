using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Authored mandacaru (Cereus jamacaru) used sparsely through the prologue
    // and the Sítios vegetation. The PS1 model and its single atlas texture
    // live under Resources so the same instantiated cactus works in builds.
    public static class MandacaruCactus
    {
        public const string ResourcePath = "Ermo/Mandacaru/mandacaru";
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
            Material bark, Material body, Material spine, Material flower, Material fruit,
            bool shadows, bool collision)
        {
            var prefab = Load();
            if (prefab == null) return null;

            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = "Mandacaru";
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;

            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                    materials[i] = name.Contains("flor") ? flower : body;
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }

            LodProxy.AttachCactus(instance, body, shadows, 75f);

            if (collision)
            {
                var capsule = instance.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 1.6f, 0f);
                capsule.height = 3.2f;
                capsule.radius = .30f;
            }
            return instance;
        }

        private static GameObject Load()
        {
            if (loaded) return template;
            loaded = true;
            template = Resources.Load<GameObject>(ResourcePath);
            if (template == null)
                Debug.LogWarning("Mandacaru: modelo ausente em Resources/" + ResourcePath);
            return template;
        }
    }
}
