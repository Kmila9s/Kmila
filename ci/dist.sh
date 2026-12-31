#!/usr/bin/env bash
# Release binaries of the Kmila heads, one function per head
# (plan Documentacion/handoffs/planes/PLAN_2026-11-28_release_binarios.md).
# Called by the dist-* jobs of .gitlab-ci.yml on a release tag; every file lands
# in dist/, which ci-templates' .kmila-dist-publish uploads and links to the
# GitLab release (and sync_metadata.py then copies to the GitHub release).
#
#   ci/dist.sh cli <rid>...   CLI, self-contained single file per RID
#   ci/dist.sh nupkg          CLI as the nuget.org .NET tool `kmila` (published from GitHub, release-nuget.yml)
#   ci/dist.sh linux-pkg      deb/rpm (kmila-cli, kmila-web, metapackage kmila), AppImages, snap and flatpak, from cli/web's linux folders
#   ci/dist.sh web <rid>...   Kmila.Web (local web app), self-contained per RID
#   ci/dist.sh android        APK arm64, release-signed (see android() for where the key comes from)
#   ci/dist.sh fdroid         the signed catalog of Kmila's own F-Droid repository, for the APK already in dist/ (macOS only)
#   ci/dist.sh macos          Mac Catalyst app, universal (macOS only)
#   ci/dist.sh sums           SHA256SUMS of every dist/*.sha256 part + its GPG signature (macOS only), once the release has every
#                             file of ci/release-assets.txt; it adds kmila-sources-vX.Y.Z.txt, the commits it was built from
#
# ci/verify.sh runs what each head built, in the same job, before anything is uploaded.
#
# Every head except sums also writes dist/<name>.sha256 for the files it built
# (dist-sums joins them, so no job needs another job's binaries on a tag).
# Version = the release tag (ci/release-env.sh).
# Kept compatible with macOS' bash 3.2.
set -euo pipefail
cd "$(dirname "$0")/.."                          # App/Kmila
. ci/release-env.sh
OUT="$PWD/dist"
WORK="$PWD/.dist-work"
mkdir -p "$OUT" "$WORK"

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

# Linux heads run without libicu (each distro names it differently: libicu72/74/76, libicu): invariant globalization,
# the same behaviour everywhere (plan PLAN_2026-12-12_distribucion_paquetes_y_windows.md, D3/R1; the engine has been
# culture-invariant since M7). Windows and macOS keep the system's ICU.
icu() {  # rid -> publish flag
  case "$1" in linux-*) echo "-p:InvariantGlobalization=true" ;; esac
}

archive() {  # dir name rid -> dist/name.zip (Windows) | dist/name.tar.gz
  case "$3" in
    win-*) (cd "$1" && zip -qr "$OUT/$2.zip" .) ;;
    # No xattrs and no AppleDouble ._ files: macOS tar would add one per file (com.apple.provenance), which GNU tar
    # extracts as junk files on Linux and which Homebrew would install beside kmila.
    *)     COPYFILE_DISABLE=1 tar --no-xattrs -C "$1" -czf "$OUT/$2.tar.gz" . ;;
  esac
}

