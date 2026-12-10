# Sling Puck 3D — Mobile Rebuild Plan (v2, portrait 9:16)

Written 2026-12-09 after R&D + audit of the v1 build (delivered 2026-12-08, WebGL 16 MB).
Goal: a polished, professional-quality MOBILE game — portrait 9:16 — fully working,
well organised, no runtime-generated objects, thoroughly tested.

## 1. R&D — the game (see RESEARCH.md for full detail)

- Sling Puck / Fast Sling Puck / Pucket. 2 players, opposite ends of a wooden board
  split by a centre divider with ONE gate (~2.25 in, just over one puck wide).
- Each side has an elastic band. Pull a puck back against it, release — it slings
  forward, bounces off rails/pucks, hopefully through the gate into the opponent's half.
- 5 pucks per side. FAST format: simultaneous play, no turns. First to clear your
  own half wins the round. Best-of-3 rounds. Timer 2:00/round; tied at 0:00 →
  60 s sudden-death overtime; still tied → next gate crossing decides.
- A puck knocked back into your half is yours again. Fly-off (leaves the board) →
  respawn on the shooter's side. Colour does not decide ownership: any puck resting
  on your half is yours to fire. One hand, one puck at a time, elastic stays attached.
- Digital controls: press a resting puck on your half, drag back toward your own band,
  release. Pull distance = power, pull angle = aim. Very short pull = cancel.
  Only a resting puck can be grabbed; moving pucks cannot be picked up.
