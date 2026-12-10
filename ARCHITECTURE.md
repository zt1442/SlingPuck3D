# Sling Puck 3D — Architecture

- **Game:** 3D remake of the wooden sling-puck board game (moopok board, 14.4:8.5 proportions).
- **Engine:** Unity 6000.0.85f2 LTS, URP, WebGL target. Single scene for gameplay; menu is UI, not a scene.
- **Format:** FAST simultaneous play, 5 pucks per side, best-of-3 rounds, sudden-death overtime on a tied timer.
- **Modes:** Player vs AI (Easy / Normal / Hard) and local 2-player (both ends, mouse/touch).
- **Status (polish complete, 2026-12-10):** portrait 9:16 mobile rebuild of the v1 landscape build (delivered 2026-12-08, 16 MB WebGL); production polish finished 2026-12-10 — visual tail applied, burst/confetti retuned, puck-pop root-fixed, Easy AI retuned, QA re-run PASS (162/162 harness, 163/163 SceneValidator), WebGL build 16,477,939 bytes Brotli-verified, first real browser playtest PASS (Firefox 162). SampleScene.unity removed. No networking is built. Multiplayer is a future update; see §12.
- **v2 locked decisions:** portrait throughout (board vertical on screen, P1 bottom / P2 top, gate middle); ZERO runtime object creation in gameplay code (§14); all 10 pucks, both bands, both controllers, all effects and audio sources pre-placed in the scene with Inspector references; AudioMixer added (§11).
- **Source of truth for rules:** `RESEARCH.md`. If this doc and `RESEARCH.md` disagree on a rule, `RESEARCH.md` wins.

## 1. Overview

- One authoritative core owns the match: `GameManager` (state machine), `GameStateSnapshot` (data), and the command pipeline (§12). Input, AI, UI, audio, and effects are clients of the core, not its drivers.
- Communication is event-driven: systems publish C# events; UI and audio subscribe. No `Update()` polling of game state, no `FindObjectOfType` / `GameObject.Find` at runtime, no direct references from gameplay into UI/audio.
- Data lives in ScriptableObjects (§4); behaviour in small components; reusable objects are prefabs (§7). Scenes contain the full pre-placed game: board, 10 pucks, both bands, both controllers, effects, audio sources, cameras, lights, managers — all wired in the Inspector. Prefabs exist only for reusable pieces.
- **Portrait (v2):** the board keeps its world orientation (long axis = world X, gate at X = 0, P1 half at −X, P2 half at +X) so all gameplay math (§8, §9) is unchanged. Portrait is achieved by the camera: an end-on angled top-down view from the P1 end, so the board's length recedes into the distance and reads vertical on a 9:16 screen. P1's band is at the bottom of the screen, P2's at the top. HUD sits at the top (scores/timer); the power bar sits above the bottom band; drags happen in the bottom half for P1 (top half for P2 in local 2-player). The centre logo is oriented to read upright from the P1 camera. HUD elements are edge-anchored, not centre-anchored (Phase 4 fix, 2026-12-09): TopBar / RoundPill / OvertimeBanner anchor to the top edge, PowerBg / PowerLabel / PauseButton to the bottom edge, so on taller-than-9:16 screens (1170x2532, 1440x3200) the HUD stays in the dark margins instead of converging onto the board — centre anchoring with fixed offsets overlapped the board rails at those aspects. Layout is pixel-identical at the 1080x1920 reference.
- Design rule: a system must be replaceable without touching the core. Input, AI, and (later) networking are interchangeable producers of the same commands; UI and audio are listeners only.

## 2. State machine — `GameManager`

- Finite state machine: exactly one state at a time, all transitions through one `SetPhase()`
  path (set the field, then raise `PhaseChanged`). Illegal transitions are rejected/logged.
