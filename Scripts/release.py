#!/usr/bin/env python3
"""
Release Script for Magnetar Client (GitHub Releases).

Reads bundle definitions from Scripts/bundles.json (and Builds/Outputs/manifest.json
when present), renders release notes from Builds/Assets/release_template.md matching
the v4.2.0 format, and creates/updates a draft GitHub release with all artifacts
and download links.

Usage:
  python Scripts/release.py
  python Scripts/release.py --target <branch-or-sha>
  python Scripts/release.py --skip-github    # only generate _release_body.md
  python Scripts/release.py --dry-run        # preview without creating/uploading
"""

import argparse
import hashlib
import json
import os
import re
import subprocess
import sys
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

# ---------------------------------------------------------------------------
# Paths & Defaults
# ---------------------------------------------------------------------------
SCRIPT_DIR = Path(__file__).resolve().parent
ROOT_DIR = SCRIPT_DIR.parent
BUILDS_DIR = ROOT_DIR / "Builds"
OUTPUTS_DIR = BUILDS_DIR / "Outputs"
BUNDLES_CONFIG_PATH = SCRIPT_DIR / "bundles.json"
MANIFEST_PATH = OUTPUTS_DIR / "manifest.json"
RELEASE_BODY_PATH = OUTPUTS_DIR / "_release_body.md"
RELEASE_TEMPLATE_PATH = BUILDS_DIR / "Assets" / "release_template.md"
CHANGELOG_FILE = ROOT_DIR / "docs" / "nightly_changelog.md"
MAGNETAR_INFO_PATH = ROOT_DIR / "Magnetar Client" / "src" / "Config" / "MagnetarInfo.cs"

GITHUB_REPO = os.environ.get("GITHUB_REPOSITORY") or "Tproplay/Magnetar-Client"


# ---------------------------------------------------------------------------
# Helpers
# ---------------------------------------------------------------------------

def log(msg: str):
    print(f"[RELEASE] {msg}")


def log_err(msg: str):
    print(f"[ERROR]   {msg}", file=sys.stderr)


def die(msg: str):
    log_err(msg)
    sys.exit(1)


def run(cmd: list, capture: bool = False, check: bool = True) -> subprocess.CompletedProcess:
    log(f"Running: {' '.join(str(c) for c in cmd)}")
    if capture:
        result = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if check and result.returncode != 0:
            die(f"Command failed (exit {result.returncode}):\n{result.stderr.strip()}")
        return result
    result = subprocess.run(cmd)
    if check and result.returncode != 0:
        die(f"Command failed with exit code {result.returncode}")
    return result


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def human_size(size_bytes: int) -> str:
    size = float(size_bytes)
    for unit in ("B", "KB", "MB", "GB"):
        if size < 1024:
            return f"{size:.2f} {unit}"
        size /= 1024
    return f"{size:.2f} GB"


def get_current_branch() -> str:
    try:
        res = subprocess.run(["git", "rev-parse", "--abbrev-ref", "HEAD"], capture_output=True, text=True)
        if res.returncode == 0 and res.stdout.strip():
            return res.stdout.strip()
    except Exception:
        pass
    return "master"


def get_version_info() -> tuple[str, str]:
    if not MAGNETAR_INFO_PATH.exists():
        die(f"MagnetarInfo.cs not found at {MAGNETAR_INFO_PATH}")
    content = MAGNETAR_INFO_PATH.read_text(encoding="utf-8")
    vm = re.search(r'public\s+const\s+string\s+Version\s*=\s*"([^"]+)";', content)
    if not vm:
        die("Could not extract Version from MagnetarInfo.cs")
    gm = re.search(r'public\s+const\s+string\s+SupportedGameVersion\s*=\s*"([^"]+)";', content)
    game_version = gm.group(1).strip() if gm else "unknown"
    return vm.group(1).strip(), game_version


