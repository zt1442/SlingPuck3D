# Reference Analysis — Sling Puck 3D

Source | Access status | Observed behavior | Evidence timestamp/file | Confidence | Unknowns
--- | --- | --- | --- | --- | ---
Harry's photo of moopok board | Accessible, in workspace | Light wood board, raised rails, centre divider with one gate, red elastic bands on steel posts, black pucks, red "moopok / SLING PUCK" logo with black arrow banner in each half, dark guide lines, red triangle marker; a hand pulling a puck at the near band | `workspace/user/media_library/image/images__3.jpeg`, 2026-12-08 | high | Photo is a still — no motion, timing, or sound observable
fastslingpuck.wiki rules | Accessible 2026-12-08 | Full rules: sling shooting, win by clearing own half, knocked-back pucks, one hand/one puck, no pushing, fly-off fetch, colour-independent ownership | RESEARCH.md | high | None material
games.programnotes.cn | Accessible 2026-12-08 | Digital adaptation: drag-back controls, aim/power UI, AI timing by difficulty | RESEARCH.md | high | One browser version's AI timings only
Other rule sources (rogueengineer, paired.games, adeniumbiotech) | Accessible 2026-12-08 | Formats (FAST/turn-based/points/DIY), dimensions, gate/puck sizes | RESEARCH.md | medium | Dimensions vary by board size
Gameplay video of the reference | NEVER SUPPLIED | — | — | — | All motion timing, easing, and audio sync are ESTIMATED, not frame-measured

Gameplay rules: FAST simultaneous play, 5 pucks/side, first to empty own half wins the round; best-of-3; 2:00 timer; 60s sudden-death overtime on a tied timer.
Controls: press a resting puck, drag back toward own band, release; pull distance = power, diagonal = aim; aim arrow + power bar; very short pull cancels; moving pucks cannot be grabbed.
Timing: physical sling is near-instant on release; puck travel is Rigidbody physics (no scripted path). No reference timings exist to compare against — see docs/MOTION_VFX_SPEC.md.
Collisions: puck-rail, puck-puck, puck-post bounces; gate crossing detected by X-sign change; fly-off respawns on shooter side.
States: Menu, Countdown, Playing, RoundEnd, MatchEnd, Paused; sudden death as overtime state.
Progression: rounds won (best-of-3), match score; no levels, economy, or boosters.
Feedback: gate burst + sound on crossing, impact sound + dust on collision, trail behind moving pucks, camera shake on hard shots, round-win banner + confetti, countdown beeps.
UI: digital addition (no UI on the physical board): mode/difficulty select, How to Play, HUD (scores, timer, pucks left, power bar, pause), pause overlay, round-win banner, match-end panel.
Sound: physical game has wood-on-wood clicks only; digital SFX (shot whoosh, impact, rail, gate, win/lose, countdown, stretch) + music loop are enhancements.
Visual style: faithful to the photo — light/matte wood (polish deepened the tone, an approved enhancement), black + white rimmed pucks, red bands, steel posts, red logo. HUD is dark navy/gold, edge-anchored.
Deviations (approved): drag-back digital controls; fly-off respawn; HUD/timer/best-of-3/overtime/AI; portrait 9:16 framing (board vertical on screen, P1 bottom / P2 top) — the physical board is landscape, the game is a portrait mobile game per Harry's 2026-12-09 brief.
Permissions: all art original/procedural; no proprietary assets copied. The moopok wordmark is recreated from Harry's own board photo.
Next questions: Easy AI balance vs a real human; live-browser performance; burst/confetti final tuning.

## v2.0 mandatory attachments
Attached: docs/RESEARCH_REPORT.md and docs/MOTION_VFX_SPEC.md. Effects cite the photo (no timestamps exist — still image) and the rules sources; confidence is marked per event. Recorded FPS vs engine performance: no reference recording exists, so there is no recorded FPS to separate; engine frame times are UNVERIFIED until a real browser playtest with profiling happens.