- AI difficulty = reaction time + aim/power error (Easy 1.8 s, Normal 1.2 s, Hard 0.7 s).
- Reference board (Harry's photo): moopok 14.4 x 8.5 in, 20 pucks (spares), 2 spare bands.

## 2. Audit of v1 — what is good, what is incomplete/broken

### Good (keep)
- Architecture doc + code structure: GameManager state machine (Menu/Countdown/Playing/
  RoundEnd/MatchEnd/Paused), C# event-driven UI, ScriptableObject configs (Board/Puck/AI),
  command pipeline + IPlayerController, multiplayer-ready seam (§12 of ARCHITECTURE.md).
- 15 scripts / 1815 lines, prefabs for Board/Puck/ElasticBand/Burst, 12 sounds, materials
  + physics materials, 2 procedural textures. Menu + gameplay render and were verified
  in screenshots (22:02, 2026-12-08). WebGL build verified (16 MB, valid data/wasm).

### Must fix in v2 (found in audit, 2026-12-09)
1. **Orientation is landscape.** ProjectSettings `defaultScreenOrientation: 4`
   (LandscapeRight). v2 must be portrait 9:16 throughout: board, camera, HUD, controls.
2. **Runtime generation — violates the v2 rule.** v1 creates objects at runtime:
   - `GameManager.cs:318` — `Instantiate(puckPrefab)` (pucks spawned per round)
   - `GameManager.cs:138,149` — `AddComponent<SlingController/AIOpponent>()` at runtime
   - `Fx.cs:21` — `new GameObject("FxPool")` at runtime
   - `ObjectPool.cs:24,33` — `Instantiate` on pool growth
   - `AudioManager.cs:45` — `AddComponent<AudioSource>()` at runtime
   v2: ALL objects pre-placed in the scene/prefabs with Inspector references. 10 pucks
   pre-placed (5 per side, reset to start spots per round, never destroyed). Effect
   objects pre-placed in the scene and reused. AudioSources pre-placed. Controllers
   pre-attached. Zero `Instantiate`/`Destroy`/`AddComponent`/`new GameObject` in gameplay.
3. **Centre logo upside-down/mirrored** from the gameplay camera angle (seen in 22:02 shot).
4. **Board too small in frame** — wide dark table around it; camera framing not tuned.
5. **Menu buttons overlap the board behind them** — busy, low contrast in places.
6. **Never playtested in a browser.** AI behaviour, overtime edge cases, 2-player touch
   input, pause/resume/quit, win/lose flows, and mobile resolutions were never verified
   live. v2 must test all of these.
7. **No AudioMixer** (documented gap in ARCHITECTURE.md §11) — add one for music/mute.
8. **HUD edge clipping** in the first capture (fixed in the second shot, but re-verify
   on portrait safe areas / notches).

## 3. v2 implementation plan (phases — do not skip, verify each before the next)

### Phase 0 — Lock the plan (no code yet)
- Confirm this plan + portrait layout sketch (board vertical: P1 at bottom, P2 at top,
  gate in the middle; HUD top: scores/timer; controls: bottom-half drag; power bar
  above the bottom band). Update ARCHITECTURE.md to v2 (portrait + no-runtime-generation).

### Phase 1 — Portrait scene rebuild
- New portrait Game scene (9:16, 1080x1920 reference): board rotated to vertical,
  camera repositioned (angled top-down from the P1 end), lighting + shadows retuned
  (1 directional light, soft shadows, warm wood), URP settings for mobile.
- Board/prefabs: fix logo orientation, richer materials (wood grain, rink lines,
  metal posts, band anchors), environment: dark wood table, subtle vignette.
- All 10 pucks, both bands, both controllers, effects, audio sources PRE-PLACED in
  the scene hierarchy with Inspector references. Prefabs only for reusable pieces.

### Phase 2 — Gameplay correctness (no new features until this passes)
- Puck physics: slide, bounce (rails/divider/pucks), rest detection, gate-cross
  detection (X-sign flip inside gate slot), fly-off respawn on shooter side.
- Shooting: drag-back with aim guide + power bar, cancel on short pull, moving
  pucks not grabbable, one puck at a time per side.
- Rules: scoring, best-of-3, 2:00 timer, overtime (60 s, then next-gate-wins),
  round/match win + lose screens, pause/resume/quit, rematch.
- AI: Easy/Normal/Hard via ScriptableObjects (reaction + error), bank-shot preference
  when the gate is crowded, seeded RNG.

### Phase 3 — Polish
- Animations: puck trails (TrailRenderer), gate burst + impact dust (ParticleSystem,
  pre-placed), camera shake on big shots, squash/stretch on pucks, countdown 3-2-1-GO,
  round/match banners, confetti on match win.
- Audio: AudioMixer (music + SFX + mute), all sounds wired to events, first-tap
  audio unlock on mobile browsers.
- UI: portrait HUD (scores top, timer centre-top, pucks remaining, pause), menus
  (main, how-to-play, pause, round/match end), safe-area + notch handling,
  Canvas Scaler for 9:16 phones (test 720x1280, 1080x1920, 1170x2532, 1440x3200).

**Phase 3 — DONE 2026-12-09 (worker 3).** What was already in place: trails,
gate burst + impact dust + confetti (Fx), trauma camera shake (CameraRig),
countdown + round/match banners (UIManager). What worker 3 added: squash/stretch
on pucks (Visual child, cosmetic only); music loop (`music_loop.wav`, 16 s
procedural ambient) on a dedicated 9th AudioSource, starting on match start,
pausing with the pause menu, stopping on quit-to-menu; mute toggle in the pause
menu (persisted `SlingPuck_Muted`); round-win + pause staged screenshots.
Bugs found by the first real play-mode runs and fixed in Phase 3: (1) the
smoke test itself hung forever — play-mode domain reload wipes static state
and EditorApplication subscriptions (fixed with SessionState +
[InitializeOnLoad] re-arm); (2) pucks sank ~0.12 into the board — the v1
root scale (1, h/2, 1) shrank the BoxCollider to h·h/2 tall (fixed by the
Visual-child restructure, root scale 1); (3) every burst rendered MAGENTA —
the Burst prefab's material was null (`Shader.Find` failed at build time;
fixed with a real `Burst.mat` asset, shader loaded from its package path);
(4) the Fx pool (6) exhausted on one hard shot's pile-up (pool 8 + 0.2 s
impact-burst throttle); (5) the power bar always rendered full — a Filled
Image with no sprite ignores fillAmount (fixed with a white 1x1 sprite).
Verification: `PlayModeSmokeTest` PASS (0 errors, phase=Menu, 10 pucks),
`SceneValidator` PASS (145 checks), play-mode capture (all pucks rest at
y=0.140, trail emitting, music playing, 0 magenta pixels, power bar empty
at rest). New tool: `PlayModeCapture` (real play-mode screenshot + checks).
Left for worker 4 (Phase 4 QA): browser playtest, 4 resolutions, physics
stress, mute-toggle click-through + music pause/resume in a real browser,
and judging the burst look (hard-edged square quads — could take a soft
radial texture later). [Phase 4 update: burst soft texture DONE — `Burst.mat`
now uses `particle_soft.png`, transparent; bursts render as soft round puffs.
4 resolutions verified in the Editor (see Phase 4 below).]

