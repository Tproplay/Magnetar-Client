using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Magnetar_Client.Api;

namespace Magnetar_Client.Utils;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
/// <summary>
/// Structured translation data for an individual setting, including its name, tooltip,
/// button/none labels, selectable options, and nested child settings.
/// </summary>
[JsonConverter(typeof(SettingTranslationNodeConverter))]
public class SettingTranslationNode
{
    [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
    public string Name { get; set; }

    [JsonProperty("tooltip", NullValueHandling = NullValueHandling.Ignore)]
    public string Tooltip { get; set; }

    [JsonProperty("buttonText", NullValueHandling = NullValueHandling.Ignore)]
    public string ButtonText { get; set; }

    [JsonProperty("noneText", NullValueHandling = NullValueHandling.Ignore)]
    public string NoneText { get; set; }

    [JsonProperty("options", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, string> Options { get; set; }

    [JsonProperty("children", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, SettingTranslationNode> Children { get; set; }
}

/// <summary>
/// Backward-compatible JSON converter for <see cref="SettingTranslationNode"/> that reads both
/// legacy flat string entries and structured setting objects, and writes the structured format.
/// </summary>
public class SettingTranslationNodeConverter : JsonConverter<SettingTranslationNode>
{
    public override SettingTranslationNode ReadJson(JsonReader reader, Type objectType, SettingTranslationNode existingValue, bool hasExistingValue, JsonSerializer serializer)
    {
        if (reader.TokenType == JsonToken.Null) return null;

        if (reader.TokenType == JsonToken.String)
        {
            return new SettingTranslationNode { Name = reader.Value?.ToString() };
        }

        if (reader.TokenType == JsonToken.StartObject)
        {
            var node = new SettingTranslationNode();
            serializer.Populate(reader, node);
            return node;
        }

        return null;
    }

    public override void WriteJson(JsonWriter writer, SettingTranslationNode value, JsonSerializer serializer)
    {
        if (value == null)
        {
            writer.WriteNull();
            return;
        }

        writer.WriteStartObject();

        if (value.Name != null)
        {
            writer.WritePropertyName("name");
            writer.WriteValue(value.Name);
        }

        if (!string.IsNullOrEmpty(value.Tooltip))
        {
            writer.WritePropertyName("tooltip");
            writer.WriteValue(value.Tooltip);
        }

        if (!string.IsNullOrEmpty(value.ButtonText))
        {
            writer.WritePropertyName("buttonText");
            writer.WriteValue(value.ButtonText);
        }

        if (!string.IsNullOrEmpty(value.NoneText))
        {
            writer.WritePropertyName("noneText");
            writer.WriteValue(value.NoneText);
        }

        if (value.Options != null && value.Options.Count > 0)
        {
            writer.WritePropertyName("options");
            serializer.Serialize(writer, value.Options);
        }

        if (value.Children != null && value.Children.Count > 0)
        {
            writer.WritePropertyName("children");
            serializer.Serialize(writer, value.Children);
        }

        writer.WriteEndObject();
    }
}

/// <summary>
/// Structured translation data for a module's <see cref="UI.CustomWindow"/>.
/// </summary>
public class CustomWindowTranslationNode
{
    [JsonProperty("name", NullValueHandling = NullValueHandling.Ignore)]
    public string Name { get; set; }

    [JsonProperty("settings", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, SettingTranslationNode> Settings { get; set; }
}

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
    public Dictionary<string, SettingTranslationNode> Settings { get; set; } = new(StringComparer.Ordinal);

    [JsonProperty("customWindows", NullValueHandling = NullValueHandling.Ignore)]
    public Dictionary<string, CustomWindowTranslationNode> CustomWindows { get; set; }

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