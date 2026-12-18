using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Magnetar_Client.Api;

namespace Magnetar_Client.Utils;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/// <summary>
/// Save data format for Modules
/// </summary>
public class ModuleTranslationNode
{
    [JsonProperty("Name")]
    public string Name { get; set; }

    [JsonProperty("Description")]
    public string Description { get; set; }

    [JsonProperty("Search Hints", NullValueHandling = NullValueHandling.Ignore)]
    public string SearchHints { get; set; }

    [JsonProperty("settings")]
    public Dictionary<string, string> Settings { get; set; } = new(StringComparer.Ordinal);

    [JsonProperty("Translations", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, string> Translations { get; set; }

    [JsonProperty("CustomTranslations", NullValueHandling = NullValueHandling.Ignore)]
    private Dictionary<string, string> CustomTranslations
    {
        set => Translations ??= value;
    }

    [JsonProperty("RegexTranslations", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, string> RegexTranslations { get; set; }
}

/// <summary>
/// Save data format for HUD Elements
/// </summary>
public class HudTranslationNode
{
    [JsonProperty("Name")]
    public string Name { get; set; }

    [JsonExtensionData]
    public IDictionary<string, JToken> ExtraData { get; set; } = new Dictionary<string, JToken>(StringComparer.Ordinal);
}

/// <summary>
/// Translation file Save Data
/// </summary>
public static class TranslationData
{
    public static bool IsLoaded { get; set; } = false;
    public static bool ModulesLinked { get; set; } = false;
    public static bool HudLinked { get; set; } = false;

    public static Dictionary<string, string> ExactTranslations { get; } = new(StringComparer.Ordinal);
    public static Dictionary<Regex, string> RegexTranslations { get; } = new();
    public static Dictionary<Type, Dictionary<int, string>> NameCache { get; } = new();
    public static Dictionary<Type, Dictionary<string, string>> StructNameCache { get; } = new();

    public static HashSet<string> RegexMatchedInputs { get; } = new(StringComparer.Ordinal);
    public static HashSet<string> KnownEnglishStrings { get; } = new(StringComparer.Ordinal);
    public static HashSet<string> DumpedUntranslated { get; } = new(StringComparer.Ordinal);
    public static object UntranslatedFileLock { get; } = new();

    public static HashSet<string> CachedBlacklist { get; } = new(StringComparer.Ordinal);
    public static bool BlacklistDirty { get; set; } = true;
    public static bool MissingStringsDirty { get; set; } = false;

    public static string TranslationRootDir => PathsManager.TranslationRootDir;
    public static string CurrentLanguage => string.IsNullOrWhiteSpace(Translator.Language) ? "English" : Translator.Language;

    public static void ResetForReload()
    {
        ExactTranslations.Clear();
        RegexTranslations.Clear();
        NameCache.Clear();
        StructNameCache.Clear();
        DumpedUntranslated.Clear();
        ModulesLinked = false;
        HudLinked = false;
    }
}
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member