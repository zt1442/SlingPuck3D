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
radial texture later).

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

### Phase 5 — Delivery
- WebGL build (portrait, Brotli, release settings per ARCHITECTURE.md §13) +
  gameplay screenshots (menu, mid-game, round win) on a 9:16 frame.
- Verify build files (data/wasm headers, sizes) and deliver ZIP + public link.
- Update ARCHITECTURE.md + this plan with what was actually shipped and any
  remaining known limits. Remove the 5-minute screenshot watch if re-added.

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
