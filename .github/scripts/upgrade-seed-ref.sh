#!/usr/bin/env bash
# Usage: upgrade-seed-ref.sh
# Prints the commit whose E2E project saves the app data for the upgrade check (upgrade-e2e.sh): the latest v* tag before
# HEAD. A tag older than UpgradeSeed.feature has no seed scenario, so for one this commit's project saves the data
# instead: the seed step writes app data through run-as and asserts only the home screen, which the tag's app also shows.
# Needs the tags and the history (fetch-depth: 0).
set -euo pipefail
feature=tests/DabRadio.E2E.Tests/Features/UpgradeSeed.feature

tag=$(git describe --tags --abbrev=0 --match 'v[0-9]*' HEAD)
if git cat-file -e "$tag:$feature" 2> /dev/null; then
  echo "$tag"
  exit 0
fi

echo "::notice title=Upgrade::$tag predates $feature: this commit's E2E project saves the app data an upgrade must keep." >&2
git rev-parse HEAD
