#!/usr/bin/env python3
"""
Automated Build and Packaging Script for Magnetar Client and Addons.
Reads bundle definitions from Scripts/bundles.json (single source of truth).
Produces release archives and manifest.json in Builds/Outputs/.

Usage:
  python Scripts/build_and_pack.py
  python Scripts/build_and_pack.py --clean
  python Scripts/build_and_pack.py --skip-build
  python Scripts/build_and_pack.py --simple-spawner-version v4.2.1
  python Scripts/build_and_pack.py --write-docs
"""

import argparse
import hashlib
import io
import json
import os
import re
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
import zipfile
from pathlib import Path

if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
if hasattr(sys.stderr, "reconfigure"):
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")

# Paths
SCRIPT_DIR = Path(__file__).resolve().parent
ROOT_DIR = SCRIPT_DIR.parent
BUILDS_DIR = ROOT_DIR / "Builds"
OUTPUTS_DIR = BUILDS_DIR / "Outputs"
CACHE_DIR = BUILDS_DIR / ".cache"
BUNDLES_CONFIG_PATH = SCRIPT_DIR / "bundles.json"
BUNDLES_DOC_PATH = ROOT_DIR / "docs" / "BUNDLES.md"
MANIFEST_PATH = OUTPUTS_DIR / "manifest.json"
MAGNETAR_INFO_PATH = ROOT_DIR / "Magnetar Client" / "src" / "Config" / "MagnetarInfo.cs"
REFERENCES_CLIENT_DLL = ROOT_DIR / "References" / "Magnetar Client.dll"


def log(msg: str):
    print(f"[BUILD] {msg}")


def log_err(msg: str):
    print(f"[ERROR] {msg}", file=sys.stderr)


def load_config() -> dict:
    if not BUNDLES_CONFIG_PATH.exists():
        raise FileNotFoundError(f"Bundle manifest not found: {BUNDLES_CONFIG_PATH}")
    return json.loads(BUNDLES_CONFIG_PATH.read_text(encoding="utf-8"))


def get_magnetar_info() -> tuple[str, str]:
    """Return (version, supported_game_version) from MagnetarInfo.cs."""
    if not MAGNETAR_INFO_PATH.exists():
        raise FileNotFoundError(f"MagnetarInfo.cs not found at {MAGNETAR_INFO_PATH}")
    content = MAGNETAR_INFO_PATH.read_text(encoding="utf-8")
    vm = re.search(r'public\s+const\s+string\s+Version\s*=\s*"([^"]+)";', content)
    if not vm:
        raise ValueError("Could not extract Version from MagnetarInfo.cs")
    gm = re.search(r'public\s+const\s+string\s+SupportedGameVersion\s*=\s*"([^"]+)";', content)
    game_version = gm.group(1).strip() if gm else "unknown"
    return vm.group(1).strip(), game_version


