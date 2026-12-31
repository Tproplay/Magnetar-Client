using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

/// <summary>
/// Base class for all modules
/// </summary>
public abstract class Module
{
    #region Register

    // --- INFO ---

    /// <summary>
    /// Name to be displayed
    /// </summary>
    public abstract string Name { get; set; }

    /// <summary>
    /// Description for the module. Supports rich text.
    /// </summary>
    public abstract string Description { get; set; }

    /// <summary>
    /// Optional name for mod author. Supports rich text.
    /// </summary>
    public virtual string Author { get; set; } = "";

    /// <summary>
    /// The category to put the module in.
    /// </summary>
    public abstract ModuleCategory Category { get; set; }

    // --- OTHER ---
    /// <summary>
    /// Search hints to be used when searching for the module
    /// </summary>
    public abstract string SearchHints { get; set; }

    /// <summary>
    /// Registers this module as allowed in the specified filter rule IDs (e.g. "vanilla", "parallel_universe").
    /// </summary>
    protected void AllowInMode(params string[] ruleIds)
    {
        if (ruleIds == null) return;
        for (int i = 0; i < ruleIds.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(ruleIds[i]))
                ModuleFilterRegistry.Allow(ruleIds[i], this);
        }
    }

    /// <summary>
    /// Registers this module as blocked in the specified filter rule IDs.
    /// </summary>
    protected void BlockInMode(params string[] ruleIds)
    {
        if (ruleIds == null) return;
        for (int i = 0; i < ruleIds.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(ruleIds[i]))
                ModuleFilterRegistry.Block(ruleIds[i], this);
        }
    }

    public virtual bool DefaultHoldMode { get; }
    public virtual bool DefaultActive { get; }

    /// <summary>
    /// Override the width of this Module
    /// </summary>
    public virtual float SettingsWidth { get; set; } = ModuleManager.SettingsWidth;

    #endregion

    #region Core

    // --- Active ---

    /// <summary>
    /// Is this module active?
    /// </summary>
    public virtual bool Active { get; set; }

    /// <summary>
    /// Used to determine whether the setting window of the module is opened.
    /// </summary>
    public virtual bool ShowSettings
    {
        get => _showSettings;
        set
        {
            if (_showSettings != value)
            {
                _showSettings = value;
                if (_showSettings)
                {
                    try { UpdateSettingVisibility(); } catch (Exception ex) { Magnetar_Logger.DebugLogger.Error($"[{Name}] UpdateSettingVisibility error: {ex}"); }
                    Core.ModuleManager_.SettingsWindowDrawer.InvalidateTargetWidth(this);
                    OnSettingOpened();
                    Api.Actions.Invoke_OnModuleSettingOpened(this);
                }
                else
                {
                    OnSettingClosed();
                    Api.Actions.Invoke_OnModuleSettingClosed(this);
                }
            }
        }
    }
    private bool _showSettings;

    // --- OVERRIDE METHODS ---

    /// <summary>
    /// Runs once when the module is enabled. Runs Before OnUpdateActive.
    /// </summary>
    public virtual void OnEnable() { }
    /// <summary>
    /// Runs once when the module is disabled. Runs After OnUpdateActive.
    /// </summary>
    public virtual void OnDisable() { }
    public virtual void Toggle()
    {
        bool prev = Active;
        Active = !Active;
        if (Active == prev) return;
        if (Active)
        {
            OnEnable();
            Api.Actions.Invoke_OnModuleEnabled(this);
        }
        else
        {
            OnDisable();
            Api.Actions.Invoke_OnModuleDisabled(this);
        }
    }

    /// <summary>
    /// Runs once when the module's setting window is opened.
    /// </summary>
    public virtual void OnSettingOpened() { }

    /// <summary>
    /// Updates <see cref="Setting.IsVisible"/> for this module's settings (e.g. based on active game mode or filter rules).
    /// Called automatically when filter rules change and before <see cref="OnSettingOpened"/>.
    /// </summary>
    public virtual void UpdateSettingVisibility() { }

    /// <summary>
    /// Sets <see cref="Setting.IsVisible"/> on any <see cref="CategorySetting"/> with the specified name.
    /// </summary>
    protected void SetCategoryVisible(string categoryName, bool visible)
    {
        if (Settings == null || string.IsNullOrEmpty(categoryName)) return;
        for (int i = 0; i < Settings.Count; i++)
        {
            if (Settings[i] is CategorySetting cat && string.Equals(cat.Name, categoryName, StringComparison.Ordinal))
            {
                cat.IsVisible = visible;
            }
        }
    }

    /// <summary>
    /// Runs once when the module's setting window is closed.
    /// </summary>
    public virtual void OnSettingClosed() { }

    /// <summary>
    /// Runs once when the module's settings are restored from persistent profile storage.
    /// </summary>
    public virtual void OnSettingsRestored() { }

    /// <summary>
    /// Runs every frame regardless of whether the module is active or not.
    /// </summary>
    public virtual void OnUpdate()
    {
        if (Active) OnUpdateActive();
        if (ShowSettings && ClientConfig.InGUI)
        {
            OnSettingUpdate();
        }
    }

    /// <summary>
    /// Runs every frame only when the module is active. Will not run if OnUpdate is overridden without calling base.OnUpdate().
    /// </summary>
    public virtual void OnUpdateActive() { }

    /// <summary>
    /// Runs every frame while the module's setting window is opened. Will not run if OnUpdate is overridden without calling base.OnUpdate().
    /// </summary>
    public virtual void OnSettingUpdate() { }

    /// <summary>
    /// Runs every frame on UnityEngine.OnEarlyGUI
    /// </summary>
    public virtual void OnGUI() { }

    /// <summary>
    /// Runs when the mod's language is changed.
    /// </summary>
    public virtual void OnLanguageChanged() { }

    #endregion

    #region Control

    /// <summary>
    /// Keybind is used for activating the module without needing to open the menu each time
    /// </summary>
    public BindSetting KeyBind = new("Keybind");

    /// <summary>
    /// Binded keys used to toggle the module without needing to open the menu each time
    /// </summary>
    public List<KeyCode> BindKeys => KeyBind.BindKeys;
    /// <summary>
    /// Formats the current keybind combination into a user-readable string (e.g., "LeftControl + F").
    /// </summary>
    /// <returns>A formatted representation of the bound keys, or "None" if empty.</returns>
    public string GetBindString() => KeyBind.GetBindString();

    /// <summary>
    /// Toggle on KeyBind release?
    /// </summary>
    public virtual bool HoldMode { get; set; }

    #endregion

    #region Settings

    /// <summary>
    /// Used to store all the settings for the module.
    /// </summary>
    public List<Setting> Settings = new();

    /// <summary>
    /// Static method to add settings to the module. Call this in the constructor of your module with all the settings you want to add.
    /// </summary>
    public void AddSettings(params Setting[] settings)
    {
        Settings.AddRange(settings);
    }

    /// <summary>
    /// Adds a collection of settings to the module. Call this in the constructor of your module with all the settings you want to add.
    /// </summary>
    /// <param name="settings">The collection of settings to add.</param>
    public void AddSettings(IEnumerable<Setting> settings)
    {
        Settings.AddRange(settings);
    }


    /// <summary>
    /// Creates a new Category. Use <see cref="EndCategory"/> to define the end.
    /// </summary>
    public void CreateCategory(string name, bool defaultExpanded = true)
    {
        AddSettings(new CategorySetting(name, defaultExpanded));
    }

    /// <summary>
    /// Creates a new Category containing the specified settings and automatically ends it.
    /// </summary>
    /// <param name="name">The display name of the category.</param>
    /// <param name="settings">The collection of settings to add to the category.</param>
    /// <param name="defaultExpanded">Whether the category is expanded by default.</param>
    public void CreateCategory(string name, IEnumerable<Setting> settings, bool defaultExpanded = true)
    {
        AddSettings(new CategorySetting(name, defaultExpanded));
        AddSettings(settings.ToArray());
        EndCategory();
    }

    /// <summary>
    /// Ends a Category
    /// </summary>
    public void EndCategory()
    {
        AddSettings(new EndCategorySetting());
    }


    /// <summary>
    /// Additional custom windows registered by this module.
    /// </summary>
    public List<UI.CustomWindow> CustomWindows { get; } = new();

    /// <summary>
    /// Registers a <see cref="UI.CustomWindow"/> with this module, binding its <see cref="UI.CustomWindow.Owner"/>
    /// so it integrates with settings lifecycle, persistence, and translations.
    /// </summary>
    public UI.CustomWindow AddCustomWindow(UI.CustomWindow window)
    {
        if (window == null) return null;
        window.Owner = this;
        if (!CustomWindows.Contains(window))
        {
            CustomWindows.Add(window);
        }
        return window;
    }


    #endregion

    #region Methods

    /// <summary>
    /// Translates an enum using the central Translator.
    /// </summary>
    public static Dictionary<int, string> TranslateEnum(Type enumType, bool enumKey = true)
    {
        if (enumType == null || !enumType.IsEnum) return new Dictionary<int, string>();

        var names = Translator.TranslateEnum(enumType);
        if (enumKey)
        {
            foreach (var kvp in names.ToList())
            {
                names[kvp.Key] = $"{kvp.Value} ({kvp.Key})";
            }
        }

        var customKind = Api.CustomEntities.CustomEntityRegistry.MapEnumType(enumType);
        if (customKind.HasValue)
        {
            Api.CustomEntities.CustomEntityRegistry.MergeNames(customKind.Value, names, appendId: enumKey);
        }

        return names;
    }

    /// <summary>
    /// Translates a Enum to { Enum_val : Translated_name }
    /// </summary>
    public static Dictionary<int, string> TranslateEnum<T>() => TranslateEnum(typeof(T));
    /// <summary>
    /// Translates a Enum to { Enum_val : Translated_name }
    /// </summary>
    public static Dictionary<int, string> TranslateEnum<T>(bool enumKey = true) => TranslateEnum(typeof(T), enumKey);

    /// <summary>
    /// Translates public instance fields of a struct using the central Translator.
    /// </summary>
    public static Dictionary<string, string> TranslateStruct(Type structType)
    {
        if (structType == null || !structType.IsValueType || structType.IsEnum)
            return new Dictionary<string, string>(StringComparer.Ordinal);

        return Translator.TranslateStruct(structType);
    }

    /// <summary>
    /// Translates public instance fields of a struct to { FieldName : TranslatedName }.
    /// </summary>
    public static Dictionary<string, string> TranslateStruct<T>() => TranslateStruct(typeof(T));

    public static bool GetKeyComboDown(BindSetting bind, bool ignoreGUI = false)
    {
        if (bind == null) return false;
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        return bind.VirtualDown || GetKeyComboDown(bind.BindKeys, ignoreGUI);
    }

    public static bool GetKeyCombo(BindSetting bind, bool ignoreGUI = false)
    {
        if (bind == null) return false;
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        return bind.VirtualHeld || GetKeyCombo(bind.BindKeys, ignoreGUI);
    }

    public static bool GetKeyComboUp(BindSetting bind, bool ignoreGUI = false)
    {
        if (bind == null) return false;
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        return bind.VirtualUp || GetKeyComboUp(bind.BindKeys, ignoreGUI);
    }

    public static bool GetKeyComboDown(List<KeyCode> keyCodes, bool ignoreGUI = false)
    {
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        if (BindSetting.IsListVirtuallyDown(keyCodes)) return true;
        if (keyCodes == null || keyCodes.Count == 0) return false;

        KeyCode triggerKey = keyCodes[keyCodes.Count - 1];
        if (!Input.GetKeyDown(triggerKey)) return false;

        for (int i = 0; i < keyCodes.Count - 1; i++)
        {
            if (!Input.GetKey(keyCodes[i]))
            {
                return false;
            }
        }
        return true;
    }

    public static bool GetKeyCombo(List<KeyCode> keyCodes, bool ignoreGUI = false)
    {
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        if (BindSetting.IsListVirtuallyHeld(keyCodes)) return true;
        if (keyCodes == null || keyCodes.Count == 0) return false;

        for (int i = 0; i < keyCodes.Count; i++)
        {
            if (!Input.GetKey(keyCodes[i]))
            {
                return false;
            }
        }
        return true;
    }

    public static bool GetKeyComboUp(List<KeyCode> keyCodes, bool ignoreGUI = false)
    {
        if (!ignoreGUI && LockUI.ShouldBlockKeys) return false;
        if (BindSetting.IsListVirtuallyUp(keyCodes)) return true;
        if (keyCodes == null || keyCodes.Count == 0) return false;

        KeyCode triggerKey = keyCodes[keyCodes.Count - 1];
        if (!Input.GetKeyUp(triggerKey)) return false;

        for (int i = 0; i < keyCodes.Count - 1; i++)
        {
            if (!Input.GetKey(keyCodes[i]))
            {
                return false;
            }
        }
        return true;
    }
    #endregion

    #region Custom Saved Profile Data
    
    /// <summary>
    /// Should the data of this module be saved in profile
    /// </summary>
    public virtual bool SaveData { get; } = true;

    /// <summary>
    /// Arbitrary key-value store for module state (floats, ints, bools, strings, objects).
    /// Serialized into the profile save file by ModuleManager and restored on profile load.
    /// </summary>
    public Dictionary<string, object> SavedData { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public void SetSaved<T>(string key, T value)
    {
        SavedData[key] = value;
    }

    public T GetSaved<T>(string key, T defaultValue = default)
    {
        if (SavedData != null && SavedData.TryGetValue(key, out var raw))
        {
            if (raw is T typed) return typed;
            if (raw == null) return defaultValue;

            try
            {
                if (raw is JToken token)
                    return token.ToObject<T>();

                Type targetType = typeof(T);
                if (targetType.IsEnum)
                    return (T)Enum.ToObject(targetType, raw);

                return (T)Convert.ChangeType(raw, targetType);
            }
            catch
            {
                return defaultValue;
            }
        }
        return defaultValue;
    }

    #endregion

    #region Custom Module Translations & Regex

    #region Direct Translation
    /// <summary>
    /// Key-value pairs for module-specific phrases. Loaded from the module's 
    /// translation JSON and overwritten with translated values when a language loads.
    /// </summary>
    public Dictionary<string, string> SavedTranslationData { get; set; } = new(StringComparer.Ordinal);

    public void RegisterTranslation(string key, string defaultValue, bool instantSave = true, bool overwrite = false)
    {
        if (!SavedTranslationData.ContainsKey(key) || overwrite)
        {
            SavedTranslationData[key] = defaultValue;
            if (instantSave)
            {
                SaveTranslationData();
            }
        }
    }

    public void RegisterTranslations(Dictionary<string, string> translations, bool instantSave = true, bool overwrite = false)
    {
        if (translations == null) return;
        bool modified = false;
        foreach (var kvp in translations)
        {
            if (!SavedTranslationData.ContainsKey(kvp.Key) || overwrite)
            {
                SavedTranslationData[kvp.Key] = kvp.Value;
                modified = true;
            }
        }
        if (modified && instantSave)
        {
            SaveTranslationData();
        }
    }
    #endregion

    #region Regex Translations
    /// <summary>
    /// Custom regex replacement rules (RegexPattern -> ReplacementTemplate).
    /// </summary>
    public Dictionary<string, string> SavedRegexTranslations { get; set; } = new();

    public void RegisterRegexTranslation(string pattern, string replacement, bool instantSave = true, bool overwrite = false)
    {
        if (!SavedRegexTranslations.ContainsKey(pattern) || overwrite)
        {
            SavedRegexTranslations[pattern] = replacement;
            if (instantSave)
            {
                SaveTranslationData();
            }
        }
    }

    public void RegisterRegexTranslations(Dictionary<string, string> translations, bool instantSave = true, bool overwrite = false)
    {
        if (translations == null) return;
        bool modified = false;
        foreach (var kvp in translations)
        {
            if (!SavedRegexTranslations.ContainsKey(kvp.Key) || overwrite)
            {
                SavedRegexTranslations[kvp.Key] = kvp.Value;
                modified = true;
            }
        }
        if (modified && instantSave)
        {
            SaveTranslationData();
        }
    }

    #endregion

    /// <summary>
    /// Saves the module's custom phrases and regex translations to disk.
    /// </summary>
    /// <param name="language">Optional target language (defaults to current language).</param>
    public void SaveTranslationData(string language = null)
    {
        if (Utils.TranslationData.ModulesLinked)
        {
            Core.ModuleManager_.ModuleTranslationHandler.SaveModuleTranslations(this, language);
        }
    }

    /// <summary>
    /// Translates an input string checking module-specific translations and regexes first,
    /// then falling back to the global Translator.
    /// </summary>
    public string Translate(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        // 1. Exact match from SavedTranslationData
        if (SavedTranslationData != null && SavedTranslationData.TryGetValue(input, out string exact) && !string.IsNullOrEmpty(exact))
        {
            return exact;
        }

        // 2. Module-specific regex rules
        if (SavedRegexTranslations != null && SavedRegexTranslations.Count > 0)
        {
            foreach (var kvp in SavedRegexTranslations)
            {
                if (Translator.TryApplyRegexReplacement(input, kvp.Key, kvp.Value, SavedTranslationData, out string replaced))
                {
                    return replaced;
                }
            }
        }

        // 3. Fallback to global Translator
        return Translator.Translate(input);
    }

    #endregion

    /// <summary>
    /// Contains default Banned HashSets for Plants and Zombies
    /// </summary>
    public struct Banned
    {
        public static HashSet<int> PlantTypeBanned = new()
        {
            // Not a plant
            (int)PlantType.Nothing, (int)PlantType.MagnetInterface,
            (int)PlantType.MagnetBox, (int)PlantType.Pit,
            (int)PlantType.Refrash, (int)PlantType.Extract_single,
            (int)PlantType.Extract_ten, (int)PlantType.HolographicPlant,

            // EnumValueAsmResolver_002EDotNet_002ESerialized_002ESerializedConstant
            261,262,263,264,265,266,267,268,269,270,271,272,273,274,275,

            // Unreleased
            3000,
        };
        public static HashSet<int> ZombieTypeBanned = new()
        {
            // Not a zombie
            (int)ZombieType.Nothing,
        };
    }
}
