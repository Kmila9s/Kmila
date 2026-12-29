#!/usr/bin/env bash
# Writes ci/siblings.lock: the commit of each sibling repository a release of the App is built from (ci-templates/siblings.yml
# clones exactly those on a tag and in a dry run). Each repository has its own version line, so the App says which one of each it takes.
#
#   ci/siblings-lock.sh                       the newest closed version (tag vX.Y.Z) of every sibling
#   ci/siblings-lock.sh Core=v3.3.3 ...       that version for the ones named
#   ci/siblings-lock.sh --main [Core=v3.3.3]  main of every sibling as it is now, except the ones named: only for a dry run, a tag refuses it
#
# The repositories are the SIBLINGS of .gitlab-ci.yml, read from the server the App's "origin" points at.
set -euo pipefail
cd "$(dirname "$0")/.."
names=$(sed -n 's/^ *SIBLINGS: *"\(.*\)"$/\1/p' .gitlab-ci.yml | head -1)
[ -n "$names" ] || { echo "siblings-lock.sh: .gitlab-ci.yml has no SIBLINGS: \"...\" line" >&2; exit 2; }
origin=$(git remote get-url origin); base=${origin%/*}
from_main=0; picks=""
for a in "$@"; do
  case "$a" in
    --main) from_main=1 ;;
    *=v[0-9]*) picks="$picks $a"; case " $names " in *" ${a%%=*} "*) ;; *) echo "siblings-lock.sh: ${a%%=*} is not one of the siblings ($names)" >&2; exit 2 ;; esac ;;
    *) echo "siblings-lock.sh: \"$a\" is neither --main nor <repository>=vX.Y.Z" >&2; exit 2 ;;
  esac
done
{
  echo "# The commit of each sibling repository a release of the App is built from: <repository> <version> <commit>."
  echo "# Written by ci/siblings-lock.sh; ci-templates/siblings.yml reads it on a tag and in a dry run."
  for r in $names; do
    refs=$(git ls-remote "$base/$r.git" refs/heads/main 'refs/tags/v*') || { echo "siblings-lock.sh: cannot read $r (git's message above)" >&2; exit 3; }
    version=$(for p in $picks; do [ "${p%%=*}" != "$r" ] || echo "${p#*=}"; done | tail -1)
    if [ -z "$version" ] && [ $from_main = 1 ]; then version=main; fi
    if [ -z "$version" ]; then
      version=$(echo "$refs" | sed -nE 's#.*refs/tags/(v[0-9]+\.[0-9]+\.[0-9]+)$#\1#p' | sort -t. -k1.2,1n -k2,2n -k3,3n | tail -1)
      [ -n "$version" ] || { echo "siblings-lock.sh: $r has no closed version (tag vX.Y.Z)" >&2; exit 3; }
    fi
    # An annotated tag has a second line, ^{}, with the commit it points at.
    if [ "$version" = main ]; then ref=refs/heads/main; else ref="refs/tags/$version"; fi
    sha=$(echo "$refs" | awk -v a="$ref" -v b="$ref^{}" '$2 == a && !s {s = $1} $2 == b {s = $1} END {print s}')
    [ -n "$sha" ] || { echo "siblings-lock.sh: $r has no $version" >&2; exit 3; }
    echo "$r $version $sha"
  done
} > ci/siblings.lock.new
mv ci/siblings.lock.new ci/siblings.lock
cat ci/siblings.lock
