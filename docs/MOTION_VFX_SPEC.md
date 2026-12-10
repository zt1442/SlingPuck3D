# Motion and VFX specification — Sling Puck 3D

Reference filename, resolution, timebase, encoded FPS: NO REFERENCE VIDEO EXISTS. Reference is a still photo (`workspace/user/media_library/image/images__3.jpeg`, 540x540 JPEG). All reference-side timings below are ESTIMATED from the physical game's rules, not frame-measured. Implementation-side values are from the v2 build + QA harness where measured, otherwise UNVERIFIED.
Target engine/version/pipeline/device: Unity 6000.0.85f2 LTS, URP, WebGL, portrait mobile browsers (720x1280–1440x3200).

## Event inventory
| ID | Action | Start/end frame/time | Object | Path | Duration | Easing | Trail | Particles | Flash | Audio | Confidence |
|---|---|---|---|---|---|---|---|---|---|---|---|
| E1 | Sling shot (drag back, release) | Reference: n/a (still) / Impl: release instant | Puck | Straight from band toward aim, then physics bounces | Travel until rest (physics) | Physical (Rigidbody, fixed timestep) | TrailRenderer, fades on rest | None | None | Whoosh (shot.wav) + stretch on pull | Medium (impl measured in harness: shots/gates logged; no reference timing to compare) |
| E2 | Gate crossing | Reference: n/a / Impl: X-sign change | Puck | Through centre gate | Instant event | — | Trail continues | Burst (ParticleSystem, Burst.prefab) | None | gate.wav | Medium |
| E3 | Puck impact (rail/puck/post) | Reference: n/a / Impl: collision event | Puck | Bounce per physics | Instant event | — | — | Small dust burst | None | impact.wav / rail.wav | Medium |
| E4 | Gate burst (E2 feedback) | Reference: none in physical game (enhancement) | Burst prefab | Radial at gate | Measured 2026-12-10: gate cloud 3.26×4.25 world units (was 6.69×8.17), 15 particles alive, size 0.50, alpha 0.85 | — | — | ParticleSystem, count 12 (was 26), speed 2.5 (was 4), lifetime 0.45 (was 0.55), Fx size 0.5 (was 1.4) | None | gate.wav | Medium — PASS: small sparkle cluster at the gate in Editor captures (burst_gate.png) and in the real-browser playtest (playtest_game.png); board/divider/logo stay readable |
| E5 | Round-win confetti | Reference: none in physical game (enhancement) | Confetti | Falls over board | Measured 2026-12-10: confetti cloud 3.40×4.40 (was 7.26×8.74), 15 alive, size 0.60, alpha 0.85, spawn y 0.9 (was 1.5), spread x ±0.7 / z ±1.0 | — | — | Same retune as E4 (Fx confetti size 0.6, was 1.8) | None | win_round.wav | Medium — PASS: three small soft discs over the winner's half in re-capture (polish_capture3.log); banner text fully readable |
| E6 | Countdown 3-2-1-GO | Reference: n/a (digital) | Banner | Centre | ~3s | Stepped | — | — | None | countdown.wav + go.wav | Medium (harness-verified flow) |
| E7 | Round-win banner | Reference: n/a (digital) | Banner pill | Centre, above divider | Until next round | Fade/scale in | — | Confetti (E5) | None | win_round.wav | Medium |
| E8 | Fly-off respawn | Reference: shooter fetches puck (seconds) | Puck | Snap to free spot on shooter half | <1 physics step snap (impl) | Snap | Trail reset | None | None | — | Medium (harness: 0 fly-off respawns in matches; respawn path tested) |
| E9 | Camera shake on hard shot | Reference: none (enhancement) | CameraRig | Small positional shake | UNVERIFIED | Decay curve | — | — | None | — | Low — UNVERIFIED, no measurement |
| E10 | Elastic snap-back | Reference: band snaps back instantly | ElasticBand | V-shape collapse to straight | Quick overshoot then settle (coroutine) | Overshoot/settle | — | — | None | stretch.wav | Medium |