- States: `Menu`, `Countdown`, `Playing`, `RoundEnd`, `MatchEnd`, `Paused`.
- `Menu` — title screen, mode/difficulty selection, no pucks simulated. → `Countdown` on Start.
- `Countdown` — 3-2-1, pucks reset to starting spots, input locked. → `Playing` when it ends.
- `Playing` — shots live, timer runs, win check on every puck-settled / gate-cross event. → `RoundEnd` when one side is empty or the timer expires with a leader; → `Paused` on pause input.
- **Both halves empty at once (v2 fix):** the round goes to the player who fired the shot that emptied the second half (the shooter wins). `GameManager` tracks the last shot's player for this (`ApplyShot` records `playerIndex`; `CheckWin` awards the round to that player). Never leave both halves empty with no winner — with no pucks left to shoot, that soft-locks the match.
- `RoundEnd` — round winner banner, match score updated. → `Countdown` (next round) or `MatchEnd`.
- `MatchEnd` — best-of-3 decided, or sudden-death winner. → `Menu` (rematch goes via `Countdown`).
- `Paused` — overlay only; physics/input/AI frozen (`Time.timeScale = 0`). → `Playing` or `Menu`.
- Sudden death: timer expires tied → 60s overtime in `Playing`; at overtime end fewer pucks left wins; if still tied, sudden death continues until the next gate crossing decides the round.

## 3. Event system

- Plain C# events on the core and a small `GameEvents` hub. Subscribers register in `OnEnable`,
  unregister in `OnDisable`. UI/audio subscribe only; they never call gameplay except via the command
  pipeline or explicit `GameManager` methods (Start/Pause/Resume/Quit).

| Event | Publisher | Subscribers | Purpose |
|---|---|---|---|
| `PhaseChanged(GamePhase)` | `GameManager` | UI | Drive screens |
| `ScoreChanged(int side, int roundsWon, int pucksLeft)` | `GameManager` | UI scoreboard | Score display |
| `TimerChanged(float secondsLeft)` | `GameManager` | UI timer | Timer text (event, not polling; whole seconds only) |
| `CountdownChanged(int)` | `GameManager` | UI, Audio | 3-2-1-GO banner and beeps |
| `ShotFired(ShotCommand)` | Command pipeline | Audio, Effects, CameraRig | Whoosh, trail, camera shake |
| `GateCrossed(Vector3 pos, PlayerSide entered)` | `Puck` (X-sign crossing check) | `GameManager`, Audio, Effects | Gate crossing, win check, burst |
| `PuckImpacted(Vector3 pos, float strength)` | `Puck` (collision) | Audio, Effects | Impact sound, dust burst |
| `PuckRespawned(PlayerSide)` | `GameManager` | UI | Fly-off respawn |
| `RoundWon(PlayerSide)` | `GameManager` | UI, Audio, Effects | Round banner, sound, confetti |
| `MatchWon(PlayerSide)` | `GameManager` | UI, Audio | Match banner, fanfare |
| `OvertimeChanged(bool)` | `GameManager` | UI, Audio | Overtime banner and warning |

## 4. ScriptableObject configs

- Configs are data assets under `Assets/ScriptableObjects/`, created via `CreateAssetMenu`. No tuning value
  is hard-coded; components reference a config asset in the Inspector — one shared copy, never duplicated.
- Runtime code reads configs, never writes them (a build cannot persist ScriptableObject changes).
  Player preferences (volume, difficulty) live in `PlayerPrefs`, not in configs.

| Config | Key fields |
|---|---|
| `BoardConfig` | board length/width, gate width, frame/divider height, puck radius/thickness, pucks per side, shot speeds, pull limits, round/overtime durations, rounds to win |
| `PuckConfig` | puck mass, drag, angular drag, bounciness, friction, rest velocity threshold, impact sound threshold |
| `AIDifficulty` (one asset per difficulty) | reaction time (Easy 2.2s / Normal 1.2s / Hard 0.7s), aim error degrees, power error, first-shot delay |

## 5. Object pooling (v2: pre-placed only)

- Pools hand out ONLY objects that already exist in the scene. `ObjectPool<T>` is constructed with a pre-placed array of instances (wired in the Inspector via the owning component); it never calls `Instantiate`. `Get()` on an exhausted pool logs an error and returns null — pools are sized to the worst case so this never happens in play, and the size is documented on the pool.
- `ParticlePool` likewise takes pre-placed `ParticleSystem` instances placed under a pre-placed `FxPool` transform in the scene (no `new GameObject` for the pool parent).
- Pucks are NOT pooled: the 10 pucks are fixed scene objects, reset to start spots per round, never destroyed.
- The hard rule (§14) forbids `Instantiate`/`Destroy`/`AddComponent`/`new GameObject` in all gameplay code. A repo grep must return zero hits in `Assets/Scripts` except Editor-only tooling under `Assets/Editor/`.

## 6. Folder structure

