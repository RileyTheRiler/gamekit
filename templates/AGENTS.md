# {{GAME_NAME}}: rules for every AI working on this game

Read `NOW.md` and this file on the latest `origin/main` before any change, and branch from there.
Replace every `{{...}}` placeholder when you copy this file into a new game, then delete this line.

AI-assisted, never AI-made. Code that compiles is not proof that the game works, is fun, or looks right.

## Team and file lanes
| Role | Owns | Hands off |
| --- | --- | --- |
| Builder A: logic, narrative, simulation | {{LOGIC_PATHS}}, logic and balance tests | visuals, shaders, UI styling, `NOW.md` |
| Builder B: visuals, UI, assets | {{VISUAL_PATHS}}, shaders, materials, concept sheets, asset scripts | game state, RNG and math, `NOW.md` |
| Overseer: review and integration | PR review, running the suite, scene wiring, `NOW.md`, merges after the human's OK | inventing mechanics or art direction |
| Human ({{OWNER}}) | creative direction, taste, audio, playtest sign-off, merge approval | |

- Edit only files in your lane. Name any file outside it in the PR description and say why.
- Never hand-edit scene files ({{SCENE_FILES}}). Generate and wire them from code.
- `main`, `NOW.md` and this file are the shared whiteboard. Never let local work drift from `origin/main`.

## Verification
- Zero trust: no claim counts until real execution backs it. Run before every review:
  - Fast logic tests: `{{FAST_TEST_COMMAND}}`
  - Full engine suite: `{{FULL_TEST_COMMAND}}`
- Measure, don't guess. Tune timings, clearances and balance with a seeded headless probe or a
  500 to 1,000 run Monte Carlo sim, and report what it measured (win rates, turn counts, deadlocks).
- Watch frame time and load time whenever dense props, shaders or particles land. Flag regressions.
- Never loosen a threshold, skip or quarantine a check, or rebaseline a golden to get green.

## Architecture
- Hard wall between logic and presentation: simulation code has no UI, rendering or engine-scene
  imports. It emits structured state and events (for example `MOVE`, `NOISE`, `ALERT`); views
  only subscribe and render.
- Prefer room and connector graphs with discrete time ticks, so one headless engine can drive a
  text UI now and a real-time-with-pause view later.
- Keep logic in text scripts, not visual node graphs or hand-edited scene files.
- One controller per system. No duplicate managers, no unrequested roadmaps or extra docs.

## Iteration
- Graybox and headless first. Lock and balance the core loop before any polish pass.
- When exploring a mechanic, layout or look, offer 5 to 10 variations for the human to pick and blend.
- After 2 to 3 failed patch attempts on one feature, recommend scrapping the branch and rebuilding
  from a tighter spec.
- Every fix ships with a regression test that fails on the old code, plus a one-line rule under
  Lessons below.

## Visuals and assets
- Concept sheet first: build a concept sheet from a screenshot of the working graybox, get the
  human's approval, then build to it.
- Asset order: reuse the project's existing kit, then curated CC0 packs on one rig and scale
  standard, then scripted Blender for low-poly or modular props only. No AI-generated 3D for
  close-up hero characters. Record source and license for every external asset.
- Before a polish pass, deconstruct a reference clip with `CLIP_DECONSTRUCTION.md`.
- After each playable milestone, critique a 30 to 60 s recording as a player of {{GENRE}}, not as a
  generic reviewer.

## Human-owned gates
- Audio: AIs cannot hear. Flag each audio hook with a name and leave the pick to the human.
- Merges: never auto-merge or mark a PR ready unless asked. Present a 5-bullet diff summary plus
  the test output, wait for the human's playtest notes, and merge only on explicit approval.
- After every merge, update `NOW.md` (under 60 lines) and push it.

## Lessons
One line per solved bug or engine quirk, each backed by a regression test.
- (none yet)
