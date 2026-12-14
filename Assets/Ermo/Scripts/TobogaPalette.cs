using System.Collections.Generic;
using UnityEngine;

namespace Ermo
{
    // Single source of truth for the authored tobogã materials sampled from
    // the .blend files. Both the park models and the giant open transition
    // trough use it so the interior never drifts from the authored colors.
    public static class TobogaPalette
    {
        public static readonly Color Turquesa = new Color(0.0f, 0.5f, 0.6f);
        public static readonly Color Coral = new Color(0.9f, 0.16f, 0.12f);
        public static readonly Color Interior = new Color(0.85f, 0.92f, 0.95f);
        public static readonly Color Borda = new Color(0.95f, 0.95f, 0.97f);
        public static readonly Color Aco = new Color(0.72f, 0.74f, 0.78f);
        public static readonly Color Concreto = new Color(0.62f, 0.60f, 0.57f);
        public static readonly Color Madeira = new Color(0.42f, 0.24f, 0.10f);

        // Cross-section dimensions measured from the authored .blend tubes.
        public const float TubeOuterRadius = 1.25f;
        public const float TubeInnerRadius = 1.18f;
        public const float WaterFilmRadius = 1.12f;
        public const float WaterFilmWidth = .95f;
        public const float CenterlineOffset = 1.08f;
        public const float RiderEyeHeight = .38f;

        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => cache.Clear();

        public static Material Get(string materialName)
        {
            string key = Normalize(materialName);
            if (key == null) return null;
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
            Color color; bool tube = true; float smoothness, metallic = 0f;
            switch (key)
            {
                case "turquesa": color = Turquesa; smoothness = .75f; break;
                case "coral": color = Coral; smoothness = .75f; break;
                case "interior": color = Interior; smoothness = .88f; break;
                case "borda": color = Borda; smoothness = .70f; break;
                case "aco": color = Aco; tube = false; smoothness = .72f; metallic = 1f; break;
                case "concreto": color = Concreto; tube = false; smoothness = .15f; break;
                case "madeira": color = Madeira; tube = false; smoothness = .35f; break;
                default: return null;
            }
            var shader = Resources.Load<Shader>("Ermo/BalnearioSurface");
            if (shader == null) shader = Shader.Find("Ermo/Balneario Surface");
            var material = new Material(shader) { name = "Tobogã / " + materialName };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Cull", tube ? 0f : 2f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            cache[key] = material;
            return material;
        }

        public static Material TubeSlot(int index)
        {
            switch (((index % 4) + 4) % 4)
            {
                case 0: return Get("Tubo turquesa");
                case 1: return Get("Tubo coral");
                case 2: return Get("Tubo interior");
                default: return Get("Tubo borda");
            }
        }

        static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string lower = name.ToLowerInvariant();
            if (lower.Contains("interior")) return "interior";
            if (lower.Contains("turquesa")) return "turquesa";
            if (lower.Contains("coral")) return "coral";
            if (lower.Contains("borda")) return "borda";
            if (lower.Contains("aco") || lower.Contains("aço") || lower.Contains("steel") || lower.Contains("metal")) return "aco";
            if (lower.Contains("concreto") || lower.Contains("concrete")) return "concreto";
            if (lower.Contains("madeira") || lower.Contains("wood")) return "madeira";
            return null;
        }
    }
}
