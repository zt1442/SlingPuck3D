using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Progress screenshots for the 5-minute cron Harry asked for.
///
///   ~/workspace/unity-hub/run-editor.sh -batchmode -executeMethod ScreenshotTool.CaptureProgress -quit
///
/// Opens the main game scene if none is open, renders the main camera at
/// 1080x1920 (portrait 9:16, v2) via Camera -&gt; RenderTexture (works headless in batchmode, no
/// visible window needed), and saves to
///   &lt;project&gt;/Screenshots/progress_yyyyMMdd_HHmmss.png
///
/// Deliberately quiet when there is nothing to shoot yet: if the scene or the
/// camera does not exist it logs and exits 0, so the cron stays silent until
/// the game exists. It never saves the scene and never holds the Editor open.
/// NOTE: global namespace on purpose — the cron calls it unqualified.
/// </summary>
public static class ScreenshotTool
{
    const string ScenePath = "Assets/Scenes/Game.unity";

    public static void CaptureProgress()
    {
        try
        {
            string sceneFullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "Scenes", "Game.unity"));
            if (!File.Exists(sceneFullPath))
            {
                Debug.Log("ScreenshotTool: no scene yet (" + sceneFullPath + " missing) — skipping.");
                return;
            }

            var active = SceneManager.GetActiveScene();
            if (!active.isLoaded || active.path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            var cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                Debug.LogWarning("ScreenshotTool: no camera in scene — skipping.");
                return;
            }
            // Portrait (v2): use the camera transform authored by SceneBuilder
            // from BoardConfig (end-on from the P1 end) — never override it
            // with a hard-coded position here.
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas != null && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }

            string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(outDir);
            string fileName = "progress_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            string path = Path.Combine(outDir, fileName);

            int w = 1080, h = 1920;
            float prevAspect = cam.aspect;
            cam.aspect = (float)w / h;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var prevTarget = cam.targetTexture;
            cam.targetTexture = rt;
            // Warm-up render: in batchmode the first Camera.Render() in a
            // session can bind wrong textures; a throwaway render first
            // makes the capture correct.
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prevTarget;
            cam.aspect = prevAspect;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Debug.Log("ScreenshotTool: wrote " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("ScreenshotTool: failed — " + e);
        }
    }
}
