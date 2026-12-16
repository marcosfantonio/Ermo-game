using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ermo.Editor
{
    public static class ErmoBuild
    {
        public static void BuildAll()
        {
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/Ermo.exe");
            Build(BuildTarget.StandaloneLinux64, "Builds/Linux/Ermo.x86_64");
            Build(BuildTarget.StandaloneOSX, "Builds/macOS/Ermo.app");
        }

        static void Build(BuildTarget target, string location)
        {
            var scenes = new List<string>();
            foreach (var scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled) continue;
                if (!File.Exists(scene.path))
                {
                    Debug.LogWarning($"[ErmoBuild] Ignorando cena ausente: {scene.path}");
                    continue;
                }
                scenes.Add(scene.path);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(location));
            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = location,
                target = target,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"[ErmoBuild] {target}: {summary.result} em {summary.totalTime} ({summary.totalSize} bytes) -> {location}");
            if (summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
