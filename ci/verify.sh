#!/usr/bin/env bash
# Runs the release files as a user would, before anything public is published (R5 of PLAN_2026-12-22_v333_nucleo_neutral_y_tiendas.md).
# Each dist job calls it on what it built and its machine can run; .github/workflows/release-verify.yml calls the same script for
# Windows, Linux x64 and Intel Macs. The first failure stops the job and says which file, what it did and what was expected.
#
#   ci/verify.sh on <platform>           runs every release file that ci/release-assets.txt gives to that platform, each by its kind:
#                                          CLI          `kmila --version` is the release's and `kmila sim` of the two files of ci/verify/ gives
#                                                       ci/verify/multi-inferred.vcd (the CLI golden of Tests/baseline/2026-12-22-v332: a
#                                                       hierarchy whose signals change; 001-and-gate has no stimulus, its dump is all 'U')
#                                          Web          starts with its data in a temporary folder and serves its page; it has the board
#                                          deb, rpm     dist/'s packages for this machine are installed and run (a throw-away machine)
#                                          AppImage     as the CLI or the Web, without FUSE
#                                          snap,flatpak installed (a throw-away machine), then the CLI and the Web's launcher, confined
#                                          nupkg        installed as a .NET tool in a temporary folder, then as the CLI
#                                          apk, Mac app package, version, architectures and (apk) the release's signing certificate
#   ci/verify.sh names [<platform>]      the release's file names (of that platform)
#   ci/verify.sh cli|web|appimage|apk|app <file>...   one kind of check, on those files (relative to dist/, or paths)
#   ci/verify.sh board <folder>          a published Web has the board tab's files
#   ci/verify.sh assets <SHA256SUMS>     the release has every file of ci/release-assets.txt and no other
#   ci/verify.sh signature <folder>      its SHA256SUMS is signed with the release key, and every other file in it matches its line
#
# Version = the release tag (ci/release-env.sh). Kept compatible with macOS' bash 3.2 and Git Bash.
set -euo pipefail
cd "$(dirname "$0")/.."                          # App/Kmila
. ci/release-env.sh
TMP=$(mktemp -d); SERVER=""
cleanup() { [ -z "$SERVER" ] || kill "$SERVER" 2>/dev/null || true; rm -rf "$TMP" 2>/dev/null || true; }   # best effort: a temporary folder of a finished job
trap cleanup EXIT
fail() { echo "verify.sh: $*" >&2; exit 4; }
file() { if [ -f "$1" ]; then echo "$1"; elif [ -f "dist/$1" ]; then echo "dist/$1"; else fail "$1 is not in $(pwd) nor in dist/"; fi; }

extract() {  # archive dir
  mkdir -p "$2"
  case "$1" in
    *.zip) if command -v unzip >/dev/null 2>&1; then unzip -q "$1" -d "$2"; else (cd "$2" && python3 -m zipfile -e "$OLDPWD/$1" .); fi ;;
    *.tar.gz) tar -xzf "$1" -C "$2" ;;
    *) fail "$1 is neither a .zip nor a .tar.gz" ;;
  esac || fail "$1 could not be extracted (see the message above)"
}

dated() { tr -d '\r' < "$1" | sed '/^\$date/,/\$end/d'; }   # a VCD without its date

check_cli() {  # what command...
  local what=$1 got out="$TMP/got.vcd" log="$TMP/sim.log"; shift
  got=$("$@" --version 2>&1 | tr -d '\r') || fail "$what: --version failed: $got"
  [ "$got" = "kmila $VER" ] || fail "$what: --version printed \"$got\", expected \"kmila $VER\""
  rm -f "$out"
  "$@" sim -t ci/verify/multi_design.vhdl --file ci/verify/chain_inv.vhdl --duration 50ns -o "$out" >"$log" 2>&1 \
    || fail "$what: kmila sim of ci/verify/multi_design.vhdl failed: $(cat "$log")"
  dated ci/verify/multi-inferred.vcd > "$TMP/want.txt"; dated "$out" > "$TMP/got.txt"
  diff "$TMP/want.txt" "$TMP/got.txt" > "$TMP/vcd.diff" \
    || fail "$what: its VCD of ci/verify/multi_design.vhdl differs from ci/verify/multi-inferred.vcd (< expected, > got): $(head -20 "$TMP/vcd.diff")"
  echo "verified $what: kmila $VER, the simulation gives the expected VCD"
}

