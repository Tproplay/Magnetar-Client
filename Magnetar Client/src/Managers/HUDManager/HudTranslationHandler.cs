using Magnetar_Client.Api;
using Magnetar_Client.HUDElements;
using Magnetar_Client.Utils;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core.HUDManager_;

/// <summary>
/// Handles reloading, saving, and cross-language syncing of HUD element translations and regex rules.
/// </summary>
public static class HudTranslationHandler
{
    #region Lifecycle & Translation Reloading

    /// <summary>
    /// Invoked when the client's language changes to reload translations for all HUD elements.
    /// </summary>
    public static void OnLanguageChanged()
    {
        string currentLang = Translator.Language ?? "English";
        ReloadAllHudTranslations(currentLang);

        if (HUDRenderer.Elements != null)
        {
            var elements = HUDRenderer.GetElementsSnapshot();
            for (int i = 0; i < elements.Length; i++)
            {
                var el = elements[i];
                if (el == null) continue;

                el.OnLanguageChanged();
            }
        }
    }

    /// <summary>
    /// Reloads translations and regexes for all registered HUD elements from the specified language file.
    /// </summary>
    /// <param name="language">Target language code or name (defaults to current language).</param>
    public static void ReloadAllHudTranslations(string language = null)
    {
        language ??= Translator.Language ?? "English";

        if (HUDRenderer.Elements != null)
        {
            var elements = HUDRenderer.GetElementsSnapshot();
            for (int i = 0; i < elements.Length; i++)
            {
                var el = elements[i];
                if (el == null) continue;

                ReloadHudElementTranslations(el, language);
            }
        }
    }

