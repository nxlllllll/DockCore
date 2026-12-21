#!/bin/sh
# Execute from the checkout root in the Android CI image.
set -eu
case "${1:-}" in
    Changed) name=android-changed ;;
    Full) name=android-full ;;
    *) exit 2 ;;
esac
test "$CI_PIPELINE_SOURCE" = merge_request_event
test "$CI_MERGE_REQUEST_EVENT_TYPE" = detached
test -n "$CI_PROJECT_ID"
test "$CI_MERGE_REQUEST_PROJECT_ID" = "$CI_PROJECT_ID"
test "$CI_MERGE_REQUEST_SOURCE_PROJECT_ID" = "$CI_PROJECT_ID"
base=$CI_MERGE_REQUEST_DIFF_BASE_SHA
head=$CI_COMMIT_SHA
target=refs/heads/$CI_MERGE_REQUEST_TARGET_BRANCH_NAME
source=refs/heads/$CI_MERGE_REQUEST_SOURCE_BRANCH_NAME
git check-ref-format "$target"
git check-ref-format "$source"
test "$(git rev-parse --verify HEAD)" = "$head"
test "$(git merge-base "$head" "$base")" = "$base"

current_pair() {
    refs=$(git ls-remote --exit-code origin "$target" "$source")
    if ! printf '%s\n' "$refs" | grep -Fxq "$(printf '%s\t%s' "$base" "$target")" ||
       ! printf '%s\n' "$refs" | grep -Fxq "$(printf '%s\t%s' "$head" "$source")"; then
        echo "MR tips no longer match the comparison. Discarding PIT results." >&2
        exit 1
    fi
}

current_pair
root=$PWD
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
trap 'exit 1' HUP INT TERM
output=$root/artifacts/mutations/$name
test ! -e "$output"
test -n "$CI_PIPELINE_ID"
test -n "$CI_JOB_ID"
for side in base head; do
    revision=$base
    if [ "$side" = head ]; then revision=$head; fi
    git ls-tree -r "$revision" -- android contracts > "$work/tree"
    if grep -Eq '^(120000|160000) ' "$work/tree"; then
        echo "Cannot export links or submodules" >&2
        exit 1
    fi
    git archive --format=zip -o "$work/$side.zip" "$revision" android contracts
    mkdir "$work/$side"
    (cd "$work/$side" && "${JAVA_HOME:+$JAVA_HOME/bin/}jar" xf "$work/$side.zip")
done

git diff --name-only --no-renames "$base" "$head" -- android contracts/sdui > "$work/changes"
if grep -q '^"' "$work/changes"; then
    echo "Unsupported quoted path in PIT scope" >&2
    exit 1
fi

# Use the same harness on both snapshots, including targets that predate the PIT plugins.
run_pair() {
    for PIT_SIDE in base head; do
        export PIT_SIDE
        (cd "$work/$PIT_SIDE/android" && sh ./gradlew --no-daemon --no-parallel --max-workers=1 \
            --no-build-cache --no-configuration-cache -Pkotlin.compiler.execution.strategy=in-process \
            --init-script "$root/tools/mutations/android/pit.gradle" "$1")
    done
}

export PIT_SCOPE=$1
# A weakened or deleted test can lose an edge. Select from both graphs before either scan.
if [ "$PIT_SCOPE" = Changed ] && grep -Eq '^android/[^/]+/src/test/.*\.(kt|java)$' "$work/changes"; then
    run_pair :ciPitIndex
fi
run_pair :ciPit

# Publish only after the second live ref check. No partial files from an interrupted job.
current_pair
mkdir -p "$root/artifacts/mutations"
mv "$work/results" "$output"