def load_artifacts(version: str) -> tuple[list[dict], dict[str, str]]:
    """
    Load artifact metadata from Builds/Outputs/manifest.json if matching version,
    otherwise derive from Scripts/bundles.json.
    Returns (artifacts_list, external_addon_versions).
    """
    if MANIFEST_PATH.exists():
        data = json.loads(MANIFEST_PATH.read_text(encoding="utf-8"))
        if data.get("version") == version:
            return data["artifacts"], data.get("external_addons", {})

    config = json.loads(BUNDLES_CONFIG_PATH.read_text(encoding="utf-8"))
    artifacts = []
    for b in config["bundles"]:
        name = b["filename"].format(version=version)
        p = OUTPUTS_DIR / name
        artifacts.append({
            "id": b["id"],
            "label": b["label"],
            "filename": name,
            "size_bytes": p.stat().st_size if p.exists() else 0,
            "sha256": sha256(p) if p.exists() else "",
            "include_in_table": bool(b.get("include_in_table", True)),
        })
    xml_name = config["client"]["xml_output"]
    xml_path = OUTPUTS_DIR / xml_name
    artifacts.append({
        "id": "xml",
        "label": "XML Docs",
        "filename": xml_name,
        "size_bytes": xml_path.stat().st_size if xml_path.exists() else 0,
        "sha256": sha256(xml_path) if xml_path.exists() else "",
        "include_in_table": False,
    })
    return artifacts, {}


def verify_artifacts(artifacts: list[dict]):
    missing = [a["filename"] for a in artifacts if not (OUTPUTS_DIR / a["filename"]).exists()]
    if missing:
        die(
            "Missing build outputs — run build_and_pack.py first:\n"
            + "\n".join(f"  {m}" for m in missing)
        )
    log(f"All {len(artifacts)} output artifacts verified.")


# ---------------------------------------------------------------------------
# Release body renderer (matches v4.2.0 format via Builds/Assets/release_template.md)
# ---------------------------------------------------------------------------

def build_downloads_table(version: str, artifacts: list[dict]) -> str:
    rows = [
        "| Platform | File | Size | SHA-256 Checksum |",
        "| :--- | :--- | :--- | :--- |",
    ]
    for a in artifacts:
        if not a.get("include_in_table"):
            continue
        filename = a["filename"]
        label = a["label"]
        gh_url = f"https://github.com/{GITHUB_REPO}/releases/download/v{version}/{filename}"
        size = human_size(a["size_bytes"])
        chk = a["sha256"]
        rows.append(f"| **{label}** | [`{filename}`]({gh_url}) | {size} | `{chk}` |")
    return "\n".join(rows)


def build_release_body(
    version: str,
    game_version: str,
    artifacts: list[dict],
    external_versions: dict[str, str],
) -> str:
    if not CHANGELOG_FILE.exists():
        die(f"Changelog file not found: {CHANGELOG_FILE}")
    changelog = CHANGELOG_FILE.read_text(encoding="utf-8").strip()

    if RELEASE_TEMPLATE_PATH.exists():
        template = RELEASE_TEMPLATE_PATH.read_text(encoding="utf-8")
    else:
        template = "{{changelog}}\n\n## Downloads\n\n{{downloads_table}}\n"

    downloads_table = build_downloads_table(version, artifacts)
    replacements = {
        "{{version}}": version,
        "{{game_version}}": game_version,
        "{{changelog}}": changelog,
        "{{downloads_table}}": downloads_table,
        "{{simple_spawner_version}}": external_versions.get("simple_spawner", "latest"),
    }
    body = template
    for key, val in replacements.items():
        body = body.replace(key, val)
    return body.strip() + "\n"


# ---------------------------------------------------------------------------
# GitHub Release
# ---------------------------------------------------------------------------

