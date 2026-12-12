#!/bin/sh
# Make a new Godot game folder from this kit's starter.
# Usage (from the gamekit repo): sh new_game.sh /c/Users/riley/Documents/my-new-game
set -e
dest="$1"
[ -n "$dest" ] || { echo "usage: new_game.sh DEST"; exit 1; }
[ ! -e "$dest" ] || { echo "$dest already exists"; exit 1; }
kit="$(cd "$(dirname "$0")" && pwd)"
mkdir -p "$dest/addons/gamekit" "$dest/assets"
cp -r "$kit/starter/." "$dest/"
for f in "$kit"/*; do
  case "$(basename "$f")" in starter|new_game.sh) ;; *) cp -r "$f" "$dest/addons/gamekit/" ;; esac
done
echo "Made $dest. Open it in Godot 4.8, or tell an AI: read AGENTS.md in $dest."