- Follows Unity's guidance: document the layout, keep names consistent, no spaces in file/folder
  names, keep internal assets separate from third-party ones, move assets in-Editor so `.meta` files
  move with them. All project content lives under `Assets/`.

```text
Assets/
  Prefabs/            Board, Puck, ElasticBand, Burst (particle)
  Scripts/
    Core/             GameManager, GameState (phases + events), Commands (ShotCommand + queue),
                      IPlayerController, Configs (BoardConfig, PuckConfig, AIDifficulty)
    Gameplay/         Puck, Board, ElasticBand, SlingController, CameraRig, Fx
    AI/               AIOpponent
    UI/               UIManager
    Audio/            AudioManager
    Utils/            ObjectPool
  ScriptableObjects/  BoardConfig, PuckConfig, AI_Easy, AI_Normal, AI_Hard
  Materials/          BoardTop, FrameWood, DividerWood, PuckBlack, PuckWhite, PostMetal,
                      GroundDark, Trail, AimGuide, Band + PhysicsMaterials
  Audio/              12 generated SFX WAVs + music_loop.wav + generate_sounds.py + generate_music.py + SlingPuckMixer.mixer
  Textures/           board_top.png, frame_wood.png + generate_textures.py
  Scenes/             Game.unity (gameplay + menu UI in one scene)
  Editor/             SceneBuilder, BuildScript, ScreenshotCapture, ScreenshotTool
```

## 7. Prefab inventory

- Every reusable object is a prefab; the scene holds prefab instances, never hand-built one-offs.
  Nested prefabs only for the board assembly; keep nesting shallow. One `Puck` prefab, colour set per instance.

| Prefab | Contents |
|---|---|
| `Board` | Board mesh/collider, outer rails, centre divider, `Gate` child, puck spawn markers |
| `Puck` | Cylinder mesh on a `Visual` child (scale carries the puck height; squash/stretch animates only this child, never the root), Rigidbody, BoxCollider (flat disc approx., true puck size — root scale is (1,1,1)), `Puck` script, TrailRenderer, black/white materials set per side |
| `ElasticBand` | LineRenderer band, anchor points, pull visual, `ElasticBand` script |
| `Burst` | ParticleSystem (pooled), `ParticleReturner` (auto-release on finish), renderer material `Assets/Materials/Burst.mat` (URP Particles/Unlit) |
| `Board` | Board surface + base, outer rails, centre divider with gate gap, two rounded gate posts, band anchors, both `ElasticBand` instances, `Board` script |

## 7.1 Scene wiring contract (v2)

Worker 2 wires `Game.unity` by hand (or via `SceneBuilder.BuildAll`, which
implements the same wiring). Every object below is pre-placed in the scene;
gameplay code never creates objects at runtime (§14). A missing reference
must fail fast: each manager logs a descriptive `Debug.LogError` in `Awake`
and disables itself rather than null-ref'ing mid-match. Serialized fields
that were removed in v2 (`puckPrefab`, `puckParent`, `burstPrefab`) must not
be re-added — the old scene's stale values for them are dropped on load.

Expected hierarchy (names are what `SceneBuilder` creates; keep them):

```text
Main Camera            (Camera + CameraRig; end-on angled top-down from the P1 end)
Directional Light      (1 light, warm, soft shadows)
Ground                 (dark wood table plane)
Board                  (Board prefab instance)
  Surface / Base / RailTop / RailBottom / RailLeft / RailRight
  Divider              (WallNorth, WallSouth, GatePostNorth, GatePostSouth)
  BandPlayer1 / BandPlayer2  (ElasticBand prefab instances + anchors)
Pucks                  (parent Transform)
  Puck_P1_0 … Puck_P1_4   (Puck prefab instances, black)
  Puck_P2_0 … Puck_P2_4   (Puck prefab instances, white)
AimGuideP1 / AimGuideP2   (LineRenderer, disabled at rest)
GameManager            (GameManager + 2× SlingController + AIOpponent)
AudioManager           (AudioManager + 8× AudioSource components on this object)
Fx                     (Fx)
  FxPool               (empty Transform)
    Burst_0 … Burst_5  (Burst prefab instances, disabled at rest)
EventSystem            (EventSystem + StandaloneInputModule)
Canvas                 (Canvas + CanvasScaler 1080×1920 portrait + GraphicRaycaster)
  MenuPanel / HUDPanel / PausePanel / RoundEndPanel / MatchEndPanel / HowToPanel
UIManager              (UIManager — may live on its own object or under Canvas)
```

