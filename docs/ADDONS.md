# 🧩 Magnetar Client — Addons

Magnetar Client features an extensible **addon framework** that allows additional modules to hook into the client and game at runtime. Official addons are distributed alongside Magnetar Client releases and install seamlessly into the same mod directory.

> All addons require **Magnetar Client** to be installed first. See the [Installation Guide](INSTALLATION.md).

---

## 📦 Addon Distribution

Addons are distributed in two ways (see [Bundles Reference](BUNDLES.md) for the exact file list):

| Method | Description |
| :--- | :--- |
| **`-FULL.zip` / `-FULL.rhp` releases** | Pre-bundled with the main client. Recommended for most users. Includes **Audio Addon**, **Advanced Difficulty**, and **Simple Spawner** across PC (MelonLoader/BepInEx) and Android. |
| **`-Addons.zip` release** | Standalone archive containing **Audio Addon**, **Advanced Difficulty**, and **Simple Spawner** for both MelonLoader and BepInEx. |

---

## 1. 🎵 Audio Addon

Dynamic in-game soundtrack and SFX replacement for Plants vs. Zombies Fusion.

### What it does

Replaces and customizes default game music and sound effects at runtime using dynamically downloaded audio bundles. No manual audio file management is needed — the addon handles streaming and caching automatically.

| Feature | Description |
| :--- | :--- |
| **Custom Soundtrack** | Replaces default game music with curated custom tracks |
| **SFX Replacement** | Swaps in themed sound effects |
| **Dynamic Download** | Audio assets are fetched and cached at runtime — no manual downloads needed |
| **MelonLoader & BepInEx** | Supported on both PC mod loaders |
| **Android** | Supported via BepInEx on the PVZRH Android Launcher |

### Installation

Audio Addon is included in all **FULL** release packages. For manual installation from `MagnetarClient-{version}-Addons.zip`, navigate into the `Audio Addon/` folder:

**MelonLoader (`Audio Addon/Melonloader/`):**
1. Copy `Mods/AudioImportLib.dll` → `[Game Folder]/Mods/`
2. Copy `Addons/AudioAddon.dll` → `[Game Folder]/Mods/Magnetar Data/Addons/`

**BepInEx (`Audio Addon/BepInEx/`):**
1. Copy `plugins/SherkeyXD.BepInEx-Sounds-Loader.dll` → `[Game Folder]/BepInEx/plugins/`
2. Copy `Addons/AudioAddon.dll` → `[Game Folder]/BepInEx/plugins/Magnetar Data/Addons/`

> **Audio files not downloading?** See [FAQ — Manual Audio Download](FAQ.md#2-audio-addon-is-showing-an-error-or-fails-to-download-the-soundtrack-automatically-where-can-i-download-audio-files-manually).

---

## 2. 🔥 Advanced Difficulty

Customize game difficulty limits and register custom difficulty presets directly inside Magnetar Client.

### What it does

Accessible under the **Addon** category as **Advanced Difficulties** (see [Advanced Difficulty Reference](Magnetar%20Client/Modules/Addons/Advanced%20Difficulty.md)):

| Feature | Description |
| :--- | :--- |
| **Difficulty Unlock** | Raise `Max Game Difficulty` and allow changing difficulty in skin levels |
| **Custom Difficulty Presets** | Configure Difficulty 6 (or custom levels) with custom names and multipliers |
| **Fine-Grained Tuning** | Adjust zombie speed, damage reduction, spawn multiplier, insta-kill threshold (and armor ignore), wave timing, Odyssey health multiplier, conveyor interval, and hypnosis resistance |

### Installation

Advanced Difficulty is included in all **FULL** release packages. For manual installation from `MagnetarClient-{version}-Addons.zip`, navigate into the `Advanced Difficulty/` folder:

**MelonLoader (`Advanced Difficulty/Melonloader/`):**
1. Copy `Addons/AdvancedDifficulty.dll` → `[Game Folder]/Mods/Magnetar Data/Addons/`

**BepInEx (`Advanced Difficulty/BepInEx/`):**
1. Copy `Addons/AdvancedDifficulty.dll` → `[Game Folder]/BepInEx/plugins/Magnetar Data/Addons/`

---

## 3. 🌱 Simple Spawner

A standalone utility mod developed as a separate project at [**github.com/Tproplay/Simple-Spawner**](https://github.com/Tproplay/Simple-Spawner).

### What it does

| Feature | Description |
| :--- | :--- |
| **Plant & Zombie Spawning** | Spawn any plant or zombie directly onto the lawn at custom coordinates |
| **Wave Control** | Manipulate wave spawns and timing |
| **Fusion Testing** | Test fusion interactions and design custom challenges |
| **Custom Challenges** | Build and replay custom lawn scenarios |

### Installation

Simple Spawner is included in all **FULL** release packages (PC & Android). For manual installation from `MagnetarClient-{version}-Addons.zip`, navigate into the `Simple Spawner/` folder:

- **MelonLoader:** Copy `Simple Spawner/Melonloader/Mods/SimpleSpawner-{ss_version}-Melonloader.dll` → `[Game Folder]/Mods/`
- **BepInEx:** Copy `Simple Spawner/BepInEx/plugins/SimpleSpawner-{ss_version}-Bepinex.dll` → `[Game Folder]/BepInEx/plugins/`

> Simple Spawner has its own repository and release cycle at [github.com/Tproplay/Simple-Spawner](https://github.com/Tproplay/Simple-Spawner).

---

## Directory Structure Reference

After installing a **FULL** package the addon files land here:

**MelonLoader:**
```text
[Game Directory]/
├── Mods/
│   ├── Magnetar Data/
│   │   └── Addons/
│   │       ├── AdvancedDifficulty.dll
│   │       └── AudioAddon.dll
│   ├── AudioImportLib.dll
│   └── SimpleSpawner-{ss_version}-Melonloader.dll
└── UserLibs/
    ├── DiscordRPC.dll
    └── Newtonsoft.Json.dll
```

**BepInEx:**
```text
[Game Directory]/
├── BepInEx/
│   ├── core/
│   │   └── Newtonsoft.Json.dll
│   └── plugins/
│       ├── Magnetar Data/
│       │   └── Addons/
│       │       ├── AdvancedDifficulty.dll
│       │       └── AudioAddon.dll
│       ├── DiscordRPC.dll
│       ├── SherkeyXD.BepInEx-Sounds-Loader.dll
│       └── SimpleSpawner-{ss_version}-Bepinex.dll
```

**Android (`.rhp`):**
```text
plugins/
├── Magnetar Data/
│   └── Addons/
│       ├── AdvancedDifficulty.dll
│       └── AudioAddon.dll
├── SherkeyXD.BepInEx-Sounds-Loader.dll
└── SimpleSpawner-{ss_version}-Bepinex.dll
core/
└── Newtonsoft.Json.dll
```

---

## ❓ More Help

- [Installation Guide](INSTALLATION.md) — Full step-by-step setup for all platforms.
- [Bundles Reference](BUNDLES.md) — Auto-generated matrix of every release bundle and file.
- [FAQ](FAQ.md) — Common questions, game version compatibility, and troubleshooting.
- [Audio Addon Source](../Addons/Audio%20Addon/README.md) — Source and build instructions.
