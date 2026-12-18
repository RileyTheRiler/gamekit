#!/bin/sh
# Shell-only checks for the AI-team templates in templates/ that new games copy.
# Checks the real files, then proves each check fires on a deliberately broken copy.
# Usage: sh tests/templates_test.sh
set -u
kit="$(cd "$(dirname "$0")/.." && pwd)"

# check DIR NOW_FILE: prints the first problem and returns 1, or returns 0.
check() {
  t="$1"; now="$2"
  for f in AGENTS.md NOW.md CLIP_DECONSTRUCTION.md; do
    [ -s "$t/$f" ] || { echo "missing $f"; return 1; }
  done
  for f in "$t/NOW.md" "$now"; do
    n="$(wc -l < "$f")"
    [ "$n" -lt 60 ] || { echo "$f has $n lines (limit: under 60)"; return 1; }
  done
  for h in 'Team and file lanes' 'Verification' 'Architecture' 'Iteration' \
      'Visuals and assets' 'Human-owned gates' 'Lessons'; do
    grep -qx "## $h" "$t/AGENTS.md" || { echo "AGENTS.md lacks '## $h'"; return 1; }
  done
  for r in 'Builder A' 'Builder B' 'Overseer' 'Human'; do
    grep -q "^| $r" "$t/AGENTS.md" || { echo "AGENTS.md lane table lacks $r"; return 1; }
  done
  for h in 'Currently Playable' 'Verified Systems' 'Broken / Blockers' 'Recommended Single Next Step'; do
    grep -qx "## $h" "$t/NOW.md" || { echo "NOW.md lacks '## $h'"; return 1; }
  done
  for i in 1 2 3 4 5 6; do
    grep -q "^$i\. \*\*" "$t/CLIP_DECONSTRUCTION.md" || { echo "CLIP_DECONSTRUCTION.md lacks step $i"; return 1; }
  done
  # Game-neutral: no game, person or machine names in what every game inherits.
  if grep -niE 'common dream|tardis|riley|c:\\users' "$t"/*.md; then
    echo "templates name a specific game, person or machine"; return 1
  fi
  return 0
}

fail() { echo "FAIL templates: $1"; exit 1; }

msg="$(check "$kit/templates" "$kit/NOW.md")" || fail "$msg"

# Each mutation must make the check fail, or the check is not checking anything.
d="$(mktemp -d)"; trap 'rm -rf "$d"' EXIT
mutate() {
  rm -rf "$d/t"; cp -r "$kit/templates" "$d/t"; cp "$kit/NOW.md" "$d/now.md"
  eval "$1"
  if check "$d/t" "$d/now.md" >/dev/null; then fail "check missed mutation: $2"; fi
  cases=$((cases + 1))
}
cases=0
mutate 'rm "$d/t/CLIP_DECONSTRUCTION.md"' 'missing clip checklist'
mutate 'yes x | head -60 >> "$d/t/NOW.md"' 'template NOW.md at 60+ lines'
mutate 'yes x | head -60 >> "$d/now.md"' 'repo NOW.md at 60+ lines'
mutate 'sed -i "/^## Lessons/d" "$d/t/AGENTS.md"' 'AGENTS.md without Lessons'
mutate 'sed -i "/^| Builder B/d" "$d/t/AGENTS.md"' 'lane table without Builder B'
mutate 'sed -i "/^## Recommended Single Next Step/d" "$d/t/NOW.md"' 'NOW.md without next step'
mutate 'sed -i "s/^4\. \*\*/4. /" "$d/t/CLIP_DECONSTRUCTION.md"' 'clip checklist without step 4'
mutate 'echo "Ask Riley." >> "$d/t/AGENTS.md"' 'person name in template'
mutate 'echo "Verified on Tardis." >> "$d/t/NOW.md"' 'machine name in template'
echo "PASS templates (AGENTS.md, NOW.md, clip checklist; $cases broken copies caught)"
