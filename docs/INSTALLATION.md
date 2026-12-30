# Magnetar Client & Addons — Installation Guide

This guide covers how to install **Magnetar Client**, **FULL release packages**, and standalone **Addons** for Plants vs. Zombies Fusion across **MelonLoader**, **BepInEx**, and **Android**.

For the exact per-bundle file list, see [BUNDLES.md](BUNDLES.md).

---

## 📦 Release Packages Overview

When downloading releases from [Releases](https://github.com/Tproplay/Magnetar-Client/releases), you will find the following packages:

| Package | Description | Recommended For |
|---|---|---|
| **`MagnetarClient-{version}-Melonloader.zip`** | Base Magnetar Client for MelonLoader (PC). | Users who only want the core client. |
| **`MagnetarClient-{version}-Melonloader-FULL.zip`** | **All-in-One Pack**: Magnetar Client + Audio Addon + Advanced Difficulty + Simple Spawner. | Most MelonLoader users. |
| **`MagnetarClient-{version}-Bepinex.zip`** | Base Magnetar Client for BepInEx (PC). | Users who only want the core client. |
| **`MagnetarClient-{version}-Bepinex-FULL.zip`** | **All-in-One Pack**: Magnetar Client + Audio Addon + Advanced Difficulty + Simple Spawner. | Most BepInEx users. |
| **`MagnetarClient-{version}-Android.rhp`** | Base Magnetar Client for Android (PVZRH Launcher). | Android users wanting only the core client. |
| **`MagnetarClient-{version}-Android-FULL.rhp`** | **All-in-One Pack**: Magnetar Client + Audio Addon + Advanced Difficulty + Simple Spawner. | Android users wanting all addons. |
| **`MagnetarClient-{version}-Addons.zip`** | Standalone archive containing **Audio Addon**, **Advanced Difficulty**, and **Simple Spawner** (MelonLoader & BepInEx). | Adding or updating individual addons. |

---

## 🍉 MelonLoader Installation (PC)

> **Prerequisite:** Ensure you have [MelonLoader](https://melonwiki.xyz/) installed on your game.

### Option A: Installing the FULL Pack (Recommended)
1. Download `MagnetarClient-{version}-Melonloader-FULL.zip`.
2. Extract the archive into your root game directory (`[Your Game Folder]\`):
   - `Mods` folder contents merge into `[Game Folder]\Mods` (includes Magnetar Client, Magnetar Data, Audio Addon, Advanced Difficulty, AudioImportLib, and Simple Spawner).
   - `UserLibs` folder contents merge into `[Game Folder]\UserLibs` (includes DiscordRPC and Newtonsoft.Json).
3. Launch `PlantsVsZombiesRH.exe`.

### Option B: Installing the Base Client Only
1. Download `MagnetarClient-{version}-Melonloader.zip`.
2. Extract the archive into your root game directory:
   - `Mods` folder contents merge into `[Game Folder]\Mods`.
   - `UserLibs` folder contents merge into `[Game Folder]\UserLibs`.
3. Launch `PlantsVsZombiesRH.exe`.

> **Note:** If you are running the multi-language version of the game, remove `Blooms_QOL.dll` from `Mods\` if present to avoid conflicts.

#### MelonLoader Directory Structure
```text
[Game Directory]/
├── MelonLoader/
├── Mods/
│   ├── Magnetar Data/
│   │   ├── Addons/
│   │   │   ├── AdvancedDifficulty.dll        <-- (Included in FULL pack)
│   │   │   └── AudioAddon.dll                <-- (Included in FULL pack)
│   │   ├── Magnetar Translation/
│   │   ├── Resources/
│   │   └── Themes/
│   ├── AudioImportLib.dll                    <-- (Included in FULL pack)
│   ├── MagnetarClient-{version}-Melonloader.dll
│   └── SimpleSpawner-{ss_version}-Melonloader.dll <-- (Included in FULL pack)
├── UserLibs/
│   ├── DiscordRPC.dll
│   └── Newtonsoft.Json.dll
├── PlantsVsZombiesRH.exe
└── version.dll
```

---

## ⚡ BepInEx Installation (PC)

> **Prerequisite:** Ensure you have [BepInEx](https://docs.bepinex.dev/articles/user_guide/installation/index.html) (IL2CPP) installed on your game.

### Option A: Installing the FULL Pack (Recommended)
1. Download `MagnetarClient-{version}-Bepinex-FULL.zip`.
2. Extract the archive into your root game directory (`[Your Game Folder]\`):
   - `BepInEx\plugins` contents merge into `[Game Folder]\BepInEx\plugins`.
   - `BepInEx\core` contents merge into `[Game Folder]\BepInEx\core` (includes Newtonsoft.Json).
3. Launch `PlantsVsZombiesRH.exe`.

### Option B: Installing the Base Client Only
1. Download `MagnetarClient-{version}-Bepinex.zip`.
2. Extract the archive into your root game directory:
   - `BepInEx\plugins` contents merge into `[Game Folder]\BepInEx\plugins`.
   - `BepInEx\core` contents merge into `[Game Folder]\BepInEx\core`.
3. Launch `PlantsVsZombiesRH.exe`.

#### BepInEx Directory Structure
```text
[Game Directory]/
├── BepInEx/
│   ├── core/
│   │   └── Newtonsoft.Json.dll
│   └── plugins/
│       ├── Magnetar Data/
│       │   ├── Addons/
│       │   │   ├── AdvancedDifficulty.dll    <-- (Included in FULL pack)
│       │   │   └── AudioAddon.dll            <-- (Included in FULL pack)
│       │   ├── Magnetar Translation/
│       │   ├── Resources/
│       │   └── Themes/
│       ├── DiscordRPC.dll
│       ├── MagnetarClient-{version}-Bepinex.dll
│       ├── SherkeyXD.BepInEx-Sounds-Loader.dll <-- (Included in FULL pack)
│       └── SimpleSpawner-{ss_version}-Bepinex.dll <-- (Included in FULL pack)
├── PlantsVsZombiesRH.exe
└── winhttp.dll
```

---

## 📱 Android Installation (PVZRH Launcher)

1. Download and install the [latest PVZRH Android Launcher](https://github.com/ModPVZRH/PVZRH.Android.Launcher/releases).
2. Open the launcher once to create default directories, then close it.
3. Download `MagnetarClient-{version}-Android-FULL.rhp` (or `MagnetarClient-{version}-Android.rhp`).
4. Re-open the PVZRH Launcher.
5. Tap the **Modpacks** tab (the 2nd icon at the bottom of the screen).
6. Tap the **Curled Page icon** in the top-right corner.
7. Select the downloaded `.rhp` file to import it.

#### Android Package Structure
```text
plugins/
├── Magnetar Data/
│   ├── Addons/
│   │   ├── AdvancedDifficulty.dll            <-- (Included in FULL pack)
│   │   └── AudioAddon.dll                    <-- (Included in FULL pack)
│   ├── Magnetar Translation/
│   ├── Resources/
│   └── Themes/
├── MagnetarClient-{version}-Android.dll
├── SherkeyXD.BepInEx-Sounds-Loader.dll       <-- (Included in FULL pack)
└── SimpleSpawner-{ss_version}-Bepinex.dll    <-- (Included in FULL pack)
core/
└── Newtonsoft.Json.dll
icon.png
modpack.json
```

---

## 🧩 Addons Installation Guide

If you downloaded `MagnetarClient-{version}-Addons.zip`, extract it to access the individual addon folders:

### 1. 🎵 Audio Addon

Audio Addon replaces and customizes game music and sound effects on the fly. Audio bundles and sound packs are downloaded dynamically by the mod at runtime.

Located inside `Audio Addon/` in `MagnetarClient-{version}-Addons.zip`:

* **For MelonLoader (`Audio Addon/Melonloader/`):**
  1. Copy `Mods/AudioImportLib.dll` into `[Game Folder]/Mods/`.
  2. Copy `Addons/AudioAddon.dll` into `[Game Folder]/Mods/Magnetar Data/Addons/`.

* **For BepInEx (`Audio Addon/BepInEx/`):**
  1. Copy `plugins/SherkeyXD.BepInEx-Sounds-Loader.dll` into `[Game Folder]/BepInEx/plugins/`.
  2. Copy `Addons/AudioAddon.dll` into `[Game Folder]/BepInEx/plugins/Magnetar Data/Addons/`.

---

### 2. 🔥 Advanced Difficulty

Allows modifying max game difficulty limits and configuring custom difficulty presets (zombie speed, spawn multiplier, wave intervals, insta-kill thresholds, hypnosis resistance, and more).

Located inside `Advanced Difficulty/` in `MagnetarClient-{version}-Addons.zip`:

* **For MelonLoader (`Advanced Difficulty/Melonloader/`):**
  1. Copy `Addons/AdvancedDifficulty.dll` into `[Game Folder]/Mods/Magnetar Data/Addons/`.

* **For BepInEx (`Advanced Difficulty/BepInEx/`):**
  1. Copy `Addons/AdvancedDifficulty.dll` into `[Game Folder]/BepInEx/plugins/Magnetar Data/Addons/`.

---

### 3. 🌱 Simple Spawner

A standalone plant and zombie spawner, wave modifier, and custom testing companion developed at [**https://github.com/Tproplay/Simple-Spawner**](https://github.com/Tproplay/Simple-Spawner).

Located inside `Simple Spawner/` in `MagnetarClient-{version}-Addons.zip`:

* **MelonLoader:** Copy `Simple Spawner/Melonloader/Mods/SimpleSpawner-{ss_version}-Melonloader.dll` into `[Game Folder]/Mods/`.
* **BepInEx:** Copy `Simple Spawner/BepInEx/plugins/SimpleSpawner-{ss_version}-Bepinex.dll` into `[Game Folder]/BepInEx/plugins/`.

*(Simple Spawner is already included in all `FULL` releases.)*

---

## ❓ Frequently Asked Questions

For the complete list of questions, compatibility details, and troubleshooting, visit the **[FAQ Guide](FAQ.md)**.

* **Game compatibility:** All supported game versions are listed on the [GitHub Releases](https://github.com/Tproplay/Magnetar-Client/releases) page of the specific version. Ensure your game version matches the release.
* **Manual audio downloads:** If Audio Addon fails to download soundtracks automatically, see the [Audio Addon Manual Download Guide in FAQ.md](FAQ.md#2-audio-addon-is-showing-an-error-or-fails-to-download-the-soundtrack-automatically-where-can-i-download-audio-files-manually).
