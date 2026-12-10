# Atomic Asset Inventory — Sling Puck 3D

UI screens and their independently editable/reusable sub-elements (dynamic text stays editable TMP text, never baked pixels):
- Menu: title, mode buttons (VS AI / Local 2P), difficulty buttons (Easy/Normal/Hard, gold selected state), How to Play button, puck-motif header (2 discs + red band), bottom 5-mini-puck row, version text.
- How to Play: title, body text (TMP, wrap — fix coded, apply pending), motif behind panel (fix coded, apply pending), close button.
- Gameplay HUD: P1/P2 labels, scores (0-0), timer, Pucks-left counters, Round pill, Overtime banner, Power bar + label, circular Pause button — all edge-anchored.
- Pause overlay: panel (0.55 alpha), Resume / Restart / Quit buttons.
- Round Win: banner pill (760x200, dark), win text, Continue button.
- Match End: panel (0.55 alpha), winner text, Rematch / Menu buttons — NO screenshot captured yet (UNVERIFIED).

## v2.0 Unity authoring inventory
Scene files (.unity) and paths: `Assets/Scenes/Game.unity` (main). `Assets/Scenes/SampleScene.unity` (leftover default — flagged for removal).
Prefab files (.prefab) and paths: `Assets/Prefabs/Board.prefab`, `Assets/Prefabs/Puck.prefab`, `Assets/Prefabs/ElasticBand.prefab`, `Assets/Prefabs/Burst.prefab`.
VFX prefab, material and shader library: Burst.prefab (ParticleSystem); TrailRenderer on Puck.prefab; CameraRig shake (scripted); Materials: DividerWood, FrameWood, GroundDark, PostMetal, PuckBlack, PuckWhite (+ others); Textures: board_top.png, frame_wood.png (generated), puck_top_black/white.png, puck_black.png, button_rounded.png, circle.png (polish additions, uncommitted).
Audio library and mixer: `Assets/Audio/SlingPuckMixer.mixer`; 13 WAV clips: shot, impact, rail, gate, win_round, win_match, click, countdown, go, overtime, stretch, lose, music_loop; 9 pre-placed AudioSources.
Serialized reference ownership: GameManager owns state + command pipeline; BoardConfig/PuckConfig/AI_Easy/Normal/Hard ScriptableObjects own tuning; all scene references bound in the Inspector (no runtime Find in gameplay).
Unity Editor existence/reference verification: SceneValidator 163/163 on 2026-12-09 (PASS, evidence in Logs/); re-verification UNVERIFIED until the Unity license is reactivated. All 127 Assets .meta files present. Polish-phase changes are UNCOMMITTED in the working tree (HEAD 7b9bb1b) — commit + push is a polish milestone, after the rebuild.