Inspector references, per component:

- **GameManager** (`GameManager` object): `boardConfig`, `puckConfig`,
  `aiDifficulties[3]` (AI_Easy, AI_Normal, AI_Hard), `board` (the Board
  instance). `pucks[10]`: Puck_P1_0…Puck_P1_4 then Puck_P2_0…Puck_P2_4 —
  ids 0–9 match the array index, `HomeSide` follows the same split
  (0–4 = Player1/black, 5–9 = Player2/white); `ResetPucks()` re-derives id
  and side from the index every round. `slingControllers[2]`: the two
  `SlingController` components on this same object, [0] Player1, [1]
  Player2 — each one's `playerIndex` (0/1) is set in the Inspector on the
  component itself, never by code. `aiOpponent`: the `AIOpponent` component
  on this same object (disabled in the scene; `GameManager` enables it only
  in VsAI mode and sets its `difficulty` at match start).
- **Board** (`Board` object): `surface`, `divider`, `gateLeftPost`,
  `gateRightPost`, `bandPlayer1`, `bandPlayer2` (the two `ElasticBand`
  instances). Spawn positions are computed by `Board.GetSpawnPosition`
  from `BoardConfig` — there are no spawn-marker transforms to wire.
- **ElasticBand** (each band): `anchorLeft`, `anchorRight` (the two band
  anchor posts at that end).
- **SlingController** (each, on the `GameManager` object): `aimGuide`
  (AimGuideP1 / AimGuideP2), `cameraRig` (the `CameraRig` on Main Camera).
- **Fx** (`Fx` object): `burstSystems[8]` — Burst_0…Burst_7, children of
  `poolParent`; `poolParent` — the `FxPool` Transform. Worst case is 8
  simultaneous bursts (5 confetti on a round win + 1 gate burst +
  throttled impact dust — impact bursts are throttled to one per 0.2 s
  in `Fx`, because a hard shot's pile-up exhausted the old pool of 6 in
  the first real play-mode run, 2026-12-09); the pool never grows, so
  all 8 must be wired. The Burst prefab's renderer uses the
  `Assets/Materials/Burst.mat` asset (URP Particles/Unlit, loaded from
  its package path — `Shader.Find` returned null at build time and the
  null material rendered every burst magenta). `Burst.mat` has a soft
  radial texture (`Assets/Textures/particle_soft.png`, transparent
  surface) — the Phase 3 "hard-edged square quads" look is resolved;
  bursts render as soft round puffs.
- **AudioManager** (`AudioManager` object): `mixer` =
  `Assets/Audio/SlingPuckMixer.mixer`; `musicGroup` / `sfxGroup` /
  `uiGroup` = the mixer's Music / SFX / UI groups; the 12 clips from
  `Assets/Audio/` (`shot`, `impact`, `rail`, `gate`, `winRound`,
  `winMatch`, `click`, `countdown`, `go`, `overtime`, `stretch`, `lose`)
  plus `musicClip` = `Assets/Audio/music_loop.wav` (16 s seamless
  ambient loop, Phase 3). Exactly 9 `AudioSource` components must sit
  on this same GameObject — 8 for the SFX pool plus 1 dedicated music
  source (`musicSource`, looped, routed to the Music group) —
  `AudioManager` collects them with `GetComponents<AudioSource>()` in
  `Awake` and excludes `musicSource` from the SFX pool; none is added
  at runtime. Music starts on match start (Countdown), keeps playing
  through rounds, pauses with the pause menu, and stops on quit-to-menu.
- **Puck** (each of the 10 instances): `visual` — the `Visual` child
  holding the MeshFilter/MeshRenderer. The root transform scale is
  (1,1,1) and the BoxCollider size is the true puck size (Phase 3 fix:
  v1's root scale of (1, h/2, 1) shrank the collider to h·h/2 tall, so
  pucks sank ~0.12 into the board at match start). Squash/stretch
  scales only `visual`, never the root.