    /// <summary>
    /// Reloads translations and regex rules for a single HUD element from hud_translations.json.
    /// </summary>
    /// <param name="element">The HUD element to reload.</param>
    /// <param name="language">Target language code or name (defaults to current language).</param>
    public static void ReloadHudElementTranslations(HudElement element, string language = null)
    {
        if (element == null) return;
        language ??= Translator.Language ?? "English";

        var pack = TranslationPack.Get(language);
        string json = pack?.ReadAllText("hud_translations.json");
        if (string.IsNullOrEmpty(json)) return;

        try
        {
            var dict = JsonConvert.DeserializeObject<Dictionary<string, HudTranslationNode>>(json);
            if (dict == null) return;

            HudTranslationNode node = null;
            if (!dict.TryGetValue(element.Name, out node))
            {
                string sanitized = Translator.SanitizeFileName(element.Name);
                dict.TryGetValue(sanitized, out node);
            }

            if (node == null) return;

            if (!string.IsNullOrEmpty(node.Name))
            {
                TranslationData.ExactTranslations[element.Name] = node.Name;
            }

            if (node.ExtraData != null && node.ExtraData.Count > 0)
            {
                foreach (var kvp in node.ExtraData)
                {
                    if (string.Equals(kvp.Key, "Name", StringComparison.OrdinalIgnoreCase)) continue;

                    if (kvp.Value is JValue jVal)
                    {
                        string val = jVal.ToString();
                        if (element.SavedRegexTranslations != null && element.SavedRegexTranslations.ContainsKey(kvp.Key))
                        {
                            element.SavedRegexTranslations[kvp.Key] = val;
                        }
                        else if (element.SavedTranslationData != null && element.SavedTranslationData.ContainsKey(kvp.Key))
                        {
                            element.SavedTranslationData[kvp.Key] = val;
                        }
                        else
                        {
                            bool isRegex = kvp.Key.Contains("(") || kvp.Key.Contains("\\d") || kvp.Key.Contains(".*") ||
                                          kvp.Key.Contains("^") || kvp.Key.Contains("$") || val.Contains("{1}") ||
                                          kvp.Key.Contains("{");
                            if (isRegex)
                            {
                                element.SavedRegexTranslations ??= new();
                                element.SavedRegexTranslations[kvp.Key] = val;
                            }
                            else
                            {
                                element.SavedTranslationData ??= new(StringComparer.Ordinal);
                                element.SavedTranslationData[kvp.Key] = val;
                            }
                        }
                    }
                    else if (kvp.Value is JObject jObj)
                    {
                        if (string.Equals(kvp.Key, "Translations", StringComparison.OrdinalIgnoreCase))
                        {
                            element.SavedTranslationData ??= new(StringComparer.Ordinal);
                            foreach (var prop in jObj.Properties())
                            {
                                element.SavedTranslationData[prop.Name] = prop.Value?.ToString() ?? "";
                            }
                        }
                        else if (string.Equals(kvp.Key, "RegexTranslations", StringComparison.OrdinalIgnoreCase))
                        {
                            element.SavedRegexTranslations ??= new();
                            foreach (var prop in jObj.Properties())
                            {
                                element.SavedRegexTranslations[prop.Name] = prop.Value?.ToString() ?? "";
                            }
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[HudTranslationHandler] Failed reloading translations for '{element.Name}': {ex.Message}");
        }
    }

    #endregion

    #region Save & Sync Translations

    /// <summary>
    /// Saves a HUD element's translations and regexes to hud_translations.json for the specified language.
    /// If saved for English, synchronizes changes to all other language folders.
    /// </summary>
    /// <param name="element">The HUD element whose translations are being saved.</param>
    /// <param name="language">Target language code or name (defaults to current language).</param>
    public static void SaveHudElementTranslations(HudElement element, string language = null)
    {
        if (element == null || string.IsNullOrWhiteSpace(element.Name)) return;

        language ??= Translator.Language ?? "English";
        if (TranslationPack.IsLanguageArchive(language)) return;

        string filePath = Path.Combine(PathsManager.TranslationRootDir, language, "hud_translations.json");

        try
        {
            Dictionary<string, HudTranslationNode> dict = null;
            if (File.Exists(filePath))
            {
                try { dict = JsonConvert.DeserializeObject<Dictionary<string, HudTranslationNode>>(File.ReadAllText(filePath)); } catch { }
            }
            dict ??= new Dictionary<string, HudTranslationNode>(StringComparer.Ordinal);

            if (!dict.TryGetValue(element.Name, out var node) || node == null)
            {
                node = new HudTranslationNode { Name = element.Name };
                dict[element.Name] = node;
            }

            if (string.IsNullOrEmpty(node.Name))
            {
                node.Name = element.Name;
            }

            node.ExtraData ??= new Dictionary<string, JToken>(StringComparer.Ordinal);

            if (element.SavedTranslationData != null && element.SavedTranslationData.Count > 0)
            {
                foreach (var kvp in element.SavedTranslationData)
                {
                    node.ExtraData[kvp.Key] = JToken.FromObject(kvp.Value);
                }
            }

            if (element.SavedRegexTranslations != null && element.SavedRegexTranslations.Count > 0)
            {
                foreach (var kvp in element.SavedRegexTranslations)
                {
                    node.ExtraData[kvp.Key] = JToken.FromObject(kvp.Value);
                }
            }

            string dir = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(filePath, JsonConvert.SerializeObject(dict, Formatting.Indented));

            if (string.Equals(language, "English", StringComparison.OrdinalIgnoreCase))
            {
                SyncHudToAllLanguages();
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[HudTranslationHandler] Failed saving translations for '{element.Name}': {ex.Message}");
        }
    }

    /// <summary>
    /// Synchronizes hud_translations.json from English to all target writable language directories.
    /// </summary>
    public static void SyncHudToAllLanguages()
    {
        var engPack = TranslationPack.Get("English");
        string engJson = engPack?.ReadAllText("hud_translations.json");
        if (string.IsNullOrEmpty(engJson)) return;

        try
        {
            foreach (string langDir in Directory.GetDirectories(PathsManager.TranslationRootDir))
            {
                string lang = Path.GetFileName(langDir);
                if (string.Equals(lang, "English", StringComparison.OrdinalIgnoreCase)) continue;
                if (TranslationPack.IsLanguageArchive(lang)) continue;

                string targetPath = Path.Combine(langDir, "hud_translations.json");
                Translator.SyncHudJsonContent(engJson, targetPath);
            }
        }
        catch (Exception ex)
        {
            TranslatorLogger.Error($"[HudTranslationHandler] Failed syncing HUD translations to all languages: {ex.Message}");
        }
    }

    #endregion
}