answers() { curl -fsS --max-time 5 "$1" 2>/dev/null | grep -q '_content/Kmila.Shared/'; }   # not yet up is the normal case of the wait

await() {  # what url log: until $SERVER serves Kmila's page at url
  local i
  for i in $(seq 1 90); do
    answers "$2/" && return 0
    kill -0 "$SERVER" 2>/dev/null || fail "$1: Kmila.Web stopped while starting; its log ends: $(tail -20 "$3")"
    sleep 1
  done
  fail "$1: Kmila.Web did not serve its page at $2 in 90 s; its log ends: $(tail -20 "$3")"
}

check_web() {  # what folder: the published Web in folder
  local what=$1 dir exe port=$((20000 + RANDOM % 20000)) url
  dir=$(cd "$2" && pwd)
  exe=$(exe_in "$dir" Kmila.Web); [ -f "$exe" ] || fail "$what: there is no Kmila.Web in it"
  board_files "$what" "$dir"
  url="http://127.0.0.1:$port"
  mkdir -p "$TMP/data" "$TMP/home/.config"
  # Its data goes to a temporary folder: a verification never writes to the user's Kmila (rule 36).
  (cd "$dir" && KMILA_DATA_DIR="$TMP/data" HOME="$TMP/home" XDG_CONFIG_HOME="$TMP/home/.config" exec "$exe" --urls "$url") > "$TMP/web.log" 2>&1 &
  SERVER=$!
  await "$what" "$url" "$TMP/web.log"
  kill "$SERVER"; wait "$SERVER" 2>/dev/null || true   # ended by our own signal
  SERVER=""
  echo "verified $what: the page answers, the board is in it"
}