### Phase 4 — QA (mandatory, written checklist, fix + re-verify)
- Full match played through in a real browser: VS AI all 3 difficulties, local
  2-player, best-of-3 to MatchEnd, overtime tie, pause/resume, quit to menu, rematch.
- Physics: 50+ shots — no puck stuck in gate/rails, no puck escaping the board,
  no puck tipping over, no two pucks overlapping at rest.
- Controls: mouse + touch, short-pull cancel, grabbing a moving puck rejected,
  dragging from the wrong half rejected.
- Resolutions: 4 portrait sizes above; HUD never clipped, board always fully visible.
- Performance: 60 fps target on mid-range, load time, memory, no console errors.
- Edge cases: both sides empty on the same shot (shooter wins), timer expiring
  mid-flight, pause mid-drag, app backgrounded mid-round.

**Phase 4 — DONE 2026-12-09 (finisher).** Final full-harness run (run 12,
`Logs/qa_harness_finisher6.log`): **PASS 162/162 assertions, 0 FAIL, 0 console
errors/exceptions.** Steps 1–11 all green. VsAI Easy 0–2 (56 shots/9 gates),
Normal 0–2 (138/42), Hard 0–2 (229/71); Local2P bot won 2–0; overtime,
sudden-death gate win, both-empty shooter win, timer-mid-flight, pause-mid-drag,
all controls, stress 60/60 shots (297 shots / 90 gates total in the run),
audio mute, quit/rematch all passed. Resolutions verified in the Editor via
`QAScreenshots`: 720x1280, 1080x1920, 1170x2532, 1440x3200 — HUD never clipped,
board fully visible (see the edge-anchoring fix below).
Bugs found and fixed in Phase 4 (see `ARCHITECTURE.md` §8/§9/§10 for detail):
(1) **Puck overlap at rest** — Y-unfreeze + GameManager stacked-snap (from the
earlier session; stress 60/60 no-overlap in the final run).
(2) **One-puck-at-a-time** — `SlingController` now rejects a second grab while
dragging; the final run's check passed non-vacuously ("second grab while
dragging puck 3 kept it").
(3) **Step-8 harness crash** — `DragTo`/`Release` dereferenced the held puck
unchecked; now total functions (no-op with no active drag). Harness
`TryGrabAny` retries a grab for up to 10 s instead of crashing.
(4) **Sudden-death gate shot flaky** — root cause was a REAL game bug, not the
harness: the puck collider is a 0.75 box and Y rotation was free, so a yawed
puck's corner (0.53 in z) clipped the gate post (inner edge 0.485) and a
straight centre shot rebounded. Proven by `SuddenDeathProbe` (0-deg crosses,
45-deg rebounds at x=-0.44, -5.5 u/s). Fixed by freezing all puck rotation
(`FreezeRotation`) + resetting rotation in `Teleport`.
(5) **HUD overlapped the board on tall screens** — centre-anchored HUD converged
on the board at 1170x2532 / 1440x3200; re-anchored to the top/bottom edges
(`FixPortraitAnchors.cs`), pixel-identical at 1080x1920.
(6) **Harness clear-lane teleport stacked pucks** — `FireAtGate` teleported up
to 3 pucks onto one corner spot; now unique back-edge slots 0.8 apart.
(7) **Stress settle race** — the settle check ran in the 0.02 s window before
`GameManager`'s stacked-snap; the harness now waits 0.25 s after all-rest
before asserting (the snap itself is correct game behaviour).
Easy AI retuned 1.8s/12°/0.20 → 2.2s/15°/0.25 (`AI_Easy.asset`); the harness
bot won one Easy match 2–1 in run 10 but lost 0–2 in runs 11–12 — the bot is a
high-variance proxy, so Easy balance vs a real human is still unconfirmed.
Known limits carried forward: hard pile-ups can pop a puck to y≈1.40 before
the snap corrects it (within one physics step); the centre logo is partly
covered by the divider by design; browser playtest + performance numbers are
in Phase 5 below.

