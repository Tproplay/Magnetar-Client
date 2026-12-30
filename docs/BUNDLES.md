# Release Bundles Specification

> Auto-generated from [`Scripts/bundles.json`](../Scripts/bundles.json) via `python Scripts/build_and_pack.py --write-docs`. Do not edit manually.

## Client Build Configurations & Naming

- **Packaged Client DLL Format:** `MagnetarClient-{version}-{platform}.dll`
- **XML Documentation Output:** `Magnetar.Client.xml` (GitHub Release only)

| Loader | `.csproj` Configuration | Example DLL Name |
| :--- | :--- | :--- |
| **melonloader** | `Release_Melon` | `MagnetarClient-4.2.1-Melonloader.dll` |
| **bepinex** | `Release_bepinex` | `MagnetarClient-4.2.1-Bepinex.dll` |
| **android** | `Release_android` | `MagnetarClient-4.2.1-Android.dll` |

## Bundle Matrix

| Bundle | File Pattern | Platform / Extension | Included Addons |
| :--- | :--- | :--- | :--- |
| **PC MelonLoader** | `MagnetarClient-{version}-Melonloader.zip` | Melonloader (`.zip`) | None (Client only) |
| **PC MelonLoader (Full)** | `MagnetarClient-{version}-Melonloader-FULL.zip` | Melonloader (`.zip`) | Audio Addon, Advanced Difficulty, Simple Spawner |
| **PC BepInEx** | `MagnetarClient-{version}-Bepinex.zip` | Bepinex (`.zip`) | None (Client only) |
| **PC BepInEx (Full)** | `MagnetarClient-{version}-Bepinex-FULL.zip` | Bepinex (`.zip`) | Audio Addon, Advanced Difficulty, Simple Spawner |
| **Android** | `MagnetarClient-{version}-Android.rhp` | Android (`.rhp`) | None (Client only) |
| **Android (Full)** | `MagnetarClient-{version}-Android-FULL.rhp` | Android (`.rhp`) | Audio Addon, Advanced Difficulty, Simple Spawner |
| **Addons Bundle** | `MagnetarClient-{version}-Addons.zip` | MelonLoader + BepInEx (`.zip`) | Audio Addon, Advanced Difficulty, Simple Spawner |

## Detailed Bundle Contents

### PC MelonLoader (`MagnetarClient-{version}-Melonloader.zip`)

- `How to install.txt` (from `Builds/Assets/Melonloader/How to install.txt`)
- `Mods/MagnetarClient-{version}-Melonloader.dll` (renamed from `Magnetar Client.dll`)
- `UserLibs/DiscordRPC.dll` (`DiscordRPC.dll`)
- `UserLibs/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `Mods/Magnetar Data/...` (uses `magnetar_ui_pc` renamed to `magnetar_ui`)

### PC MelonLoader (Full) (`MagnetarClient-{version}-Melonloader-FULL.zip`)

- `How to install.txt` (from `Builds/Assets/Melonloader/How to install.txt`)
- `Mods/MagnetarClient-{version}-Melonloader.dll` (renamed from `Magnetar Client.dll`)
- `UserLibs/DiscordRPC.dll` (`DiscordRPC.dll`)
- `UserLibs/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `Mods/Magnetar Data/...` (uses `magnetar_ui_pc` renamed to `magnetar_ui`)
- `Mods/Magnetar Data/Addons/AudioAddon.dll` (Audio Addon)
- `Mods/AudioImportLib.dll` (Audio Addon)
- `Mods/Magnetar Data/Addons/AdvancedDifficulty.dll` (Advanced Difficulty)
- `Mods/{asset_name}` (Simple Spawner from `Tproplay/Simple-Spawner`)

### PC BepInEx (`MagnetarClient-{version}-Bepinex.zip`)

