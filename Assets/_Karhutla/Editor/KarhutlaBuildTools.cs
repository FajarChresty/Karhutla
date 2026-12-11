using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Karhutla.EditorTools
{
    /// <summary>
    /// Utilitas build Non-Development untuk verifikasi playtest bebas fitur [DEBUG].
    /// </summary>
    public static class KarhutlaBuildTools
    {
        private const string ScenePath = "Assets/_Karhutla/Scenes/KarhutlaPrototype.unity";

        [MenuItem("Karhutla/Build Non-Development (Win64)")]
        public static void BuildWindowsNonDevelopment()
        {
            string buildDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "Win64_NonDev");
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "Karhutla.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None // Non-Development: Debug.isDebugBuild == false
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Karhutla] Build Non-Development berhasil: " + exePath + " (" + summary.totalSize + " bytes)");
            }
            else
            {
                Debug.LogError("[Karhutla] Build Non-Development gagal: " + summary.result + " (errors: " + summary.totalErrors + ")");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }
    }
}