def sha256(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def run_command(cmd: list[str], cwd: Path = ROOT_DIR):
    log(f"Running: {' '.join(str(c) for c in cmd)}")
    res = subprocess.run(cmd, cwd=cwd)
    if res.returncode != 0:
        raise RuntimeError(f"Command failed (exit {res.returncode}): {' '.join(str(c) for c in cmd)}")


def build_all_projects(config: dict, skip_build: bool = False):
    if skip_build:
        log("Skipping build stage (--skip-build).")
        return

    client_cfg = config["client"]
    client_proj = ROOT_DIR / client_cfg["project"]
    client_cfgs = client_cfg["configurations"]

    log("==========================================")
    log("Building Magnetar Client Release Configs")
    log("==========================================")
    for loader, cfg_name in client_cfgs.items():
        log(f"Building Magnetar Client [{loader} -> {cfg_name}]...")
        run_command([
            "dotnet", "build", str(client_proj),
            "-c", cfg_name,
            "/p:PostBuildEvent=",
            "-p:GenerateAssemblyInfo=false",
            "--nologo",
            "-v:q",
        ])

    addons = config.get("addons", [])
    if not addons:
        return

    # Save original References/Magnetar Client.dll so local working tree stays clean
    original_ref_bytes = REFERENCES_CLIENT_DLL.read_bytes() if REFERENCES_CLIENT_DLL.exists() else None
    try:
        for loader in ("melonloader", "bepinex"):
            client_bin = ROOT_DIR / "Magnetar Client" / "bin" / client_cfgs[loader] / client_cfg["source_dll"]
            if not client_bin.exists():
                raise FileNotFoundError(f"Built client DLL not found: {client_bin}")
            REFERENCES_CLIENT_DLL.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(client_bin, REFERENCES_CLIENT_DLL)
            log(f"Synced References/Magnetar Client.dll from {client_cfgs[loader]}")

            log("==========================================")
            log(f"Building Addons [{loader}]")
            log("==========================================")
            for addon in addons:
                addon_cfg = addon["configurations"].get(loader)
                if not addon_cfg:
                    continue
                addon_proj = ROOT_DIR / addon["project"]
                log(f"Building {addon['name']} [{addon_cfg}]...")
                run_command([
                    "dotnet", "build", str(addon_proj),
                    "-c", addon_cfg,
                    "--nologo",
                    "-v:q",
                ])
    finally:
        if original_ref_bytes is not None:
            REFERENCES_CLIENT_DLL.write_bytes(original_ref_bytes)
            log("Restored original References/Magnetar Client.dll")


def github_request_json(url: str) -> dict:
    headers = {
        "User-Agent": "MagnetarBuildPipeline/2.0",
        "Accept": "application/vnd.github+json",
    }
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
    if token:
        headers["Authorization"] = f"Bearer {token}"
    req = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(req, timeout=20) as resp:
        return json.loads(resp.read().decode("utf-8"))


def download_binary(url: str, dest: Path):
    headers = {"User-Agent": "MagnetarBuildPipeline/2.0"}
    token = os.environ.get("GITHUB_TOKEN") or os.environ.get("GH_TOKEN")
    if token:
        headers["Authorization"] = f"Bearer {token}"
    req = urllib.request.Request(url, headers=headers)
    with urllib.request.urlopen(req, timeout=60) as resp:
        dest.write_bytes(resp.read())


def resolve_external_addon_assets(ext: dict, requested_version: str) -> tuple[str, dict[str, Path]]:
    """
    Download external addon DLLs from GitHub Releases (latest or specified version/tag).
    Stores downloads in Builds/.cache/<id>/<tag>/<asset_name> so versions never collide.
    Returns (resolved_tag, {asset_loader_key: local_path}).
    """
    repo = ext["github_repo"]
    ext_id = ext["id"]
    req_ver = (requested_version or "latest").strip()
    is_latest = req_ver.lower() == "latest"

    candidate_urls = []
    if is_latest:
        candidate_urls.append(f"https://api.github.com/repos/{repo}/releases/latest")
    else:
        tag = req_ver if req_ver.startswith("v") else f"v{req_ver}"
        candidate_urls.append(f"https://api.github.com/repos/{repo}/releases/tags/{tag}")
        if tag != req_ver:
            candidate_urls.append(f"https://api.github.com/repos/{repo}/releases/tags/{req_ver}")

    release_data = None
    last_err = None
    for api_url in candidate_urls:
        log(f"Fetching {ext['name']} release metadata from {api_url}...")
        try:
            release_data = github_request_json(api_url)
            break
        except urllib.error.HTTPError as e:
            last_err = e
            if e.code == 404:
                continue
            break
        except Exception as e:
            last_err = e
            break

    if release_data is None:
        # Only allow offline cache fallback for an exact pinned tag that already exists locally
        if not is_latest:
            for tag_try in (req_ver, req_ver if req_ver.startswith("v") else f"v{req_ver}"):
                tag_dir = CACHE_DIR / ext_id / tag_try
                if tag_dir.exists():
                    found = {}
                    for loader_key, spec in ext["assets"].items():
                        substr = spec["match_substring"].lower()
                        matches = [p for p in tag_dir.glob("*.dll") if substr in p.name.lower()]
                        if matches:
                            found[loader_key] = matches[0]
                    if len(found) == len(ext["assets"]):
                        log(f"Using cached {ext['name']} ({tag_try}) from {tag_dir}")
                        return tag_try, found
        raise RuntimeError(
            f"Failed to fetch {ext['name']} release '{req_ver}' from {repo}: {last_err}"
        )

    tag = release_data.get("tag_name") or req_ver
    tag_dir = CACHE_DIR / ext_id / tag
    tag_dir.mkdir(parents=True, exist_ok=True)
    log(f"Resolved {ext['name']} version: {tag}")

    assets_list = release_data.get("assets", [])
    resolved: dict[str, Path] = {}
    for loader_key, spec in ext["assets"].items():
        substr = spec["match_substring"].lower()
        match = next(
            (a for a in assets_list if substr in a.get("name", "").lower() and a.get("name", "").lower().endswith(".dll")),
            None,
        )
        if not match:
            raise FileNotFoundError(
                f"Release {tag} of {repo} has no DLL asset matching '{substr}' (available: {[a.get('name') for a in assets_list]})"
            )
        asset_name = match["name"]
        local_path = tag_dir / asset_name
        if not local_path.exists() or local_path.stat().st_size == 0:
            log(f"Downloading {asset_name} ({tag})...")
            download_binary(match["browser_download_url"], local_path)
        else:
            log(f"Using cached {asset_name} ({tag})")
        resolved[loader_key] = local_path

    return tag, resolved


def pack_language_dir_to_bytes(lang_dir: Path) -> bytes:
    """Pack a translation language folder into an in-memory .lang zip archive using forward slashes."""
    buf = io.BytesIO()
    with zipfile.ZipFile(buf, "w", compression=zipfile.ZIP_DEFLATED) as lang_zf:
        for file_path in sorted(lang_dir.rglob("*")):
            if not file_path.is_file():
                continue
            rel_entry = file_path.relative_to(lang_dir).as_posix()
            lang_zf.write(file_path, rel_entry)
    return buf.getvalue()


def add_magnetar_data(zf: zipfile.ZipFile, prefix: str, target_platform: str):
    """
    Add Magnetar Data files to archive under prefix.
    Only the 'English' translation folder under 'Magnetar Translation/' is packed into
    'English.lang'; other languages are distributed separately.
    target_platform: 'pc' or 'android'.
    """
    source_dir = ROOT_DIR / "Magnetar Client" / "Magnetar Data"
    if not source_dir.exists():
        source_dir = ROOT_DIR / "Magnetar Data"
    if not source_dir.exists():
        raise FileNotFoundError(f"Source Magnetar Data not found at {source_dir}")

    for root, dirs, files in os.walk(source_dir):
        if "Addons" in dirs:
            dirs.remove("Addons")

        rel_root = Path(root).relative_to(source_dir)

        # Only pack the "English" translation folder into "English.lang"
        if len(rel_root.parts) == 1 and rel_root.parts[0].lower() == "magnetar translation":
            english_dir = next((Path(root) / d for d in dirs if d.lower() == "english"), None)
            if english_dir is not None:
                lang_bytes = pack_language_dir_to_bytes(english_dir)
                arcname = (Path(prefix) / "Magnetar Data" / rel_root / "English.lang").as_posix()
                zf.writestr(arcname, lang_bytes)
                log(f"Packed English translation -> {arcname} ({len(lang_bytes) / 1024:.1f} KB)")
            else:
                # Fallback if a pre-packed English.lang already exists locally
                english_lang = next((Path(root) / f for f in files if f.lower() == "english.lang"), None)
                if english_lang is not None:
                    arcname = (Path(prefix) / "Magnetar Data" / rel_root / "English.lang").as_posix()
                    zf.write(english_lang, arcname)
                    log(f"Copied pre-packed English.lang -> {arcname}")
                else:
                    log_err(f"Warning: English translation folder/archive not found in {root}")

            dirs.clear()
            continue

        for f in files:
            source_file = Path(root) / f
            rel_file_path = rel_root / f

            if rel_root.parts and rel_root.parts[0].lower() == "resources":
                if target_platform == "pc":
                    if f == "magnetar_ui_android":
                        continue
                    elif f == "magnetar_ui_pc":
                        arc_file = rel_root / "magnetar_ui"
                    else:
                        arc_file = rel_file_path
                else:
                    if f == "magnetar_ui_pc":
                        continue
                    elif f == "magnetar_ui_android":
                        arc_file = rel_root / "magnetar_ui"
                    else:
                        arc_file = rel_file_path
            else:
                arc_file = rel_file_path

            arcname = (Path(prefix) / "Magnetar Data" / arc_file).as_posix()
            zf.write(source_file, arcname)


def get_addon_bin_dir(addon: dict, loader: str) -> Path:
    return (ROOT_DIR / addon["project"]).parent / "bin" / addon["configurations"][loader]


def package_bundle(
    bundle: dict,
    config: dict,
    version: str,
    external_files: dict[str, dict[str, Path]],
) -> Path:
    filename = bundle["filename"].format(version=version)
    out_path = OUTPUTS_DIR / filename
    addons_by_id = {a["id"]: a for a in config.get("addons", [])}
    ext_by_id = {e["id"]: e for e in config.get("external_addons", [])}

    with zipfile.ZipFile(out_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        if bundle.get("kind") == "addons_only":
            for addon_id in bundle.get("addons", []):
                addon = addons_by_id[addon_id]
                for loader_key in ("melonloader", "bepinex"):
                    bin_dir = get_addon_bin_dir(addon, loader_key)
                    for entry in addon["files"].get(loader_key, []):
                        addons_dest = entry.get("addons_dest")
                        if not addons_dest:
                            continue
                        src_path = bin_dir / entry["src"]
                        if not src_path.exists():
                            raise FileNotFoundError(f"Addon file missing: {src_path}")
                        zf.write(src_path, addons_dest)

            for ext_id in bundle.get("external_addons", []):
                ext = ext_by_id[ext_id]
                for loader_key in ("melonloader", "bepinex"):
                    spec = ext["assets"][loader_key]
                    addons_dest = spec.get("addons_dest")
                    if not addons_dest:
                        continue
                    src_path = external_files[ext_id][loader_key]
                    zf.write(src_path, addons_dest.format(asset_name=src_path.name))
        else:
            loader = bundle["loader"]
            platform = bundle["platform"]
            client_cfg = config["client"]
            client_bin_dir = ROOT_DIR / "Magnetar Client" / "bin" / client_cfg["configurations"][loader]
            client_src_dll = client_bin_dir / client_cfg["source_dll"]
            if not client_src_dll.exists():
                raise FileNotFoundError(f"Client DLL missing: {client_src_dll}")

            renamed_dll = client_cfg["dll_name_format"].format(version=version, platform=platform)

            # Extra static assets (How to install.txt, icon.png, modpack.json, ...)
            for asset in bundle.get("extra_assets", []):
                asset_path = ROOT_DIR / asset["src"]
                if asset_path.exists():
                    zf.write(asset_path, asset["dest"])
                else:
                    log_err(f"Warning: Extra asset not found: {asset_path}")

            # Renamed Magnetar Client DLL
            zf.write(client_src_dll, bundle["client_dest"].format(client_dll=renamed_dll))

            # Client dependency libs (DiscordRPC, Newtonsoft.Json, ...)
            for lib in bundle.get("client_libs", []):
                lib_path = client_bin_dir / lib["src"]
                if lib_path.exists():
                    zf.write(lib_path, lib["dest"])
                elif lib.get("required", True):
                    raise FileNotFoundError(f"Required library missing: {lib_path}")

            # Magnetar Data
            add_magnetar_data(zf, prefix=bundle["data_prefix"], target_platform=bundle["data_platform"])

            # Built Addons
            for addon_id in bundle.get("addons", []):
                addon = addons_by_id[addon_id]
                for entry in addon["files"].get(loader, []):
                    src_loader = entry.get("source_loader", loader)
                    bin_dir = get_addon_bin_dir(addon, src_loader)
                    src_path = bin_dir / entry["src"]
                    if not src_path.exists():
                        raise FileNotFoundError(f"Addon file missing: {src_path}")
                    zf.write(src_path, entry["dest"])

            # External Addons (Simple Spawner)
            for ext_id in bundle.get("external_addons", []):
                ext = ext_by_id[ext_id]
                spec = ext["assets"][loader]
                src_loader = spec.get("source_loader", loader)
                src_path = external_files[ext_id][src_loader]
                zf.write(src_path, spec["dest"].format(asset_name=src_path.name))

    log(f"Created: {out_path.name} ({out_path.stat().st_size / (1024 * 1024):.2f} MB)")
    return out_path


def copy_client_xml(config: dict) -> Path:
    client_cfg = config["client"]
    candidates = [
        ROOT_DIR / "Magnetar Client" / "bin" / cfg / "Magnetar Client.xml"
        for cfg in client_cfg["configurations"].values()
    ] + [ROOT_DIR / "References" / "Magnetar Client.xml"]

    src_xml = next((c for c in candidates if c.exists()), None)
    if not src_xml:
        raise FileNotFoundError("Could not find Magnetar Client.xml in any build output.")

    dest_xml = OUTPUTS_DIR / client_cfg["xml_output"]
    shutil.copy2(src_xml, dest_xml)
    log(f"Copied {src_xml.name} -> {dest_xml.name}")
    return dest_xml


def generate_bundles_doc(config: dict, version: str):
    """Generate docs/BUNDLES.md directly from Scripts/bundles.json."""
    client_cfg = config["client"]
    addons_by_id = {a["id"]: a for a in config.get("addons", [])}
    ext_by_id = {e["id"]: e for e in config.get("external_addons", [])}

    lines = [
        "# Release Bundles Specification",
        "",
        "> Auto-generated from [`Scripts/bundles.json`](../Scripts/bundles.json) via `python Scripts/build_and_pack.py --write-docs`. Do not edit manually.",
        "",
        "## Client Build Configurations & Naming",
        "",
        f"- **Packaged Client DLL Format:** `{client_cfg['dll_name_format']}`",
        f"- **XML Documentation Output:** `{client_cfg['xml_output']}` (GitHub Release only)",
        "",
        "| Loader | `.csproj` Configuration | Example DLL Name |",
        "| :--- | :--- | :--- |",
    ]
    for loader, cfg_name in client_cfg["configurations"].items():
        platform_map = {"melonloader": "Melonloader", "bepinex": "Bepinex", "android": "Android"}
        example_dll = client_cfg["dll_name_format"].format(version=version, platform=platform_map.get(loader, loader))
        lines.append(f"| **{loader}** | `{cfg_name}` | `{example_dll}` |")

    lines += [
        "",
        "## Bundle Matrix",
        "",
        "| Bundle | File Pattern | Platform / Extension | Included Addons |",
        "| :--- | :--- | :--- | :--- |",
    ]
    for b in config["bundles"]:
        addon_names = [addons_by_id[a]["name"] for a in b.get("addons", [])]
        addon_names += [ext_by_id[e]["name"] for e in b.get("external_addons", [])]
        addons_str = ", ".join(addon_names) if addon_names else "None (Client only)"
        ext_type = Path(b["filename"]).suffix
        plat = b.get("platform", "MelonLoader + BepInEx")
        lines.append(f"| **{b['label']}** | `{b['filename']}` | {plat} (`{ext_type}`) | {addons_str} |")

    lines += ["", "## Detailed Bundle Contents", ""]
    for b in config["bundles"]:
        lines.append(f"### {b['label']} (`{b['filename']}`)")
        lines.append("")
        if b.get("kind") == "addons_only":
            lines.append("Standalone addon archive containing both **MelonLoader** and **BepInEx** builds:")
            lines.append("")
            for addon_id in b.get("addons", []):
                addon = addons_by_id[addon_id]
                for loader_key in ("melonloader", "bepinex"):
                    for entry in addon["files"].get(loader_key, []):
                        if entry.get("addons_dest"):
                            lines.append(f"- `{entry['addons_dest']}` ({addon['name']}, {loader_key})")
            for ext_id in b.get("external_addons", []):
                ext = ext_by_id[ext_id]
                for loader_key in ("melonloader", "bepinex"):
                    spec = ext["assets"][loader_key]
                    if spec.get("addons_dest"):
                        lines.append(f"- `{spec['addons_dest']}` ({ext['name']} from `{ext['github_repo']}`, {loader_key})")
        else:
            loader = b["loader"]
            dll_name = client_cfg["dll_name_format"].format(version="{version}", platform=b["platform"])
            for asset in b.get("extra_assets", []):
                lines.append(f"- `{asset['dest']}` (from `{asset['src']}`)")
            lines.append(f"- `{b['client_dest'].format(client_dll=dll_name)}` (renamed from `{client_cfg['source_dll']}`)")
            for lib in b.get("client_libs", []):
                req = "" if lib.get("required", True) else " *(if present)*"
                lines.append(f"- `{lib['dest']}` (`{lib['src']}`){req}")
            bundle_name = "magnetar_ui_pc" if b["data_platform"] == "pc" else "magnetar_ui_android"
            lines.append(f"- `{b['data_prefix']}/Magnetar Data/...` (uses `{bundle_name}` renamed to `magnetar_ui`)")
            for addon_id in b.get("addons", []):
                addon = addons_by_id[addon_id]
                for entry in addon["files"].get(loader, []):
                    src_loader = entry.get("source_loader", loader)
                    note = f" *(uses {src_loader} build)*" if src_loader != loader else ""
                    lines.append(f"- `{entry['dest']}` ({addon['name']}){note}")
            for ext_id in b.get("external_addons", []):
                ext = ext_by_id[ext_id]
                spec = ext["assets"][loader]
                src_loader = spec.get("source_loader", loader)
                note = f" *(uses {src_loader} build)*" if src_loader != loader else ""
                lines.append(f"- `{spec['dest']}` ({ext['name']} from `{ext['github_repo']}`){note}")
        lines.append("")

    lines += [
        "## External Addon Versions",
        "",
        "External addons are downloaded from GitHub Releases during the build:",
        "",
    ]
    for ext in config.get("external_addons", []):
        lines.append(f"- **{ext['name']}**: https://github.com/{ext['github_repo']}/releases (`--simple-spawner-version latest` or specific tag such as `v4.2.1`)")
    lines.append("")

    BUNDLES_DOC_PATH.parent.mkdir(parents=True, exist_ok=True)
    BUNDLES_DOC_PATH.write_text("\n".join(lines), encoding="utf-8")
    log(f"Generated bundle documentation: {BUNDLES_DOC_PATH}")


def parse_args():
    parser = argparse.ArgumentParser(description="Build and package Magnetar Client release bundles.")
    parser.add_argument("--skip-build", action="store_true", help="Skip dotnet build steps and only repack.")
    parser.add_argument("--clean", action="store_true", help="Remove existing files in Builds/Outputs/ before packing.")
    parser.add_argument(
        "--simple-spawner-version",
        default=os.environ.get("SIMPLE_SPAWNER_VERSION", "latest"),
        help="Simple Spawner release tag (e.g. v4.2.1) or 'latest'.",
    )
    parser.add_argument("--write-docs", action="store_true", help="Regenerate docs/BUNDLES.md from Scripts/bundles.json.")
    return parser.parse_args()


def main():
    args = parse_args()
    config = load_config()
    version, game_version = get_magnetar_info()

    if args.write_docs:
        generate_bundles_doc(config, version)
        if not (args.clean or args.skip_build or len(sys.argv) > 2):
            return

    log("=====================================================")
    log(" Magnetar Client & Addons Build and Release Pipeline")
    log(f" Target Version:         {version}")
    log(f" Supported Game Version: {game_version}")
    log(f" Simple Spawner Version: {args.simple_spawner_version}")
    log(f" Output Directory:       {OUTPUTS_DIR}")
    log("=====================================================")

    if args.clean and OUTPUTS_DIR.exists():
        log("Cleaning Builds/Outputs/...")
        shutil.rmtree(OUTPUTS_DIR)
    OUTPUTS_DIR.mkdir(parents=True, exist_ok=True)

    # 1. Build Magnetar Client + Addons
    build_all_projects(config, skip_build=args.skip_build)

    # 2. Download external addons (Simple Spawner)
    external_versions: dict[str, str] = {}
    external_files: dict[str, dict[str, Path]] = {}
    for ext in config.get("external_addons", []):
        req_ver = args.simple_spawner_version if ext["id"] == "simple_spawner" else "latest"
        tag, files_map = resolve_external_addon_assets(ext, req_ver)
        external_versions[ext["id"]] = tag
        external_files[ext["id"]] = files_map

    # 3. Package all bundles
    artifacts_meta = []
    for bundle in config["bundles"]:
        out_path = package_bundle(bundle, config, version, external_files)
        artifacts_meta.append({
            "id": bundle["id"],
            "label": bundle["label"],
            "filename": out_path.name,
            "size_bytes": out_path.stat().st_size,
            "sha256": sha256(out_path),
            "include_in_table": bool(bundle.get("include_in_table", True)),
        })

    # 4. Copy XML doc
    xml_path = copy_client_xml(config)
    artifacts_meta.append({
        "id": "xml",
        "label": "XML Docs",
        "filename": xml_path.name,
        "size_bytes": xml_path.stat().st_size,
        "sha256": sha256(xml_path),
        "include_in_table": False,
    })

    # 5. Write build manifest for release.py & CI
    manifest = {
        "version": version,
        "game_version": game_version,
        "external_addons": external_versions,
        "artifacts": artifacts_meta,
    }
    MANIFEST_PATH.write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    log(f"Wrote build manifest: {MANIFEST_PATH}")

    log("=====================================================")
    log(" Build and Packaging Completed Successfully!")
    for item in artifacts_meta:
        size_mb = item["size_bytes"] / (1024 * 1024)
        log(f"  * {item['filename']:44} ({size_mb:.2f} MB)")
    log("=====================================================")


if __name__ == "__main__":
    try:
        main()
    except Exception as e:
        log_err(f"Pipeline failed: {e}")
        import traceback
        traceback.print_exc()
        sys.exit(1)