cli() {
  restore Kmila.CLI/Kmila.CLI.csproj "$@"
  local rid d
  for rid in "$@"; do
    d="$WORK/cli-$rid"; rm -rf "$d"
    dotnet publish Kmila.CLI/Kmila.CLI.csproj --no-restore -r "$rid" --self-contained "${Q[@]}" "${NET[@]}" $(icu "$rid") \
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

# ---------------------------------------------------------------- Linux packages (R3.b)
# ci/dist.sh linux-pkg repackages, without rebuilding, the folders that `cli` and `web` left in .dist-work for
# linux-x64 and linux-arm64 (run in the same job, after them): deb and rpm of kmila-cli and kmila-web, the metapackage
# kmila (both; a few KB), and three AppImages per architecture (Web + CLI, Web, CLI) with their zsync update files.
# Plans PLAN_2026-12-25_v333_R3_canales_gratis.md (R3.b) and PLAN_2026-12-12_distribucion_paquetes_y_windows.md (§4).
# Their integrity rides on the GPG-signed SHA256SUMS; per-package signatures come with an apt/dnf repository (D7),
# which is what checks them. The tools are pinned by version and SHA-256.
NFPM_VER=2.49.2
NFPM_SHA_arm64=c8fbda66464c76d0dff238ac6edbca5d818c14b333a10611f7dd9a492b7cefde
NFPM_SHA_x86_64=494554fc9105c0bcea5c5e8e6cb9b4ac155ff5b22f27501c9e9e8d8803ca1c15
AIT_VER=1.9.1
AIT_SHA_aarch64=f0837e7448a0c1e4e650a93bb3e85802546e60654ef287576f46c71c126a9158
AIT_SHA_x86_64=ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0
RUNTIME_VER=20251108
RUNTIME_SHA_aarch64=00cbdfcf917cc6c0ff6d3347d59e0ca1f7f45a6df1a428a0d6d8a78664d87444
RUNTIME_SHA_x86_64=2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d

fetch() {  # url sha256 file
  [ -f "$3" ] && return 0
  curl -fsSL --retry 3 "$1" -o "$3.part" || { echo "dist.sh: could not download $1" >&2; exit 3; }
  echo "$2  $3.part" | sha -c - >/dev/null 2>&1 \
    || { echo "dist.sh: $1 does not match its pinned SHA-256 $2 (was the release file replaced?)" >&2; exit 3; }
  mv "$3.part" "$3"
}

linux_tools() {  # -> $NFPM, $AIT and both AppImage runtimes in $WORK/tools
  local host t="$WORK/tools" nf=arm64 nsha=$NFPM_SHA_arm64 asha=$AIT_SHA_aarch64
  mkdir -p "$t"
  host=$(uname -m)
  case "$host" in
    aarch64|arm64) host=aarch64 ;;
    x86_64|amd64) host=x86_64; nf=x86_64; nsha=$NFPM_SHA_x86_64; asha=$AIT_SHA_x86_64 ;;
    *) echo "dist.sh linux-pkg: no pinned nfpm/appimagetool for this machine ($host); run it on aarch64 or x86_64 Linux" >&2; exit 3 ;;
  esac
  fetch "https://github.com/goreleaser/nfpm/releases/download/v$NFPM_VER/nfpm_${NFPM_VER}_Linux_$nf.tar.gz" "$nsha" "$t/nfpm.tar.gz"
  tar -xzf "$t/nfpm.tar.gz" -C "$t" nfpm
  fetch "https://github.com/AppImage/appimagetool/releases/download/$AIT_VER/appimagetool-$host.AppImage" "$asha" "$t/appimagetool"
  chmod +x "$t/appimagetool"
  fetch "https://github.com/AppImage/type2-runtime/releases/download/$RUNTIME_VER/runtime-aarch64" "$RUNTIME_SHA_aarch64" "$t/runtime-aarch64"
  fetch "https://github.com/AppImage/type2-runtime/releases/download/$RUNTIME_VER/runtime-x86_64" "$RUNTIME_SHA_x86_64" "$t/runtime-x86_64"
  NFPM="$t/nfpm"; AIT="$t/appimagetool"
}

