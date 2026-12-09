using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SlingPuck.Editor
{
    /// <summary>
    /// Final deliverable screenshots (menu + staged mid-game), rendered via
    /// Camera -&gt; RenderTexture in batchmode. Run under xvfb (no visible window):
    ///   xvfb-run -a ./run-unity.sh -batchmode -executeMethod SlingPuck.Editor.ScreenshotCapture.RenderShots -quit
    /// The gameplay shot stages a mid-game state in edit mode: scattered pucks,
    /// one puck pulled back with the aim guide + band visible, HUD filled in,
    /// and a fake gold trail arc behind a fast-looking puck (real trails only
    /// record during play, so the arc stands in for one).
    /// NOTE: menu and gameplay are rendered in SEPARATE Editor invocations
    /// (RenderMenu / RenderGameplay) — rendering both in one session can leave
    /// the camera in a bad state.
    /// </summary>
    public static class ScreenshotCapture
    {
        public static void RenderShots()
        {
            RenderMenu();
            RenderGameplay();
        }

        public static void RenderMenu()
        {
            string outDir = OutDir();
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            var gm = Object.FindFirstObjectByType<GameManager>();
            gm.StageDemo(); // pucks in formation behind the semi-transparent menu
            RenderCamera(Path.Combine(outDir, "menu.png"));
            Debug.Log("SlingPuck: menu.png rendered.");
        }

        public static void RenderGameplay()
        {
            string outDir = OutDir();
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            var gm = Object.FindFirstObjectByType<GameManager>();
            gm.StageDemo();
            gm.ScatterDemo();

            // HUD on, menu off, values filled in as if mid-round 2.
            var ui = Object.FindFirstObjectByType<UIManager>();
            ui.menuPanel.SetActive(false);
            ui.hudPanel.SetActive(true);
            ui.pausePanel.SetActive(false);
            ui.roundEndPanel.SetActive(false);
            ui.matchEndPanel.SetActive(false);
            ui.p1PucksText.text = "P1  •  Pucks: 3";
            ui.p2PucksText.text = "Pucks: 4  •  P2";
            ui.scoreText.text = "1  -  0";
            ui.timerText.text = "1:24";
            ui.roundText.text = "Round 2";
            ui.countdownText.gameObject.SetActive(false);
            ui.overtimeBanner.SetActive(false);

            // Pull one P1 puck back with aim guide + band stretched.
            var sling = gm.GetComponent<SlingController>();
            var puck = FindPuck(gm, 1);
            sling.DebugShowAim(puck, new Vector3(-1.1f, 0f, 0.45f), 0.68f);
            // DebugShowAim's SetPower goes through UIManager.Instance,
            // which is null in edit mode (Awake never runs) — set the
            // staged power directly on the found UIManager instead.
            ui.SetPower(0.68f);
            // Bands need an explicit refresh in edit mode (LateUpdate never runs there).
            gm.board.bandPlayer1.Refresh();
            gm.board.bandPlayer2.Refresh();

            // Fake trail arc behind a puck near the gate (real trails need play mode).
            MakeDemoTrail(new Vector3(0.8f, 0.2f, 0.2f), new Vector3(2.6f, 0.2f, 1.0f));

            RenderCamera(Path.Combine(outDir, "gameplay.png"));
            Debug.Log("SlingPuck: gameplay.png rendered.");
        }

        /// <summary>Round-win banner shot (Phase 3): opaque RoundEndPanel over a
        /// scattered board, HUD filled in as if Player 1 just won Round 2.</summary>
        public static void RenderRoundWin()
        {
            string outDir = OutDir();
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            var gm = Object.FindFirstObjectByType<GameManager>();
            gm.StageDemo();
            gm.ScatterDemo();

            var ui = Object.FindFirstObjectByType<UIManager>();
            ui.menuPanel.SetActive(false);
            ui.hudPanel.SetActive(true);
            ui.pausePanel.SetActive(false);
            ui.roundEndPanel.SetActive(true);
            ui.matchEndPanel.SetActive(false);
            ui.p1PucksText.text = "P1  •  Pucks: 0";
            ui.p2PucksText.text = "Pucks: 3  •  P2";
            ui.scoreText.text = "2  -  0";
            ui.timerText.text = "0:47";
            ui.roundText.text = "Round 2";
            ui.roundEndText.text = "Player 1 wins Round 2!";
            ui.countdownText.gameObject.SetActive(false);
            ui.overtimeBanner.SetActive(false);

            RenderCamera(Path.Combine(outDir, "round_win.png"));
            Debug.Log("SlingPuck: round_win.png rendered.");
        }

        /// <summary>Pause menu shot (Phase 3): opaque PausePanel with the
        /// mute toggle, to verify the 4th button fits without overlap.</summary>
        public static void RenderPause()
        {
            string outDir = OutDir();
            EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
            var gm = Object.FindFirstObjectByType<GameManager>();
            gm.StageDemo();

            var ui = Object.FindFirstObjectByType<UIManager>();
            ui.menuPanel.SetActive(false);
            ui.hudPanel.SetActive(false);
            ui.pausePanel.SetActive(true);
            ui.roundEndPanel.SetActive(false);
            ui.matchEndPanel.SetActive(false);
            if (ui.muteButtonText != null) ui.muteButtonText.text = "SOUND: ON";

            RenderCamera(Path.Combine(outDir, "pause.png"));
            Debug.Log("SlingPuck: pause.png rendered.");
        }

        static Puck FindPuck(GameManager gm, int id)
        {
            foreach (var p in gm.Pucks) if (p != null && p.Id == id) return p;
            return null;
        }

        static void MakeDemoTrail(Vector3 from, Vector3 to)
        {
            var go = new GameObject("DemoTrail");
            var line = go.AddComponent<LineRenderer>();
            // Use the real Trail material asset — a fresh Shader.Find material
            // renders magenta in this URP batchmode path.
            line.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Trail.mat");
            line.startColor = new Color(1f, 0.85f, 0.2f, 0.9f);
            line.endColor = new Color(1f, 0.85f, 0.2f, 0f);
            line.startWidth = 0.14f;
            line.endWidth = 0.02f;
            line.useWorldSpace = true;
            line.positionCount = 5;
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                line.SetPosition(i, Vector3.Lerp(from, to, t) + new Vector3(0f, 0f, Mathf.Sin(t * 3f) * 0.25f));
            }
        }

        static string OutDir()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void RenderCamera(string path)
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("ScreenshotCapture: no Main Camera."); return; }
            // Portrait (v2): use the camera transform authored by SceneBuilder
            // from BoardConfig (end-on from the P1 end) — never override it
            // with a hard-coded position here.
            var canvas = Object.FindFirstObjectByType<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1f;
            }
            // Edit mode has no player loop, so the Canvas never rebuilds its
            // batches after staging changes fillAmount / texts — force the
            // rebuild here, or the HUD renders stale (the power bar showed
            // full, then empty, regardless of the staged value).
            Canvas.ForceUpdateCanvases();
            int w = 1080, h = 1920;
            float prevAspect = cam.aspect;
            cam.aspect = (float)w / h;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = prev;
            cam.aspect = prevAspect;
            rt.Release();
            Object.DestroyImmediate(rt);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Debug.Log("SlingPuck: wrote " + path);
        }
    }
}
