using Magnetar_Client.Api;
using Magnetar_Client.Modules;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.Core.ModuleManager_;

public class ModuleSaveHandler : ISaveHandler
{
    public string SectionKey => "Modules";

    public static Dictionary<string, ModuleSaveData> CachedModuleData { get; private set; } = new(StringComparer.OrdinalIgnoreCase);

    public object ExportData()
    {
        var export = new ModuleManagerSaveData();

        // 1. Export Category window positions
        if (CategoryWindowDrawer.WindowPositions != null)
        {
            foreach (var kvp in CategoryWindowDrawer.WindowPositions)
                export.CategoryPositions[kvp.Key.ToString()] = kvp.Value;
        }

        // 2. Preserve any previously cached module data
        if (CachedModuleData != null)
        {
            foreach (var kvp in CachedModuleData)
            {
                export.Modules[kvp.Key] = kvp.Value;
            }
        }

        // 3. Export currently registered modules state, settings, and arbitrary SavedData
        if (ModuleManager.Modules != null)
        {
            foreach (var mod in ModuleManager.Modules)
            {
                if (mod == null || !mod.SaveData) continue;

                var modData = new ModuleSaveData
                {
                    Active = mod.Active || (VanillaMode.instance != null && VanillaMode.instance.Active && VanillaMode.instance.IsModuleSuppressed(mod.Name)),
                    HoldMode = mod.HoldMode,
                    KeyBinds = mod.BindKeys != null ? new List<KeyCode>(mod.BindKeys) : new List<KeyCode>(),
                    SavedData = mod.SavedData != null ? new Dictionary<string, object>(mod.SavedData) : new()
                };

                if (mod.Settings != null)
                {
                    var seenKeys = new HashSet<string>();
                    foreach (var setting in mod.Settings)
                    {
                        if (setting == null || string.IsNullOrEmpty(setting.Name)) continue;
                        string saveKey = setting.SaveKey;
                        if (seenKeys.Contains(saveKey))
                        {
                            int counter = 2;
                            string uniqueKey = $"{saveKey} {counter}";
                            while (seenKeys.Contains(uniqueKey))
                            {
                                counter++;
                                uniqueKey = $"{saveKey} {counter}";
                            }
                            saveKey = uniqueKey;
                        }
                        seenKeys.Add(saveKey);
                        object serialized = SaveLoadData.SerializeSettingValue(setting);
                        if (serialized != null) modData.Settings[saveKey] = serialized;
                    }
                }

                if (mod.CustomWindows != null)
                {
                    foreach (var window in mod.CustomWindows)
                    {
                        if (window == null || !window.SaveSettings || string.IsNullOrEmpty(window.Title) || window.Settings == null || window.Settings.Count == 0)
                            continue;

                        var windowSettings = new Dictionary<string, object>();
                        var seenKeys = new HashSet<string>();
                        foreach (var setting in window.Settings)
                        {
                            if (setting == null || string.IsNullOrEmpty(setting.Name)) continue;
                            string saveKey = setting.SaveKey;
                            if (seenKeys.Contains(saveKey))
                            {
                                int counter = 2;
                                string uniqueKey = $"{saveKey} {counter}";
                                while (seenKeys.Contains(uniqueKey))
                                {
                                    counter++;
                                    uniqueKey = $"{saveKey} {counter}";
                                }
                                saveKey = uniqueKey;
                            }
                            seenKeys.Add(saveKey);
                            object serialized = SaveLoadData.SerializeSettingValue(setting);
                            if (serialized != null) windowSettings[saveKey] = serialized;
                        }

                        if (windowSettings.Count > 0)
                        {
                            modData.CustomWindows[window.Title] = windowSettings;
                        }
                    }
                }

                export.Modules[mod.Name] = modData;
                CachedModuleData[mod.Name] = modData;
            }
        }

        return export;
    }

    public void ImportData(JToken token)
    {
        if (token == null) return;

        // Restore category window layout
        JToken catPosToken = token["CategoryPositions"];
        if (catPosToken != null && CategoryWindowDrawer.WindowPositions != null)
        {
            var catDict = catPosToken.ToObject<Dictionary<string, SaveLoadData.SimpleRect>>();
            if (catDict != null)
            {
                foreach (var entry in catDict)
                {
                    if (ModuleCategory.TryGet(entry.Key, out ModuleCategory category))
                    {
                        CategoryWindowDrawer.WindowPositions[category] = new Rect(entry.Value.x, entry.Value.y, entry.Value.w, entry.Value.h);
                    }
                }
            }
        }

        // Restore individual module states
        JToken modToken = token["Modules"] ?? token;
        if (modToken != null)
        {
            var modDict = modToken.ToObject<Dictionary<string, ModuleSaveData>>();
            if (modDict != null)
            {
                CachedModuleData = new Dictionary<string, ModuleSaveData>(modDict, StringComparer.OrdinalIgnoreCase);

                if (ModuleManager.Modules != null)
                {
                    foreach (var mod in ModuleManager.Modules)
                    {
                        if (mod == null || !mod.SaveData || string.IsNullOrEmpty(mod.Name)) continue;
                        if (CachedModuleData.TryGetValue(mod.Name, out var data))
                        {
                            RestoreModuleSettings(mod, data);
                        }
                    }
                }
            }
        }
    }

