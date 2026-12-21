#!/bin/sh
# Exercise the job with a private Git remote and a recording Gradle substitute.
set -eu
runner=$(cd "$(dirname "$0")" && pwd)/run.sh
. "$(dirname "$runner")/../git-fixture.sh"
work=$(mktemp -d)
test -d "$work" && test -n "$work"
trap 'rm -rf -- "$work"' EXIT
init_fixture_repo "$work/checkout"
mkdir android contracts
echo fixture > contracts/input
cat > android/gradlew <<'EOF'
set -eu
test -f ../contracts/input
test "$(cat snapshot)" = "$PIT_SIDE"
task=$9
flags="--no-daemon --no-parallel --max-workers=1 --no-build-cache --no-configuration-cache"
flags="$flags -Pkotlin.compiler.execution.strategy=in-process --init-script"
test "$*" = "$flags $FIXTURE/tools/mutations/android/pit.gradle $task"
grep -Fxq android/snapshot ../../changes
if [ "$task" = :ciPitIndex ]; then
    test "$PIT_SCOPE" = Changed
    grep -Fxq android/app/src/test/PolicyTests.kt ../../changes
    echo "$PIT_SIDE index" >> "$FIXTURE/trace"
    if [ "${SCENARIO:-}" = index-fail ]; then exit 4; fi
    exit 0
fi
test "$task" = :ciPit
echo "$PIT_SIDE $PIT_SCOPE" >> "$FIXTURE/trace"
mkdir -p ../../results/app
if [ "$PIT_SIDE" = head ]; then
    case "${SCENARIO:-}" in
        fail) exit 3 ;;
        stale) git --git-dir="$FIXTURE/../remote" update-ref refs/heads/dev "$CI_COMMIT_SHA" ;;
    esac
    echo result > ../../results/app/comparison.json
fi
EOF
echo base > android/snapshot
git add android contracts
git commit -qm base
git switch -qc topic
echo head > android/snapshot
git add android
git commit -qm head
git clone --template= -q --bare . ../remote
git remote add origin ../remote
export FIXTURE=$PWD CI_PIPELINE_SOURCE=merge_request_event CI_MERGE_REQUEST_EVENT_TYPE=detached
export CI_PROJECT_ID=1 CI_MERGE_REQUEST_PROJECT_ID=1 CI_MERGE_REQUEST_SOURCE_PROJECT_ID=1
export CI_MERGE_REQUEST_SOURCE_BRANCH_NAME=topic CI_MERGE_REQUEST_TARGET_BRANCH_NAME=dev
export CI_PIPELINE_ID=2 CI_JOB_ID=3
CI_MERGE_REQUEST_DIFF_BASE_SHA=$(git rev-parse dev)
CI_COMMIT_SHA=$(git rev-parse topic)
export CI_MERGE_REQUEST_DIFF_BASE_SHA CI_COMMIT_SHA

reject() {
    if sh "$runner" "$1"; then echo "Unexpected success for $1" >&2; exit 1; fi
    test ! -e artifacts
}
reject Unknown
CI_MERGE_REQUEST_SOURCE_PROJECT_ID=7 reject Changed
CI_MERGE_REQUEST_EVENT_TYPE=merged_result reject Full
test ! -e trace
SCENARIO=fail reject Changed
SCENARIO=stale reject Full
reject Changed
test "$(cat trace)" = "$(printf 'base Changed\nhead Changed\nbase Full\nhead Full')"
git --git-dir=../remote update-ref refs/heads/dev "$CI_MERGE_REQUEST_DIFF_BASE_SHA"
mkdir -p android/app/src/test
echo test > android/app/src/test/PolicyTests.kt
git add android/app/src/test/PolicyTests.kt
git commit -qm tests
CI_COMMIT_SHA=$(git rev-parse topic)
git --git-dir=../remote fetch -q "$FIXTURE" topic:refs/heads/topic
: > trace
SCENARIO=index-fail reject Changed
test "$(cat trace)" = 'base index'
for scope in Changed Full; do
    : > trace
    sh "$runner" "$scope"
    if [ "$scope" = Changed ]; then
        test "$(cat trace)" = "$(printf 'base index\nhead index\nbase Changed\nhead Changed')"
    else
        test "$(cat trace)" = "$(printf 'base Full\nhead Full')"
    fi
done
test -f artifacts/mutations/android-changed/app/comparison.json
test -f artifacts/mutations/android-full/app/comparison.json
if sh "$runner" Changed; then exit 1; fi
echo 'Detached MR, fork, stale refs, failure, order, scope and output checks passed'