### Phase 5 — Delivery
- WebGL build (portrait, Brotli, release settings per ARCHITECTURE.md §13) +
  gameplay screenshots (menu, mid-game, round win) on a 9:16 frame.
- Verify build files (data/wasm headers, sizes) and deliver ZIP + public link.
- Update ARCHITECTURE.md + this plan with what was actually shipped and any
  remaining known limits. Remove the 5-minute screenshot watch if re-added.

**Phase 5 — DONE 2026-12-09 (finisher), except the live browser playtest
(see below).** WebGL release build rebuilt with the final code (yaw fix +
controller guards) via `SlingPuck.Editor.BuildScript.BuildWebGL`: **Succeeded
(15 MB, 850.1 s)**, output `~/workspace/unity-games/SlingPuck3D-Build/WebGL`
(replaces the v1 build), total **16,452,589 bytes**. Verified by decompressing
with Python brotli: `WebGL.data.unityweb` 6,449,938 → 17,419,816 bytes, header
`UnityWebData1.0`; `WebGL.wasm.unityweb` 9,784,997 → 56,555,082 bytes, header
`\0asm` (valid wasm); `WebGL.framework.js.unityweb` 79,325 → 478,392 bytes JS;
`WebGL.loader.js` 117,366 bytes; `index.html` present and references the three
`.unityweb` files, canvas 540x960 (9:16). Deliverable screenshots (fresh, from
the final passing harness run 12, 1080x1920, inspected): `Screenshots/qa_menu.png`,
`Screenshots/qa_midgame.png`, `Screenshots/qa_roundwin.png` — menu clean, board
fully visible with HUD inside the frame, round-win banner clean. `ARCHITECTURE.md`
updated (§4/§8/§9/§10 + burst texture + HUD anchoring); this plan updated.
**Browser playtest — NOT achieved from this environment (honest limit).**
Three routes tried: (1) Playwright-managed Chromium — CDN blocked by the egress
proxy (`cdn.playwright.dev` and `storage.googleapis.com` return 403; `google.com`
returns 200). (2) `/opt/meta-chromium/chrome` (Muse Browser 158) directly —
refuses to start without the Hatch WebGL domain policy ("Hatch WebGL domain
policy is required for browser startup"). (3) `/opt/hatch/bin/hatch-chromium-sandbox`
(the intended entry point, `PUPPETEER_EXECUTABLE_PATH`) via playwright-core —
the browser DOES launch, but it has no working network in a bare Playwright
launch: public sites fail `ERR_INTERNET_DISCONNECTED`, and the locally served
build (`python3 -m http.server` on port 8901, verified 200 from the host shell)
fails `ERR_CONNECTION_REFUSED` — the sandbox's proxy bridge is not available
outside the main browser infrastructure, and `--proxy-bypass-list=<-loopback>`
did not change it. So load time, fps, memory and console errors in a real
browser were NOT measured; what stands in their place is the full play-mode QA
(harness 162/162, 0 errors), the build-file verification above, and the
Editor resolution checks. A live playtest needs the main agent's browser (or a
machine with a normal Chromium install) pointed at the build — the local
server was left running on port 8901 (pid 15270) for that. ZIP + public link
for the build is a parent-agent step (needs Muse storage upload).

