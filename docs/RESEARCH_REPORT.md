# Game research report — Sling Puck 3D

Game name/version/platform: Sling Puck (aka Fast Sling Puck / Pucket / Sling Hockey), moopok board 14.4 x 8.5 x 1 in; digital remake in Unity 6000.0.85f2, WebGL, portrait mobile.
Provided links/videos: Harry's photo of the moopok board (`workspace/user/media_library/image/images__3.jpeg`, supplied 2026-12-08 21:30 PKT). NO gameplay video was supplied. No store link was supplied (moopok product dimensions taken from an Amazon listing via a review roundup).
Research performed: 2026-12-08, web search + rule sources; full notes in RESEARCH.md (project root).
Official sources: none — no official moopok/Fast Sling Puck publisher page was found or used.
Additional gameplay evidence: rules pages (below); digital adaptation notes from existing browser 3D versions of the game (controls, AI difficulty timing, bank shots).
Unavailable/blocked sources: official publisher/store page (not found); gameplay video of the reference (never supplied) — motion/timing analysis is therefore ESTIMATED, not frame-measured; see docs/MOTION_VFX_SPEC.md.
Evidence table (claim | source | timestamp/page | status | confidence):
- 2 players, opposite ends, centre divider with ONE gate | fastslingpuck.wiki/sling-puck-rules/ | 2026-12-08 | OBSERVED | high
- Elastic band sling: pull back, release to fire | fastslingpuck.wiki + Harry's photo | 2026-12-08 | OBSERVED | high
- First to clear all pucks from own half wins the round | fastslingpuck.wiki/sling-puck-rules/ | 2026-12-08 | OBSERVED | high
- Puck knocked back into your half is yours again | fastslingpuck.wiki/sling-puck-rules/ | 2026-12-08 | OBSERVED | high
- One hand only, one puck at a time, no pushing forward by hand | fastslingpuck.wiki/sling-puck-rules/ | 2026-12-08 | OBSERVED | high
- Fly-off: shooter fetches it (digital: respawn on shooter side) | fastslingpuck.wiki | 2026-12-08 | OBSERVED (digital adaptation INFERRED) | medium
- Colour does not decide ownership | fastslingpuck.wiki | 2026-12-08 | OBSERVED | high
- FAST format: simultaneous, 5 pucks/side, tie -> sudden death | fastslingpuck.wiki; rogueengineer.com/diy-pucket-game-plans/ (8 pucks variant) | 2026-12-08 | OBSERVED | high
- moopok board 14.4 x 8.5 x 1 in, 20 pucks, 2 spare bands | Amazon listing via review roundup | 2026-12-08 | OBSERVED | medium
- Gate ~2.25 in wide, just over one puck wide | fastslingpuck.wiki; paired.games/games/sling-puck | 2026-12-08 | OBSERVED | medium
- Pucks ~1.5 in / 3.8-4 cm diameter | adeniumbiotech.com/fast-sling-puck-game-rules/ | 2026-12-08 | OBSERVED | medium
- Digital controls: press resting puck, drag back, release; pull = power, diagonal = aim; aim arrow + power bar | games.programnotes.cn/en/games/slingpuck | 2026-12-08 | OBSERVED | high
- AI difficulty by reaction time + aim error (Easy ~1.8s, Normal ~1.2s, Hard ~0.7s) | games.programnotes.cn/en/games/slingpuck | 2026-12-08 | OBSERVED (one browser version; retuned in-project: Easy 2.2s/15°/0.25) | medium
Conflicting versions: puck count per side — FAST 5 vs DIY 8. Resolved: FAST 5 adopted (matches the moopok product family in the photo). Turn-based and points variants exist but were not adopted.
Reference priority and constraints: Harry's photo is the primary authority for the board's look; the rules pages are the authority for rules; where they conflict, the photo wins for visuals and the rules pages win for mechanics. No proprietary assets may be copied — all art is original/procedural.
Open questions: (1) no reference video — motion fidelity cannot be frame-compared; (2) Easy AI human balance unconfirmed; (3) no official source for moopok branding beyond the photo itself.
