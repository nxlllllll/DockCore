#!/bin/sh
# Run from the checkout root. The mutation fixtures use local Git repositories and fake engines.
set -eu

echo 'Compose configuration (default and all profiles)'
docker compose -f deploy/compose.dev.yaml config --quiet
docker compose -f deploy/compose.dev.yaml --profile all config --quiet

echo 'Skill scripts and report tests'
# Check entry points without invoking commands that wait for or modify real MRs.
find .agents/skills -type f \( -name '*.mjs' -o -name '*.js' \) -exec sh -ec '
    for file do node --check "$file"; done
' sh {} +
node --test --test-concurrency=1 .agents/skills/*/scripts/*.test.mjs
for test in .agents/skills/*/scripts/Test-*.ps1; do
    pwsh -NoProfile -File "$test"
done

echo 'Test catalog generator self-test'
pwsh -NoProfile -File tools/test-catalog/Test-TestCatalog.ps1

echo 'SDK and Android mutation harnesses with inherited Git state'
(
    . ./tools/mutations/git-fixture.sh
    tools=$(pwd)/tools/mutations
    work=$(mktemp -d)
    test -d "$work" && test -n "$work"
    trap 'rm -rf -- "$work"' EXIT
    init_fixture_repo "$work/caller"
    caller=$(git rev-parse --show-toplevel)
    echo original > sample
    git add sample
    git commit -qm original
    echo staged > sample
    git add sample
    echo unstaged > sample
    cp .git/index ../index
    cp .git/HEAD ../HEAD
    cp sample ../sample
    git show-ref > ../refs

    check_caller() {
        cmp .git/index ../index
        cmp .git/HEAD ../HEAD
        cmp sample ../sample
        git show-ref > ../current
        cmp ../refs ../current
        return "$1"
    }

    check_fixture() {
        rc=0
        GIT_INDEX_FILE="$caller/.git/index" "$@" || rc=$?
        check_caller "$rc"
        GIT_DIR="$caller/.git" GIT_WORK_TREE="$caller" "$@" || rc=$?
        check_caller "$rc"
    }

    check_fixture pwsh -NoProfile -File "$tools/Test-SdkMutation.ps1"
    check_fixture sh "$tools/android/test.sh"
)
# Use the wrapper's own Groovy distribution without configuring or building the Android project.
sh android/gradlew --version
properties=android/gradle/wrapper/gradle-wrapper.properties
distribution=$(sed -n 's|^distributionUrl=.*/\(gradle-.*-bin\)\.zip$|\1|p' "$properties")
test -n "$distribution"
set -- "${GRADLE_USER_HOME:-$HOME/.gradle}/wrapper/dists/$distribution"/*/"${distribution%-bin}/lib"
if [ "$#" -ne 1 ] || [ ! -d "$1" ]; then
    echo "Expected one installation of $distribution" >&2
    exit 1
fi
"${JAVA_HOME:+$JAVA_HOME/bin/}java" -cp "$1/*" groovy.ui.GroovyMain \
    tools/mutations/android/test.groovy tools/mutations/android/pit.gradle
