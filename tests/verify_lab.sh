#!/bin/sh
# Phase 2 evidence collection. A successful exit is NOT visual approval.
# Usage: sh tests/verify_lab.sh GODOT REAL_CHARACTER.glb NEW_EVIDENCE_DIR
set -u
if [ "$#" -ne 3 ]; then
  echo 'Usage: sh tests/verify_lab.sh GODOT REAL_CHARACTER.glb NEW_EVIDENCE_DIR' >&2
  exit 2
fi
kit="$(cd "$(dirname "$0")/.." && pwd)" || exit 2
godot="$1"
model="$2"
out="$3"
[ -f "$model" ] || { echo 'Real character GLB not found' >&2; exit 2; }
case "$model" in *.glb|*.GLB) ;; *) echo 'Expected a GLB file' >&2; exit 2 ;; esac
# Resolve absolute paths before starting subprocesses; Git Bash needs native paths for Godot.
model="$(cd "$(dirname "$model")" && pwd)/$(basename "$model")" || exit 2
if cmp -s "$model" "$kit/tests/fixtures/figure_ok.glb"; then
  echo 'The real character cannot be the fixture' >&2
  exit 2
fi
command -v "$godot" >/dev/null 2>&1 || { echo 'Godot executable unavailable' >&2; exit 2; }
command -v timeout >/dev/null 2>&1 || { echo 'timeout unavailable (required by run_all.sh)' >&2; exit 2; }
version="$("$godot" --version 2>&1)" || { echo 'Godot version check failed' >&2; exit 2; }
case "$version" in 4.8.stable*|4.8.*.stable*) ;; *) echo "Expected Godot 4.8 stable; got $version" >&2; exit 2 ;; esac
# Never overwrite evidence or accidentally commit it inside the kit.
parent="$(cd "$(dirname "$out")" && pwd -P)" || exit 2
out="$parent/$(basename "$out")"
case "$out/" in "$kit/"*) echo 'Evidence must be outside the kit' >&2; exit 2 ;; esac
mkdir "$out" || exit 2
scratch="$(mktemp -d)" || exit 2
trap 'rm -rf "$scratch"' EXIT
trap 'exit 130' INT
trap 'exit 143' TERM
native() {
  if command -v cygpath >/dev/null 2>&1; then cygpath -am "$1"; else printf '%s\n' "$1"; fi
}
model_native="$(native "$model")" || exit 2
project_native="$(native "$scratch/project")" || exit 2
out_native="$(native "$out")" || exit 2
export GAMEKIT_LAB_REQUIRE_MODEL=1
export GAMEKIT_LAB_MODEL="$model_native"
status=0
printf 'Godot: %s\nUTC: %s\nCharacter: %s\n' "$version" "$(date -u +%FT%TZ)" "$model_native" > "$out/environment.txt"
if command -v git >/dev/null 2>&1; then
  git -C "$kit" rev-parse HEAD >> "$out/environment.txt" 2>/dev/null || true
  git -C "$kit" status --short >> "$out/environment.txt" 2>/dev/null || true
fi
if command -v sha256sum >/dev/null 2>&1; then sha256sum "$model" >> "$out/environment.txt"; fi
printf 'step\texit\n' > "$out/results.tsv"
run() {
  name="$1"; shift
  "$@" > "$out/$name.log" 2>&1
  rc=$?
  # Some engine errors do not affect the process exit status.
  if [ "$rc" -eq 0 ] && grep -qE 'SCRIPT ERROR|^FAIL|^ERROR:' "$out/$name.log"; then
    rc=1
  fi
  printf '%s\t%s\n' "$name" "$rc" >> "$out/results.tsv"
  printf '%s: %s\n' "$name" "$rc"
  [ "$rc" -eq 0 ] || status=1
  return "$rc"
}
# run_all.sh handles expected negative diagnostics internally, so its summarized output is checked.
run suite sh "$kit/tests/run_all.sh" "$godot" || true
run scaffold sh "$kit/new_game.sh" "$scratch/project" || exit 1
run import timeout 300 "$godot" --headless --path "$project_native" --import || exit 1
run lab_headless timeout 300 "$godot" --headless --path "$project_native" -s res://addons/gamekit/tests/mechanics_lab_test.gd || true
scene=res://addons/gamekit/testing/mechanics_lab.tscn
for rig in fixture character; do
  if [ "$rig" = fixture ]; then set --; else set -- "--model=$model_native"; fi
  run "${rig}_capture" timeout 300 "$godot" --path "$project_native" --resolution 1920x1080 --write-movie "$out_native/$rig.avi" --fixed-fps 60 "$scene" -- --quit-on-finish "$@" || true
  if [ ! -s "$out/$rig.avi" ]; then
    printf '%s_video\t1\n' "$rig" >> "$out/results.tsv"
    status=1
  else
    printf '%s_video\t0\n' "$rig" >> "$out/results.tsv"
  fi
  # Capture and real-time measurements are deliberately separate.
  run "${rig}_timing" timeout 300 "$godot" --path "$project_native" --resolution 1920x1080 "$scene" -- --quit-on-finish "$@" || true
  if ! grep -q '^LAB FRAME TIMING ' "$out/${rig}_timing.log"; then
    printf '%s_timing_report\t1\n' "$rig" >> "$out/results.tsv"
    status=1
  fi
done
printf 'Visual review is REQUIRED; no automatic approval.\n' > "$out/review.txt"
printf 'Check both clips: foot sliding, clipping, turns, sit/stand, kneel/reach, camera jumps.\n' >> "$out/review.txt"
printf 'Record hardware, renderer, resolution, VSync, FPS, p50, p99 and any observed issues.\n' >> "$out/review.txt"
printf 'Automated result: %s. Evidence: %s\n' "$status" "$out"
exit "$status"