# The head of one nfpm config: name arch(amd64|arm64|all) description [depends...]
nfpm_head() {
  local name=$1 arch=$2 desc=$3 d
  shift 3
  cat <<YAML
name: $name
arch: $arch
platform: linux
version: $VER
release: 1
section: devel
priority: optional
maintainer: Ulrich Tamayo Daniel <noreply@kmila.com.mx>
vendor: Kmila9s
homepage: https://kmila.com.mx
license: MIT
description: |
  $desc
YAML
  if [ $# -gt 0 ]; then echo "depends:"; for d in "$@"; do echo "  - $d"; done; fi
}

# The self-contained .NET heads need the C and C++ runtimes (no libicu: invariant globalization); the Web also needs
# OpenSSL, without which .NET aborts at start ("No usable version of libssl was found"). rpm names them by soname,
# which every rpm family provides (the package names differ: libgcc on Fedora, libgcc_s1 on openSUSE); deb lists the
# names of each release (libssl3t64 on Ubuntu 24.04, libssl3 on Debian 12).
nfpm_runtime_deps() {  # [ssl]
  local deb="libc6, libgcc-s1, libstdc++6" rpm='"libc.so.6()(64bit)", "libgcc_s.so.1()(64bit)", "libstdc++.so.6()(64bit)"'
  if [ "${1:-}" = ssl ]; then
    deb="$deb, libssl3t64 | libssl3 | libssl1.1"
    rpm="$rpm, \"(libssl.so.3()(64bit) or libssl.so.1.1()(64bit))\""
  fi
  printf 'overrides:\n  deb:\n    depends: [%s]\n  rpm:\n    depends: [%s]\n' "$deb" "$rpm"
}

nfpm_build() {  # config: one deb and one rpm into dist/
  local fmt
  for fmt in deb rpm; do
    "$NFPM" package -f "$1" -p "$fmt" -t "$OUT/" >/dev/null || { echo "dist.sh linux-pkg: nfpm could not build the $fmt of $1" >&2; exit 3; }
  done
}

# `type: tree` and the shared /usr/lib/kmila entry make each package own its directories, so removing them leaves
# nothing behind (rpm keeps the directories no package owns).
# Files shared by every architecture of kmila-web: the (disabled) classroom unit from deploy/kmila.service, its system
# user and the package scripts.
linux_web_extras() {
  sed -e "s#^WorkingDirectory=.*#WorkingDirectory=/usr/lib/kmila/web#" \
      -e "s#^ExecStart=.*#ExecStart=/usr/lib/kmila/web/Kmila.Web#" \
      -e "s#^\# Template — install.sh .*#\# Installed disabled by the kmila-web package (classroom server: systemctl enable --now kmila).#" \
      -e "/^\# and installs this to/d" deploy/kmila.service > "$WORK/kmila.service"
  grep -qx "ExecStart=/usr/lib/kmila/web/Kmila.Web" "$WORK/kmila.service" \
    || { echo "dist.sh linux-pkg: deploy/kmila.service has no ExecStart= line to point at the packaged binary" >&2; exit 3; }
  printf 'u kmila - "Kmila web service" /var/lib/kmila\n' > "$WORK/kmila.sysusers"
  cat > "$WORK/kmila-web.postinst" <<'SH'
#!/bin/sh
# The kmila system user of the optional, disabled classroom service (systemctl enable --now kmila).
if command -v systemd-sysusers >/dev/null 2>&1; then
  systemd-sysusers /usr/lib/sysusers.d/kmila.conf || echo "kmila-web: systemd-sysusers could not create the kmila user, which the optional kmila.service needs" >&2
fi
if [ -d /run/systemd/system ]; then
  systemctl daemon-reload || echo "kmila-web: systemctl daemon-reload failed; run it before enabling kmila.service" >&2
fi
exit 0
SH
  cat > "$WORK/kmila-web.postrm" <<'SH'
#!/bin/sh
if [ -d /run/systemd/system ]; then
  systemctl daemon-reload || echo "kmila-web: systemctl daemon-reload failed after removing kmila.service" >&2
fi
exit 0
SH
}

linux_packages() {  # arch(amd64|arm64) rid
  local arch=$1 rid=$2 cli="$WORK/cli-$2" web="$WORK/web-$2"
  [ -x "$cli/kmila" ] && [ -x "$web/Kmila.Web" ] \
    || { echo "dist.sh linux-pkg: $cli/kmila or $web/Kmila.Web is missing: run 'ci/dist.sh cli $rid' and 'ci/dist.sh web $rid' first, in the same job" >&2; exit 3; }
  { nfpm_head kmila-cli "$arch" "Kmila from the terminal: simulate, check and synthesize VHDL designs (kmila sim, check, synth, ui)."
    cat <<YAML
contents:
  - dst: /usr/lib/kmila
    type: dir
  - src: $cli/
    dst: /usr/lib/kmila/cli
    type: tree
  - src: /usr/lib/kmila/cli/kmila
    dst: /usr/bin/kmila
    type: symlink
  - src: LICENSE
    dst: /usr/share/doc/kmila-cli/copyright
YAML
    nfpm_runtime_deps; } > "$WORK/nfpm-cli-$arch.yaml"
  { nfpm_head kmila-web "$arch" "Kmila, the local web app to write, simulate and debug VHDL without an FPGA (kmila-web opens it in the browser)."
    cat <<YAML
contents:
  - dst: /usr/lib/kmila
    type: dir
  - src: $web/
    dst: /usr/lib/kmila/web
    type: tree
  - src: ci/linux/kmila-web
    dst: /usr/bin/kmila-web
    file_info:
      mode: 0755
  - src: ci/linux/mx.com.kmila.desktop
    dst: /usr/share/applications/mx.com.kmila.desktop
  - src: ci/linux/mx.com.kmila.metainfo.xml
    dst: /usr/share/metainfo/mx.com.kmila.metainfo.xml
  - src: docs/assets/icon.png
    dst: /usr/share/icons/hicolor/512x512/apps/mx.com.kmila.png
  - src: $WORK/kmila.service
    dst: /usr/lib/systemd/system/kmila.service
  - src: $WORK/kmila.sysusers
    dst: /usr/lib/sysusers.d/kmila.conf
  - src: LICENSE
    dst: /usr/share/doc/kmila-web/copyright
scripts:
  postinstall: $WORK/kmila-web.postinst
  postremove: $WORK/kmila-web.postrm
YAML
    nfpm_runtime_deps ssl; } > "$WORK/nfpm-web-$arch.yaml"
  nfpm_build "$WORK/nfpm-cli-$arch.yaml"
  nfpm_build "$WORK/nfpm-web-$arch.yaml"
}

heads_tree() {  # variant(kmila|kmila-web|kmila-cli) rid prefix: the heads under prefix/lib/kmila and the launcher in prefix/bin
  mkdir -p "$3/lib/kmila" "$3/bin"
  case "$1" in kmila|kmila-web) cp -a "$WORK/web-$2" "$3/lib/kmila/web"; cp ci/linux/kmila-web "$3/bin/"; chmod 755 "$3/bin/kmila-web" ;; esac
  case "$1" in kmila|kmila-cli) cp -a "$WORK/cli-$2" "$3/lib/kmila/cli" ;; esac
}

