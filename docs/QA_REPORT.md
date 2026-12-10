# QA Report — Sling Puck 3D (polish phase)

Platform/engine version: Unity 6000.0.85f2 LTS, URP, WebGL, portrait 9:16.
Test environment: headless Linux VM, batchmode via run-editor.sh (nochown shim); QA harness in-editor; captures at 720x1280 / 1080x1920 / 1170x2532 / 1440x3200. Real-browser environment (added 2026-12-10): Firefox 162 under Xvfb, software llvmpipe WebGL2, served from this VM over http://127.0.0.1:8901/, driven by Selenium + geckodriver (scripts in ~/workspace/firefox/playtest/).
Build command + actual exit status: polish-phase build RUN 2026-12-10 (license reactivated ~16:37 PKT): `./run-unity.sh -batchmode -nographics -executeMethod SlingPuck.Editor.BuildScript.BuildWebGL -quit -logFile Logs/build_webgl_polish.log` → exit 0, "SlingPuck WebGL build result: Succeeded (15 MB, 838.3s)". Output `~/workspace/unity-games/SlingPuck3D-Build/WebGL`, 16,477,939 bytes, verified by fresh Brotli decompression: data 6,478,710 → 17,471,914 bytes (UnityWebData1.0 header), wasm 9,781,575 → 56,556,595 bytes (\0asm header), framework 79,325 → 478,392 bytes (valid JS, `var unityFramework`).

## v2 carried-forward results (2026-12-09, evidence: Logs/qa_harness.log, SceneValidator)
| Test | Expected | Actual | Evidence | PASS/FAIL/NOT RUN |
| --- | --- | --- | --- | --- |
| Compile | 0 C# errors | 0 errors | Editor log | PASS |
| SceneValidator | All checks pass | 163/163 | SceneValidator run | PASS |
| No-runtime-generation grep | 0 hits | 0 hits (re-verified 2026-12-10) | grep over Assets/Scripts/ | PASS |
| VsAI Easy/Normal/Hard best-of-3 | Complete without errors | Completed, 0 console errors | qa_harness.log | PASS |
| Local 2-player | Full match playable | Completed | qa_harness.log | PASS |
| Overtime / sudden death | Tie -> 60s OT -> winner | Verified incl. sudden-death gate win | qa_harness.log | PASS |
| Both-halves-empty edge case | Shooter wins, no softlock | Fixed + verified | qa_harness.log | PASS |
| Timer-mid-flight / pause-mid-drag | No corruption | Verified | qa_harness.log | PASS |
| Controls / stress 60 shots | No errors | 60/60 | qa_harness.log | PASS |
| 4 portrait resolutions | No clipping/overlap | Verified (HUD re-anchored fix) | qa_res_*.png | PASS |
| Audio mute / quit / rematch | Correct state | Verified (mute-toggle, quit-music-stopped, rematch-started) | qa_harness.log tail | PASS |

## Polish-phase QA (RUN 2026-12-10, after license reactivation ~16:37 PKT)
| Test | Expected | Actual | Evidence | PASS/FAIL/NOT RUN |
| --- | --- | --- | --- | --- |
| Visual tail applied (how-to wrap, motif layering/highlight) | Text wrapped, motif behind panel, softer highlight | Applied, exit 0; all 6 how-to bullets readable, motif reads as pucks behind panel | Logs/polish_apply2.log, Logs/polish_capture2.log | PASS |
| Burst/confetti retune | Small, short, board stays readable | Gate cloud 3.26×4.25 (was 6.69×8.17), confetti 3.40×4.40 (was 7.26×8.74); small sparkle cluster at gate in Editor captures AND in real-browser playtest | burst_gate.png, burst_confetti.png, playtest_game.png | PASS |
| Puck-pop root fix | No puck above board surface | Y ceiling (restY+0.30) + overlap snap in Puck.cs/GameManager.cs; 0 y≈1.40 events in harness; snaps never fired (0 events) — they stand as safety nets, untested in live play | Logs/qa_harness.log | PASS |
| Easy AI human balance | Casual human finds it easy | Retuned (reaction 2.2→3.0, aim error 15→22°, power error 0.25→0.35, first-shot delay 2→2.5); retuned Easy beat the harness bot 2–0 — the bot is deliberately weak, so this does NOT confirm human balance | AI_Easy.asset, Logs/qa_harness.log | UNVERIFIED (human test still needed) |
| Audio balance / mute | Balanced, mute persists | Unchanged by design (music 0.35, SFX 0.4–1.0, mute via mixer −80 dB/0 dB in PlayerPrefs); mute covered by harness | Logs/qa_harness.log | PASS (in-editor); UNVERIFIED in a real browser |
| Match-end screen capture | Captured + inspected | First-ever capture: "Player 1 wins the match!" 2–0, PLAY AGAIN / MAIN MENU | polish_matchend.png | PASS |
| Full QA re-run (harness + SceneValidator) | 162/162 + 163/163 | Harness 162/162, 0 failures, 0 console errors (2026-12-10 11:53); SceneValidator 163/163, 0 failures | Logs/qa_harness.log, Logs/scene_validator_polish.log | PASS |
| Browser playtest | Real browser load + play + FPS | FIRST real playtest achieved: Firefox 162 under Xvfb (llvmpipe software WebGL) — page loaded, menu rendered, START GAME click entered gameplay, drag shot crossed the gate (burst visible), timer counted 2:00→1:45 in real time; 0 failed resources, no warning banner, no alert; FPS 8.8 menu / 9.8 game — SOFTWARE-rendered on a 1.5-CPU VM, indicative only, NOT a device measurement; console messages not directly captured (Selenium+Firefox has no console-log API) — absence of errors is inferred from visible behaviour | Logs/playtest_browser.json, Screenshots/playtest_menu.png, playtest_game.png | PASS (with the FPS/console caveats above) |
| WebGL rebuild + verify | Brotli-verified build | 16,477,939 bytes, exit 0, Brotli-verified (data UnityWebData1.0, wasm \0asm, framework valid JS) | Logs/build_webgl_polish.log | PASS |

Blockers and release decision: license blocker CLEARED (reactivated 2026-12-10 ~16:37 PKT). No release claim until Harry (owner) gives release approval — the coordinator does NOT record implementation/release approvals. Remaining honest limits: Easy AI human balance unverified (needs a real person to play); no real-device frame-time profiling (only software-rendered browser FPS); known-minor dark hatch where resting pucks touch (rendering nit, not interpenetration).

## v2.0 independent gates
Visual Fidelity: PASS (evidence: docs/FIDELITY_COMPARISON.md — all 2026-12-10 FAILs resolved with Editor + real-browser evidence).
Authored Unity Architecture: PASS (evidence: docs/ARCHITECTURE_AUDIT.md — fresh Editor verification 2026-12-10: SceneValidator 163/163, harness 162/162, 0 runtime-creation hits; SampleScene.unity removed).
Matched-action frame comparison: NOT POSSIBLE — no reference video exists (still photo only); still-to-still comparison done instead.
Target device frame-time profiling: UNVERIFIED — only software-rendered browser FPS exists (8.8 menu / 9.8 game, llvmpipe, weak VM); no real-device profiling.
Known mismatches and iteration outcomes: polish iteration 1 COMPLETE — burst/confetti retuned and probe-verified; how-to/motif fixed and re-captured; far end lighting fixed; match-end captured; puck-pop root-fixed; Easy AI retuned (human balance still unverified); first real browser playtest passed. Known-minor: dark hatch at puck contact edges.
