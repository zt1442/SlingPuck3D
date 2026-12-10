# Sling Puck 3D

A polished, professional-quality 3D remake of the wooden Sling Puck game, built in Unity as a **portrait (9:16) mobile game** for WebGL.

Pull a puck back against the elastic band, aim, release — and sling it through the centre gate into your opponent's half. First player to clear **all pucks from their own half** wins the round. Best of 3 rounds, 2:00 per round, sudden-death overtime on a tie.

## Features

- **Game modes:** Player vs AI (Easy / Normal / Hard) and local 2-player
- **Rules:** 5 pucks per side, simultaneous fast play, gate detection, fly-off respawn, best-of-3 rounds
- **Physics:** Real Unity 3D physics — puck collisions, rails, elastic-band shooting with drag-back aim and power bar
- **Presentation:** URP, portrait 9:16 layout, wooden moopok-style board, trails, burst particles, camera shake, AudioMixer with music + SFX
- **Architecture:** Clean, modular, multiplayer-ready — one command pipeline for all shots, players behind one `IPlayerController` interface (Local / AI now, Network later), event-driven state changes, ScriptableObject configs. See `ARCHITECTURE.md`.
- **No runtime generation:** Every game object, UI element and effect is pre-placed in the scene/prefabs with Inspector references — zero `Instantiate` / `Destroy` / `AddComponent` in gameplay code.

## Requirements

- Unity **6000.0.85f2 LTS** (or newer 6000 LTS) with the **WebGL** build module
- No other modules needed

## How to open

1. Clone the repo.
2. Open the project in Unity Hub / the Unity Editor (6000.0.85f2).
3. Open the main scene in `Assets/Scenes/` and press Play.

## How to play

- Press a **resting** puck on your half, drag it back toward your band to aim and set power, release to shoot.
- A very short pull cancels the shot. You can only grab a puck that has stopped moving.
- Pucks knocked into your half are yours again — clear them to win.

## Project structure

```
Assets/
  Scenes/        Main scene (portrait 9:16)
  Scripts/       Gameplay, AI, UI, audio, effects
  Prefabs/       Board, Puck, ElasticBand, Burst
  Materials/     Board, pucks, bands
  Textures/      Procedural board textures
  Audio/         Music + SFX
  Editor/        QA harness and tooling
Packages/        Package manifest
ProjectSettings/ Unity project settings (portrait orientation, WebGL)
```

## Docs

- `RESEARCH.md` — game rules and research behind the design
- `REBUILD_PLAN.md` — the portrait rebuild plan (R&D, audit, phases, QA)
- `ARCHITECTURE.md` — architecture and the multiplayer seam

## Status

Production polish COMPLETE 2026-12-10 (design approved by owner 2026-12-10 16:34 PKT; license reactivated same day). Visual tail applied, burst/confetti retuned and probe-verified, puck-pop root-fixed, Easy AI retuned, full QA re-run PASS (harness 162/162, SceneValidator 163/163), WebGL build 16,477,939 bytes Brotli-verified, and the FIRST real browser playtest passed (Firefox 162 under Xvfb: menu → START GAME → drag shot through the gate, timer live, 0 failed resources). Gates: Visual Fidelity PASS, Authored Architecture PASS (see `docs/`). Release still needs the owner's release approval.

Download the polished WebGL build: https://muse.ai/files/1457883744083339/1217667931204353/nbukklhhr146d9sibxyi25h1/SlingPuck3D-WebGL-polish-final.zip (16,166,566 bytes; link expires 2026-12-12 17:31 PKT). Unzip and serve the folder over HTTP (e.g. `python3 -m http.server`), then open `index.html` in a browser.

Honest limits: no reference video exists (still photo only), so motion timing is estimated; no real-device frame profiling (browser FPS measured was software-rendered: 8.8 menu / 9.8 game on a weak VM — not a device number); Easy AI human balance unverified (needs a real person to play); known-minor dark hatch where resting pucks touch.