**Phase 5 — FINISHED 2026-12-09 14:00 PKT (finisher, license active).**
Round-win backdrop polish applied: `RoundEndPanel` alpha 1.0 → 0.55 (board
shows through dimmed) + centred `RoundEndBanner` pill (960x200 at y=+30,
dark 0.80 alpha) behind the win text. Changed in `SceneBuilder.cs` (round-end
section) AND applied to the live `Game.unity` by new editor tool
`Assets/Editor/RoundWinPolish.cs` (idempotent, same pattern as
`Phase3Polish`/`FixPortraitAnchors`); a full `RebuildScene` was deliberately
NOT run — it would undo the Phase 3/4 live-scene fixes not mirrored in
`SceneBuilder` (e.g. the edge re-anchoring). Scene verified in YAML:
panel colour (0.07, 0.08, 0.12, 0.55), pill present as first child.
Compile: 0 C# errors. `SceneValidator` PASS (163 checks, 0 failures).
No-runtime-generation grep (`grep -rn -E "Instantiate|Destroy|AddComponent|new GameObject" Assets/Scripts/`) → 0 hits.
Round-win re-captured at 1080x1920 via `ScreenshotCapture.RenderRoundWin`
→ `Screenshots/qa_roundwin.png` (overwritten, 1,519,564 bytes): inspected —
gold "Player 1 wins Round 2!" readable on the pill, board + pucks visible
dimmed behind, HUD clean, no overlap/clipping/magenta. No re-capture needed.
WebGL REBUILT (visible UI change — shipping the 12:47 build would have
shipped the old black screen): `BuildScript.BuildWebGL` Succeeded in 85.6 s
(warm cache), output `~/workspace/unity-games/SlingPuck3D-Build/WebGL`,
total 16,451,652 bytes. Verified by Brotli decompression: data → 17,419,930
bytes (+114 vs pre-polish — exactly the added banner object), header
`UnityWebData1.0`; wasm → 56,555,082 bytes (exact), header `\0asm`;
`index.html` present. Caveat: GameObject name strings are not all stored
plainly in player data (several pre-existing panel names are equally absent
from the decompressed data), so the banner was confirmed by its float values
(960/200/0.80 present) and the +114-byte delta, not by name search. Live
browser playtest still outstanding (see Phase 5 above); ZIP + public link
remain parent-agent steps.

**PAUSED 2026-12-09 ~12:56 PKT — machine wiped AGAIN (new machine ID
d1f10bce…, boot 07:55 UTC).** Auth survived (Daily TelPak, fresh session,
insecure-storage tokens in home) but the Personal license is INACTIVE again.
CORRECTION: the v2 build SURVIVED the wipe — the build folder still holds the
v2 files (timestamps 07:47 UTC, `.unityweb` Brotli files), re-verified after
the wipe by Node decompression (data → 17,419,816 bytes `UnityWebData1.0`,
wasm → 56,555,082 bytes valid `\0asm`). It is NOT the old v1 build (v1 used
`.br` files). Project, logs, screenshots and the 8901 server all intact.
Only remaining work: the round-win backdrop polish (opaque black → dimmed
board visible; fix located in `SceneBuilder.cs:746-750`, plan ready, no
changes made — the polish agent stopped cleanly on the dead license) +
SceneValidator re-run + round-win re-capture. Resume after Harry signs in
and the license is reactivated; do NOT start any `unity auth login` flow
from here.

## 4. Architecture rules (carried over + new)

