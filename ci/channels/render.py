#!/usr/bin/env python3
"""Writes the package-manager files of the `kmila` CLI for one release, from its SHA256SUMS.

    python3 ci/channels/render.py --tag vX.Y.Z --sums SHA256SUMS --out DIR [--base-url URL]

DIR/homebrew-tap/Formula/kmila.rb   Homebrew formula (macOS arm64/x64, Linux arm64/x64), tap Kmila9s/homebrew-tap
DIR/scoop-bucket/bucket/kmila.json  Scoop manifest (Windows x64/arm64), bucket Kmila9s/scoop-bucket
DIR/winget-pkgs/manifests/k/...     winget manifests (Windows x64/arm64) for a pull request to microsoft/winget-pkgs

The layout of DIR mirrors the repositories, so publishing is copying it over their clones. Every URL points at
the GitHub release of the tag (or --base-url, for a local test) and every checksum comes from SHA256SUMS, whose GPG
signature the caller checks first. Used by .github/workflows/release-channels.yml; plan
Documentacion/handoffs/planes/PLAN_2026-12-25_v333_R3_canales_gratis.md (R3.d).
"""
import argparse
import json
import re
import sys
from pathlib import Path

RELEASES = "https://github.com/Kmila9s/Kmila/releases/download"
HOMEPAGE = "https://kmila.com.mx"
DESC = "Simulate, check and synthesize VHDL designs from the terminal"
# Homebrew: (on_os, on_arch, RID); Scoop: (architecture key, RID).
BREW = [("on_macos", "on_arm", "osx-arm64"), ("on_macos", "on_intel", "osx-x64"),
        ("on_linux", "on_arm", "linux-arm64"), ("on_linux", "on_intel", "linux-x64")]
SCOOP = [("64bit", "win-x64"), ("arm64", "win-arm64")]
# winget: (architecture, RID). The identifier names the CLI: Kmila9s.Kmila stays free for the Windows app.
WINGET = [("x64", "win-x64"), ("arm64", "win-arm64")]
WINGET_ID = "Kmila9s.KmilaCLI"
WINGET_SCHEMA = "1.10.0"   # the winget of GitHub's Windows machines (1.11) and of many users does not know 1.12


def read_sums(path):
    sums = {}
    for n, line in enumerate(Path(path).read_text().splitlines(), 1):
        m = re.fullmatch(r"([0-9a-f]{64})  (\S+)", line.strip())
        if not m:
            sys.exit(f"render.py: {path}:{n} is not a '<sha256>  <file>' line: {line!r}")
        sums[m.group(2)] = m.group(1)
    return sums


def asset(sums, tag, rid, ext, sums_path):
    name = f"kmila-cli-{tag}-{rid}.{ext}"
    if name not in sums:
        sys.exit(f"render.py: {sums_path} has no line for {name}; did the dist job for {rid} run in the {tag} pipeline?")
    return name, sums[name]


def formula(tag, ver, sums, base, sums_path):
    blocks = []
    for os_name in ("on_macos", "on_linux"):
        arches = []
        for o, arch, rid in BREW:
            if o != os_name:
                continue
            name, sha = asset(sums, tag, rid, "tar.gz", sums_path)
            arches.append(f'    {arch} do\n      url "{base}/{name}"\n      sha256 "{sha}"\n    end')
        blocks.append(f"  {os_name} do\n" + "\n".join(arches) + "\n  end")
    return f'''# Written by Kmila's release pipeline (Kmila9s/Kmila, ci/channels/render.py) from the GPG-signed SHA256SUMS of
# release {tag}. Do not edit by hand: the next release overwrites it.
class Kmila < Formula
  desc "{DESC}"
  homepage "{HOMEPAGE}"
  license "MIT"

{chr(10).join(blocks)}

  def install
    # Self-contained single-file binary plus the device, dictionary and practice files it reads beside itself.
    libexec.install Dir["*"]
    bin.install_symlink libexec/"kmila"
  end

  test do
    assert_equal "kmila #{{version}}", shell_output("#{{bin}}/kmila --version").strip
    (testpath/"and2.vhd").write <<~VHDL
      library ieee; use ieee.std_logic_1164.all;
      entity and2 is port (a, b : in std_logic; y : out std_logic); end entity;
      architecture rtl of and2 is begin y <= a and b; end architecture;
    VHDL
    system bin/"kmila", "check", testpath/"and2.vhd"
  end
end
'''


