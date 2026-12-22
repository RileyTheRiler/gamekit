#!/bin/sh
# Runs every kit check in a fresh starter project made by new_game.sh, then boots the starter scene.
# Usage: sh tests/run_all.sh [GODOT]   (GODOT defaults to $GODOT, then `godot` on PATH)
# Exit code 0 only if every check printed PASS and the starter booted without script errors.
kit="$(cd "$(dirname "$0")/.." && pwd)"
godot="${1:-${GODOT:-godot}}"
tmp="$(mktemp -d)" || exit 1
trap 'rm -rf "$tmp"' EXIT
sh "$kit/new_game.sh" "$tmp/game" >/dev/null || exit 1
out="$(timeout 300 "$godot" --headless --path "$tmp/game" --import 2>&1)"
code=$?
if [ "$code" -ne 0 ] || printf '%s\n' "$out" | grep -qE 'SCRIPT ERROR|^ERROR:'; then
  echo "FAIL starter import (exit $code)"
  printf '%s\n' "$out" | tail -30
  exit 1
fi
status=0
# Engine-free checks of the AI-team templates every new game copies.
sh "$kit/tests/templates_test.sh" || status=1
for t in "$kit"/tests/*_test.gd; do
  name="$(basename "$t")"
  out="$(timeout 300 "$godot" --headless --path "$tmp/game" -s "res://addons/gamekit/tests/$name" 2>&1)"
  code=$?
  line="$(printf '%s\n' "$out" | grep -E '^(PASS|FAIL)' | head -1)"
  # Negative tests deliberately emit ERROR lines for invalid input.
  if [ "$code" -ne 0 ] || [ "${line#PASS}" = "$line" ] ||
      printf '%s\n' "$out" | grep -qE '^FAIL|SCRIPT ERROR'; then
    status=1; echo "FAIL $name (exit $code)"
    printf '%s\n' "$out" | grep -E '^(SCRIPT ERROR|ERROR)' | head -10
    printf '%s\n' "$out" | sed -n '/^FAIL/,$p' | head -30
  else
    echo "$line"
  fi
done
# The model check's command line: exit 0 for a good model, 1 for a broken one.
fx="res://addons/gamekit/tests/fixtures"
timeout 120 "$godot" --headless --path "$tmp/game" -s res://addons/gamekit/testing/check_assets.gd -- "$fx/figure_ok.glb" >/dev/null 2>&1
good=$?
timeout 120 "$godot" --headless --path "$tmp/game" -s res://addons/gamekit/testing/check_assets.gd -- "$fx/figure_no_walk.glb" >/dev/null 2>&1
bad=$?
if [ "$good" -eq 0 ] && [ "$bad" -eq 1 ]; then
  echo "PASS check_assets command (good 0, broken 1)"
else
  status=1; echo "FAIL check_assets command (good $good, broken $bad; want 0 and 1)"
fi
out="$(timeout 120 "$godot" --headless --path "$tmp/game" --quit-after 120 2>&1)"
code=$?
if [ "$code" -ne 0 ] || printf '%s\n' "$out" | grep -qE 'SCRIPT ERROR|^ERROR'; then
  status=1; echo "FAIL starter boot (exit $code)"; printf '%s\n' "$out" | grep -E -A3 'SCRIPT ERROR|^ERROR' | head -20
else
  echo "PASS starter boot (120 frames)"
fi
exit $status
