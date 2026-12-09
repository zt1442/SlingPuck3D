# Sling Puck 3D — Research Notes (collected 2026-12-08)

Source image: moopok "SLING PUCK" wooden board (Harry's photo). Game also known as:
Fast Sling Puck, Pucket, Sling Hockey, Slingshot Hockey, Bungee Table Hockey.

## The real game

- 2 players, opposite ends of a wooden board split by a centre divider with ONE gate.
- Each player has an elastic band (bungee) stretched across their end.
- Pull a puck back against your elastic, release — it slings forward, bounces off
  rails/pucks, hopefully through the centre gate into the opponent's half.
- First player to clear ALL pucks from their own half wins the round.
- A puck knocked back into your half is yours again and must be cleared again.
- One hand only, one puck at a time, elastic stays attached to the board.
- No pushing a puck forward by hand; you may slide pucks around on your own side.
- Fly-off (puck leaves the board): the shooter fetches it (in digital: respawn on shooter side).
- Colour does not decide ownership: any puck resting on your half is yours to fire.

## Formats (agree before play — the build uses the FAST format as default)

- FAST (default, from the photo's product family): simultaneous play, no turns.
  Both players fire whenever they like. 5 pucks per side. First to empty their half wins.
  Tie at time limit -> 60-second sudden-death overtime.
- TURN-BASED variant: players alternate one shot each; same win condition.
- POINTS variant: each puck through the gate = 1 point; first to 5 / 7 / 11 wins.
- DIY/pucket variant: 8 pucks per side, best of 3 rounds.

## Dimensions (real boards — use as proportions for the 3D model)

- moopok board in Harry's photo: 14.4 x 8.5 x 1 in (36.6 x 21.6 x 2.5 cm),
  20 pucks (10 black + 10 white, spares included), 2 spare elastic bands.
- Common full-size boards: 56 x 30 cm / 22 x 14 in (also 20 x 16.5 in DIY, 58 x 32 cm).
- Gate: ~2.25 in (5.7 cm) wide — just over one puck wide — x ~0.75 in tall,
  centred in the middle divider. Rounded gate posts help glancing shots through.
- Pucks: ~1.5 in (3.8-4 cm) diameter, ~0.5-0.8 cm thick, flat cylinders.
- Board surface: smooth, low-friction (waxed wood / printed rink lines).
- Frame: raised wooden rails around the outside; centre divider is a raised wall
  with the single gap.

## Digital adaptations (from existing browser 3D versions)

- Controls (mouse/touch): press a resting puck on your half, drag it back toward
  your own band, release to fire. Pull further = more power; pull diagonally = aim.
- Aiming arrow + power bar while pulling. Very short pull = cancelled shot.
- Only a puck that has come to rest can be grabbed; a puck still moving can't be picked up.
- AI opponent: difficulty = reaction time + aim error (Easy ~1.8s between shots,
  Normal ~1.2s, Hard ~0.7s), with aim/power error on lower difficulties.
- Bank shots off the side rails are a real strategy when the gate is crowded.
- Gate is one puck wide — timing the window matters when the opponent fires through.

## Sources

- https://fastslingpuck.wiki/sling-puck-rules/
- https://fastslingpuck.wiki/
- https://rogueengineer.com/diy-pucket-game-plans/
- https://games.programnotes.cn/en/games/slingpuck
- https://www.paired.games/games/sling-puck
- https://adeniumbiotech.com/fast-sling-puck-game-rules/
- moopok product: 14.4 x 8.5 x 1 in, 20 pucks, 2 spare bands (Amazon listing via review roundup)

## Multiplayer-ready architecture (locked decision, 2026-12-08 — future update, NOT built now)

Harry will update this game to multiplayer later. The architecture must make adding
multiplayer easy without rewriting gameplay:
- Simulation decoupled from input and presentation: the game core never knows whether
  a shot came from a local player, the AI, or (later) the network. All shots/actions
  go through ONE command pipeline (Command pattern — ShotCommand with puck id,
  direction, power, timestamp).
- Players abstracted behind one interface (IPlayerController): LocalPlayerController
  and AIPlayerController now, NetworkPlayerController later — all feeding the same
  commands into the same game core.
- Single source of truth for game state (puck positions, scores, round/timer, phase)
  held in the core, not scattered across MonoBehaviours. State serializable /
  snapshot-friendly for later sync (server-authoritative, state snapshots + commands,
  not RPC-spaghetti).
- Simulation as deterministic as practical: fixed-timestep physics steps for gameplay
  decisions, seeded RNG for AI (no Random in core logic), no gameplay logic reading
  input devices or UI directly.
- Event-driven state changes (C# events) so a future network layer can subscribe to
  the same events to replicate state — UI and audio only listen, never drive the game.
- The multiplayer seam (where a transport such as Netcode for GameObjects plugs in)
  is documented in ARCHITECTURE.md. No networking is built now: no Netcode, no lobby,
  no server.

## Design decisions for the Unity 3D build (locked)

- 3D, board proportions from the moopok board (14.4:8.5), 5 pucks per side, FAST simultaneous format.
- Modes: Player vs AI (Easy / Normal / Hard) + local 2-player (both ends, mouse/touch).
- Best-of-3 rounds, sudden-death overtime on a tied timer.
- Physics: Unity 3D physics (Rigidbody + Physics Material, low friction) on a flat board.
- Unity built-in components where they fit: TrailRenderer for puck trails,
  LineRenderer for aim guide, ParticleSystem for goal/collision bursts,
  AudioSource + AudioMixer for sounds, URP.
- Architecture (Unity production-ready): GameManager (game state machine),
  event-driven UI (C# events, no Update polling), ScriptableObject config
  (board/puck/AI tuning), object pooling for pucks/effects, prefab-driven
  scene (no scene-placed magic objects), addressable-style folder structure.
- Folder structure: Assets/Prefabs, Assets/Scripts (Core, Gameplay, AI, UI, Audio, Utils),
  Assets/ScriptableObjects, Assets/Materials, Assets/Audio, Assets/Scenes, Assets/Models.