- **UIManager**: all panels (`menuPanel`, `hudPanel`, `pausePanel`,
  `roundEndPanel`, `matchEndPanel`, `howToPanel`, `overtimeBanner`),
  menu buttons (`vsAiButton`, `twoPlayerButton`, `easyButton`,
  `normalButton`, `hardButton`, `startButton`, `howToButton`,
  `howToCloseButton`), HUD (`p1PucksText`, `p2PucksText`, `scoreText`,
  `timerText`, `roundText`, `countdownText`, `powerFill`, `pauseButton`),
  end screens (`roundEndText`, `matchEndText`, `playAgainButton`,
  `menuButton`, `resumeButton`, `restartButton`, `quitButton`),
  pause menu (`muteButton`, `muteButtonText` — "SOUND: ON/OFF" toggle,
  Phase 3). The HUD power bar (`powerFill`) is a Filled Image with the
  `Assets/Textures/white.png` sprite assigned — a Filled Image with no
  sprite renders as a full quad whatever `fillAmount` says, which made
  the bar show full in every screenshot before the Phase 3 fix.
- **CameraRig** (Main Camera): no Inspector refs — it finds its own
  `Camera` in `Awake` and reads the board through `GameManager.Instance`.

## 8. Physics

- Unity 3D physics: `Rigidbody` (non-kinematic, continuous collision detection for fast pucks) +
  `BoxCollider` on pucks (flat-disc approximation — there is no cylinder collider in Unity),
  `BoxCollider` on rails/divider, capsule colliders on the rounded gate posts.
- Low friction, waxed-wood feel: board PhysicsMaterial with dynamic/static friction ~0.02–0.05 and
  bounciness ~0.05; rails bounciness ~0.5 so bank shots stay lively; pucks bounciness ~0.45.
  Combine `Minimum` for friction, `Maximum` for bounce (combine modes decide the pair result — see Physic Material docs).
- A shot is a single velocity set along the pull direction, scaled by pull distance, capped by
  `BoardConfig` min/max shot speed. No per-frame forces while sliding; drag and friction do the work.
- A puck is "at rest" (grabbable) when velocity stays below `PuckConfig.restVelocity`; rotation is
  FULLY frozen (Phase 4 QA, 2026-12-09 — it used to be frozen except around Y, and that was a real
  bug: the puck is a round disc visually but its collider is a 0.75 x 0.28 x 0.75 BOX, so a yawed
  puck's corner reaches 0.375*(cos+sin) = 0.53 in z at 45 deg — past the gate-post inner edge
  (gate half-width 0.575 minus post radius 0.09 = 0.485) — and a straight centre gate shot bounced
  off the post instead of crossing. Proven by SuddenDeathProbe: a 0-deg shot crosses, the same shot
  with the puck yawed 45 deg rebounds at x=-0.44 with -5.5 u/s and never crosses. Yaw is invisible
  on a round disc, so the bounce looked like a phantom deflection. With Y frozen the box stays
  axis-aligned and gate clearance is always 0.375 < 0.485. `Puck.Teleport` also resets rotation to
  identity, so a respawned / clear-lane-moved puck is always in a known state.) Position Y is deliberately NOT
  frozen (Phase 4 QA, 2026-12-09): freezing Y made deep puck-puck overlaps unresolvable — for two
  flat boxes the minimum-penetration axis is Y, which the freeze blocks, so pucks rested
  interpenetrated (0.19 apart in a 60-shot stress run). With Y free the solver pushes overlapping
  pucks up and they settle back down; a puck that still comes to rest stacked on another (y = 0.42,
  seen in run 3; hard pile-ups can pop one as high as y = 1.40 before the snap) is snapped by `GameManager.FixedUpdate` to a free spot on its own half. The
  fly-off respawn rule stays as a safety net.
- Fly-off: a puck leaving the board is respawned on the shooter's side (the shooter fetches it), never
  deleted. Gate crossing is detected by `Puck` itself: its X sign flips while inside the gate slot
  (|z| < gate half-width) — cheap, exact, and no trigger volume needed.
- **Portrait (v2):** board orientation is unchanged (long axis world X). The camera (`CameraRig`) frames it end-on from the P1 end, so the board reads vertical on screen. Gate-cross detection, rest detection, and all physics are unchanged. The centre logo decal is rotated so it reads upright from the P1 camera (it was upside-down/mirrored in v1).

## 9. Input handling

- Mouse and touch share one path: pointer-down on a resting puck on your own half starts a drag;
  drag back toward your own band sets direction and power; release fires, a very short pull cancels.
