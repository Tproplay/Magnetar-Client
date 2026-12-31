using System;
using System.IO;
using UnityEngine;
using static Magnetar_Client.Utils.Magnetar_Logger;

#if MELONLOADER
using MelonLoader.Utils;
#elif BEPINEX
using BepInEx;
#endif

namespace Magnetar_Client.Api;

/// <summary>
/// Contains consistent paths for all mod loaders
/// </summary>
public static class PathsManager
{

    #region Mods / Plugin Directory 
    static string _cachedModsDir;
    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins
    /// </remarks>
    public static string ModsDir
    {
        get
        {
            if (!string.IsNullOrEmpty(_cachedModsDir) && Directory.Exists(_cachedModsDir))
            {
                return _cachedModsDir;
            }

            string targetDir = null;

#if ANDROID
            string mobilePlugins = "/storage/emulated/0/PVZRH_Launcher/com.LanPiaoPiao.PlantsVsZombiesRH/BepInEx/plugins";

            try
            {
                if (Directory.Exists("/storage/emulated/0/PVZRH_Launcher/com.LanPiaoPiao.PlantsVsZombiesRH/BepInEx"))
                {
                    targetDir = mobilePlugins;
                }
            }
            catch { }

            if (string.IsNullOrEmpty(targetDir))
            {
                try
                {
                    if (!string.IsNullOrEmpty(Paths.PluginPath)) targetDir = Paths.PluginPath;
                }
                catch { }
            }

            if (string.IsNullOrEmpty(targetDir))
            {
                targetDir = Path.Combine(Application.persistentDataPath, "Magnetar", "Plugins");
            }
#elif MELONLOADER
            targetDir = MelonEnvironment.ModsDirectory;
#elif BEPINEX
            targetDir = Paths.PluginPath;
#else
            targetDir = Path.Combine(Application.persistentDataPath, "Magnetar", "Plugins");
#endif

            try
            {
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                _cachedModsDir = targetDir;
            }
            catch
            {
                _cachedModsDir = ConfigDir;
                return _cachedModsDir;
            }

            return targetDir;
        }
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data
    /// </remarks>
    public static string DataDir => GetSafeDataDir();
    static string GetSafeDataDir()
    {
        var path = Path.Combine(ModsDir, "Magnetar Data");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    #endregion

    #region UserData / Config
    private static string _cachedConfigDir;

    /// <summary>
    /// Melonloader:
    /// Game Folder / UserData
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / config
    /// </remarks>
    public static string ConfigDir
    {
        get
        {
            if (!string.IsNullOrEmpty(_cachedConfigDir) && Directory.Exists(_cachedConfigDir))
            {
                return _cachedConfigDir;
            }

            string targetDir = null;

#if ANDROID
            // 1. Mobile BepInEx path
            string mobileBepInExConfig = "/storage/emulated/0/PVZRH_Launcher/com.LanPiaoPiao.PlantsVsZombiesRH/BepInEx/config";

            try
            {
                if (Directory.Exists("/storage/emulated/0/PVZRH_Launcher/com.LanPiaoPiao.PlantsVsZombiesRH/BepInEx"))
                {
                    targetDir = mobileBepInExConfig;
                }
            }
            catch { }

            // 2. Fallback to BepInEx Paths.ConfigPath if available
            if (string.IsNullOrEmpty(targetDir))
            {
                try
                {
#if BEPINEX
                    if (!string.IsNullOrEmpty(Paths.ConfigPath))
                    {
                        targetDir = Paths.ConfigPath;
                    }
#endif
                }
                catch { }
            }

            // 3. Fallback to internal app sandbox storage
            if (string.IsNullOrEmpty(targetDir))
            {
                targetDir = Path.Combine(Application.persistentDataPath, "Magnetar", "Config");
            }
#elif MELONLOADER
            targetDir = MelonEnvironment.UserDataDirectory;
#elif BEPINEX
            targetDir = Paths.ConfigPath;
#endif

            try
            {
                if (!Directory.Exists(targetDir))
                {
                    Directory.CreateDirectory(targetDir);
                }
                _cachedConfigDir = targetDir;
            }
            catch (Exception ex)
            {
                AutoSaveLogger.Error($"[ProfileManager] Failed to create config path '{targetDir}': {ex.Message}");
                _cachedConfigDir = Application.persistentDataPath;
                return _cachedConfigDir;
            }

            return targetDir;
        }
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / UserData / Magnetar Profiles
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / config / Magnetar Profiles
    /// </remarks>
    public static string ProfilesDir => GetProfilesDir();
    static string GetProfilesDir()
    {
        var path = Path.Combine(ConfigDir, "Magnetar Profiles");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Gets the path to the save file of the profile.
    /// </summary>
    public static string GetProfilePath(string profileName)
    {
        string safeName = string.Join("_", profileName.Split(Path.GetInvalidFileNameChars()));
        return Path.Combine(ProfilesDir, $"Magnetar_{safeName}.json");
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / UserData / Custom_Setups.json
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / config / Custom_Setups.json
    /// </remarks>
    public static string SavedSetupPlantPath => Path.Combine(ConfigDir, "Custom_Setups.json");

    /// <summary>
    /// Melonloader:
    /// Game Folder / UserData / Custom_Zombie_Setups.json
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / config / Custom_Zombie_Setups.json
    /// </remarks>
    public static string SavedSetupZombiePath => Path.Combine(ConfigDir, "Custom_Zombie_Setups.json");

    /// <summary>
    /// Melonloader:
    /// Game Folder / UserData / Chest_Presets
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / config / Chest_Presets
    /// </remarks>
    public static string ChestPresetsDir => GetChestPresetsDir();
    private static string GetChestPresetsDir()
    {
        string path = Path.Combine(ConfigDir, "Chest Presets");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    #endregion

    #region Magnetar Data

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Addons
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Addons
    /// </remarks>
    public static string AddonsDir => GetAddonsDir();
    static string GetAddonsDir()
    {
        var path = Path.Combine(DataDir, "Addons");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Magnetar Translation
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Magnetar Translation
    /// </remarks>
    public static string TranslationRootDir => GetSafeTranslationRootDir();

    static string GetSafeTranslationRootDir()
    {
        var path = Path.Combine(DataDir, "Magnetar Translation");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Magnetar Translation / targetLanguage
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Magnetar Translation / targetLanguage
    /// </remarks>
    public static string GetLanguageDir(string targetLanguage) => Path.Combine(TranslationRootDir, targetLanguage);

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Resources
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Resources
    /// </remarks>
    public static string ResouceDataDir => GetSafeResouceDataDir();
    static string GetSafeResouceDataDir()
    {
        var path = Path.Combine(DataDir, "Resources");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / TextureData.json
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / TextureData.json
    /// </remarks>
    public static string TextureDataPath => GetSafeTexturePath();
    static string GetSafeTexturePath()
    {
        if (!Directory.Exists(DataDir)) Directory.CreateDirectory(DataDir);
        return Path.Combine(DataDir, "TextureData.json");
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Themes
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Themes
    /// </remarks>
    public static string ThemesDir => GetSafeThemesDir();
    static string GetSafeThemesDir()
    {
        var path = Path.Combine(ModsDir, "Magnetar Data", "Themes");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Resources / magnetar_ui
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Resources / magnetar_ui
    /// </remarks>
    public static string MagnetarUIABPath => Path.Combine(ResouceDataDir, "magnetar_ui");

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / FxData.json
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / FxData.json
    /// </remarks>
    public static string FXDataPath => Path.Combine(DataDir, "FxData.json");

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Debug Mode
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Debug Mode
    /// </remarks>
    public static string DebugModeDir => GetDebugModeDir();

    private static string GetDebugModeDir()
    {
        var path = Path.Combine(DataDir, "Debug Mode");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Resources / Magnetar_logo.png
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Resources / Magnetar_logo.png
    /// </remarks>
    public static string MagnetarLogoPath => Path.Combine(ResouceDataDir, "Magnetar_logo.png");

    /// <summary>
    /// Melonloader:
    /// Game Folder / Mods / Magnetar Data / Resources / Sprites
    /// </summary>
    /// <remarks>
    /// BepInEx:
    /// Game Folder / BepInEx / plugins / Magnetar Data / Resources / Sprites
    /// </remarks>
    public static string ResourceSpriteDir => GetResourceSpriteDir();

    private static string GetResourceSpriteDir()
    {
        var path = Path.Combine(ResouceDataDir, "Sprites");
        if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        return path;
    }

    #endregion

}
