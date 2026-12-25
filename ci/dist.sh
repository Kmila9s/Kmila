#!/usr/bin/env bash
# Release binaries of the Kmila heads, one function per head
# (plan Documentacion/handoffs/planes/PLAN_2026-11-28_release_binarios.md).
# Called by the dist-* jobs of .gitlab-ci.yml on a release tag; every file lands
# in dist/, which ci-templates' .kmila-dist-publish uploads and links to the
# GitLab release (and sync_metadata.py then copies to the GitHub release).
#
#   ci/dist.sh cli <rid>...   CLI, self-contained single file per RID
#   ci/dist.sh nupkg          CLI as the nuget.org .NET tool `kmila` (published from GitHub, release-nuget.yml)
#   ci/dist.sh web <rid>...   Kmila.Web (local web app), self-contained per RID
#   ci/dist.sh android        APK arm64, release-signed (see android() for where the key comes from)
#   ci/dist.sh macos          Mac Catalyst app, universal (macOS only)
#   ci/dist.sh sums           SHA256SUMS of every dist/*.sha256 part + its GPG signature (macOS only)
#
# Every head except sums also writes dist/<name>.sha256 for the files it built
# (dist-sums joins them, so no job needs another job's binaries on a tag).
# Version = the release tag vX.Y.Z: CI_COMMIT_TAG, or KMILA_DIST_VERSION_TAG (set by
# ci-templates' .kmila-dist, also in a dry run), or KMILA_DIST_TAG for a local run.
# Kept compatible with macOS' bash 3.2.
set -euo pipefail
cd "$(dirname "$0")/.."                          # App/Kmila
TAG="${CI_COMMIT_TAG:-${KMILA_DIST_VERSION_TAG:-${KMILA_DIST_TAG:?run on a release tag or set KMILA_DIST_TAG=vX.Y.Z}}}"
case "$TAG" in v[0-9]*.[0-9]*.[0-9]*) ;; *) echo "dist.sh: \"$TAG\" is not a release tag vX.Y.Z (CI_COMMIT_TAG / KMILA_DIST_TAG)" >&2; exit 2 ;; esac
VER="${TAG#v}"
IFS=. read -r MAJ MIN PAT <<<"$VER"
CODE=$((MAJ * 10000 + MIN * 100 + PAT))          # Android versionCode: grows with every release
OUT="$PWD/dist"
WORK="$PWD/.dist-work"
mkdir -p "$OUT" "$WORK"
# sha256sum (Linux) or shasum (macOS): same "hash  name" lines, same -c.
sha() { if command -v sha256sum >/dev/null 2>&1; then sha256sum "$@"; else shasum -a 256 "$@"; fi; }

# Shared publish flags of the .NET heads. TargetFrameworks=net10.0 keeps the
# MAUI TFMs of Kmila.Shared out of the graph (as in deploy/Dockerfile). The
# engine projects Interpreter, Debugger and TimeMachine are Exe (their own dev
# CLIs), so a self-contained publish sees their apphost/deps/runtimeconfig
# twice: the duplicates are tolerated and those leftovers deleted afterwards.
# MAUI/analyzer warnings run to thousands of lines; past 4 MB GitLab truncates
# the job log and hides the upload/link lines, so only errors are printed.
Q=(-nologo -clp:ErrorsOnly)
NET=(-c Release -p:TargetFrameworks=net10.0 -p:ErrorOnDuplicatePublishOutputFiles=false "-p:Version=$VER"
     -p:DebugType=none -p:PublishDocumentationFiles=false -p:PublishReferencesDocumentationFiles=false)

# One restore for every RID, plus this machine's (the Exe references infer it
# when built without one): a restore per RID rewrites the engine projects'
# shared assets files and breaks the next publish (NETSDK1047).
restore() {  # csproj rid...
  local proj=$1; shift
  local host rids
  host=$(dotnet --info | awk '/ RID:/ {print $2; exit}')
  rids="$*"
  dotnet restore "$proj" "${Q[@]}" -p:TargetFrameworks=net10.0 "-p:RuntimeIdentifiers=\"${rids// /;};$host\""
}

