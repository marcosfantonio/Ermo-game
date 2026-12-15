using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ermo
{
    public enum GraphicsPreset { Baixo, Medio, Ermos }

    // Three graphics presets. "Ermos" is the authored experience and the
    // default; "Baixo" and "Médio" only reduce scene-heavy effects. The
    // Cyber-shot capture (resolution, cadence, optics, exposure, white
    // balance and handheld motion) is never touched here.
    public static class GraphicsPresets
    {
        const string PrefKey = "ermo.graphics.preset";
        public const int TargetFrameRate = 30;

        public static GraphicsPreset Current { get; private set; } = GraphicsPreset.Ermos;
        public static float LodDistanceScale =>
            Current == GraphicsPreset.Baixo ? .55f : Current == GraphicsPreset.Medio ? .8f : 1f;

        // Raised after a preset is applied so live scenes can refresh their
        // own WorldSettings (view distance, chunk budget and dressing).
        public static event Action Changed;

        private sealed class Baseline
        {
            public readonly int viewDistance, chunksPerFrame;
            public readonly float treeDensity, fenceDensity;
            public Baseline(WorldSettings settings)
            {
                viewDistance = settings.viewDistance;
                chunksPerFrame = settings.chunksPerFrame;
                treeDensity = settings.treeDensity;
                fenceDensity = settings.fenceDensity;
            }
        }

        // The authored values of each runtime WorldSettings clone, captured the
        // first time a preset is applied so "Ermos" can always be restored.
        static readonly Dictionary<WorldSettings, Baseline> baselines = new Dictionary<WorldSettings, Baseline>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            baselines.Clear();
            Changed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            Load();
            ApplyPipeline();
        }

        public static void Load()
        {
            int stored = PlayerPrefs.GetInt(PrefKey, (int)GraphicsPreset.Ermos);
            if (!Enum.IsDefined(typeof(GraphicsPreset), stored)) stored = (int)GraphicsPreset.Ermos;
            Current = (GraphicsPreset)stored;
        }

        public static void Set(GraphicsPreset preset)
        {
            bool changed = Current != preset;
            Current = preset;
            PlayerPrefs.SetInt(PrefKey, (int)preset);
            PlayerPrefs.Save();
            ApplyPipeline();
            if (changed) Changed?.Invoke();
        }

        public static string Label(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Baixo: return "Baixo";
                case GraphicsPreset.Medio: return "Médio";
                default: return "Ermos (experiência original)";
            }
        }

        public static string Description(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Baixo:
                    return "Sombras curtas, sem oclusão ambiente e menos cenário. A câmera antiga continua igual.";
                case GraphicsPreset.Medio:
                    return "Menos alcance e densidade, sombras equilibradas. A câmera antiga continua igual.";
                default:
                    return "O visual e o alcance originais do jogo.";
            }
        }

        // Applies the engine-side part: quality level, URP asset tuning and
        // the 30 fps engine limit that matches the 29.97 fps capture.
        public static void ApplyPipeline()
        {
            Application.targetFrameRate = TargetFrameRate;

            // 0 = Mobile pipeline, 1 = PC pipeline in this project.
            int level = Current == GraphicsPreset.Baixo ? 0 : 1;
            level = Mathf.Clamp(level, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            if (QualitySettings.GetQualityLevel() != level) QualitySettings.SetQualityLevel(level, true);
            // Set after the level: a quality level carries its own vsync value.
            QualitySettings.vSyncCount = 0;

            // Tune the asset that belongs to the requested level rather than
            // whatever is current this frame (a quality change can apply on the
            // next frame, which would tune the wrong pipeline).
            UniversalRenderPipelineAsset pipeline = null;
            if (level < QualitySettings.names.Length)
                pipeline = QualitySettings.GetRenderPipelineAssetAt(level) as UniversalRenderPipelineAsset;
            if (pipeline == null)
                pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline != null) Tune(pipeline);
        }

        static void Tune(UniversalRenderPipelineAsset pipeline)
        {
            bool low = Current == GraphicsPreset.Baixo;
            bool original = Current == GraphicsPreset.Ermos;

            pipeline.shadowDistance = low ? 35f : original ? 140f : 80f;
            pipeline.shadowCascadeCount = low ? 1 : original ? 4 : 2;
            pipeline.mainLightShadowmapResolution = original ? 2048 : 1024;
            // Soft shadows are authored per pipeline asset (the Mobile asset
            // used by "Baixo" already has them off). The public URP property
            // is read-only, so Médio keeps them with a shorter, cheaper setup.
            pipeline.renderScale = low ? .75f : original ? 1f : .9f;
            pipeline.msaaSampleCount = 1;
            pipeline.supportsHDR = !low;
            pipeline.supportsCameraOpaqueTexture = original;
            SetFeature(pipeline, "ScreenSpaceAmbientOcclusion", original);
        }

        static void SetFeature(UniversalRenderPipelineAsset pipeline, string featureName, bool active)
        {
            var renderers = pipeline.rendererDataList;
            for (int i = 0; i < renderers.Length; i++)
            {
                var data = renderers[i];
                if (data == null) continue;
                foreach (var feature in data.rendererFeatures)
                {
                    if (feature == null || feature.GetType().Name != featureName) continue;
                    feature.SetActive(active);
                }
            }
        }

        // Applies the world-side part of a preset to one runtime settings clone.
        // Call before ProceduralWorld.Initialize and again whenever the preset
        // changes while a phase is already running.
        public static void Apply(WorldSettings settings)
        {
            if (settings == null) return;
            if (!baselines.TryGetValue(settings, out var baseline))
            {
                baseline = new Baseline(settings);
                baselines[settings] = baseline;
            }

            switch (Current)
            {
                case GraphicsPreset.Baixo:
                    settings.viewDistance = Mathf.Clamp(Mathf.Min(baseline.viewDistance, 4), 2, 12);
                    settings.chunksPerFrame = 1;
                    settings.treeDensity = Mathf.Min(baseline.treeDensity, .3f);
                    settings.fenceDensity = Mathf.Min(baseline.fenceDensity, .35f);
                    break;
                case GraphicsPreset.Medio:
                    settings.viewDistance = Mathf.Clamp(Mathf.Min(baseline.viewDistance, 6), 2, 12);
                    settings.chunksPerFrame = 2;
                    settings.treeDensity = Mathf.Min(baseline.treeDensity, .5f);
                    settings.fenceDensity = Mathf.Min(baseline.fenceDensity, .6f);
                    break;
                default:
                    settings.viewDistance = baseline.viewDistance;
                    settings.chunksPerFrame = baseline.chunksPerFrame;
                    settings.treeDensity = baseline.treeDensity;
                    settings.fenceDensity = baseline.fenceDensity;
                    break;
            }
        }

        public static void Forget(WorldSettings settings)
        {
            if (settings != null) baselines.Remove(settings);
        }
    }
}