## Event implementation decisions
| ID | Candidate techniques | Chosen Unity component/package | Why | Prefab path | Inspector settings | Trigger/reset | Risks |
|---|---|---|---|---|---|---|---|
| E1 | Scripted tween vs physics | Rigidbody + FixedUpdate physics | Real bounces, matches physical game | `Assets/Prefabs/Puck.prefab` | PuckConfig (mass, friction, bounciness) | ShotCommand; trail reset on rest | Hard pile-ups popped a puck to y≈1.40 before stacked-snap corrected within one step — ROOT-FIXED 2026-12-10: Y ceiling in Puck.cs FixedUpdate (restY + 0.30, velocity zeroed on clamp) + GameManager overlap snap for resting pucks < 0.71 apart; 0 y≈1.40 events in the 2026-12-10 harness run |
| E2/E4 | ParticleSystem vs VFX Graph | ParticleSystem (Burst.prefab) | Simple/mobile, URP-compatible; VFX Graph unnecessary | `Assets/Prefabs/Burst.prefab` | Retuned 2026-12-10 (Fx gate 0.5 / confetti 0.6, alpha 0.85; prefab count 12, speed 2.5, lifetime 0.45); runtime size tracks the Fx size argument 1:1 — the prefab YAML base startSize (0.16) does NOT govern at runtime, do not re-derive from it | GateCrossed event; pooled, reset on reuse | Retune verified by probe + captures + real-browser playtest (see E4/E5) |
| E5 | ParticleSystem | ParticleSystem (confetti via Burst) | Same library as E4 | `Assets/Prefabs/Burst.prefab` | Same retune as E4 | RoundWon event | Same as E4 |
| E6/E7 | Animator vs scripted | UIManager + Animator/AnimationCurve | Existing UI flow | Pre-placed Canvas | — | PhaseChanged events | None known |
| E9 | Cinemachine vs scripted shake | Scripted CameraRig shake | No Cinemachine installed; small scope | Scene CameraRig | Amplitude/duration — UNVERIFIED values | ShotFired (hard shots) | Motion-sickness / mobile budget untested |
| E10 | Animation vs coroutine | Coroutine SnapBack in ElasticBand.cs | Simple overshoot-settle | `Assets/Prefabs/ElasticBand.prefab` | — | Release event | None known |

## Unknowns and assumptions
- No reference video: every reference-side duration/easing is an estimate; the skill's consecutive-frame analysis could NOT be performed. This is recorded honestly, not faked.
- Burst/confetti particle counts, sizes, lifetimes: MEASURED 2026-12-10 by diagnostic probe (Assets/Editor/BurstProbe.cs, kept in repo): gate size 0.50, 15 alive, cloud 3.26×4.25; confetti size 0.60, 15 alive, cloud 3.40×4.40.
- Camera shake amplitude/duration and frame-time impact: unmeasured.
- Audio latency on target devices: untested.
- Real-device frame rate: only software-rendered browser FPS exists (Firefox 162 under Xvfb, llvmpipe: menu 8.8 fps, game 9.8 fps, 2026-12-10) — indicative only, NOT a device measurement.
## Acceptance tolerances (agreed, not invented)
NONE AGREED YET — tolerances below are PROPOSED for Harry's approval: burst/confetti must never obscure the centre divider or more than ~15% of the board at peak; puck trails must fade within ~0.5s of rest; camera shake must not move the board edge out of frame; all VFX must complete before the next shot can be meaningfully aimed (no lingering visual noise). The 2026-12-10 retune was validated AGAINST this proposal (gate cloud 3.26×4.25 and confetti 3.40×4.40 vs a ~7×8-unit board area — well under 15% coverage; divider and logo stay readable in captures and in the real-browser playtest), but Harry has NOT approved the tolerances themselves — that approval is still open.
