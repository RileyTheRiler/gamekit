# Integrator Role Notes (Antigravity on Tardis)

- **Owns:** PR reviews, real Unity `6000.7.0f1` verification, `Editor/` scene wiring, `NOW.md`, and merging to `main`.

## Project Lessons
- Unity batchmode on Tardis requires Unity Hub open once after reboot for Personal license IPC, and the Unity Editor closed on the target project before `unity/run_unity_tests.ps1`.
- Real GPU visual checks (`GameKitVisualVerify.CaptureMoodScreenshots`) must run WITHOUT `-nographics` so the RTX 5050 renders real URP pixels; also exports `starter_walkmask.png` for paint-to-fix navigation checks.
- Always run `python tests/check_zero_spend.py`, `unity/run_core_tests.ps1`, and `unity/run_unity_tests.ps1` before approving/merging Unity PRs.
- When new C# scripts are added under `unity/Packages/com.riley.gamekit/`, never hand-write `.meta` files — run Unity batchmode so Unity generates valid `.meta` GUIDs, then commit them cleanly.
