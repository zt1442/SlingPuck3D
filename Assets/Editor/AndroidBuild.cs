using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SlingPuck.Editor
{
    /// <summary>
    /// Android APK build (Harry request 2026-12-13). Run via run-unity.sh:
    ///   ./run-unity.sh -batchmode -executeMethod SlingPuck.Editor.AndroidBuild.Configure -quit
    ///   ./run-unity.sh -batchmode -executeMethod SlingPuck.Editor.AndroidBuild.BuildApk -quit
    ///   ./run-unity.sh -batchmode -executeMethod SlingPuck.Editor.AndroidBuild.ExportProject -quit
    /// Configure sets version/package/orientation and adds the menu version
    /// label (idempotent). BuildApk produces a debug-signed sideloadable APK.
    /// ExportProject exports the Gradle project for the manual offline
    /// Gradle fallback used by Foosball/DeliveryLife in this VM.
    /// </summary>
    public static class AndroidBuild
    {
        public const string Version = "1.0.1";
        public const int VersionCode = 2;
        public const string PackageId = "com.gigglegalaxy.slingpuck3d";
        const string ScenePath = "Assets/Scenes/Game.unity";

        public static void Configure()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = VersionCode;
            PlayerSettings.SetApplicationIdentifier(
                BuildTargetGroup.Android, PackageId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel23;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(
                BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.useCustomKeystore = false; // debug signing

            AddVersionLabel();
            AssetDatabase.SaveAssets();
            Debug.Log($"SlingPuck Android configured: v{Version} code {VersionCode} " +
                      $"{PackageId} portrait ARM64 IL2CPP minSdk23");
        }

        static void AddVersionLabel()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menu = GameObject.Find("MenuPanel");
            if (menu == null)
            {
                Debug.LogError("MenuPanel not found; version label NOT added.");
                EditorApplication.Exit(1);
                return;
            }
            var existing = menu.transform.Find("VersionLabel");
            if (existing != null)
            {
                var t = existing.GetComponent<Text>();
                if (t != null) t.text = "v" + Version;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("VersionLabel already present; text updated.");
                return;
            }

            var go = new GameObject("VersionLabel",
                typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(menu.transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 18f);
            rt.sizeDelta = new Vector2(220f, 40f);

            var text = go.GetComponent<Text>();
            text.text = "v" + Version;
            text.fontSize = 28;
            text.alignment = TextAnchor.MiddleRight;
            text.color = new Color(1f, 1f, 1f, 0.75f);
            text.raycastTarget = false;
            // Match the menu subtitle font if available.
            var subtitle = menu.transform.Find("Subtitle");
            var subText = subtitle != null ? subtitle.GetComponent<Text>() : null;
            if (subText != null && subText.font != null) text.font = subText.font;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("VersionLabel v" + Version + " added to MenuPanel bottom-right.");
        }

        public static void BuildApk()
        {
            Configure();
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            string dir = Path.Combine(Directory.GetCurrentDirectory(),
                "Builds", "Android");
            Directory.CreateDirectory(dir);
            string apk = Path.Combine(dir, "SlingPuck3D.apk");
            Build(apk);
        }

        public static void ExportProject()
        {
            Configure();
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
            string dir = Path.Combine(Directory.GetCurrentDirectory(),
                "Builds", "AndroidExport");
            Directory.CreateDirectory(dir);
            Build(dir);
        }

        static void Build(string outputPath)
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"SlingPuck Android build result: {report.summary.result} " +
                      $"({report.summary.totalSize} bytes, " +
                      $"{report.summary.totalTime.TotalSeconds:F1}s) -> {outputPath}");
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("SlingPuck Android build FAILED.");
                EditorApplication.Exit(1);
            }
        }
    }
}
