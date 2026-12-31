using Magnetar_Client.Api;
using Magnetar_Client.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core.ModuleManager_;

public static class ModuleTranslationHandler
{
    #region Lifecycle & Translation Reloading

    public static void OnLanguageChanged()
    {
        string currentLang = Translator.Language ?? "English";

        if (ModuleManager.Modules != null)
        {
            var modules = ModuleManager.GetModulesSnapshot();
            for (int i = 0; i < modules.Length; i++)
            {
                var mod = modules[i];
                if (mod == null) continue;

                ReloadModuleTranslations(mod, currentLang);
                mod.OnLanguageChanged();
            }
        }
    }

    public static void ReloadModuleTranslations(Modules.Module mod, string language)
    {
        if (mod == null) return;

        string sanitized = Translator.SanitizeFileName(mod.Name);
        var pack = TranslationPack.Get(language);
        if (pack == null) return;

        string json = pack.ReadAllText($"Modules/{sanitized}.json")
                      ?? pack.ReadAllText($"Modules/{mod.Name}.json");
        if (json == null) return;

        try
        {
            var token = JToken.Parse(json);

            // 1. Reload module custom translation dictionary
            var customTransToken = token["Translations"] ?? token["CustomTranslations"];
            if (customTransToken != null)
            {
                var dict = customTransToken.ToObject<Dictionary<string, string>>();
                if (dict != null)
                {
                    foreach (var kvp in dict)
                    {
                        mod.SavedTranslationData[kvp.Key] = kvp.Value;
                    }
                }
            }

            // 2. Reload module custom regex dictionary
            var regexToken = token["RegexTranslations"];
            if (regexToken != null)
            {
                var regexDict = regexToken.ToObject<Dictionary<string, string>>();
                if (regexDict != null)
                {
                    foreach (var kvp in regexDict)
                    {
                        mod.SavedRegexTranslations[kvp.Key] = kvp.Value;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[ModuleTranslationHandler] Failed to reload translations for module '{mod.Name}': {ex.Message}");
        }
    }

    /// <summary>
    /// Saves the module's translation data (including SavedTranslationData and SavedRegexTranslations)
    /// to its JSON file in the specified language (defaulting to current language).
    /// </summary>
    public static void SaveModuleTranslations(Modules.Module mod, string language = null)
    {
        if (mod == null || string.IsNullOrWhiteSpace(mod.Name)) return;

        language ??= Translator.Language ?? "English";
        if (TranslationPack.IsLanguageArchive(language)) return;

        string sanitized = Translator.SanitizeFileName(mod.Name);
        string modulesDir = Path.Combine(PathsManager.TranslationRootDir, language, "Modules");
        if (!Directory.Exists(modulesDir)) Directory.CreateDirectory(modulesDir);

        string filePath = Path.Combine(modulesDir, $"{sanitized}.json");

        try
        {
            ModuleTranslationNode node = null;
            if (File.Exists(filePath))
            {
                try { node = JsonConvert.DeserializeObject<ModuleTranslationNode>(File.ReadAllText(filePath)); } catch { }
            }

            node ??= new ModuleTranslationNode();
            node.Name = string.IsNullOrEmpty(node.Name) ? mod.Name : node.Name;
            node.Description = string.IsNullOrEmpty(node.Description) ? mod.Description : node.Description;
            node.SearchHints = mod.SearchHints ?? node.SearchHints ?? "";

            node.Settings ??= new(StringComparer.Ordinal);
            if (mod.Settings != null)
            {
                Translator.PopulateSettingTranslationNodes(mod.Settings, node.Settings);
            }

            if (mod.CustomWindows != null && mod.CustomWindows.Count > 0)
            {
                node.CustomWindows ??= new(StringComparer.Ordinal);
                Translator.PopulateCustomWindowTranslationNodes(mod.CustomWindows, node.CustomWindows);
            }

            Translator.MigrateLegacyFlatSettings(mod, node);

            if (mod.SavedTranslationData != null && mod.SavedTranslationData.Count > 0)
            {
                node.Translations ??= new(StringComparer.Ordinal);
                foreach (var kvp in mod.SavedTranslationData)
                {
                    node.Translations[kvp.Key] = kvp.Value;
                }
            }

            if (mod.SavedRegexTranslations != null && mod.SavedRegexTranslations.Count > 0)
            {
                node.RegexTranslations ??= new();
                foreach (var kvp in mod.SavedRegexTranslations)
                {
                    node.RegexTranslations[kvp.Key] = kvp.Value;
                }
            }

            File.WriteAllText(filePath, JsonConvert.SerializeObject(node, Formatting.Indented));

            // If we modified the English template, sync this module's file to all target languages
            if (string.Equals(language, "English", StringComparison.OrdinalIgnoreCase))
            {
                SyncModuleFileToAllLanguages(sanitized);
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[ModuleTranslationHandler] Failed to save translations for module '{mod.Name}': {ex.Message}");
        }
    }

    /// <summary>
    /// Syncs a single module translation file from English to all other writable language folders.
    /// </summary>
    public static void SyncModuleFileToAllLanguages(string sanitizedFileName)
    {
        var engPack = TranslationPack.Get("English");
        string engJson = engPack?.ReadAllText($"Modules/{sanitizedFileName}.json");
        if (string.IsNullOrEmpty(engJson)) return;

        try
        {
            var engNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(engJson);
            if (engNode == null) return;

            foreach (string langDir in Directory.GetDirectories(PathsManager.TranslationRootDir))
            {
                string lang = Path.GetFileName(langDir);
                if (string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase)) continue;
                if (TranslationPack.IsLanguageArchive(lang)) continue;

                string targetModulesDir = Path.Combine(langDir, "Modules");
                if (!Directory.Exists(targetModulesDir)) Directory.CreateDirectory(targetModulesDir);

                string targetFile = Path.Combine(targetModulesDir, $"{sanitizedFileName}.json");
                ModuleTranslationNode targetNode = null;
                if (File.Exists(targetFile))
                {
                    try { targetNode = JsonConvert.DeserializeObject<ModuleTranslationNode>(File.ReadAllText(targetFile)); } catch { }
                }

                bool dirty = false;
                if (targetNode == null)
                {
                    targetNode = Translator.CreateSyncedModuleNode(engNode);
                    dirty = true;
                }
                else
                {
                    dirty = Translator.SyncModuleNode(engNode, targetNode);
                }

                if (dirty || !File.Exists(targetFile))
                {
                    File.WriteAllText(targetFile, JsonConvert.SerializeObject(targetNode, Formatting.Indented));
                }
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[ModuleTranslationHandler] Failed syncing '{sanitizedFileName}.json' to languages: {ex.Message}");
        }
    }

    #endregion
}