strip_exe_leftovers() {  # dir main: apphost/deps/runtimeconfig of the referenced Exe projects (their .dll stays)
  local d=$1 main=$2 f n
  for f in "$d"/*.runtimeconfig.json; do
    [ -e "$f" ] || continue
    n=$(basename "$f" .runtimeconfig.json)
    [ "$n" = "$main" ] && continue
    rm -f "$d/$n" "$d/$n.exe" "$d/$n.deps.json" "$f"
  done
}

archive() {  # dir name rid -> dist/name.zip (Windows) | dist/name.tar.gz
  case "$3" in
    win-*) (cd "$1" && zip -qr "$OUT/$2.zip" .) ;;
    *)     tar -C "$1" -czf "$OUT/$2.tar.gz" . ;;
  esac
}

cli() {
  restore Kmila.CLI/Kmila.CLI.csproj "$@"
  local rid d
  for rid in "$@"; do
    d="$WORK/cli-$rid"; rm -rf "$d"
    dotnet publish Kmila.CLI/Kmila.CLI.csproj --no-restore -r "$rid" --self-contained "${Q[@]}" "${NET[@]}" \
      -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
      -p:EnableCompressionInSingleFile=true -o "$d"
    strip_exe_leftovers "$d" kmila
    archive "$d" "kmila-cli-$TAG-$rid" "$rid"
  done
}

# nuget.org package `kmila` (a .NET tool: `dotnet tool install -g kmila`), framework-dependent, so it runs
# wherever the .NET 10 runtime does. Its own restore without RIDs comes after cli()'s, which needs them (NETSDK1047).
# UseAppHost=false: a tool runs through the dotnet shim, and the engine Exe projects need no apphost inside it.
nupkg() {
  dotnet pack Kmila.CLI/Kmila.CLI.csproj "${Q[@]}" "${NET[@]}" -p:UseAppHost=false -o "$OUT"
}

web_readme() {
  cat <<EOF
Kmila $TAG - Kmila.Web (local web app / app web local)

EN: run it and open the address in a browser.
ES: ejecútalo y abre la dirección en un navegador.

  Linux / macOS:  ./Kmila.Web --urls http://127.0.0.1:5297
  Windows:        Kmila.Web.exe --urls http://127.0.0.1:5297

  -> http://127.0.0.1:5297

https://github.com/Kmila9s/Kmila
EOF
}

web() {
  restore Kmila.Web/Kmila.Web.csproj "$@"
  local rid d
  for rid in "$@"; do
    d="$WORK/web-$rid"; rm -rf "$d"
    # CompressionEnabled=false: no precompressed .gz/.br twin of every static
    # asset (a server optimisation; a local app reads from disk): 90 -> 64 MB.
    dotnet publish Kmila.Web/Kmila.Web.csproj --no-restore -f net10.0 -r "$rid" --self-contained "${Q[@]}" "${NET[@]}" \
      -p:CompressionEnabled=false -o "$d"
    strip_exe_leftovers "$d" Kmila.Web
    web_readme > "$d/README.txt"
    archive "$d" "kmila-web-$TAG-$rid" "$rid"
  done
}

# Release signing of the APK. The keystore never leaves the Mac (plan v3.3.3, R1):
# the dist-android job runs on the Mac runner, reads ~/KmilaKeys/kmila-release.jks
# (alias kmila) and its password from the login keychain (service
# kmila-android-keystore; a PKCS12 store, so the key shares the store's password).
# The password only travels in the environment of the build (env: in the MSBuild
# properties), never on a command line, in a file or in the log. Elsewhere, or
# with KMILA_ANDROID_KEYSTORE already set, the variables below are used as they come.
android_key_from_keychain() {
  local ks="$HOME/KmilaKeys/kmila-release.jks" pass
  [ -n "${KMILA_ANDROID_KEYSTORE:-}" ] && return 0
  [ "$(uname -s)" = Darwin ] && [ -f "$ks" ] || return 0
  if ! pass=$(security find-generic-password -a "$USER" -s kmila-android-keystore -w 2>/dev/null); then
    echo "dist.sh android: $ks exists but the keychain did not give the password of service kmila-android-keystore" >&2
    echo "  (is the login keychain unlocked for the runner's session?). Refusing to build an unsigned release APK." >&2
    exit 3
  fi
  export KMILA_ANDROID_KEYSTORE="$ks" KMILA_ANDROID_KEY_ALIAS=kmila
  export KMILA_ANDROID_STORE_PASS="$pass" KMILA_ANDROID_KEY_PASS="$pass"
}

android() {
  local tfm sign=() kind=-debug
  android_key_from_keychain
  tfm=$(grep -o 'net10\.0-android[0-9.]*' Kmila/Kmila.csproj | head -1)
  # Clean build: an incremental Android build can drop the Java resources of the
  # AndroidX jars and keep a stale Kmila.Shared.aar (PLAN_2026-11-28_apk_android_tamano.md).
  rm -rf Kmila/bin Kmila/obj Kmila.Shared/bin/Release/net10.0-android* Kmila.Shared/obj/Release/net10.0-android*
  if [ -n "${KMILA_ANDROID_KEYSTORE:-}" ]; then
    sign=(-p:AndroidKeyStore=true "-p:AndroidSigningKeyStore=$KMILA_ANDROID_KEYSTORE"
          "-p:AndroidSigningKeyAlias=${KMILA_ANDROID_KEY_ALIAS:?KMILA_ANDROID_KEY_ALIAS is required with a keystore}"
          -p:AndroidSigningStorePass=env:KMILA_ANDROID_STORE_PASS -p:AndroidSigningKeyPass=env:KMILA_ANDROID_KEY_PASS)
    kind=""
  fi
  dotnet build Kmila/Kmila.csproj "${Q[@]}" -c Release -f "$tfm" \
    -p:ApplicationVersion=$CODE -p:ApplicationDisplayVersion=$VER ${sign[@]+"${sign[@]}"}
  cp Kmila/bin/Release/"$tfm"/*-Signed.apk "$OUT/kmila-$TAG-android-arm64$kind.apk"
  apk_check "$OUT/kmila-$TAG-android-arm64$kind.apk"
}

# The APK's package, version and signing certificate in the log (R5 compares the
# certificate's SHA-256 with the one published for the release keystore).
apk_check() {
  local bt
  bt=$(ls -d "${ANDROID_HOME:-$HOME/Library/Android/sdk}"/build-tools/* 2>/dev/null | tail -1)
  [ -n "$bt" ] || { echo "dist.sh android: no Android build-tools found; APK not checked"; return 0; }
  "$bt/aapt2" dump badging "$1" | grep -E "^package|native-code"
  "$bt/apksigner" verify --print-certs "$1" | grep -E "certificate (DN|SHA-256)" \
    || { echo "dist.sh android: apksigner does not verify $1" >&2; exit 3; }
}

macos() {
  rm -rf Kmila/bin/Release/net10.0-maccatalyst Kmila/obj/Release/net10.0-maccatalyst
  dotnet build Kmila/Kmila.csproj "${Q[@]}" -c Release -f net10.0-maccatalyst \
    -p:ApplicationVersion=$CODE -p:ApplicationDisplayVersion=$VER
  ditto -c -k --sequesterRsrc --keepParent Kmila/bin/Release/net10.0-maccatalyst/Kmila.app \
    "$OUT/kmila-$TAG-macos-universal.zip"
}

# SHA256SUMS: the parts every dist job left in dist/*.sha256, sorted by file name,
# signed with the release GPG key (ACF88C8DA047CCA6; public key in the release
# notes and ~/KmilaKeys/kmila-release-gpg.pub.asc). The passphrase comes from the
# keychain (service kmila-gpg-release) through a pipe, never a file or the log.
sums() {
  local key=ACF88C8DA047CCA6 parts
  parts=$(ls "$OUT"/*.sha256 2>/dev/null || true)
  [ -n "$parts" ] || { echo "dist.sh sums: no dist/*.sha256 parts (did the dist jobs run?)" >&2; exit 3; }
  sort -k2 $parts > "$OUT/SHA256SUMS"
  rm -f $parts
  if (cd "$OUT" && ls | grep -qv '^SHA256SUMS$'); then   # a local run: the binaries are here too
    (cd "$OUT" && sha -c SHA256SUMS) || { echo "dist.sh sums: a file does not match its SHA256SUMS line" >&2; exit 3; }
  fi
  security find-generic-password -a "$USER" -s kmila-gpg-release -w 2>/dev/null \
    | gpg --batch --yes --pinentry-mode loopback --passphrase-fd 0 --local-user "$key" \
          --armor --detach-sign -o "$OUT/SHA256SUMS.asc" "$OUT/SHA256SUMS" \
    || { echo "dist.sh sums: gpg could not sign with $key (key in the runner user's keyring? keychain service kmila-gpg-release?)" >&2; exit 3; }
  gpg --batch --verify "$OUT/SHA256SUMS.asc" "$OUT/SHA256SUMS"
}

# dist/<head>-<n>.sha256: the files this run added to dist/ (sums excepted).
write_part() {  # head before-list
  local f new=() name
  for f in "$OUT"/*; do
    name=$(basename "$f")
    case "$name" in *.sha256|links.txt|SHA256SUMS*) continue ;; esac
    grep -qxF "$name" <<<"$2" || new+=("$name")
  done
  [ ${#new[@]} -gt 0 ] || { echo "dist.sh $1: built no file into dist/" >&2; exit 3; }
  (cd "$OUT" && sha "${new[@]}") > "$OUT/$1-$$.sha256"
}

head=${1:?usage: ci/dist.sh cli|web <rid>... | nupkg | android | macos | sums}; shift
before=$(ls "$OUT")
case "$head" in
  cli|web|nupkg|android|macos) "$head" "$@"; write_part "$head" "$before" ;;
  sums) sums ;;
  *) echo "unknown head: $head" >&2; exit 2 ;;
esac
ls -l "$OUT"
