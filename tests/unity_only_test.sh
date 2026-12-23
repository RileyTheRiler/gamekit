#!/bin/sh
# Fails if any Godot file is tracked: gamekit is Unity only.
# Checks the repo's file list, then proves the check fires on each kind of Godot file.
# Usage: sh tests/unity_only_test.sh
set -u
kit="$(cd "$(dirname "$0")/.." && pwd)"

# Reads a file list on stdin and prints the Godot files in it.
godot_files() {
  grep -iE '(^|/)project\.godot$|(^|/)\.gdignore$|(^|/)export_presets\.cfg$|\.(gd|gdshader|gdshaderinc|gdextension|tscn|scn|tres)(\.uid)?$'
}

files="$(git -C "$kit" ls-files --cached --others --exclude-standard)" && [ -n "$files" ] || {
  echo "FAIL unity_only: could not list the repo's files"; exit 1
}
found="$(printf '%s\n' "$files" | godot_files)"
if [ -n "$found" ]; then
  echo "FAIL unity_only: Godot files in the repo:"
  printf '%s\n' "$found"
  exit 1
fi

cases=0
for f in starter/project.godot unity/.gdignore export_presets.cfg story/a.gd story/a.gd.uid \
    b.gdshader b.gdshaderinc c.gdextension d.tscn d.scn e.tres; do
  printf '%s\n' "$f" | godot_files >/dev/null || { echo "FAIL unity_only: check missed $f"; exit 1; }
  cases=$((cases + 1))
done
echo "PASS unity_only (no Godot files; $cases kinds caught)"
