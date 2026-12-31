using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.Modules;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Utils;

/// <summary>
/// Summary returned after exporting Markdown module documentation.
/// </summary>
public readonly struct DocsExportResult
{
    public int CategoryFiles { get; }
    public int AddonFiles { get; }
    public int ModuleCount { get; }
    public string OutputDirectory { get; }

    public DocsExportResult(int categoryFiles, int addonFiles, int moduleCount, string outputDirectory)
    {
        CategoryFiles = categoryFiles;
        AddonFiles = addonFiles;
        ModuleCount = moduleCount;
        OutputDirectory = outputDirectory;
    }
}

/// <summary>
/// Exports Markdown documentation for all registered built-in modules (grouped by category)
/// and loaded addon modules (one file per addon) to <c>Magnetar Data/Docs/Modules/</c>.
/// </summary>
public static class ModuleDocsExporter
{
    public static string OutputDir => Path.Combine(PathsManager.DataDir, "Docs", "Modules");

    /// <summary>
    /// Exports Markdown docs for all currently registered modules.
    /// </summary>
    public static DocsExportResult ExportAll(bool includeAddons = true)
    {
        string outDir = OutputDir;
        Directory.CreateDirectory(outDir);

        var modules = ModuleManager.GetModulesSnapshot()
            .Where(m => m != null && !string.IsNullOrWhiteSpace(m.Name))
            .ToArray();

        // Build lookup from Module instance -> AddonInfo
        var moduleToAddon = new Dictionary<Modules.Module, AddonInfo>();
        if (AddonManager.LoadedAddons != null)
        {
            foreach (var addon in AddonManager.LoadedAddons)
            {
                if (addon?.RegisteredModules == null) continue;
                foreach (var mod in addon.RegisteredModules)
                {
                    if (mod != null)
                        moduleToAddon[mod] = addon;
                }
            }
        }

        Assembly coreAssembly = typeof(Modules.Module).Assembly;

        var categoryGroups = new Dictionary<string, List<Modules.Module>>(StringComparer.OrdinalIgnoreCase);
        var addonGroups = new Dictionary<string, (AddonInfo Info, List<Modules.Module> Modules)>(StringComparer.OrdinalIgnoreCase);

        int exportedModules = 0;

        foreach (var mod in modules)
        {
            bool isAddon = moduleToAddon.TryGetValue(mod, out var addonInfo)
                || mod.GetType().Assembly != coreAssembly;

            if (isAddon)
            {
                if (!includeAddons) continue;

                string addonKey = GetAddonDisplayName(addonInfo, mod.GetType().Assembly);
                if (!addonGroups.TryGetValue(addonKey, out var group))
                {
                    group = (addonInfo, new List<Modules.Module>());
                    addonGroups[addonKey] = group;
                }
                group.Modules.Add(mod);
                exportedModules++;
            }
            else
            {
                string catName = string.IsNullOrWhiteSpace(mod.Category?.Name) ? "Uncategorized" : mod.Category.Name;
                if (!categoryGroups.TryGetValue(catName, out var list))
                {
                    list = new List<Modules.Module>();
                    categoryGroups[catName] = list;
                }
                list.Add(mod);
                exportedModules++;
            }
        }

        int categoryFiles = 0;
        foreach (var kvp in categoryGroups.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
        {
            string fileName = $"{Translator.SanitizeFileName(kvp.Key)}.md";
            string filePath = Path.Combine(outDir, fileName);
            string markdown = BuildCategoryMarkdown(kvp.Key, kvp.Value);
            File.WriteAllText(filePath, markdown, Encoding.UTF8);
            categoryFiles++;
        }

        int addonFiles = 0;
        if (includeAddons && addonGroups.Count > 0)
        {
            string addonsDir = Path.Combine(outDir, "Addons");
            Directory.CreateDirectory(addonsDir);

            foreach (var kvp in addonGroups.OrderBy(k => k.Key, StringComparer.OrdinalIgnoreCase))
            {
                string fileName = $"{Translator.SanitizeFileName(kvp.Key)}.md";
                string filePath = Path.Combine(addonsDir, fileName);
                string markdown = BuildAddonMarkdown(kvp.Key, kvp.Value.Info, kvp.Value.Modules);
                File.WriteAllText(filePath, markdown, Encoding.UTF8);
                addonFiles++;
            }
        }

        DebugLogger.Msg($"[DocsExporter] Exported {exportedModules} modules ({categoryFiles} category file(s), {addonFiles} addon file(s)) to '{outDir}'.");
        return new DocsExportResult(categoryFiles, addonFiles, exportedModules, outDir);
    }

    private static string GetAddonDisplayName(AddonInfo info, Assembly fallbackAssembly)
    {
        var primary = info?.AddonInstances?.FirstOrDefault(a => !string.IsNullOrWhiteSpace(a?.Name));
        if (primary != null) return primary.Name.Trim();

        if (!string.IsNullOrWhiteSpace(info?.FileName))
            return Path.GetFileNameWithoutExtension(info.FileName);

        return fallbackAssembly?.GetName().Name ?? "Unknown Addon";
    }

    private static string BuildCategoryMarkdown(string categoryName, List<Modules.Module> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {categoryName}");
        sb.AppendLine();
        sb.AppendLine("> Auto-generated by Magnetar Client Docs Exporter. Do not edit manually.");
        sb.AppendLine();

        foreach (var mod in modules.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
        {
            AppendModuleSection(sb, mod, includeCategoryLine: false);
        }

        return sb.ToString();
    }

    private static string BuildAddonMarkdown(string addonName, AddonInfo info, List<Modules.Module> modules)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {addonName}");
        sb.AppendLine();
        sb.AppendLine("> Auto-generated by Magnetar Client Docs Exporter. Do not edit manually.");
        sb.AppendLine();

        var primary = info?.AddonInstances?.FirstOrDefault();
        if (primary != null)
        {
            if (!string.IsNullOrWhiteSpace(primary.Version))
                sb.AppendLine($"- **Version:** {EscapeInline(primary.Version)}");
            if (!string.IsNullOrWhiteSpace(primary.Author))
                sb.AppendLine($"- **Author:** {EscapeInline(primary.Author)}");
            sb.AppendLine();
        }

        foreach (var mod in modules.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
        {
            AppendModuleSection(sb, mod, includeCategoryLine: true);
        }

        return sb.ToString();
    }

    private static void AppendModuleSection(StringBuilder sb, Modules.Module mod, bool includeCategoryLine)
    {
        sb.AppendLine($"## {EscapeInline(mod.Name)}");
        sb.AppendLine();

        if (includeCategoryLine && !string.IsNullOrWhiteSpace(mod.Category?.Name))
        {
            sb.AppendLine($"**Category:** {EscapeInline(mod.Category.Name)}  ");
        }

        if (!string.IsNullOrWhiteSpace(mod.Description))
        {
            sb.AppendLine(EscapeInline(mod.Description));
            sb.AppendLine();
        }
        else if (includeCategoryLine)
        {
            sb.AppendLine();
        }

        bool hasSettings = mod.Settings != null && mod.Settings.Any(s => s != null && s is not EndCategorySetting);
        if (hasSettings)
        {
            AppendSettingBullets(sb, mod.Settings, depth: 0);
            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("_No settings._");
            sb.AppendLine();
        }

        if (mod.CustomWindows != null)
        {
            foreach (var window in mod.CustomWindows)
            {
                if (window == null) continue;
                bool hasWinSettings = window.Settings != null && window.Settings.Any(s => s != null && s is not EndCategorySetting);
                if (!hasWinSettings) continue;

                string title = string.IsNullOrWhiteSpace(window.Title) ? "Custom Window" : window.Title;
                sb.AppendLine($"### Custom Window: {EscapeInline(title)}");
                sb.AppendLine();
                AppendSettingBullets(sb, window.Settings, depth: 0);
                sb.AppendLine();
            }
        }
    }

    private static void AppendSettingBullets(StringBuilder sb, IEnumerable<Setting> settings, int depth)
    {
        if (settings == null) return;

        foreach (var setting in settings)
        {
            if (setting == null || setting is EndCategorySetting) continue;

            string indent = new string(' ', depth * 2);
            string name = EscapeInline(string.IsNullOrWhiteSpace(setting.Name) ? "(unnamed)" : setting.Name);
            string type = GetSettingTypeName(setting);
            string tooltip = EscapeInline(setting.Tooltip);

            if (!string.IsNullOrEmpty(tooltip))
                sb.AppendLine($"{indent}- **{name}** (`{type}`) — {tooltip}");
            else
                sb.AppendLine($"{indent}- **{name}** (`{type}`)");

            // Recurse into composite/container settings
            if (setting is SectionSetting sec)
            {
                List<Setting> children = null;
                if (sec.Sections != null && sec.Sections.Count > 0 && sec.Sections[0]?.ChildSettings != null)
                {
                    children = sec.Sections[0].ChildSettings;
                }
                else if (sec.TemplateFactory != null)
                {
                    try { children = sec.TemplateFactory(0); } catch { }
                }

                if (children != null && children.Count > 0)
                {
                    AppendSettingBullets(sb, children, depth + 1);
                }
            }
            else if (setting is StyleSetting style && style.ChildSettings != null && style.ChildSettings.Count > 0)
            {
                AppendSettingBullets(sb, style.ChildSettings, depth + 1);
            }
        }
    }

    private static string GetSettingTypeName(Setting setting)
    {
        return setting switch
        {
            BoolSetting => "Bool",
            IntSetting => "Int",
            FloatSetting => "Float",
            StringSetting => "String",
            ColorSetting => "Color",
            BindSetting => "Bind",
            Vector2Setting => "Vector2",
            Vector2IntSetting => "Vector2Int",
            Vector3Setting => "Vector3",
            Vector3IntSetting => "Vector3Int",
            ListStringSetting => "List<String>",
            ButtonSetting => "Button",
            ButtonGroupSetting => "ButtonGroup",
            EntitySelectSetting es => $"EntitySelect ({(es.EntityType.HasValue ? es.EntityType.Value.ToString() : "Custom")})",
            SectionToggleSetting => "SectionToggle",
            SectionSetting => "Section",
            StyleSetting => "Style",
            LabelSetting => "Label",
            CategorySetting => "Category",
            _ => GetFriendlyGenericTypeName(setting.GetType())
        };
    }

    private static string GetFriendlyGenericTypeName(Type type)
    {
        if (!type.IsGenericType)
        {
            string name = type.Name;
            return name.EndsWith("Setting", StringComparison.Ordinal) && name.Length > 7
                ? name.Substring(0, name.Length - 7)
                : name;
        }

        string baseName = type.Name;
        int tickIdx = baseName.IndexOf('`');
        if (tickIdx > 0) baseName = baseName.Substring(0, tickIdx);
        if (baseName.EndsWith("Setting", StringComparison.Ordinal) && baseName.Length > 7)
            baseName = baseName.Substring(0, baseName.Length - 7);

        string args = string.Join(", ", type.GetGenericArguments().Select(a => a.Name));
        return $"{baseName}<{args}>";
    }

    private static string EscapeInline(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        return text.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ").Trim();
    }
}
