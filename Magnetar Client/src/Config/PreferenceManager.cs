using System;
using Magnetar_Client.Api;
using Magnetar_Client.Utils;
using static Magnetar_Client.Utils.Magnetar_Logger;
using UnityEngine;


#if MELONLOADER
using MelonLoader;
#elif BEPINEX
using BepInEx.Configuration;
using System.IO;
#endif

namespace Magnetar_Client;

/// <summary>
/// Allows adding prefrences entries supported by both mod loaders.
/// </summary>
public static class PreferenceManager
{
    public interface IPreferenceEntry<T>
    {
        string Key { get; }
        T Value { get; set; }
        void Save();
    }

#if MELONLOADER
    public static MelonPreferences_Category MagnetarCategory { get; private set; }

    private class MelonEntryWrapper<T> : IPreferenceEntry<T>
    {
        private readonly MelonPreferences_Entry<T> _entry;
        public string Key => _entry.Identifier;
        public T Value
        {
            get => _entry.Value;
            set => _entry.Value = value;
        }

        public MelonEntryWrapper(MelonPreferences_Entry<T> entry) => _entry = entry;
        public void Save() => MagnetarCategory?.SaveToFile();
    }
#elif BEPINEX
    public static ConfigFile BepInExConfig;

    private class BepInExEntryWrapper<T> : IPreferenceEntry<T>
    {
        private readonly ConfigEntry<T> _entry;
        public string Key => _entry.Definition.Key;
        public T Value
        {
            get => _entry.Value;
            set => _entry.Value = value;
        }

        public BepInExEntryWrapper(ConfigEntry<T> entry) => _entry = entry;
        public void Save() => BepInExConfig?.Save();
    }
#endif

    public static IPreferenceEntry<bool> ShowFloatingIconEntry { get; private set; }
    public static IPreferenceEntry<bool> ShowMobileButtonsEntry { get; private set; }
    public static IPreferenceEntry<string> CurrentProfileEntry { get; private set; }
    public static IPreferenceEntry<string> LanguageEntry { get; private set; }
    public static IPreferenceEntry<KeyCode> ModMenuKeyEntry { get; private set; }
    public static IPreferenceEntry<bool> ShowHiddenModulesEntry { get; private set; }

    /// <summary>
    /// API to create new preference entries at runtime.
    /// </summary>
    public static IPreferenceEntry<T> CreateEntry<T>(string category, string key, T defaultValue, string displayName = null, string description = null)
    {
#if MELONLOADER
        MagnetarCategory ??= MelonPreferences.CreateCategory("Magnetar Client", "Magnetar Client");

        var melonEntry = MagnetarCategory.CreateEntry(key, defaultValue, displayName ?? key, description);
        return new MelonEntryWrapper<T>(melonEntry);
#elif BEPINEX
        if (BepInExConfig == null)
        {
            string configDir = PathsManager.ConfigDir;
            if (!Directory.Exists(configDir)) Directory.CreateDirectory(configDir);
            string configFilePath = Path.Combine(configDir, "Magnetar_Client.cfg");
            BepInExConfig = new ConfigFile(configFilePath, true);
        }

        var bepEntry = BepInExConfig.Bind(category ?? "General", key, defaultValue, description ?? displayName ?? key);
        return new BepInExEntryWrapper<T>(bepEntry);
#else
        return null;
#endif
    }

    internal static void InitializePreferences()
    {
        try
        {
            // Creating Category

#if MELONLOADER
            MagnetarCategory = MelonPreferences.CreateCategory("Magnetar Client", "Magnetar Client");
#elif BEPINEX
            string configDir = PathsManager.ConfigDir;
            if (!Directory.Exists(configDir)) Directory.CreateDirectory(configDir);
            string configFilePath = Path.Combine(configDir, "Magnetar_Client.cfg");
            BepInExConfig = new ConfigFile(configFilePath, true);
#endif

            // --- Entries ---

            ShowFloatingIconEntry = CreateEntry("UI", "ShowFloatingIcon",
#if ANDROID
                true,
#else
                false,
#endif
                "Show Floating Icon", "Display floating draggable menu button.");

            ShowMobileButtonsEntry = CreateEntry("UI", "ShowMobileButtons",
#if ANDROID
                true,
#else
                false,
#endif
                "Show Mobile Buttons", "Display top-right close buttons on popup windows.");

            CurrentProfileEntry = CreateEntry("ProfileManager", "CurrentProfile", ProfileManager.DefaultProfile,
                "Active Profile", "The active configuration profile name.");
            LanguageEntry = CreateEntry("Localization", "Language", "English", "Language", "Active client language.");

            if (LanguageEntry != null && !string.IsNullOrWhiteSpace(LanguageEntry.Value))
            {
                Translator.Language = LanguageEntry.Value;
            }

            ModMenuKeyEntry = CreateEntry("UI", "MenuBind", KeyCode.RightShift, "MenuBind", "KeyCode to open the gui.");
            ShowHiddenModulesEntry = CreateEntry("UI", "ShowHiddenModules", false,
                "Show Hidden Modules", "Display the Hidden module category.");

        }
        catch (Exception ex)
        {
            AutoSaveLogger.Error($"Failed initializing preferences: {ex.Message}");
        }

        Actions.Invoke_OnInitializePreferences();
    }
}