    public static void RestoreIfCached(Modules.Module mod)
    {
        if (mod == null || !mod.SaveData || string.IsNullOrEmpty(mod.Name)) return;
        if (CachedModuleData != null && CachedModuleData.TryGetValue(mod.Name, out var data))
        {
            RestoreModuleSettings(mod, data);
        }
    }

    public void ResetToDefault()
    {
        CachedModuleData?.Clear();
        ModuleManager.ResetToDefault();
    }

    public static void RestoreModuleSettings(Modules.Module mod, ModuleSaveData modData)
    {
        if (mod == null || !mod.SaveData || modData == null) return;

        // Restore arbitrary custom module SavedData
        if (modData.SavedData != null)
        {
            mod.SavedData = new Dictionary<string, object>(modData.SavedData, System.StringComparer.OrdinalIgnoreCase);
        }

        if (modData.KeyBinds != null && mod.KeyBind != null)
        {
            mod.KeyBind.BindKeys = new List<KeyCode>(modData.KeyBinds);
        }
        mod.HoldMode = modData.HoldMode;

        if (modData.Settings != null && mod.Settings != null)
        {
            foreach (var setting in mod.Settings)
            {
                if (setting == null || string.IsNullOrEmpty(setting.Name)) continue;

                string loadKey = setting.SaveKey;
                object rawValue = null;
                bool found = false;

                if (modData.Settings.TryGetValue(loadKey, out rawValue))
                {
                    found = true;
                }
                else if (!string.IsNullOrEmpty(setting.CustomSaveKey) && modData.Settings.TryGetValue(setting.CustomSaveKey, out rawValue))
                {
                    found = true;
                }
                else if (setting.FallbackSaveKeys != null && setting.FallbackSaveKeys.Count > 0)
                {
                    foreach (var fallback in setting.FallbackSaveKeys)
                    {
                        if (!string.IsNullOrEmpty(fallback) && modData.Settings.TryGetValue(fallback, out rawValue))
                        {
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    if (setting is CategorySetting && modData.Settings.TryGetValue(setting.Name + "_Category", out rawValue))
                    {
                        found = true;
                    }
                    else if (modData.Settings.TryGetValue(setting.Name, out rawValue))
                    {
                        found = true;
                    }
                }

                if (found)
                {
                    SaveLoadData.RestoreSettingValue(setting, rawValue);
                }
            }
        }

        if (modData.CustomWindows != null && mod.CustomWindows != null)
        {
            foreach (var window in mod.CustomWindows)
            {
                if (window == null || !window.SaveSettings || string.IsNullOrEmpty(window.Title) || window.Settings == null)
                    continue;

                if (!modData.CustomWindows.TryGetValue(window.Title, out var windowSettings) || windowSettings == null)
                    continue;

                foreach (var setting in window.Settings)
                {
                    if (setting == null || string.IsNullOrEmpty(setting.Name)) continue;
                    if (windowSettings.TryGetValue(setting.SaveKey, out object rawValue))
                    {
                        SaveLoadData.RestoreSettingValue(setting, rawValue);
                    }
                    else if (windowSettings.TryGetValue(setting.Name, out rawValue))
                    {
                        SaveLoadData.RestoreSettingValue(setting, rawValue);
                    }
                }
            }
        }

        mod.OnSettingsRestored();

        if (mod.Active != modData.Active)
        {
            if (modData.Active && VanillaMode.instance != null && VanillaMode.instance.Active && !VanillaMode.instance.IsAllowed(mod))
            {
                VanillaMode.instance.RegisterDisabledModule(mod.Name);
            }
            else
            {
                mod.Toggle();
            }
        }
    }
}

public class ModuleManagerSaveData
{
    public Dictionary<string, SaveLoadData.SimpleRect> CategoryPositions = new();
    public Dictionary<string, ModuleSaveData> Modules = new();
}

public class ModuleSaveData
{
    public bool Active;
    public bool HoldMode;
    public List<KeyCode> KeyBinds = new();
    public Dictionary<string, object> Settings = new();
    public Dictionary<string, object> SavedData = new();
    public Dictionary<string, Dictionary<string, object>> CustomWindows = new(StringComparer.OrdinalIgnoreCase);
}
