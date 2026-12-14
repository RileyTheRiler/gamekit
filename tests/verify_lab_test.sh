#!/bin/sh
# Shell-only regression tests. No engine is invoked and no real model is used.
set -eu
here="$(cd "$(dirname "$0")" && pwd)"
d="$(mktemp -d)"
trap 'rm -rf "$d"' EXIT
mkdir -p "$d/kit/tests/fixtures" "$d/bin" "$d/evidence"
cp "$here/verify_lab.sh" "$d/kit/tests/"
printf fixture > "$d/kit/tests/fixtures/figure_ok.glb"
printf real > "$d/character.glb"
printf '#!/bin/sh\nexit ${MOCK_SUITE_EXIT:-0}\n' > "$d/kit/tests/run_all.sh"
printf '#!/bin/sh\nmkdir -p "$1"\n' > "$d/kit/new_game.sh"
cat > "$d/bin/godot" <<'MOCK'
#!/bin/sh
case "$1" in --version) echo 4.8.stable.mock; exit 0;; esac
movie=0
for arg in "$@"; do
  if [ "$movie" = 1 ]; then
    [ "${MOCK_NO_VIDEO:-0}" = 1 ] || printf mock > "$arg"
    exit "${MOCK_CAPTURE_EXIT:-0}"
  fi
  case "$arg" in --write-movie) movie=1;; --import) exit "${MOCK_IMPORT_EXIT:-0}";; esac
done
case " $* " in
  *' --headless '*)
    if [ "${MOCK_SCRIPT_ERROR:-0}" = 1 ]; then echo 'SCRIPT ERROR: mock'; else echo 'PASS mechanics_lab'; fi ;;
  *) [ "${MOCK_NO_TIMING:-0}" = 1 ] || echo 'LAB FRAME TIMING mock';;
esac
MOCK
chmod +x "$d/bin/godot"
check() {
  want="$1"; name="$2"; shift 2
  got=0
  "$@" > "$d/$name.log" 2>&1 || got=$?
  if [ "$got" != "$want" ]; then
    cat "$d/$name.log"
    echo "FAIL $name: expected $want got $got"
    exit 1
  fi
  printf '%s PASS (exit %s)\n' "$name" "$got"
}
s="$d/kit/tests/verify_lab.sh"; g="$d/bin/godot"; m="$d/character.glb"; e="$d/evidence"
check 0 success sh "$s" "$g" "$m" "$e/success"
check 1 suite_failure env MOCK_SUITE_EXIT=3 sh "$s" "$g" "$m" "$e/suite_failure"
check 1 import_failure env MOCK_IMPORT_EXIT=9 sh "$s" "$g" "$m" "$e/import_failure"
check 1 capture_failure env MOCK_CAPTURE_EXIT=4 sh "$s" "$g" "$m" "$e/capture_failure"
check 1 no_video env MOCK_NO_VIDEO=1 sh "$s" "$g" "$m" "$e/no_video"
check 1 no_timing env MOCK_NO_TIMING=1 sh "$s" "$g" "$m" "$e/no_timing"
check 1 silent_engine_failure env MOCK_SCRIPT_ERROR=1 sh "$s" "$g" "$m" "$e/silent_engine_failure"
check 2 fixture_rejection sh "$s" "$g" "$d/kit/tests/fixtures/figure_ok.glb" "$e/fixture_rejection"
check 2 overwrite_rejection sh "$s" "$g" "$m" "$e/success"
check 2 missing_model sh "$s" "$g" "$d/missing.glb" "$e/missing_model"
check 2 absent_engine sh "$s" "$d/no-godot" "$m" "$e/absent_engine"
check 2 inside_repo sh "$s" "$g" "$m" "$d/kit/rejected"
[ -s "$e/suite_failure/fixture.avi" ] && [ -s "$e/suite_failure/character.avi" ] || { echo 'FAIL evidence lost after suite failure'; exit 1; }
[ ! -e "$e/import_failure/fixture.avi" ] || { echo 'FAIL captured after failed import'; exit 1; }
printf 'PASS verify_lab shell-only mocks (12 cases; failure evidence preserved)\n'