- Keep v1's good architecture: state machine, events, ScriptableObject configs,
  command pipeline, IPlayerController, multiplayer-ready seam (NO networking now).
- NEW: zero runtime object creation in gameplay code (see §2.2). Pre-place everything.
- SOLID: one responsibility per class; depend on interfaces (IPlayerController,
  config interfaces); open/closed via ScriptableObjects; no Find calls at runtime.
- Folder structure: Assets/{Prefabs,Scripts/{Core,Gameplay,AI,UI,Audio,Utils},
  ScriptableObjects,Materials,Textures,Audio,Scenes,Editor}. No spaces in names.
- All C# compiles with 0 errors. All scenes in Build Settings.

## 5. Environment notes (hard-won)

- Open Unity only via ~/workspace/unity-hub/run-editor.sh (nochown shim). Never the
  plain Editor binary (chown EPERM on workspace). /tmp is 512 MB — never use it.
- Machine wipes remove Unity sign-in/license; verify auth + license before Editor work.
- Memory is tight (~8 GB) — one Editor job at a time.

---

# Production polish (2026-12-09 23:09 PKT) — Harry: "Full polished the game A to Z for production ready improve board and other related"

Goal goal_33aaa017f9ca reopened for this phase. License active (Daily TelPak, fresh
session, restored 23:09 PKT after the ~22:49 wipe). 5-min screenshot watch re-added.

## Phase A — Audit (coordinator, own eyes, from qa_menu/qa_midgame/qa_roundwin/qa_res_1440x3200 + pause.png)
1. Board too small in tall frames: 1440x3200 has ~450px dead dark gap above the board and ~350px below it before the POWER bar; 1080x1920 has ~250px above / ~120px below. Board must fill the vertical space.
2. Centre logo COVERED: "moopok" red wordmark is bisected by the centre divider (reads "oopok"); the red circle is cut by the divider. Root cause: the logo is baked into the centre of board_top.png (2048x1208, logo layer pasted at texture centre) and the 3D divider crosses world X=0 = texture centre. Fix: regenerate the texture with the logo moved fully into one half (or split marks per half), clear of the divider; verify with a screenshot.
3. Wood flat/pale: board_top.png grain is subtle and washed out; frame wood plain. Needs richer varnish depth (matte-friendly, smoothness ~0.3, not glossy).
4. Pucks are featureless flat discs: black pucks near-pure-black with no edge definition; white pucks flat cream. Needs a subtle rim/bevel highlight so they read at a glance.
5. Bands are thin flat red lines; anchors plain grey cylinders. Thicken bands slightly, make anchors read as metal.
6. Gate posts grey cylinders; gate edges could be crisper.
7. Background is a flat near-black void; the Ground dark-wood table is barely visible. Needs richer dark wood + visible grain + soft vignette.
8. Lighting flat: soft blob shadows under pucks; far end of board washed out. Warmer directional light + stronger contact shadows.
9. Menu bare: ~25% empty dark space top, ~20% bottom, flat square buttons, no game art, selected mode/difficulty not visually distinguishable. Needs a board/promo visual or puck motif, tighter composition, rounded buttons with depth, clear selected state.
10. Pause screen same flatness + opaque black background (board invisible behind). Make it semi-transparent with the board visible.
11. Round-win banner good (pill + dimmed board) but sits over the divider and its "Next round starting…" text overlaps the "SLING PUCK" plaque; banner spans edge-to-edge. Minor: inset/shift so it never covers the plaque.
12. HUD clean. Minor: "Pucks: N" labels small vs score; pause button is a small dark square — clearer circular button.
13. Camera: position (-3.93, 10.81, 0), FOV 50 (BoardConfig data). Framing tune must fill 1440x3200 without cropping the board at 720x1280 — verify at all 4 resolutions.
14. Known gameplay items (for the gameplay agent): hard pile-ups pop a puck to y≈1.40 before the snap; Easy AI balance unconfirmed vs a real human.

