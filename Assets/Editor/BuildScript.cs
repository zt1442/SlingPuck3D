using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlingPuck.Editor
{
    /// <summary>
    /// WebGL build. Run from the command line (use run-unity.sh — it tolerates
    /// the 5-minute screenshot cron holding the project lock):
    ///   ./run-unity.sh -batchmode -nographics -executeMethod SlingPuck.Editor.BuildScript.BuildWebGL -quit
    /// Output: ~/workspace/unity-games/SlingPuck3D-Build/WebGL
    /// </summary>
    public static class BuildScript
    {
        public static void BuildWebGL()
        {
            // Release settings per ARCHITECTURE.md §13: Brotli compression
            // (smallest) + Decompression Fallback ON, so the build also loads
            // from a plain static server that does not send
            // Content-Encoding: br (e.g. python -m http.server). Set here
            // (not by hand-editing ProjectSettings.asset) so every build
            // carries them. Verified 2026-12-09: the project previously had
            // Gzip + fallback OFF.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;

            var scenes = new[] { "Assets/Scenes/Game.unity" };
            string outputPath = System.Environment.GetEnvironmentVariable("HOME")
                + "/workspace/unity-games/SlingPuck3D-Build/WebGL";

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None,
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"SlingPuck WebGL build result: {report.summary.result} " +
                      $"({report.summary.totalSize / 1024 / 1024} MB, " +
                      $"{report.summary.totalTime.TotalSeconds:F1}s)");
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("SlingPuck WebGL build FAILED.");
                EditorApplication.Exit(1);
            }
        }
    }
}