def check_gh_auth(dry_run: bool = False):
    result = subprocess.run(["gh", "auth", "status"], capture_output=True, text=True)
    if result.returncode != 0:
        if dry_run:
            log("[DRY RUN] Warning: GitHub CLI is not authenticated. Proceeding with dry-run...")
            return
        die("GitHub CLI is not authenticated. Run `gh auth login` or set GH_TOKEN.")
    log("GitHub CLI authenticated.")


def release_exists(tag: str) -> bool:
    res = subprocess.run(
        ["gh", "release", "view", tag, "--repo", GITHUB_REPO, "--json", "tagName"],
        capture_output=True,
        text=True,
    )
    return res.returncode == 0


def create_or_update_github_draft(
    version: str,
    body: str,
    artifacts: list[dict],
    target_ref: str,
    dry_run: bool,
):
    tag = f"v{version}"
    title = f"Magnetar Client v{version}"
    OUTPUTS_DIR.mkdir(parents=True, exist_ok=True)
    RELEASE_BODY_PATH.write_text(body, encoding="utf-8")
    files = [str(OUTPUTS_DIR / a["filename"]) for a in artifacts]

    if dry_run:
        log(f"[DRY RUN] Would create/update draft release '{title}' (tag {tag}, target {target_ref})")
        log(f"[DRY RUN] Would upload {len(files)} artifacts.")
        log(f"[DRY RUN] Release body preview written to: {RELEASE_BODY_PATH}")
        return

    if release_exists(tag):
        log(f"Draft release {tag} already exists — updating metadata & notes...")
        run([
            "gh", "release", "edit", tag,
            "--repo", GITHUB_REPO,
            "--title", title,
            "--notes-file", str(RELEASE_BODY_PATH),
            "--draft",
        ])
    else:
        log(f"Creating draft GitHub release '{title}' (tag {tag}, target {target_ref})...")
        run([
            "gh", "release", "create", tag,
            "--repo", GITHUB_REPO,
            "--target", target_ref,
            "--title", title,
            "--notes-file", str(RELEASE_BODY_PATH),
            "--draft",
        ])

    log("Uploading artifacts to GitHub draft release...")
    run([
        "gh", "release", "upload", tag,
        "--repo", GITHUB_REPO,
        "--clobber",
    ] + files)
    log(f"Draft release ready: https://github.com/{GITHUB_REPO}/releases")


# ---------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------

def parse_args():
    parser = argparse.ArgumentParser(description="Magnetar Client GitHub release publisher.")
    parser.add_argument("--skip-github", action="store_true", help="Only write _release_body.md without calling GitHub.")
    parser.add_argument("--dry-run", action="store_true", help="Preview actions without uploading.")
    parser.add_argument("--target", default=None, help="Git ref/branch/SHA for tag creation.")
    return parser.parse_args()


def main():
    args = parse_args()
    target_ref = args.target or get_current_branch()

    print()
    print("=" * 60)
    print("  Magnetar Client GitHub Release Pipeline")
    print("=" * 60)

    if args.dry_run:
        log("DRY RUN mode — no remote changes will be made.")

    version, game_version = get_version_info()
    log(f"Version: {version} (Game {game_version})")

    artifacts, external_versions = load_artifacts(version)
    verify_artifacts(artifacts)

    body = build_release_body(version, game_version, artifacts, external_versions)
    if args.skip_github:
        OUTPUTS_DIR.mkdir(parents=True, exist_ok=True)
        RELEASE_BODY_PATH.write_text(body, encoding="utf-8")
        log(f"Skipped GitHub release; body written to: {RELEASE_BODY_PATH}")
        return

    check_gh_auth(dry_run=args.dry_run)
    create_or_update_github_draft(version, body, artifacts, target_ref, dry_run=args.dry_run)

    print()
    print("=" * 60)
    print("  Release Pipeline Complete!")
    if not args.dry_run:
        print(f"  Review & publish: https://github.com/{GITHUB_REPO}/releases")
    print("=" * 60)


if __name__ == "__main__":
    main()
