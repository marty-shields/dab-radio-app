#!/usr/bin/env bash
# upgrade-seed-ref.sh in a throwaway repo: which commit's E2E project saves the upgrade check's app data.
set -uo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
source "$here/lib.sh"
script="$here/../upgrade-seed-ref.sh"
feature=tests/DabRadio.E2E.Tests/Features/UpgradeSeed.feature

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
repo="$work/repo"

git_() { git -C "$repo" "$@"; }
fresh() {
  rm -rf "$repo"
  git init -q -b main "$repo"
  git_ config user.email t@t; git_ config user.name t
  git_ commit -q --allow-empty -m base
}
commit() { git_ commit -q --allow-empty -m "$1"; git_ rev-parse HEAD; }
write_feature() {
  mkdir -p "$repo/$(dirname "$feature")"
  echo "$1" > "$repo/$feature"
  git_ add -A; git_ commit -q -m "$2"; git_ rev-parse HEAD
}
delete_feature() { git_ rm -q "$feature"; git_ commit -q -m "delete"; }

# run <name> <expected stdout and exit>
run() {
  local out
  out=$(cd "$repo" && bash "$script" 2> /dev/null; echo "exit=$?")
  check "$1" "$2" "$out"
}

fresh; git_ tag v1.0.0
write_feature seed "add the seed" > /dev/null
run "a tag older than the feature takes this commit" "$(git_ rev-parse HEAD)
exit=0"

write_feature "seed, changed" "change the seed" > /dev/null
commit later > /dev/null
run "a later change to the feature still takes this commit" "$(git_ rev-parse HEAD)
exit=0"

git_ tag v1.1.0
commit next > /dev/null
run "a tag with the feature is its own seed" "v1.1.0
exit=0"

delete_feature; git_ tag v1.2.0
commit next > /dev/null
run "a tag without the feature takes this commit" "$(git_ rev-parse HEAD)
exit=0"

fresh; git_ tag v1.0.0
commit next > /dev/null
run "no feature anywhere takes this commit" "$(git_ rev-parse HEAD)
exit=0"

finish