- Only a resting puck on your own half can be grabbed; a moving puck cannot be picked up. In local
  2-player, each end's input maps to its own half (touch id / screen half).
- Input translates pointer positions into a `ShotCommand` for the pipeline (§12). It never applies
  forces, never reads game state, and touches UI only for the aim guide / power bar (drag feedback).
- `SlingController.DragTo` / `Release` are total functions: they no-op when no drag is active
  (Phase 4 QA, 2026-12-09 — `DragTo` used to dereference the held puck unchecked, so a missed grab
  followed by a drag call threw a NullReferenceException through the harness's reflection path).
- Aim guide (`LineRenderer`) + power bar show direction/power while dragging; both hide on fire/cancel.
- **Portrait (v2):** P1 drags in the bottom half of the screen, P2 in the top half (local 2-player; touch id tracked per side, mouse maps to P1 in VsAI). The power bar sits above the bottom band. Input still raycasts through the camera onto the board plane, so the end-on camera needs no input-code change. Portrait camera framing values (position/angle/FOV) are data in the config assets, not hard-coded.

## 10. AI difficulty model

- Difficulty is data, not code: three `AIDifficulty` assets (Easy / Normal / Hard). The AI controller
  is identical for all three; only the config changes.
- Two knobs, per `RESEARCH.md`: reaction time between shots (Easy ~2.2s, Normal ~1.2s, Hard ~0.7s)
  and aim/power error (error added to chosen direction and power, largest on Easy: Easy 15 deg /
  0.25 power, Normal 6 deg / 0.12, Hard 2.5 deg / 0.05). Easy was retuned in Phase 4 QA
  (2026-12-09, 1.8s/12 deg/0.20 -> 2.2s/15 deg/0.25) because the harness bot — a weak,
  high-variance casual-player proxy — lost every Easy match 2-0; after the tune it won one 2-1.
  Human feel on Easy is still unconfirmed by a real player (see the browser playtest notes).
- Shot selection: pick the resting puck with the clearest line to the gate (prefer bank shots when the
  gate is crowded), then add the configured error. AI never sees the player's drag or reads input.
- AI uses the seeded RNG (§12.4) so a match can be replayed from a seed; it acts only in `Playing`,
  and only through the same command pipeline as the player.

## 11. Audio (v2: mixer added)

- One `AudioManager` with 9 pre-placed `AudioSource` child components (8 SFX pool + 1 dedicated music source), wired in the Inspector and collected with `GetComponents<AudioSource>()` in `Awake` — never `AddComponent` at runtime.
- AudioMixer asset `Assets/Audio/SlingPuckMixer.mixer` with Music / SFX / UI groups; mute persisted in `PlayerPrefs` (`SlingPuck_Muted`) via `AudioManager.SetMuted(bool)`, applied to the mixer's exposed `MasterVolume` parameter on the Master group (-80 dB = silent, 0 dB = full). `AudioManager` also has a `musicGroup` field for the music source added in the polish phase.
- Music (Phase 3): `Assets/Audio/music_loop.wav`, a 16 s procedurally generated calm ambient loop (Cmaj7–Am7–Fmaj7–Gadd9 pad + sparse pentatonic plucks, generated by `Assets/Audio/generate_music.py`, seamless — crossfade weights sum to 1 at the loop point). It plays on the dedicated looped `musicSource` (Music group, volume 0.35): starts on match start (Countdown), plays through rounds and end screens, pauses with the pause menu, stops on quit-to-menu. A mute toggle ("SOUND: ON/OFF") lives on the pause menu (`UIManager.muteButton`); it calls `SetMuted` and re-reads `IsMuted` for its label.
- Sounds are triggered by events (§3), never by polling state. Clips are 12 procedurally generated
  WAVs in `Assets/Audio/` (see `generate_sounds.py`).
- Web limits: browsers block audio until user interaction, so sounds start only after the first click/tap (menu Start counts as the unlock tap). Music starts from the Countdown phase, which is only reachable via the Start button, so no audio is ever attempted before first interaction.

## 12. Multiplayer-ready architecture (future update — NOT built now)

- No networking code exists here. This section is a seam: decisions that make multiplayer addable later
  without rewriting gameplay. Any change breaking it needs an explicit decision, recorded here.

### 12.1 Decouple simulation from input and presentation

- The core never knows where a shot came from — local player, AI, or (later) the network. All
  shots/actions go through ONE command pipeline as `ShotCommand` values: puck id, direction, power,
  timestamp. The core validates each command (right state? puck at rest? on the shooter's half? power
  within cap?) and applies or rejects it.
- Presentation (aim guide, trails, particles, UI, audio) reacts to core events, never feeds the core.
  Gameplay logic never reads input devices or UI directly.

### 12.2 One player interface

- All players implement `IPlayerController`, whose only job is producing `ShotCommand`s for the pipeline.
  `LocalPlayerController` (pointer input) and `AIPlayerController` (config + seeded RNG) exist now;
  `NetworkPlayerController` is added later via the same interface — no core change.
- Controllers are owned per side (Player 1 / Player 2 slots, bound at match start). Local 2-player is
  two locals; vs-AI is local + AI; network play is local + network. The core never distinguishes them.

### 12.3 Single source of truth, snapshot-friendly

- All authoritative state lives in one place — `GameStateSnapshot` (puck positions/velocities, scores, round,
  timer, game phase) — captured by the core from `GameManager`, not scattered across MonoBehaviours. UI/AI/effects read it via
  events or read-only access; they never keep their own copy of the score.
- State is serializable/snapshot-friendly: plain data (ids, vectors, floats, enums), no UnityEngine
  references, no MonoBehaviour state. Snapshot = whole match state at a tick; command = small delta.
  Sync model: server-authoritative snapshots plus commands. No RPC-spaghetti.

### 12.4 Determinism (as practical as Unity physics allows)

- Gameplay decisions run on fixed-timestep physics steps (`FixedUpdate` cadence), not per-frame `Update`.
  Timer, win checks, and round transitions are driven from those steps and from events.
- Seeded RNG only: `SeededRandom` in `Utils` (`Assets/Scripts/Utils/SeededRandom.cs`, a deterministic wrapper around `System.Random` — created in the v2 refactor; §12.4 referenced it before it existed), seeded per match. `GameManager` seeds it once per match from wall-clock time taken at the menu edge (`SeededRandom.FromWallClock()` folds `DateTime.UtcNow.Ticks` to an int seed). AI error and tie-breaks draw from it. `UnityEngine.Random` is banned from core logic and AI (cosmetic effects only). Same seed + same commands must produce the same match decisions.
- No gameplay logic reads input, the clock, or UI directly. Wall-clock time is converted once, at the
  edge, into the command timestamp.

### 12.5 Event-driven replication

- State changes are already events (§3). A future network layer subscribes to the same events
  (`PhaseChanged`, `ScoreChanged`, `GateCrossed`, `ShotFired`, …) to replicate state, exactly as
  UI/audio subscribe today. Adding a subscriber must not change the publisher.

### 12.6 The multiplayer seam — where the transport plugs in

- Transport (e.g. Netcode for GameObjects) plugs in at exactly three points, and nowhere else:
  1. **Command ingress:** `NetworkPlayerController` implements `IPlayerController`; it receives remote `ShotCommand`s and feeds them into the same pipeline as local ones. The server validates every command the same way, whoever sent it.
  2. **State egress:** a network synchroniser subscribes to the §3 events and sends `GameStateSnapshot` snapshots (plus commands since the last snapshot) to clients. Clients apply snapshots and render from them; they do not run their own authoritative simulation.
  3. **Session lifecycle:** menu/lobby code (not the core) creates the session, binds the two controller slots, and hands the match seed to both sides. `GameManager` starts identically for local and network matches.
- What NOT to touch: the state machine (§2), command validation, physics (§8), the AI controller, and
  the event list (§3). If a network feature seems to need a change there, put the adaptation in the network layer.
- Server-authoritative, always: clients predict presentation only (aim guide, local drag feedback).
  A client never decides a score, a round win, or a respawn.

## 13. WebGL build notes (URP, release)

- URP setup: create a URP Asset (`Create → Rendering → Universal Render Pipeline → Pipeline Asset`) and assign it in `Project Settings → Graphics → Scriptable Render Pipeline Settings`. Keep URP minimal for Web: no post-processing, one directional light, no/cheap shadows, low-poly board/pucks, compressed textures.
- Release settings (Unity's recommended Web player settings): Compression **Brotli** (smallest; needs HTTPS + server sending `Content-Encoding: br` — Decompression Fallback only if the host cannot), API Compatibility **.NET Standard 2.1**, Managed Stripping **High**, Enable Exceptions **None** (with Target WebAssembly 2023 on), Data Caching **on**, Debug Symbols **off**, IL2CPP optimised for size.
- Memory: keep Maximum Memory Size as small as the game fits in (start 256–512 MB; Unity supports up to
  4096 MB, but oversized heaps can fail to allocate — 2048 MB is enough for most apps). The `.data` file
  is held in browser memory for the whole session, so keep assets small.
- Development builds are uncompressed and very large — never judge release size from one. Measure the
  `Build/` folder itself, not the Build Report.
- Before release, verify over HTTPS on a real host: (1) cold-cache load in Chrome/Firefox, (2) Brotli
  headers correct, (3) audio starts after first interaction, (4) no out-of-memory in a full best-of-3,
  (5) 60 fps on a mid-range laptop, (6) touch works on a phone browser, (7) pause/resume/quit work.
- **Portrait (v2):** `defaultScreenOrientation: Portrait`, reference resolution 1080x1920, Canvas Scaler set for 9:16 phones, WebGL canvas sized 9:16. Test resolutions: 720x1280, 1080x1920, 1170x2532, 1440x3200.

## 14. Rules and non-goals

- No `Update()` polling of game state; no `Find` calls at runtime; no magic numbers — configs.
- No scene-placed magic objects: everything reusable is a prefab, wired in the Inspector.
- **No runtime generation (v2 hard rule):** zero `Instantiate` / `Destroy` / `AddComponent` / `new GameObject` in gameplay code (`Assets/Scripts`, except Editor-only tooling under `Assets/Editor/`). Everything is pre-placed in the scene/prefabs with Inspector references. Singleton guards must not destroy: with exactly one instance placed in the scene, a duplicate logs an error and disables itself instead of destroying.
- **One serializable class per script file:** Unity resolves ScriptableObject / MonoBehaviour script assets by file name — v1's `Configs.cs` held three ScriptableObject classes and, on reimport, `PuckConfig` / `AIDifficulty` lost their `m_Script` refs and loaded as null (v2 fix: `BoardConfig.cs`, `PuckConfig.cs`, `AIDifficulty.cs`, plus `ParticleReturner.cs` split out of `ObjectPool.cs`). Never put two serialized classes in one file.
- **Seeded RNG (v2 enforcement):** `UnityEngine.Random` is banned from core logic and AI. The match seed comes from `SeededRandom`, seeded once per match from a time-derived value at the menu edge. Cosmetic effects only may use `UnityEngine.Random`.
- No networking now. Do not add Netcode, RPCs, or a lobby until Harry asks for multiplayer.
- Changing a locked decision (state list, command shape, config list, folder layout) means updating
  this file in the same change — the doc is the contract.

## References

- https://unity.com/how-to/organizing-your-project — Unity's project-organisation guidance: folder structure, naming, no spaces in names, keep internal assets separate, break work into prefabs.
- https://docs.unity.com/en-us/engine/7000.0/manual/scripting/get-started/fundamental-unity-types/class-scriptable-object — ScriptableObject data assets: shared data by reference, created via CreateAssetMenu, read-only at runtime in a build.
- https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Pool.ObjectPool_1.html — UnityEngine.Pool.ObjectPool<T> API: create/get/release/destroy callbacks, collectionCheck, capacities.
- https://learn.unity.com/tutorial/mobile-development-techniques — Unity Learn (Trash Dash): GameManager as Singleton + finite state machine, and object pooling to avoid Instantiate/Destroy churn and GC.
- https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@7.2/manual/configuring-universalrp-for-use.html — Configuring URP: create the URP Asset and assign it in Graphics settings.
- https://docs.unity.com/en-us/engine/6000.5/manual/platform-specific/webgl/building-distribution/web-optimization/player — Recommended Web player settings: Brotli, .NET Standard 2.1, stripping High, exceptions None, memory up to 4096 MB.
- https://docs.unity3d.com/6000.4/Documentation/Manual/webgl-audio.html — Audio in Web: Web Audio implementation, only mixer volume changeable on Web, AAC encoding, compressed-audio load types, autoplay blocked until user interaction.
- https://docs.unity3d.com/2022.3/Documentation/Manual/class-PhysicMaterial.html — Physic Material reference: dynamic/static friction, bounciness, friction/bounce combine modes and defaults.