## STATUS 23:36 PKT — STOPPED on a machine wipe (coordinator, verified)
- Visual agent (Phases B/C/F) DONE except a 2-step tail. Machine wiped ~23:35 PKT (new ID dd1cadd2…, up 4 min at 23:36); auth survived (fresh session) but Unity Personal license INACTIVE. Visual agent stopped per rules; no login flow started.
- Visual work VERIFIED on disk by the coordinator: VisualPolish.cs + PolishCapture.cs exist; polish_menu/howto/pause/roundwin + 4-resolution shots exist; git working tree holds the changes uncommitted (HEAD still 7b9bb1b). SceneValidator was PASS 163/163 after the first apply; compile 0 errors.
- Visual results (coordinator inspected polish_menu.png + polish_res_1440x3200.png itself): logo fixed (0 red pixels in divider band; "moopok" readable in both halves, divider clear); board 72.5%→75.5% of frame height (~76% is the geometric max from the P1-end camera — remaining gaps are HUD zone + aspect geometry); wood deeper, table now reads as dark wood with grain; pucks rimmed and readable; bands thicker/brighter; posts brighter steel; light warmer with stronger contact shadows; menu rounded buttons with clear gold selected state + puck motif + bottom row; pause/match-end panels 0.55 alpha; round-win banner narrowed to 760 and shifted up, clear of divider/plaque; "Pucks: N" 30pt; circular pause button.
- KNOWN UNFINISHED (visual): (1) how-to body text wrap fix + (2) menu motif forced behind the how-to panel + (3) motif highlight softened (reads a bit like eyeballs) — all CODED in VisualPolish.cs/SceneBuilder.cs/generate_textures.py but NOT yet applied to the live scene; (4) NO match-end screenshot yet. Resume after license reactivation with exactly:
  1. `./run-unity.sh -batchmode -executeMethod VisualPolish.Apply -quit -logFile Logs/polish_apply2.log`
  2. `./run-unity.sh -batchmode -executeMethod PolishCapture.Run -logFile Logs/polish_capture2.log`
  (run from ~/workspace/unity-games/SlingPuck3D; run-editor.sh via the launcher wrapper — see run-unity.sh.)
- FLAGGED for the gameplay agent (not visual scope): round-win confetti / gate bursts are huge soft yellow blobs covering half the board in the 1440 capture — burst size/alpha needs tuning. Puck-pop fix + Easy AI balance + audio balance still untouched.
- STILL TO DO after the visual tail: gameplay agent (Phase D+E), full QA re-run (Phase G), browser playtest attempt + WebGL rebuild + ZIP/link + git push (Phases H+I). NO new build, link, or QA results exist yet for this polish phase.


## STATUS 2026-12-10 ~17:35 PKT — PRODUCTION POLISH COMPLETE (coordinator, verified)

License reactivated 2026-12-10 ~16:37 PKT (Daily TelPak, fresh sign-in approved by Harry; Unity Personal + Asset Store Assigned). Design approval given by Harry 2026-12-10 16:34 PKT (recorded in project.json, phase implementation). Polish coordinator ran the full plan under AI Game Development Skills v2.0.

