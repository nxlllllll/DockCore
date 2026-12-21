#!/bin/sh
# Source only in a fixture process or subshell. Enter a new repository under its private directory.
init_fixture_repo() {
    names=$(git rev-parse --local-env-vars) || return 1
    test -n "$names" || return 1
    for name in $names; do
        unset "$name"
    done
    export GIT_CONFIG_NOSYSTEM=1 GIT_CONFIG_GLOBAL=/dev/null
    git init --template= -q -b dev "$1"
    cd "$1"
    root=$(git rev-parse --show-toplevel)
    test "$(cd "$root" && pwd -P)" = "$(pwd -P)"
    test "$(git rev-parse --git-dir)" = .git
    test "$(git rev-parse --git-path index)" = .git/index
    git config user.name "CI test"
    git config user.email "fixture@example.org"
    git config core.autocrlf false
}
