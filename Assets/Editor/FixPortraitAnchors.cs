using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-time layout fix (Phase 4 QA, finisher run): the HUD elements were
/// center-anchored with fixed reference offsets, so on phones taller than
/// 9:16 (1170x2532, 1440x3200) the top bar / round pill drifted down and the
/// power bar / pause button drifted up until they overlapped the board's
/// top and bottom rails (the board's screen fraction is aspect-independent
/// — fixed camera + vertical FOV — but the center-anchored UI converges on
/// it as the screen gets taller). Re-anchor the HUD chrome to the screen
/// edges, preserving each element's exact 1080x1920 pixel position, so the
/// 9:16 layout is pixel-identical and taller aspects keep the HUD glued to
/// the top / bottom with the board clear between them.
///   TopBar, RoundPill, OvertimeBanner -> anchor (0.5, 1), y = oldY - refH/2
///   PowerBg, PowerLabel, PauseButton  -> anchor (0.5, 0), y = refH/2 + oldY
/// (refH = CanvasScaler reference height, 1920; parent HUDPanel is full-screen,
/// so oldY is measured from the screen centre.) Center-screen content
/// (menu, countdown, end panels) is intentionally left center-anchored.
/// Run: ./run-unity.sh -batchmode -nographics -executeMethod FixPortraitAnchors.Run -quit
/// </summary>
public static class FixPortraitAnchors
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Game.unity");
        var canvas = GameObject.Find("Canvas");
        if (canvas == null) { Debug.LogError("FixPortraitAnchors: Canvas not found."); EditorApplication.Exit(1); return; }
        var scaler = canvas.GetComponent<CanvasScaler>();
        float refH = scaler != null ? scaler.referenceResolution.y : 1920f;
        // GameObject.Find skips inactive objects and HUDPanel is inactive
        // in the menu state — walk the Canvas subtree instead.
        Transform hud = FindChildRecursive(canvas.transform, "HUDPanel");
        if (hud == null) { Debug.LogError("FixPortraitAnchors: HUDPanel not found."); EditorApplication.Exit(1); return; }

        string[] top = { "TopBar", "RoundPill", "OvertimeBanner" };
        string[] bottom = { "PowerBg", "PowerLabel", "PauseButton" };
        bool ok = true;
        foreach (string name in top)
            ok &= Reanchor(FindChildRecursive(hud, name), new Vector2(0.5f, 1f), refH, top: true);
        foreach (string name in bottom)
            ok &= Reanchor(FindChildRecursive(hud, name), new Vector2(0.5f, 0f), refH, top: false);

        if (!ok) { Debug.LogError("FixPortraitAnchors: some elements could not be re-anchored (see errors above); scene NOT saved."); EditorApplication.Exit(1); return; }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("FixPortraitAnchors: done — HUD chrome is edge-anchored, 9:16 positions preserved (refH=" + refH + ").");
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

    static bool Reanchor(Transform t, Vector2 anchor, float refH, bool top)
    {
        if (t == null) { Debug.LogError("FixPortraitAnchors: element not found under HUDPanel."); return false; }
        var rt = t.GetComponent<RectTransform>();
        if (rt == null) { Debug.LogError("FixPortraitAnchors: " + t.name + " has no RectTransform."); return false; }
        if (rt.pivot != new Vector2(0.5f, 0.5f)) { Debug.LogError("FixPortraitAnchors: " + t.name + " pivot is " + rt.pivot + " (expected 0.5,0.5) — refusing to guess the offset."); return false; }
        if (rt.anchorMin != new Vector2(0.5f, 0.5f) || rt.anchorMax != new Vector2(0.5f, 0.5f))
        { Debug.LogError("FixPortraitAnchors: " + t.name + " is not center-anchored (already fixed?)."); return false; }
        Vector2 old = rt.anchoredPosition;
        float newY = top ? old.y - refH / 2f : refH / 2f + old.y;
        Debug.Log("FixPortraitAnchors: " + t.name + " anchoredPosition " + old + " -> (" + old.x + ", " + newY + "), anchor -> " + anchor);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.anchoredPosition = new Vector2(old.x, newY);
        EditorUtility.SetDirty(rt);
        return true;
    }
}