appimage() {  # variant(kmila|kmila-web|kmila-cli) arch(aarch64|x86_64) rid
  local v=$1 arch=$2 rid=$3 d="$WORK/appdir-$1-$2" exec_line=kmila-web terminal=false out
  rm -rf "$d"; mkdir -p "$d/usr/share/metainfo"
  heads_tree "$v" "$rid" "$d/usr"
  [ "$v" = kmila-cli ] && { exec_line=kmila; terminal=true; }
  cp docs/assets/icon.png "$d/mx.com.kmila.png"
  sed -e "s/^Exec=.*/Exec=$exec_line/" -e "s/^Terminal=.*/Terminal=$terminal/" ci/linux/mx.com.kmila.desktop > "$d/mx.com.kmila.desktop"
  [ "$v" = kmila-cli ] || cp ci/linux/mx.com.kmila.metainfo.xml "$d/usr/share/metainfo/mx.com.kmila.appdata.xml"
  # AppRun: without arguments it opens the Web (when this AppImage has it); arguments go to the CLI (when it has it).
  cat > "$d/AppRun" <<'SH'
#!/bin/sh
HERE=$(dirname "$(readlink -f "$0")")
export KMILA_WEB_DIR="$HERE/usr/lib/kmila/web" KMILA_WEB_FOREGROUND=1
if [ -x "$HERE/usr/lib/kmila/cli/kmila" ] && { [ $# -gt 0 ] || [ ! -x "$KMILA_WEB_DIR/Kmila.Web" ]; }; then
  exec "$HERE/usr/lib/kmila/cli/kmila" "$@"
fi
exec "$HERE/usr/bin/kmila-web"
SH
  chmod +x "$d/AppRun"
  out="$OUT/$v-$TAG-$arch.AppImage"
  (cd "$OUT" && ARCH=$arch APPIMAGE_EXTRACT_AND_RUN=1 "$AIT" --no-appstream --runtime-file "$WORK/tools/runtime-$arch" \
      -u "gh-releases-zsync|Kmila9s|Kmila|latest|$v-v*-$arch.AppImage.zsync" "$d" "$out") >"$WORK/appimagetool-$v-$arch.log" 2>&1 \
    || { echo "dist.sh linux-pkg: appimagetool could not build $(basename "$out"); the end of its log:" >&2; tail -n 30 "$WORK/appimagetool-$v-$arch.log" >&2; exit 3; }
  [ -f "$out" ] || { echo "dist.sh linux-pkg: appimagetool ended without writing $out; the end of its log:" >&2; tail -n 30 "$WORK/appimagetool-$v-$arch.log" >&2; exit 3; }
}

# The snap and the flatpak carry both heads (Web + CLI). Each is put together from its documented layout with the tools of the
# distribution (mksquashfs, flatpak), for both architectures and without running anything of the other one: no snapcraft, no SDK.
# Both are confined: they read the user's files only under the home folder, and keep Kmila's data in the folder their system gives
# each app. The checks are release-verify.yml's (GitHub), because a CI container runs neither.
snap() {  # arch(amd64|arm64) rid
  local arch=$1 d="$WORK/snap-$1" out="$OUT/kmila_${VER}_$1.snap"
  rm -rf "$d" "$out"; mkdir -p "$d/meta/gui"
  heads_tree kmila "$2" "$d"
  cp docs/assets/icon.png "$d/meta/gui/icon.png"
  # shellcheck disable=SC2016  # ${SNAP} is for snapd, which replaces it when the snap is installed
  sed -e 's/^Exec=.*/Exec=kmila.web/' -e 's#^Icon=.*#Icon=${SNAP}/meta/gui/icon.png#' ci/linux/mx.com.kmila.desktop > "$d/meta/gui/web.desktop"
  # Data in SNAP_USER_COMMON: snapd copies SNAP_USER_DATA (the default HOME) on every update, with all the projects.
  cat > "$d/meta/snap.yaml" <<YAML
name: kmila
version: '$VER'
summary: Write, simulate and debug HDL without an FPGA
description: |
  Kmila is a local app to learn and debug VHDL without physical hardware.
  Open it in the browser with kmila.web; kmila is its terminal head.
license: MIT
base: core24
grade: stable
confinement: strict
architectures: [$arch]
environment:
  XDG_CONFIG_HOME: \$SNAP_USER_COMMON/.config
  XDG_STATE_HOME: \$SNAP_USER_COMMON/.local/state
  KMILA_WEB_DIR: \$SNAP/lib/kmila/web
  KMILA_WEB_FOREGROUND: "1"
apps:
  kmila:
    command: lib/kmila/cli/kmila
    plugs: [home]
  web:
    command: bin/kmila-web
    plugs: [home, network, network-bind, desktop]
YAML
  # The options snapd's own packer uses; the store refuses others.
  mksquashfs "$d" "$out" -noappend -comp xz -no-fragments -no-xattrs -all-root -no-progress > "$WORK/snap-$arch.log" 2>&1 \
    || { echo "dist.sh linux-pkg: mksquashfs could not build $(basename "$out"); the end of its log:" >&2; tail -n 30 "$WORK/snap-$arch.log" >&2; exit 3; }
}

FLATPAK_RUNTIME=26.08   # org.freedesktop.Platform: glibc, libstdc++ and OpenSSL
flatpak_bundle() {  # arch(x86_64|aarch64) rid
  local arch=$1 id=mx.com.kmila d="$WORK/flatpak-$1" repo="$WORK/flatpak-repo-$1" out="$OUT/kmila-$TAG-$1.flatpak" top
  rm -rf "$d" "$repo" "$out"; mkdir -p "$d/files" "$d/var"
  heads_tree kmila "$2" "$d/files"
  ln -s ../lib/kmila/cli/kmila "$d/files/bin/kmila"
  for top in files export; do   # export/ is what the desktop sees
    install -D -m 644 "ci/linux/$id.desktop" "$d/$top/share/applications/$id.desktop"
    install -D -m 644 "ci/linux/$id.metainfo.xml" "$d/$top/share/metainfo/$id.metainfo.xml"
    install -D -m 644 docs/assets/icon.png "$d/$top/share/icons/hicolor/512x512/apps/$id.png"
  done
  cat > "$d/metadata" <<INI
[Application]
name=$id
runtime=org.freedesktop.Platform/$arch/$FLATPAK_RUNTIME
sdk=org.freedesktop.Sdk/$arch/$FLATPAK_RUNTIME
command=kmila-web

[Context]
shared=network;
filesystems=home;

[Environment]
KMILA_WEB_DIR=/app/lib/kmila/web
KMILA_WEB_FOREGROUND=1
INI
  # --disable-sandbox: the icon check would start bubblewrap, which a CI container does not allow.
  { flatpak build-export --disable-sandbox --arch="$arch" "$repo" "$d" stable \
      && flatpak build-bundle --arch="$arch" --runtime-repo=https://dl.flathub.org/repo/flathub.flatpakrepo "$repo" "$out" "$id" stable
  } > "$WORK/flatpak-$arch.log" 2>&1 \
    || { echo "dist.sh linux-pkg: flatpak could not build $(basename "$out"); the end of its log:" >&2; tail -n 30 "$WORK/flatpak-$arch.log" >&2; exit 3; }
  rm -rf "$repo"
}

linux_pkg() {
  local v
  for v in mksquashfs flatpak; do
    command -v "$v" >/dev/null 2>&1 || { echo "dist.sh linux-pkg: $v is not installed (apt-get install squashfs-tools flatpak): the snap and the flatpak need it" >&2; exit 3; }
  done
  linux_tools
  linux_web_extras
  linux_packages amd64 linux-x64
  linux_packages arm64 linux-arm64
  # Each format writes "same version" its own way: deb "name (= v)", rpm "name = v".
  { nfpm_head kmila all "Kmila: the local web app and the terminal head (installs kmila-web and kmila-cli)."
    cat <<YAML
overrides:
  deb:
    depends: ["kmila-web (= $VER-1)", "kmila-cli (= $VER-1)"]
  rpm:
    depends: ["kmila-web = $VER-1", "kmila-cli = $VER-1"]
YAML
  } > "$WORK/nfpm-meta.yaml"
  nfpm_build "$WORK/nfpm-meta.yaml"
  for v in kmila kmila-web kmila-cli; do
    appimage "$v" x86_64 linux-x64
    appimage "$v" aarch64 linux-arm64
  done
  snap amd64 linux-x64
  snap arm64 linux-arm64
  flatpak_bundle x86_64 linux-x64
  flatpak_bundle aarch64 linux-arm64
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
    dotnet publish Kmila.Web/Kmila.Web.csproj --no-restore -f net10.0 -r "$rid" --self-contained "${Q[@]}" "${NET[@]}" $(icu "$rid") \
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
}

macos() {
  rm -rf Kmila/bin/Release/net10.0-maccatalyst Kmila/obj/Release/net10.0-maccatalyst
  dotnet build Kmila/Kmila.csproj "${Q[@]}" -c Release -f net10.0-maccatalyst \
    -p:ApplicationVersion=$CODE -p:ApplicationDisplayVersion=$VER
  ditto -c -k --sequesterRsrc --keepParent Kmila/bin/Release/net10.0-maccatalyst/Kmila.app \
    "$OUT/kmila-$TAG-macos-universal.zip"
}

# kmila-sources-vX.Y.Z.txt: the exact commit of the App and of each sibling (ci/siblings.lock) this release was built from.
sources() {
  local lock=ci/siblings.lock out="kmila-sources-$TAG.txt"
  [ -f "$lock" ] || { echo "dist.sh sums: $lock is missing: it names the commit of each sibling repository" >&2; exit 3; }
  { echo "# Kmila $TAG was built from these commits (https://github.com/Kmila9s/<repository>)"
    echo "Kmila $TAG ${CI_COMMIT_SHA:-$(git rev-parse HEAD)}"
    grep -v '^#' "$lock"; } > "$OUT/$out"
  (cd "$OUT" && sha "$out") > "$OUT/sources.sha256"
}

# SHA256SUMS: the parts every dist job left in dist/*.sha256, sorted by file name,
# signed with the release GPG key (ACF88C8DA047CCA6; public key in the release
# notes and ~/KmilaKeys/kmila-release-gpg.pub.asc). The passphrase comes from the
# keychain (service kmila-gpg-release) through a pipe, never a file or the log.
# What kmila.com.mx/fdroid/repo serves (KmilaWeb takes it from the verified GitHub release and checks its signature); the APK is not in it:
# the site takes it from the same release and serves it itself (F-Droid's app refuses redirects). Its images are PNG only. The key is only on this Mac: ~/KmilaKeys/kmila-fdroid.p12, its password in the
# keychain (service kmila-fdroid-keystore). KMILA_FDROID_KEYSTORE and KMILA_FDROID_PASS replace them in a trial with a throw-away key.
fdroid() {
  local apk="kmila-$TAG-android-arm64.apk" ks="${KMILA_FDROID_KEYSTORE:-}" w="$WORK/fdroid" venv l
  [ -f "$OUT/$apk" ] || { echo "dist.sh fdroid: dist/$apk is not there: run ci/dist.sh android first" >&2; exit 3; }
  if [ -z "$ks" ]; then
    ks="$HOME/KmilaKeys/kmila-fdroid.p12"
    [ -f "$ks" ] || { echo "dist.sh fdroid: there is no $ks (the key of the F-Droid repository; it is in KmilaKeys-backup.dmg)" >&2; exit 3; }
    KMILA_FDROID_PASS=$(security find-generic-password -a "$USER" -s kmila-fdroid-keystore -w 2>/dev/null) \
      || { echo "dist.sh fdroid: the keychain did not give the password of service kmila-fdroid-keystore (is the login keychain unlocked for the runner's session?)" >&2; exit 3; }
  fi
  export KMILA_FDROID_PASS
  # fdroidserver and its libraries at fixed versions; one folder per version of the list, kept between releases.
  venv="$HOME/Library/Caches/kmila/fdroidserver-$(sha ci/fdroid/requirements.txt | cut -c1-12)"
  if [ ! -x "$venv/ok" ]; then
    rm -rf "$venv"; python3 -m venv "$venv"
    "$venv/bin/pip" install -q --disable-pip-version-check -r ci/fdroid/requirements.txt
    ln -s bin/fdroid "$venv/ok"      # last: an installation cut half way is done again
  fi
  # The tool is called by its path: this function has its name.
  rm -rf "$w"; mkdir -p "$w/repo" "$w/metadata/mx.com.kmila"
  cp "$OUT/$apk" "$w/repo/"; cp docs/assets/icon.png "$w/icon.png"
  # Without its build the version would appear without its release notes (fastlane/.../changelogs/$CODE.txt).
  { cat ci/fdroid/mx.com.kmila.yml
    printf 'Builds:\n  - versionName: %s\n    versionCode: %s\n    commit: %s\nCurrentVersion: %s\nCurrentVersionCode: %s\n' "$VER" "$CODE" "$TAG" "$VER" "$CODE"; } > "$w/metadata/mx.com.kmila.yml"
  for l in fastlane/metadata/android/*/; do cp -R "${l%/}" "$w/metadata/mx.com.kmila/"; done
  cat > "$w/config.yml" <<EOF
repo_url: https://kmila.com.mx/fdroid/repo
repo_name: Kmila
repo_description: Kmila's own repository. Its files are those of each release on GitHub.
archive_older: 0
sdk_path: ${ANDROID_HOME:-$HOME/Library/Android/sdk}
keystore: $ks
repo_keyalias: kmila
keystorepass: {env: KMILA_FDROID_PASS}
keypass: {env: KMILA_FDROID_PASS}
EOF
  chmod 600 "$w/config.yml"
  (cd "$w" && PATH="$venv/bin:$PATH" "$venv/bin/fdroid" update) > "$w/update.log" 2>&1 || { echo "dist.sh fdroid: fdroid update failed: $(tail -20 "$w/update.log")" >&2; exit 3; }
  # Only what the site serves: no HTML, no status, no index of clients older than 2017.
  (cd "$w/repo" && find . -type f \( -name '*.png' -o -path './diff/*.json' -o -name entry.jar -o -name entry.json -o -name index-v1.jar -o -name index-v2.json \) \
    ! -name index.png | sed 's|^\./||' | sort | zip -q -X "$OUT/kmila-fdroid-$TAG.zip" -@)
}

sums() {
  sources
  sort -k2 "$OUT"/*.sha256 > "$OUT/SHA256SUMS"
  rm -f "$OUT"/*.sha256
  ci/verify.sh assets "$OUT/SHA256SUMS"
  security find-generic-password -a "$USER" -s kmila-gpg-release -w 2>/dev/null \
    | gpg --batch --yes --pinentry-mode loopback --passphrase-fd 0 --local-user "$KEY_FPR" \
          --armor --detach-sign -o "$OUT/SHA256SUMS.asc" "$OUT/SHA256SUMS" \
    || { echo "dist.sh sums: gpg could not sign with $KEY_FPR (key in the runner user's keyring? keychain service kmila-gpg-release?)" >&2; exit 3; }
  ci/verify.sh signature "$OUT"   # and every file present in dist/ matches its line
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

head=${1:?usage: ci/dist.sh cli|web <rid>... | nupkg | linux-pkg | android | fdroid | macos | sums}; shift
before=$(ls "$OUT")
case "$head" in
  cli|web|nupkg|android|fdroid|macos) "$head" "$@"; write_part "$head" "$before" ;;
  linux-pkg) linux_pkg; write_part linux-pkg "$before" ;;
  sums) sums ;;
  *) echo "unknown head: $head" >&2; exit 2 ;;
esac
ls -l "$OUT"
