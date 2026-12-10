using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phase 5 round-win backdrop polish: applies the RoundEndPanel change to
/// the LIVE Game.unity WITHOUT a full SceneBuilder rebuild (a full rebuild
/// would undo the Phase 3/4 live-scene fixes that are not all mirrored in
/// SceneBuilder, e.g. the FixPortraitAnchors edge re-anchoring).
/// SceneBuilder.cs carries the same change, so a future full rebuild
/// produces the same result. Idempotent — safe to re-run.
/// What it does:
///   1. RoundEndPanel Image alpha 1.0 -> 0.55, so the board shows through
///      dimmed behind the round-win screen instead of opaque black.
///   2. Adds a centred "RoundEndBanner" pill (dark, 0.80 alpha, 760x200
///      at y=+180) as the panel's first child, behind the win text
///      (y=+230) and note (y=+130), so the text stays readable over the
///      board. Production polish 2026-12-09: the pill was 960x200 at
///      y=+30 — it spanned edge-to-edge, sat over the divider and its
///      note overlapped the board's SLING PUCK plaque. At 760 wide and
///      y=+180 its bottom edge (+80) clears both.
/// Run: ./run-unity.sh -batchmode -nographics -executeMethod RoundWinPolish.Apply -quit
/// </summary>
public static class RoundWinPolish
{
    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) { Debug.LogError("RoundWinPolish: Canvas not found."); EditorApplication.Exit(1); return; }
        var panel = FindChildRecursive(canvas.transform, "RoundEndPanel");
        if (panel == null) { Debug.LogError("RoundWinPolish: RoundEndPanel not found."); EditorApplication.Exit(1); return; }

        var img = panel.GetComponent<Image>();
        if (img == null) { Debug.LogError("RoundWinPolish: RoundEndPanel has no Image."); EditorApplication.Exit(1); return; }
        var c = img.color;
        img.color = new Color(c.r, c.g, c.b, 0.55f);
        Debug.Log("RoundWinPolish: RoundEndPanel alpha " + c.a + " -> 0.55.");

        var existing = panel.Find("RoundEndBanner");
        if (existing != null)
        {
            // Reposition an existing banner to the polished geometry.
            var ert = existing.GetComponent<RectTransform>();
            ert.anchoredPosition = new Vector2(0f, 180f);
            ert.sizeDelta = new Vector2(760f, 200f);
            Debug.Log("RoundWinPolish: RoundEndBanner repositioned to 760x200 at y=+180.");
        }
        else
        {
            var pill = new GameObject("RoundEndBanner", typeof(RectTransform));
            pill.transform.SetParent(panel, false);
            var rt = pill.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 180f);
            rt.sizeDelta = new Vector2(760f, 200f);
            var pillImg = pill.AddComponent<Image>();
            pillImg.color = new Color(0.05f, 0.06f, 0.10f, 0.80f);
            // First child, so it renders behind RoundEndText / RoundEndNote.
            pill.transform.SetSiblingIndex(0);
            Debug.Log("RoundWinPolish: RoundEndBanner pill added (760x200 at y=+180, alpha 0.80).");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("RoundWinPolish: applied and scene saved.");
        EditorApplication.Exit(0);
    }

    static Transform FindChildRecursive(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var found = FindChildRecursive(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