- `How to install.txt` (from `Builds/Assets/Bepinex/How to install.txt`)
- `BepInEx/plugins/MagnetarClient-{version}-Bepinex.dll` (renamed from `Magnetar Client.dll`)
- `BepInEx/plugins/DiscordRPC.dll` (`DiscordRPC.dll`)
- `BepInEx/core/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `BepInEx/plugins/Magnetar Data/...` (uses `magnetar_ui_pc` renamed to `magnetar_ui`)

### PC BepInEx (Full) (`MagnetarClient-{version}-Bepinex-FULL.zip`)

- `How to install.txt` (from `Builds/Assets/Bepinex/How to install.txt`)
- `BepInEx/plugins/MagnetarClient-{version}-Bepinex.dll` (renamed from `Magnetar Client.dll`)
- `BepInEx/plugins/DiscordRPC.dll` (`DiscordRPC.dll`)
- `BepInEx/core/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `BepInEx/plugins/Magnetar Data/...` (uses `magnetar_ui_pc` renamed to `magnetar_ui`)
- `BepInEx/plugins/Magnetar Data/Addons/AudioAddon.dll` (Audio Addon)
- `BepInEx/plugins/SherkeyXD.BepInEx-Sounds-Loader.dll` (Audio Addon)
- `BepInEx/plugins/Magnetar Data/Addons/AdvancedDifficulty.dll` (Advanced Difficulty)
- `BepInEx/plugins/{asset_name}` (Simple Spawner from `Tproplay/Simple-Spawner`)

### Android (`MagnetarClient-{version}-Android.rhp`)

- `icon.png` (from `Builds/Assets/Android/icon.png`)
- `modpack.json` (from `Builds/Assets/Android/modpack.json`)
- `plugins/MagnetarClient-{version}-Android.dll` (renamed from `Magnetar Client.dll`)
- `core/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `plugins/Magnetar Data/...` (uses `magnetar_ui_android` renamed to `magnetar_ui`)

### Android (Full) (`MagnetarClient-{version}-Android-FULL.rhp`)

- `icon.png` (from `Builds/Assets/Android/icon.png`)
- `modpack.json` (from `Builds/Assets/Android/modpack.json`)
- `plugins/MagnetarClient-{version}-Android.dll` (renamed from `Magnetar Client.dll`)
- `core/Newtonsoft.Json.dll` (`Newtonsoft.Json.dll`) *(if present)*
- `plugins/Magnetar Data/...` (uses `magnetar_ui_android` renamed to `magnetar_ui`)
- `plugins/Magnetar Data/Addons/AudioAddon.dll` (Audio Addon) *(uses bepinex build)*
- `plugins/SherkeyXD.BepInEx-Sounds-Loader.dll` (Audio Addon) *(uses bepinex build)*
- `plugins/Magnetar Data/Addons/AdvancedDifficulty.dll` (Advanced Difficulty) *(uses bepinex build)*
- `plugins/{asset_name}` (Simple Spawner from `Tproplay/Simple-Spawner`) *(uses bepinex build)*

### Addons Bundle (`MagnetarClient-{version}-Addons.zip`)

Standalone addon archive containing both **MelonLoader** and **BepInEx** builds:

- `Audio Addon/Melonloader/Addons/AudioAddon.dll` (Audio Addon, melonloader)
- `Audio Addon/Melonloader/Mods/AudioImportLib.dll` (Audio Addon, melonloader)
- `Audio Addon/BepInEx/Addons/AudioAddon.dll` (Audio Addon, bepinex)
- `Audio Addon/BepInEx/plugins/SherkeyXD.BepInEx-Sounds-Loader.dll` (Audio Addon, bepinex)
- `Advanced Difficulty/Melonloader/Addons/AdvancedDifficulty.dll` (Advanced Difficulty, melonloader)
- `Advanced Difficulty/BepInEx/Addons/AdvancedDifficulty.dll` (Advanced Difficulty, bepinex)
- `Simple Spawner/Melonloader/Mods/{asset_name}` (Simple Spawner from `Tproplay/Simple-Spawner`, melonloader)
- `Simple Spawner/BepInEx/plugins/{asset_name}` (Simple Spawner from `Tproplay/Simple-Spawner`, bepinex)

## External Addon Versions

External addons are downloaded from GitHub Releases during the build:

- **Simple Spawner**: https://github.com/Tproplay/Simple-Spawner/releases (`--simple-spawner-version latest` or specific tag such as `v4.2.1`)