DONE, in order:
1. Visual tail — `./run-unity.sh -batchmode -executeMethod VisualPolish.Apply -quit -logFile Logs/polish_apply2.log` exit 0; `PolishCapture.Run` (Logs/polish_capture2.log) exit 0, incl. first-ever polish_matchend.png. Verified by inspection: how-to text wraps (all 6 bullets readable), motif behind the panel reading as pucks, menu gold selections clean, match-end "Player 1 wins the match!" 2–0 with PLAY AGAIN / MAIN MENU, board warm and even at 1440×3200, far end no longer pale.
2. Gameplay — burst root cause found by diagnostic probe (Assets/Editor/BurstProbe.cs, kept in repo): runtime particle size tracks the Fx size argument 1:1 (prefab YAML base does NOT govern). Retune: Fx gate 1.4→0.5 (alpha 0.85), confetti 1.8→0.6 (spawn y 1.5→0.9, spread ±0.7/±1.0, alpha 0.85), dust 0.7→0.35; Burst.prefab count 26→12, speed 4→2.5, lifetime 0.55→0.45. Probe: gate cloud 3.26×4.25 (was 6.69×8.17), confetti 3.40×4.40 (was 7.26×8.74). Puck-pop ROOT FIX: Y ceiling in Puck.cs FixedUpdate (restY + 0.30, velocity zeroed on clamp) + GameManager overlap snap (< 0.71 apart → free spot on own half; held pucks skipped). Easy AI retuned (reaction 2.2→3.0, aim error 15→22°, power error 0.25→0.35, first-shot delay 2→2.5). Audio unchanged by design. SampleScene.unity removed; templateDefaultScene pointer cleared.
3. Full QA re-run — SceneValidator PASS 163/163 (Logs/scene_validator_polish.log); harness PASS 162/162, 0 failures, 0 console errors (Logs/qa_harness.log, 2026-12-10 11:53). 0 puck-pop events; overlap snaps never fired (safety nets, untested in live play). Retuned Easy AI beat the harness bot 2–0 — bot is deliberately weak, so human balance stays UNVERIFIED.
4. Browser playtest — FIRST REAL ONE, PASS. Firefox 162 under Xvfb (llvmpipe software WebGL2), served from this VM, driven by Selenium + geckodriver (scripts kept in ~/workspace/firefox/playtest/; Firefox + geckodriver installs kept in ~/workspace/firefox/ for reuse). Page loaded, menu rendered, START GAME click entered gameplay, drag shot crossed the gate (small burst visible, board readable), timer counted 2:00→1:45 in real time; 0 failed resources, no warning banner, no alert. FPS 8.8 menu / 9.8 game — SOFTWARE-rendered on a 1.5-shared-CPU VM, indicative only, NOT a device measurement. Console messages were not directly captured (Selenium+Firefox has no console-log API); absence of errors is inferred from visible behaviour. Evidence: Logs/playtest_browser.json, Screenshots/playtest_menu.png, playtest_game.png. Dead ends recorded: /opt/meta-chromium/chrome refuses without Hatch WebGL domain policy (exit 13); hatch-chromium-sandbox execlp fails; Playwright CDN unreachable; headless Firefox has no WebGL until run under Xvfb with webgl.force-enabled + webgl.disable-fail-if-major-performance-caveat + LIBGL_ALWAYS_SOFTWARE=1.
5. Delivery — WebGL rebuild exit 0 (Logs/build_webgl_polish.log, 838.3s): 16,477,939 bytes, Brotli-verified (data UnityWebData1.0, wasm \0asm, framework valid JS). ZIP SlingPuck3D-WebGL-polish-final.zip (16,166,566 bytes) uploaded: https://muse.ai/files/1457883744083339/1217667931204353/nbukklhhr146d9sibxyi25h1/SlingPuck3D-WebGL-polish-final.zip — expires 2026-12-12 17:31 PKT. GitHub push (this commit) — repo https://github.com/zt1442/SlingPuck3D, no Library/Temp/Logs/Screenshots.

GATES (docs/ updated): Visual Fidelity PASS, Authored Architecture PASS. Target-device frame-time profiling UNVERIFIED; Easy AI human balance UNVERIFIED; audio balance in a real browser UNVERIFIED.
KNOWN-MINOR: small dark hatch where resting pucks touch (visible on white pucks in round-win/match-end shots) — rendering nit at contact, not interpenetration; harness overlap assertions pass 60/60.
STILL NEEDS: Harry's RELEASE approval (coordinator does NOT record implementation/release approvals — parent takes them to Harry). Goal NOT marked complete by the coordinator.