def scoop(tag, ver, sums, base, sums_path):
    arch = {}
    for key, rid in SCOOP:
        name, sha = asset(sums, tag, rid, "zip", sums_path)
        arch[key] = {"url": f"{base}/{name}", "hash": sha}
    auto = f"{RELEASES}/v$version"
    return {
        "##": f"Written by Kmila's release pipeline (Kmila9s/Kmila, ci/channels/render.py) from the GPG-signed SHA256SUMS of release {tag}. Do not edit by hand.",
        "version": ver,
        "description": "Kmila from the terminal: simulate, check and synthesize VHDL designs, or open a full-screen terminal UI.",
        "homepage": HOMEPAGE,
        "license": "MIT",
        "architecture": arch,
        "bin": "kmila.exe",
        "checkver": {"github": "https://github.com/Kmila9s/Kmila"},
        "autoupdate": {
            "architecture": {key: {"url": f"{auto}/kmila-cli-v$version-{rid}.zip"} for key, rid in SCOOP},
            "hash": {"url": f"{auto}/SHA256SUMS"},
        },
    }


def winget(tag, ver, sums, base, sums_path):
    """The multi-file manifest winget-pkgs asks for: {file name: text}."""
    installers = []
    for arch, rid in WINGET:
        name, sha = asset(sums, tag, rid, "zip", sums_path)
        installers.append(f"- Architecture: {arch}\n  InstallerUrl: {base}/{name}\n  InstallerSha256: '{sha.upper()}'\n")

    def manifest(kind, body):
        return (f"# Written by Kmila's release pipeline (Kmila9s/Kmila, ci/channels/render.py)\n"
                f"# yaml-language-server: $schema=https://aka.ms/winget-manifest.{kind}.{WINGET_SCHEMA}.schema.json\n\n"
                f"PackageIdentifier: {WINGET_ID}\nPackageVersion: {ver}\n{body}"
                f"ManifestType: {kind}\nManifestVersion: {WINGET_SCHEMA}\n")

    repo = "https://github.com/Kmila9s/Kmila"
    about = (f"Publisher: Kmila9s\nPublisherUrl: {HOMEPAGE}\nPublisherSupportUrl: {repo}/issues\n"
             f"PackageName: Kmila CLI\nPackageUrl: {repo}\nLicense: MIT\nLicenseUrl: {repo}/blob/main/LICENSE\n")
    return {
        f"{WINGET_ID}.yaml": manifest("version", "DefaultLocale: en-US\n"),
        f"{WINGET_ID}.installer.yaml": manifest("installer",
            "InstallerType: zip\nNestedInstallerType: portable\nNestedInstallerFiles:\n"
            "- RelativeFilePath: kmila.exe\n  PortableCommandAlias: kmila\n"
            "Commands:\n- kmila\nInstallers:\n" + "".join(installers)),
        f"{WINGET_ID}.locale.en-US.yaml": manifest("defaultLocale",
            f"PackageLocale: en-US\n{about}ShortDescription: {DESC}\n"
            "Moniker: kmila\nTags:\n- fpga\n- hdl\n- simulator\n- vhdl\n"
            f"ReleaseNotesUrl: {repo}/releases/tag/{tag}\n"),
        f"{WINGET_ID}.locale.es-MX.yaml": manifest("locale",
            f"PackageLocale: es-MX\n{about}ShortDescription: Simula, revisa y sintetiza diseños VHDL desde la terminal\n"),
    }


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--tag", required=True)
    ap.add_argument("--sums", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--base-url", help="where the files are (default: the GitHub release of the tag)")
    a = ap.parse_args()
    if not re.fullmatch(r"v\d+\.\d+\.\d+", a.tag):
        sys.exit(f"render.py: '{a.tag}' is not a release tag vX.Y.Z")
    ver = a.tag[1:]
    base = (a.base_url or f"{RELEASES}/{a.tag}").rstrip("/")
    sums = read_sums(a.sums)
    out = Path(a.out)
    f = out / "homebrew-tap" / "Formula" / "kmila.rb"
    s = out / "scoop-bucket" / "bucket" / "kmila.json"
    f.parent.mkdir(parents=True, exist_ok=True)
    s.parent.mkdir(parents=True, exist_ok=True)
    f.write_text(formula(a.tag, ver, sums, base, a.sums), newline="\n")
    s.write_text(json.dumps(scoop(a.tag, ver, sums, base, a.sums), indent=4) + "\n", newline="\n")
    publisher, package = WINGET_ID.split(".")
    w = out / "winget-pkgs" / "manifests" / publisher[0].lower() / publisher / package / ver
    w.mkdir(parents=True, exist_ok=True)
    for name, text in winget(a.tag, ver, sums, base, a.sums).items():
        (w / name).write_text(text, encoding="utf-8", newline="\n")   # the same bytes when written on Windows
    print(f"wrote {f}, {s} and {w} for {a.tag}")


if __name__ == "__main__":
    main()
