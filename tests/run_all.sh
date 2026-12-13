#!/bin/sh
# Runs every kit check in a fresh starter project made by new_game.sh, then boots the starter scene.
# Usage: sh tests/run_all.sh [GODOT]   (GODOT defaults to $GODOT, then `godot` on PATH)
# Exit code 0 only if every check printed PASS and the starter booted without script errors.
kit="$(cd "$(dirname "$0")/.." && pwd)"
godot="${1:-${GODOT:-godot}}"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
sh "$kit/new_game.sh" "$tmp/game" >/dev/null || exit 1
"$godot" --headless --path "$tmp/game" --import >/dev/null 2>&1
status=0
for t in "$kit"/tests/*_test.gd; do
  name="$(basename "$t")"
  out="$(timeout 300 "$godot" --headless --path "$tmp/game" -s "res://addons/gamekit/tests/$name" 2>&1)"
  code=$?
  line="$(printf '%s\n' "$out" | grep -E '^(PASS|FAIL)' | head -1)"
  if [ $code -ne 0 ] || [ "${line#PASS}" = "$line" ]; then
    status=1; echo "FAIL $name (exit $code)"
    printf '%s\n' "$out" | grep -E '^(SCRIPT ERROR|ERROR)' | head -10
    printf '%s\n' "$out" | sed -n '/^FAIL/,$p' | head -30
  else
    echo "$line"
  fi
done
out="$(timeout 120 "$godot" --headless --path "$tmp/game" --quit-after 120 2>&1)"
if printf '%s\n' "$out" | grep -qE 'SCRIPT ERROR|^ERROR'; then
  status=1; echo "FAIL starter boot"; printf '%s\n' "$out" | grep -E -A3 'SCRIPT ERROR|^ERROR' | head -20
else
  echo "PASS starter boot (120 frames)"
fi
exit $status