board_files() {  # what folder
  local f
  for f in Kmila.Board.dll Kmila.Hardware.dll; do
    [ -f "$2/$f" ] || fail "$1: $f is missing, so the App would ship without the board: was KmilaHardware cloned next to the App (SIBLINGS in .gitlab-ci.yml, ci/siblings.lock)?"
  done
  ls "$2"/boards/*.json >/dev/null 2>&1 || fail "$1: boards/ has no board description (KmilaHardware/boards/*.json)"
}

nupkg() {
  dotnet tool install kmila --tool-path "$TMP/tool" --add-source "$PWD/dist" --version "$VER" > "$TMP/tool.log" 2>&1 \
    || fail "dotnet tool install of dist/kmila.$VER.nupkg failed: $(tail -20 "$TMP/tool.log")"
  check_cli "kmila.$VER.nupkg" "$TMP/tool/kmila"
}

signature() {  # folder with SHA256SUMS, SHA256SUMS.asc and any release files
  local d=$1 signer f line
  export GNUPGHOME="$TMP/gnupg"; (umask 077; mkdir "$GNUPGHOME")   # not "mkdir -m 700": Git Bash on Windows cannot change permissions and fails
  gpg --batch --quiet --import ci/kmila-release-gpg.pub.asc
  gpg --batch --status-fd 3 --verify "$d/SHA256SUMS.asc" "$d/SHA256SUMS" 3> "$TMP/gpg.status" 2> "$TMP/gpg.err" \
    || fail "SHA256SUMS of $TAG does not verify against the release key $KEY_FPR: $(tr '\n' ' ' < "$TMP/gpg.err")"
  signer=$(awk '$2 == "VALIDSIG" { print $NF }' "$TMP/gpg.status")
  [ "$signer" = "$KEY_FPR" ] || fail "SHA256SUMS of $TAG is signed by \"$signer\", not by the release key $KEY_FPR"
  for f in "$d"/*; do
    f=$(basename "$f"); case "$f" in SHA256SUMS*) continue ;; esac
    line=$(awk -v f="$f" '$2 == f' "$d/SHA256SUMS")
    [ -n "$line" ] || fail "SHA256SUMS of $TAG has no line for $f"
    (cd "$d" && echo "$line" | sha -c -) \
      || fail "$f does not match its line of SHA256SUMS ($line)"
  done
  echo "verified SHA256SUMS of $TAG: signed by $signer"
}

archives() {  # cli|web archive...
  local kind=$1 a f name; shift
  for a in "$@"; do
    f=$(file "$a"); name=$(basename "$a"); extract "$f" "$TMP/$name"
    if [ "$kind" = cli ]; then check_cli "$name" "$(exe_in "$TMP/$name" kmila)"; else check_web "$name" "$TMP/$name"; fi
  done
}
exe_in() { if [ -f "$1/$2.exe" ]; then echo "$1/$2.exe"; else echo "$1/$2"; fi; }

# Stops the Kmila.Web the launcher left running on a port (minimal containers have no pkill); fails when there is none.
stop_server_on() {
  local p found=1
  for p in /proc/[0-9]*; do
    case "$({ tr '\0' ' ' < "$p/cmdline"; } 2>/dev/null)" in *"Kmila.Web --urls http://127.0.0.1:$1"*) kill "${p#/proc/}" && found=0 ;; esac   # a process may end while it is read
  done
  return $found
}

installed() {  # format: what a package installation left
  check_cli "$1 kmila-cli" /usr/bin/kmila
  board_files "$1 kmila-web" /usr/lib/kmila/web
  mkdir -p "$TMP/data" "$TMP/home/.config"
  KMILA_NO_BROWSER=1 KMILA_PORT=5311 HOME="$TMP/home" XDG_CONFIG_HOME="$TMP/home/.config" KMILA_DATA_DIR="$TMP/data" /usr/bin/kmila-web > "$TMP/launcher.log" 2>&1 \
    || fail "$1: kmila-web (the launcher) failed: $(cat "$TMP/launcher.log")"
  stop_server_on 5311 || fail "$1: kmila-web said it opened Kmila, but its server is not running: $(cat "$TMP/launcher.log")"
  echo "verified $1 kmila-web: its launcher starts the Web"
}
as_root() { if [ "$(id -u)" = 0 ]; then "$@"; else sudo "$@"; fi; }
# The index first: a machine image's is weeks old and names packages its mirror no longer has (404).
apt_install() { as_root apt-get -o Acquire::Retries=3 update && as_root apt-get -o Acquire::Retries=3 install -y --no-install-recommends "$@"; }
deb() {
  local arch; arch=$(dpkg --print-architecture)
  apt_install "./dist/kmila-cli_$VER-1_$arch.deb" "./dist/kmila-web_$VER-1_$arch.deb" "./dist/kmila_$VER-1_all.deb" > "$TMP/apt.log" 2>&1 \
    || fail "apt-get could not install the deb packages of dist/ for $arch: $(tail -20 "$TMP/apt.log")"
  installed deb
}
rpm() {
  local arch; arch=$(uname -m)
  as_root dnf install -y "./dist/kmila-cli-$VER-1.$arch.rpm" "./dist/kmila-web-$VER-1.$arch.rpm" "./dist/kmila-$VER-1.noarch.rpm" > "$TMP/dnf.log" 2>&1 \
    || fail "dnf could not install the rpm packages of dist/ for $arch: $(tail -20 "$TMP/dnf.log")"
  installed rpm
}
appimage() {
  local a f
  for a in "$@"; do
    f=$(file "$a"); f="$(cd "$(dirname "$f")" && pwd)/$(basename "$f")"; chmod +x "$f"
    case "$(basename "$a")" in
      kmila-web-*) (cd "$TMP" && rm -rf squashfs-root && "$f" --appimage-extract > /dev/null) || fail "$(basename "$a") could not be extracted"
                   check_web "$(basename "$a")" "$TMP/squashfs-root/usr/lib/kmila/web" ;;
      *) check_cli "$(basename "$a")" env APPIMAGE_EXTRACT_AND_RUN=1 "$f" ;;
    esac
  done
}

# A snap and a flatpak see neither /tmp nor hidden folders of the home: what they write goes to a visible one.
in_home() { rm -rf "$TMP"; TMP=$(mktemp -d "$HOME/kmila-verify-XXXXXX"); }
launched() {  # what command...: a launcher that stays while the Web runs
  local what=$1; shift
  KMILA_NO_BROWSER=1 KMILA_PORT=5311 "$@" > "$TMP/launcher.log" 2>&1 &
  SERVER=$!
  await "$what" http://127.0.0.1:5311 "$TMP/launcher.log"
  stop_server_on 5311 || fail "$what: the page answered on port 5311, but no Kmila.Web --urls process was found to stop"
  wait "$SERVER" 2>/dev/null || true   # ended by our own signal
  SERVER=""
  echo "verified $what: its launcher starts the Web"
}
snap_file() {  # file
  local f what; f=$(file "$1"); what=$(basename "$1"); in_home
  as_root snap install --dangerous "$f" > "$TMP/snap.log" 2>&1 || fail "snap could not install $what: $(tail -20 "$TMP/snap.log")"   # not from the store: no store signature
  check_cli "$what" /snap/bin/kmila
  board_files "$what" /snap/kmila/current/lib/kmila/web
  launched "$what" /snap/bin/kmila.web
}
flatpak_file() {  # file
  local f what id=mx.com.kmila; f=$(file "$1"); what=$(basename "$1"); in_home
  command -v flatpak >/dev/null 2>&1 || apt_install flatpak > "$TMP/apt.log" 2>&1 \
    || fail "apt-get could not install flatpak to check $what: $(tail -20 "$TMP/apt.log")"
  { flatpak remote-add --user --if-not-exists flathub https://dl.flathub.org/repo/flathub.flatpakrepo \
      && flatpak install --user -y --noninteractive "$f"; } > "$TMP/flatpak.log" 2>&1 \
    || fail "flatpak could not install $what and its runtime: $(tail -20 "$TMP/flatpak.log")"
  check_cli "$what" flatpak run --command=kmila "$id"
  board_files "$what" "$(flatpak info --user --show-location "$id")/files/lib/kmila/web"
  launched "$what" flatpak run "$id"
}

# The APK's package, version and signing certificate: they must be the release's (R5). A copy signed with another key could not
# update an installed Kmila, so it never ships. The certificate's SHA-256 is public (plan v3.3.3, R1).
APK_CERT=EA:A1:A9:A9:AB:CC:E5:6E:FB:73:22:3B:84:A4:85:74:5A:08:8A:C8:10:88:77:00:65:03:B5:D9:4A:F9:FA:5A
native_libs() {  # apk: every library in it is Android's. One built for Linux needs glibc, which Android does not have: the app closes when it opens (v3.4.0)
  local so dir
  dir="$TMP/apk-lib"; rm -rf "$dir"; unzip -q "$1" 'lib/*' -d "$dir" || fail "$(basename "$1") has no readable lib/ folder"
  for so in "$dir"/lib/*/*.so; do
    if LC_ALL=C grep -qa 'GLIBC_2' "$so"; then fail "$(basename "$1"): ${so#"$dir"/} is a Linux library (it needs glibc), so the app would close when it opens: which package brings it (Kmila.Shared.csproj)?"; fi
  done
}
apk() {  # file
  local f bt badging cert want
  f=$(file "$1")
  bt=$(ls -d "${ANDROID_HOME:-$HOME/Library/Android/sdk}"/build-tools/* 2>/dev/null | tail -1)
  [ -n "$bt" ] || fail "no Android build-tools under ${ANDROID_HOME:-$HOME/Library/Android/sdk}, so the APK cannot be checked: install them with sdkmanager"
  badging=$("$bt/aapt2" dump badging "$f" | grep -E "^package|native-code")
  echo "$badging"
  for want in "name='mx.com.kmila'" "versionCode='$CODE'" "versionName='$VER'"; do
    case "$badging" in *"$want"*) ;; *) fail "$f should have $want; it has: $badging" ;; esac
  done
  cert=$("$bt/apksigner" verify --print-certs "$f") || fail "apksigner does not verify $1"
  echo "$cert" | grep -E "certificate (DN|SHA-256)"
  want=$(echo "$APK_CERT" | tr -d ':' | tr '[:upper:]' '[:lower:]')
  case "$cert" in *"$want"*) ;; *) fail "$f is not signed with the release certificate $APK_CERT" ;; esac
  native_libs "$f"
  echo "verified $(basename "$f"): $VER, signed with the release certificate"
}

# The signed catalog of the F-Droid repository: signed with the repository's key, for this release's APK, byte by byte the one in dist/.
fdroid_zip() {  # file
  local f d="$TMP/fdroid" jar got; f=$(file "$1"); extract "$f" "$d"
  for jar in entry.jar index-v1.jar; do
    [ -f "$d/$jar" ] || fail "$1 has no $jar"
    got=$(keytool -printcert -jarfile "$d/$jar" 2>/dev/null | sed -n 's/^[[:space:]]*SHA256: //p' | head -1 | tr -d ':')
    [ "$got" = "${KMILA_FDROID_FPR:-$FDROID_FPR}" ] || fail "$1: $jar is signed by \"$got\", not by the key of the repository ${KMILA_FDROID_FPR:-$FDROID_FPR}"
  done
  python3 -I - "$d" "kmila-$TAG-android-arm64.apk" "$CODE" "$(sha "$(file "kmila-$TAG-android-arm64.apk")" | cut -d' ' -f1)" <<'P' || fail "$1: its index is not this release's (see above)"
import hashlib, json, sys, zipfile
d, apk, code, digest = sys.argv[1:]
entry = json.loads(zipfile.ZipFile(f"{d}/entry.jar").read("entry.json")); raw = open(f"{d}/index-v2.json", "rb").read()
if hashlib.sha256(raw).hexdigest() != entry["index"]["sha256"]: sys.exit("index-v2.json is not the one entry.jar signs")
index = json.loads(raw)
def named(x):   # every file the index names with its digest, in the order it appears
    if isinstance(x, dict):
        if isinstance(x.get("name"), str) and "sha256" in x: yield x
        for v in x.values(): yield from named(v)
    elif isinstance(x, list):
        for v in x: yield from named(v)
for f in named(index):
    if f["name"] == "/" + apk: continue
    try: have = hashlib.sha256(open(d + f["name"], "rb").read()).hexdigest()
    except FileNotFoundError: sys.exit(f"the index names {f['name']}, which is not in the zip (its images must be PNG: ci/dist.sh fdroid)")
    if have != f["sha256"]: sys.exit(f"{f['name']} has SHA-256 {have}, signed as {f['sha256']}")
got = [(p, v["file"]["name"], str(v["manifest"]["versionCode"]), v["file"]["sha256"]) for p, x in index["packages"].items() for v in x["versions"].values()]
want = [("mx.com.kmila", "/" + apk, code, digest)]
if got != want: sys.exit(f"the index lists {got}, expected {want}")
P
  echo "verified $1: signed with the repository's key, for $VER"
}

app() {  # the Mac app's zip (on a Mac)
  local f dir plist got archs
  f=$(file "$1"); dir="$TMP/$(basename "$1")"
  ditto -x -k "$f" "$dir" || fail "$1 could not be extracted (see ditto's message above)"
  plist="$dir/Kmila.app/Contents/Info.plist"
  [ -f "$plist" ] || fail "$1 has no Kmila.app/Contents/Info.plist"
  got=$(plutil -extract CFBundleShortVersionString raw "$plist"); [ "$got" = "$VER" ] || fail "$1: Kmila.app is version \"$got\", expected \"$VER\""
  archs=$(lipo -archs "$dir/Kmila.app/Contents/MacOS/$(plutil -extract CFBundleExecutable raw "$plist")")
  case "$archs" in *x86_64*arm64*|*arm64*x86_64*) ;; *) fail "$1: Kmila.app is for \"$archs\", expected x86_64 and arm64" ;; esac
  echo "verified $1: $VER, $archs"
}

names() {  # [platform]
  sed -e '/^#/d' -e '/^ *$/d' -e "s/{TAG}/$TAG/g" -e "s/{VER}/$VER/g" ci/release-assets.txt \
    | awk -v p="${1:-}" 'p == "" || index("," $2 ",", "," p ",") {print $1}'
}

on() {  # platform
  local f pkg="" list; list=$(names "$1")
  [ -n "$list" ] || fail "ci/release-assets.txt gives no file to the platform \"$1\""
  for f in $list; do
    case "$f" in
      *.AppImage) appimage "$f" ;;
      *.nupkg) nupkg ;;
      *.snap) snap_file "$f" ;;
      *.flatpak) flatpak_file "$f" ;;
      *.apk) apk "$f" ;;
      kmila-fdroid-*.zip) fdroid_zip "$f" ;;
      kmila-*-macos-universal.zip) app "$f" ;;
      kmila-cli-*.tar.gz|kmila-cli-*.zip) archives cli "$f" ;;
      kmila-web-*.tar.gz|kmila-web-*.zip) archives web "$f" ;;
      *.deb) pkg=deb ;;
      *.rpm) pkg=rpm ;;
      *) fail "ci/release-assets.txt says $f runs on $1, but no check knows that kind of file" ;;
    esac
  done
  [ -z "$pkg" ] || "$pkg"
}

assets() {
  local sums=$1 missing extra
  [ -f "$sums" ] || fail "assets: there is no $sums"
  names | sort > "$TMP/want"
  awk '{print $2}' "$sums" | sort > "$TMP/have"
  missing=$(comm -23 "$TMP/want" "$TMP/have"); extra=$(comm -13 "$TMP/want" "$TMP/have")
  [ -z "$missing" ] || echo "verify.sh assets: the release $TAG lacks $(echo "$missing" | wc -l | tr -d " ") file(s) of ci/release-assets.txt (did their dist job run?):"$'\n'"$(echo "$missing" | sed 's/^/  /')" >&2
  [ -z "$extra" ] || echo "verify.sh assets: ci/release-assets.txt does not name (add them to it, or stop building them):"$'\n'"$(echo "$extra" | sed 's/^/  /')" >&2
  [ -z "$missing$extra" ] || exit 4
  echo "verified the release has its $(wc -l < "$TMP/want" | tr -d ' ') files"
}

head=${1:?usage: ci/verify.sh on <platform> | names [<platform>] | cli|web|appimage|apk|app <file>... | board <folder> | assets <SHA256SUMS> | signature <folder>}; shift
case "$head" in
  cli|web) [ $# -gt 0 ] || fail "$head needs at least one file"; archives "$head" "$@" ;;
  appimage) [ $# -gt 0 ] || fail "$head needs at least one file"; appimage "$@" ;;
  apk|app) "$head" "${1:?$head needs a file}" ;;
  on) on "${1:?on needs a platform of ci/release-assets.txt}" ;;
  names) names "${1:-}" ;;
  board) board_files "$1" "${1:?board needs the folder of the published Web}" ;;
  signature) signature "${1:?signature needs the folder with SHA256SUMS}" ;;
  assets) assets "${1:?assets needs the SHA256SUMS file}" ;;
  *) fail "unknown check \"$head\" (on, names, cli, web, appimage, apk, app, board, assets, signature)" ;;
esac
