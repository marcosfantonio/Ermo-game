using UnityEngine;
using UnityEngine.Rendering;

namespace Ermo
{
    // Concrete road pole shared by the prologue corridor and the Sítios roads.
    // The authored FBX (crossarm, insulators, meter boxes and conduit) lives in
    // Resources so the same pole works in player builds.
    public static class PosteConcreto
    {
        public const string ResourcePath = "Ermo/Poste/poste_concreto";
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
            Material concrete, Material metal, Material dark, bool shadows, bool collision)
        {
            var prefab = Load();
            if (prefab == null) return null;

            var instance = Object.Instantiate(prefab, parent, false);
            instance.name = "Poste";
            instance.transform.localPosition = localPosition;
            instance.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.localScale = Vector3.one * scale;

            foreach (var renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string name = materials[i] != null ? materials[i].name.ToLowerInvariant() : "";
                    if (name.Contains("concreto") || name.Contains("isolador")) materials[i] = concrete;
                    else if (name.Contains("plastico")) materials[i] = dark;
                    else if (name.Contains("metal") || name.Contains("cruzeta") || name.Contains("pino") ||
                             name.Contains("eletroduto") || name.Contains("caixa") || name.Contains("vidro"))
                        materials[i] = metal;
                    else materials[i] = concrete;
                }
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows = true;
            }

            LodProxy.AttachPole(instance, concrete, shadows, 85f);

            if (collision)
            {
                var capsule = instance.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 4.5f, 0f);
                capsule.height = 9f;
                capsule.radius = .22f;
            }
            return instance;
        }

        private static GameObject Load()
        {
            if (loaded) return template;
            loaded = true;
            template = Resources.Load<GameObject>(ResourcePath);
            if (template == null)
                Debug.LogWarning("Poste: modelo ausente em Resources/" + ResourcePath);
            return template;
        }
    }
}
