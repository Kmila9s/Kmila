# The release both ci/dist.sh and ci/verify.sh work on; sourced by them from App/Kmila, in bash 3.2 or later.
# Version = the release tag vX.Y.Z: CI_COMMIT_TAG, or KMILA_DIST_VERSION_TAG (set by ci-templates' .kmila-dist, also in a dry
# run), or KMILA_DIST_TAG for a local run.
TAG="${CI_COMMIT_TAG:-${KMILA_DIST_VERSION_TAG:-${KMILA_DIST_TAG:?run on a release tag or set KMILA_DIST_TAG=vX.Y.Z}}}"
case "$TAG" in v[0-9]*.[0-9]*.[0-9]*) ;; *) echo "$0: \"$TAG\" is not a release tag vX.Y.Z (CI_COMMIT_TAG / KMILA_DIST_TAG)" >&2; exit 2 ;; esac
VER="${TAG#v}"
IFS=. read -r MAJ MIN PAT <<<"$VER"
CODE=$((MAJ * 10000 + MIN * 100 + PAT))          # Android versionCode: grows with every release
KEY_FPR=B0CEC9EDDD9E4533BE6C8084ACF88C8DA047CCA6   # primary key that signs SHA256SUMS: ci/kmila-release-gpg.pub.asc
FDROID_FPR=7859EEDF68F155DD00E66D764ABC752880D760D341FD97E3A31CF02C577D1FB6   # certificate of the F-Droid repository; KmilaWeb has the same one
# sha256sum (Linux) or shasum (macOS): same "hash  name" lines, same -c.
sha() { if command -v sha256sum >/dev/null 2>&1; then sha256sum "$@"; else shasum -a 256 "$@"; fi; }
