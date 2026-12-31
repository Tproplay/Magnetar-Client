using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Magnetar_Client.Api;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Modules;
using Magnetar_Client.UI.Setting;
using UnityEngine;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Handles lookup, querying, resetting, mutating, and context-aware autocomplete
/// for module settings across ".m {module} {setting} ..." and ".m {module} resetsetting ...".
/// </summary>
internal static class ModuleSettingCommandHelper
{
    private readonly struct SettingEntry
    {
        public readonly Setting Setting;
        public readonly string Slug;
        public readonly string SaveKeySlug;

        public SettingEntry(Setting setting, string slug, string saveKeySlug)
        {
            Setting = setting;
            Slug = slug;
            SaveKeySlug = saveKeySlug;
        }
    }

    public static string ToSlug(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        return string.Join("_", name.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
    }

    public static string FormatToken(string token)
    {
        if (string.IsNullOrEmpty(token)) return "\"\"";
        bool needsQuotes = false;
        for (int i = 0; i < token.Length; i++)
        {
            if (char.IsWhiteSpace(token[i]) || token[i] == '"' || token[i] == '\\')
            {
                needsQuotes = true;
                break;
            }
        }
        if (!needsQuotes) return token;

        var sb = new StringBuilder(token.Length + 2);
        sb.Append('"');
        for (int i = 0; i < token.Length; i++)
        {
            char c = token[i];
            if (c == '"' || c == '\\') sb.Append('\\');
            sb.Append(c);
        }
        sb.Append('"');
        return sb.ToString();
    }

    #region Entry Points

    public static string HandleSettingTail(Module target, string[] args)
    {
        if (target == null) return "unknown module.";
        string modSlug = ToSlug(target.Name);
        if (args == null || args.Length == 0)
            return $"usage: .m {modSlug} <on|off|toggle|resetall|resetsetting|setting>";

        if (target.Settings != null && TryFindSetting(target.Settings, args[0], out _))
            return HandleSettingList(target.Settings, args, modSlug);

        if (TryHandleBaseModuleSetting(target, args, modSlug, out string baseResult))
            return baseResult;

        if (target.Settings == null || target.Settings.Count == 0)
            return $"unknown setting '{args[0]}' in {modSlug}.";

        return HandleSettingList(target.Settings, args, modSlug);
    }

    public static string HandleResetSetting(Module target, string[] args)
    {
        if (target == null) return "unknown module.";
        string modSlug = ToSlug(target.Name);
        if (args == null || args.Length == 0)
            return $"usage: .m {modSlug} resetsetting <setting> [<section#> <child>]";

        if (target.Settings != null && TryFindSetting(target.Settings, args[0], out _))
            return HandleResetInList(target.Settings, args, modSlug);

        if (IsKeybindToken(args[0]) && target.KeyBind != null)
        {
            if (args.Length > 1)
                return $"unexpected argument '{args[1]}' for resetting {modSlug}.keybind.";
            if (target.KeyBind.IsDisabled)
                return $"{modSlug}.keybind is currently disabled.";

            target.KeyBind.Reset();
            return $"{modSlug}.keybind -> reset ({target.KeyBind.GetBindString()})";
        }

        if (IsHoldModeToken(args[0]))
        {
            if (args.Length > 1)
                return $"unexpected argument '{args[1]}' for resetting {modSlug}.hold_mode.";

            target.HoldMode = target.DefaultHoldMode;
            return $"{modSlug}.hold_mode -> reset ({(target.HoldMode ? "on" : "off")})";
        }

        if (target.Settings == null || target.Settings.Count == 0)
            return $"unknown setting '{args[0]}' in {modSlug}.";

        return HandleResetInList(target.Settings, args, modSlug);
    }

    public static IEnumerable<ConsoleSuggestion> GetTailSuggestions(
        ConsoleCommandContext context,
        Module target,
        string[] completedRemaining)
    {
        if (target == null) yield break;

        if (completedRemaining.Length == 0)
        {
            if (target.Settings != null)
            {
                foreach (var s in GetSuggestionsForList(context, target.Settings, completedRemaining, 0))
                    yield return s;
            }

            if (target.KeyBind != null && (target.Settings == null || !TryFindSetting(target.Settings, "keybind", out _)))
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} keybind",
                    DisplayText = "keybind",
                    Description = target.KeyBind.GetBindString()
                };
            }

            if (target.Settings == null || !TryFindSetting(target.Settings, "hold_mode", out _))
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} hold_mode",
                    DisplayText = "hold_mode",
                    Description = target.HoldMode ? "on" : "off"
                };
            }

            yield break;
        }

        if (target.Settings != null && TryFindSetting(target.Settings, completedRemaining[0], out _))
        {
            foreach (var s in GetSuggestionsForList(context, target.Settings, completedRemaining, 0))
                yield return s;
            yield break;
        }

        if (completedRemaining.Length == 1)
        {
            if (IsKeybindToken(completedRemaining[0]) && target.KeyBind != null)
            {
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} bind", DisplayText = "bind", Description = "press key/combo to bind" };
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} none", DisplayText = "none", Description = "clear keybind" };
                yield return Placeholder("<Key+Key>", $"current: {target.KeyBind.GetBindString()} (use ?key)");
            }
            else if (IsHoldModeToken(completedRemaining[0]))
            {
                foreach (var s in BuildBoolSuggestions(context, target.HoldMode))
                    yield return s;
            }
        }
    }

    public static IEnumerable<ConsoleSuggestion> GetResetSuggestions(
        ConsoleCommandContext context,
        Module target,
        string[] completedRemaining)
    {
        if (target == null) yield break;

        if (target.Settings != null)
        {
            foreach (var s in GetResetSuggestionsForList(context, target.Settings, completedRemaining, 0))
                yield return s;
        }

        if (completedRemaining.Length == 0)
        {
            if (target.KeyBind != null && (target.Settings == null || !TryFindSetting(target.Settings, "keybind", out _)))
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} keybind",
                    DisplayText = "keybind",
                    Description = target.KeyBind.GetBindString()
                };
            }

            if (target.Settings == null || !TryFindSetting(target.Settings, "hold_mode", out _))
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} hold_mode",
                    DisplayText = "hold_mode",
                    Description = target.HoldMode ? "on" : "off"
                };
            }
        }
    }

    private static bool TryHandleBaseModuleSetting(Module target, string[] args, string modSlug, out string result)
    {
        result = null;
        string token = args[0];

        if (IsKeybindToken(token) && target.KeyBind != null)
        {
            string path = $"{modSlug}.keybind";
            if (args.Length == 1)
            {
                result = $"{path} = {target.KeyBind.GetBindString()}";
                return true;
            }

            if (target.KeyBind.IsDisabled)
            {
                result = $"{path} is currently disabled.";
                return true;
            }

            result = HandleBindSetting(target.KeyBind, Slice(args, 1), path);
            return true;
        }

        if (IsHoldModeToken(token))
        {
            string path = $"{modSlug}.hold_mode";
            if (args.Length == 1)
            {
                result = $"{path} = {(target.HoldMode ? "on" : "off")}";
                return true;
            }

            if (!TryParseBoolAction(args[1], target.HoldMode, out bool enabled))
            {
                result = $"expected on/off/true/false/toggle for {path}";
                return true;
            }

            target.HoldMode = enabled;
            result = $"{path} -> {(target.HoldMode ? "on" : "off")}";
            return true;
        }

        return false;
    }

    private static bool IsKeybindToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        string compact = token.Trim().ToLowerInvariant().Replace("_", "").Replace(" ", "");
        return compact == "keybind";
    }

    private static bool IsHoldModeToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        string compact = token.Trim().ToLowerInvariant().Replace("_", "").Replace(" ", "");
        return compact == "holdmode";
    }

    #endregion

    #region Recursive Execution

    private static string HandleSettingList(List<Setting> settings, string[] args, string pathLabel)
    {
        if (!TryFindSetting(settings, args[0], out SettingEntry entry))
            return $"unknown setting '{args[0]}' in {pathLabel}.";

        Setting setting = entry.Setting;
        string settingPath = $"{pathLabel}.{entry.Slug}";

        // Query mode: no value arguments provided.
        if (args.Length == 1)
            return FormatQueryResult(setting, settingPath);

        string[] rest = Slice(args, 1);

        // Container settings recurse cleanly even before IsDisabled checks for read-only queries.
        if (setting is SectionSetting sectionSetting)
            return HandleSectionSetting(sectionSetting, rest, settingPath);

        if (setting is StyleSetting styleSetting)
            return HandleStyleSetting(styleSetting, rest, settingPath);

        if (setting.IsDisabled)
            return $"{settingPath} is currently disabled.";

        if (setting is BoolSetting boolSetting)
            return HandleBoolSetting(boolSetting, rest, settingPath);

        if (setting is IntSetting intSetting)
            return HandleIntSetting(intSetting, rest, settingPath);

        if (setting is FloatSetting floatSetting)
            return HandleFloatSetting(floatSetting, rest, settingPath);

        if (setting is StringSetting stringSetting)
            return HandleStringSetting(stringSetting, rest, settingPath);

        if (setting is ColorSetting colorSetting)
            return HandleColorSetting(colorSetting, rest, settingPath);

        if (setting is BindSetting bindSetting)
            return HandleBindSetting(bindSetting, rest, settingPath);

        if (setting is Vector2Setting v2Setting)
            return HandleVector2Setting(v2Setting, rest, settingPath);

        if (setting is Vector2IntSetting v2iSetting)
            return HandleVector2IntSetting(v2iSetting, rest, settingPath);

        if (setting is Vector3Setting v3Setting)
            return HandleVector3Setting(v3Setting, rest, settingPath);

        if (setting is Vector3IntSetting v3iSetting)
            return HandleVector3IntSetting(v3iSetting, rest, settingPath);

        if (setting is ListStringSetting listSetting)
            return HandleListStringSetting(listSetting, rest, settingPath);

        if (setting is BaseSelectSetting selectSetting)
            return HandleSelectSetting(selectSetting, rest, settingPath);

        // SingleSelectSetting<T> inherits from BaseMultiSelectSetting, so check it FIRST.
        if (setting is BaseMultiSelectSetting multiBase)
        {
            if (IsSingleSelectSetting(multiBase))
                return HandleSingleSelectSetting(multiBase, rest, settingPath);

            return HandleMultiSelectSetting(multiBase, rest, settingPath);
        }

        if (setting is CategorySetting categorySetting)
            return HandleCategorySetting(categorySetting, rest, settingPath);

        return $"{settingPath} ({setting.GetType().Name}) cannot be modified via console.";
    }

    private static string HandleResetInList(List<Setting> settings, string[] args, string pathLabel)
    {
        if (!TryFindSetting(settings, args[0], out SettingEntry entry))
            return $"unknown setting '{args[0]}' in {pathLabel}.";

        Setting setting = entry.Setting;
        string settingPath = $"{pathLabel}.{entry.Slug}";

        if (args.Length > 1)
        {
            if (setting is SectionSetting sec)
            {
                if (!TryParseSectionIndex(sec, args[1], settingPath, out int index, out string error))
                    return error;

                if (args.Length == 2)
                    return $"usage: resetsetting {entry.Slug} {index + 1} <child_setting>";

                return HandleResetInList(sec.Sections[index].ChildSettings, Slice(args, 2), $"{settingPath}[{index + 1}]");
            }

            if (setting is StyleSetting style)
            {
                string result = HandleResetInList(style.ChildSettings, Slice(args, 1), settingPath);
                style.MarkDirty();
                return result;
            }

            return $"unexpected argument '{args[1]}' for resetting {settingPath}.";
        }

        if (!setting.CanReset)
            return $"{settingPath} cannot be reset.";

        if (setting.IsDisabled)
            return $"{settingPath} is currently disabled.";

        setting.Reset();
        return $"{settingPath} -> reset ({FormatCompactValue(setting)})";
    }

    private static string HandleSectionSetting(SectionSetting sec, string[] args, string path)
    {
        if (string.Equals(args[0], "new", StringComparison.OrdinalIgnoreCase))
        {
            if (sec.IsDisabled)
                return $"{path} is currently disabled.";

            if (!sec.AllowAdd)
                return $"{path} does not allow adding sections.";

            if (sec.MaxSections != -1 && sec.Sections.Count >= sec.MaxSections)
                return $"{path} reached max sections ({sec.MaxSections}).";

            SectionInstance created = sec.AddSection();
            if (created == null)
                return $"failed to add section to {path}.";

            return $"{path} added #{sec.Sections.Count} ({created.Title})";
        }

        if (sec.Sections == null || sec.Sections.Count == 0)
            return $"{path} has no sections.";

        if (!TryParseSectionIndex(sec, args[0], path, out int index, out string error))
            return error;

        SectionInstance instance = sec.Sections[index];
        string secPath = $"{path}[{index + 1}]";

        if (args.Length == 1)
        {
            var children = GetEditableEntries(instance.ChildSettings).Select(e => e.Slug).ToList();
            string toggleInfo = sec is SectionToggleSetting ? $"enabled={(instance.IsEnabled ? "on" : "off")}, " : "";
            return $"{secPath} ({instance.Title}): {toggleInfo}settings=[{string.Join(", ", children)}]";
        }

        // SectionToggleSetting exposes a virtual "enabled" property per section.
        if (sec is SectionToggleSetting secToggle && string.Equals(args[1], "enabled", StringComparison.OrdinalIgnoreCase))
        {
            if (args.Length == 2)
                return $"{secPath}.enabled = {(instance.IsEnabled ? "on" : "off")}";

            if (sec.IsDisabled)
                return $"{secPath} is currently disabled.";

            if (!TryParseBoolAction(args[2], instance.IsEnabled, out bool enabled))
                return $"expected on/off/true/false/toggle for {secPath}.enabled";

            if (instance.IsEnabled != enabled)
            {
                instance.IsEnabled = enabled;
                secToggle.OnSectionToggled?.Invoke(instance, enabled);
            }
            return $"{secPath}.enabled -> {(instance.IsEnabled ? "on" : "off")}";
        }

        if (sec.IsDisabled && args.Length > 2)
            return $"{path} is currently disabled.";

        return HandleSettingList(instance.ChildSettings, Slice(args, 1), secPath);
    }

    private static string HandleStyleSetting(StyleSetting style, string[] args, string path)
    {
        if (style.IsDisabled && args.Length > 1)
            return $"{path} is currently disabled.";

        string result = HandleSettingList(style.ChildSettings, args, path);
        if (args.Length > 1) style.MarkDirty();
        return result;
    }

    #endregion

    #region Per-Type Handlers

    private static string HandleBoolSetting(BoolSetting setting, string[] args, string path)
    {
        if (!TryParseBoolAction(args[0], setting.Value, out bool parsed))
            return $"expected on/off/true/false/toggle for {path}";

        setting.Value = parsed;
        return $"{path} -> {(setting.Value ? "on" : "off")}";
    }

    private static string HandleCategorySetting(CategorySetting setting, string[] args, string path)
    {
        string raw = args[0].Trim().ToLowerInvariant();
        bool parsed;
        if (raw is "expanded" or "expand" or "open")
            parsed = true;
        else if (raw is "collapsed" or "collapse" or "close")
            parsed = false;
        else if (!TryParseBoolAction(raw, setting.IsExpanded, out parsed))
            return $"expected on/off/expanded/collapsed/toggle for {path}";

        setting.IsExpanded = parsed;
        return $"{path} -> {(setting.IsExpanded ? "expanded" : "collapsed")}";
    }

    private static string HandleIntSetting(IntSetting setting, string[] args, string path)
    {
        if (!int.TryParse(args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            return $"expected int for {path}";

        int min = (setting.TrueMin == 0 && setting.TrueMax == 0) ? int.MinValue : setting.TrueMin;
        int max = (setting.TrueMin == 0 && setting.TrueMax == 0) ? int.MaxValue : setting.TrueMax;
        if (max < min) max = int.MaxValue;

        if (parsed < min || parsed > max)
            return $"{path} must be between {min} and {max}.";

        setting.PendingValue = null;
        setting.DragValue = null;
        setting.Value = parsed;
        return $"{path} -> {setting.Value}";
    }

    private static string HandleFloatSetting(FloatSetting setting, string[] args, string path)
    {
        if (!TryParseFloat(args[0], out float parsed))
            return $"expected float for {path}";

        float min = (setting.TrueMin == 0f && setting.TrueMax == 0f) ? float.MinValue : setting.TrueMin;
        float max = (setting.TrueMin == 0f && setting.TrueMax == 0f) ? float.MaxValue : setting.TrueMax;
        if (max < min) max = float.MaxValue;

        if (parsed < min || parsed > max)
            return $"{path} must be between {min.ToString("0.###", CultureInfo.InvariantCulture)} and {max.ToString("0.###", CultureInfo.InvariantCulture)}.";

        setting.PendingValue = null;
        setting.DragValue = null;
        setting.Value = parsed;
        return $"{path} -> {setting.Value.ToString($"0.{new string('0', Math.Max(0, setting.DecimalPlaces))}", CultureInfo.InvariantCulture)}";
    }

    private static string HandleStringSetting(StringSetting setting, string[] args, string path)
    {
        string value = args.Length == 1 ? args[0] : string.Join(" ", args);
        setting.Value = value;
        return $"{path} -> \"{setting.Value}\"";
    }

    private static string HandleColorSetting(ColorSetting setting, string[] args, string path)
    {
        string input = string.Join("", args);
        if (!ColorSetting.TryParseColor(input, out Color color))
            return $"invalid color '{input}' for {path}. expected hex like #RRGGBB or #RRGGBBAA.";

        setting.Value = color;
        return $"{path} -> {ColorSetting.ColorToHex(setting.Value, setting.SupportAlpha)}";
    }

    private static string HandleBindSetting(BindSetting setting, string[] args, string path)
    {
        if (args.Length == 1 && string.Equals(args[0], "bind", StringComparison.OrdinalIgnoreCase))
        {
            ConsoleKeyCapture.Start(capturedKeys =>
            {
                if (setting.IsDisabled)
                {
                    ConsoleCommandRegistry.EmitWarning($"{path} is currently disabled.");
                    return;
                }

                setting.BindKeys = capturedKeys;
                ConsoleCommandRegistry.EmitOutput($"{path} -> {setting.GetBindString()}");
            });
            return $"press any key or key combo to bind to {path}...";
        }

        string combined = string.Join("+", args).Trim();
        if (string.Equals(combined, "none", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(combined, "clear", StringComparison.OrdinalIgnoreCase))
        {
            setting.BindKeys = new List<KeyCode>();
            return $"{path} -> None";
        }

        string[] parts = combined.Split(new[] { '+', ',' }, StringSplitOptions.RemoveEmptyEntries);
        var keys = new List<KeyCode>(parts.Length);
        for (int i = 0; i < parts.Length; i++)
        {
            string part = parts[i].Trim();
            if (!Enum.TryParse(part, ignoreCase: true, out KeyCode kc) || kc == KeyCode.None)
                return $"unknown KeyCode '{part}' for {path}. use ?key to inspect key names.";

            if (!keys.Contains(kc))
                keys.Add(kc);
        }

        setting.BindKeys = keys;
        return $"{path} -> {setting.GetBindString()}";
    }

    private static string HandleVector2Setting(Vector2Setting setting, string[] args, string path)
    {
        if (!TryParseFloats(args, 2, out float[] vals))
            return $"expected 2 floats (e.g. \"1,2\" or \"1 2\") for {path}.";

        setting.Value = new Vector2(vals[0], vals[1]);
        return $"{path} -> ({setting.Value.x.ToString("0.##", CultureInfo.InvariantCulture)}, {setting.Value.y.ToString("0.##", CultureInfo.InvariantCulture)})";
    }

    private static string HandleVector2IntSetting(Vector2IntSetting setting, string[] args, string path)
    {
        if (!TryParseInts(args, 2, out int[] vals))
            return $"expected 2 ints (e.g. \"1,2\" or \"1 2\") for {path}.";

        setting.Value = new Vector2Int(vals[0], vals[1]);
        return $"{path} -> ({setting.Value.x}, {setting.Value.y})";
    }

    private static string HandleVector3Setting(Vector3Setting setting, string[] args, string path)
    {
        if (!TryParseFloats(args, 3, out float[] vals))
            return $"expected 3 floats (e.g. \"1,2,3\" or \"1 2 3\") for {path}.";

        setting.Value = new Vector3(vals[0], vals[1], vals[2]);
        return $"{path} -> ({setting.Value.x.ToString("0.##", CultureInfo.InvariantCulture)}, {setting.Value.y.ToString("0.##", CultureInfo.InvariantCulture)}, {setting.Value.z.ToString("0.##", CultureInfo.InvariantCulture)})";
    }

    private static string HandleVector3IntSetting(Vector3IntSetting setting, string[] args, string path)
    {
        if (!TryParseInts(args, 3, out int[] vals))
            return $"expected 3 ints (e.g. \"1,2,3\" or \"1 2 3\") for {path}.";

        setting.Value = new Vector3Int(vals[0], vals[1], vals[2]);
        return $"{path} -> ({setting.Value.x}, {setting.Value.y}, {setting.Value.z})";
    }

    private static string HandleListStringSetting(ListStringSetting setting, string[] args, string path)
    {
        string action = args[0].Trim().ToLowerInvariant();
        switch (action)
        {
            case "add":
                if (args.Length < 2) return $"usage: {path} add <text>";
                if (setting.Values.Count >= setting.MaxCount)
                    return $"{path} reached max count ({setting.MaxCount}).";

                string toAdd = args.Length == 2 ? args[1] : string.Join(" ", Slice(args, 1));
                setting.Values.Add(toAdd);
                setting.OnValueChanged?.Invoke(setting.Values);
                return $"{path} added \"{toAdd}\" ({setting.Values.Count}/{setting.MaxCount})";

            case "remove":
                if (args.Length < 2) return $"usage: {path} remove <index|text>";
                string remArg = args.Length == 2 ? args[1] : string.Join(" ", Slice(args, 1));

                if (int.TryParse(remArg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) &&
                    idx >= 1 && idx <= setting.Values.Count)
                {
                    string removed = setting.Values[idx - 1];
                    setting.Values.RemoveAt(idx - 1);
                    setting.OnValueChanged?.Invoke(setting.Values);
                    return $"{path} removed #{idx} (\"{removed}\")";
                }

                int matchIdx = setting.Values.FindIndex(v => string.Equals(v, remArg, StringComparison.OrdinalIgnoreCase));
                if (matchIdx >= 0)
                {
                    string removed = setting.Values[matchIdx];
                    setting.Values.RemoveAt(matchIdx);
                    setting.OnValueChanged?.Invoke(setting.Values);
                    return $"{path} removed \"{removed}\"";
                }

                return $"item '{remArg}' not found in {path}.";

            case "clear":
                int count = setting.Values.Count;
                setting.Values.Clear();
                setting.OnValueChanged?.Invoke(setting.Values);
                return $"{path} cleared ({count} item(s) removed)";

            default:
                return $"expected add/remove/clear for {path}.";
        }
    }

    private static string HandleSelectSetting(BaseSelectSetting setting, string[] args, string path)
    {
        string input = args.Length == 1 ? args[0] : string.Join(" ", args);
        if (!TryResolveSelectOption(setting, input, out object key, out string displayName))
            return $"unknown option '{input}' for {path}.";

        setting.SetValueRaw(key);
        return $"{path} -> {FormatOptionLabel(displayName, key)}";
    }

    private static string HandleSingleSelectSetting(BaseMultiSelectSetting setting, string[] args, string path)
    {
        string input = args.Length == 1 ? args[0] : string.Join(" ", args);
        if (string.Equals(input, "none", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(input, "clear", StringComparison.OrdinalIgnoreCase))
        {
            if (!setting.AllowNone)
                return $"{path} does not allow clearing to None.";

            setting.ClearSelections();
            return $"{path} -> None";
        }

        if (!TryResolveMultiSelectOption(setting, input, out object key, out string displayName, out string internalName))
            return $"unknown option '{input}' for {path}.";

        if (setting.IsBlacklisted(key, internalName))
            return $"option '{displayName}' is blacklisted in {path}.";

        setting.SelectRaw(key);
        return $"{path} -> {FormatOptionLabel(displayName, key)}";
    }

    private static string HandleMultiSelectSetting(BaseMultiSelectSetting setting, string[] args, string path)
    {
        string action = args[0].Trim().ToLowerInvariant();
        if (action == "clear")
        {
            int count = setting.SelectedCount;
            setting.DeselectAll();
            return $"{path} cleared ({count} deselected)";
        }

        if (action != "add" && action != "remove")
            return $"expected add/remove/clear for {path}.";

        if (args.Length < 2)
            return $"usage: {path} {action} <key|name>";

        string optionInput = args.Length == 2 ? args[1] : string.Join(" ", Slice(args, 1));
        if (!TryResolveMultiSelectOption(setting, optionInput, out object key, out string displayName, out string internalName))
            return $"unknown option '{optionInput}' for {path}.";

        string label = FormatOptionLabel(displayName, key);
        if (action == "add")
        {
            if (setting.IsBlacklisted(key, internalName))
                return $"option '{displayName}' is blacklisted in {path}.";

            if (setting.IsSelectedRaw(key))
                return $"{path} already contains {label}.";

            if (setting.MaxSelection != -1 && setting.SelectedCount >= setting.MaxSelection)
                return $"{path} reached max selection ({setting.MaxSelection}).";

            setting.SelectRaw(key);
            return $"{path} + {label} [{setting.SelectedCount} selected]";
        }

        if (!setting.IsSelectedRaw(key))
            return $"{path} does not contain {label}.";

        setting.DeselectRaw(key);
        return $"{path} - {label} [{setting.SelectedCount} selected]";
    }

    #endregion

    #region Autocomplete Suggestions

    private static IEnumerable<ConsoleSuggestion> GetSuggestionsForList(
        ConsoleCommandContext context,
        List<Setting> settings,
        string[] completedRemaining,
        int offset)
    {
        if (settings == null || settings.Count == 0) yield break;

        if (completedRemaining.Length <= offset)
        {
            foreach (var entry in GetEditableEntries(settings))
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} {FormatToken(entry.Slug)}",
                    DisplayText = entry.Slug,
                    Description = FormatCompactValue(entry.Setting)
                };
            }
            yield break;
        }

        if (!TryFindSetting(settings, completedRemaining[offset], out SettingEntry matched))
            yield break;

        int nextOffset = offset + 1;
        Setting setting = matched.Setting;

        if (setting is SectionSetting sec)
        {
            if (completedRemaining.Length <= nextOffset)
            {
                if (!sec.IsDisabled && sec.AllowAdd && (sec.MaxSections == -1 || sec.Sections.Count < sec.MaxSections))
                {
                    yield return new ConsoleSuggestion
                    {
                        InsertText = $"{context.BasePath} new",
                        DisplayText = "new",
                        Description = "add section"
                    };
                }

                for (int i = 0; i < sec.Sections.Count; i++)
                {
                    string num = (i + 1).ToString(CultureInfo.InvariantCulture);
                    yield return new ConsoleSuggestion
                    {
                        InsertText = $"{context.BasePath} {num}",
                        DisplayText = num,
                        Description = sec.Sections[i].Title ?? $"Section #{num}"
                    };
                }
                yield break;
            }

            if (string.Equals(completedRemaining[nextOffset], "new", StringComparison.OrdinalIgnoreCase))
                yield break;

            if (!int.TryParse(completedRemaining[nextOffset], NumberStyles.Integer, CultureInfo.InvariantCulture, out int secNum) ||
                secNum < 1 || secNum > sec.Sections.Count)
            {
                yield break;
            }

            SectionInstance instance = sec.Sections[secNum - 1];
            int childOffset = nextOffset + 1;

            if (sec is SectionToggleSetting && completedRemaining.Length <= childOffset)
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} enabled",
                    DisplayText = "enabled",
                    Description = instance.IsEnabled ? "on" : "off"
                };
            }

            if (sec is SectionToggleSetting &&
                completedRemaining.Length > childOffset &&
                string.Equals(completedRemaining[childOffset], "enabled", StringComparison.OrdinalIgnoreCase))
            {
                if (completedRemaining.Length == childOffset + 1)
                {
                    foreach (var s in BuildBoolSuggestions(context, instance.IsEnabled))
                        yield return s;
                }
                yield break;
            }

            foreach (var s in GetSuggestionsForList(context, instance.ChildSettings, completedRemaining, childOffset))
                yield return s;
            yield break;
        }

        if (setting is StyleSetting style)
        {
            foreach (var s in GetSuggestionsForList(context, style.ChildSettings, completedRemaining, nextOffset))
                yield return s;
            yield break;
        }

        if (setting is BaseMultiSelectSetting ms && !IsSingleSelectSetting(ms))
        {
            if (completedRemaining.Length <= nextOffset)
            {
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} add", DisplayText = "add", Description = "select option" };
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} remove", DisplayText = "remove", Description = "deselect option" };
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} clear", DisplayText = "clear", Description = $"clear ({ms.SelectedCount})" };
                yield break;
            }

            if (completedRemaining.Length == nextOffset + 1)
            {
                string action = completedRemaining[nextOffset].Trim().ToLowerInvariant();
                if (action == "add" || action == "remove")
                {
                    bool wantSelected = action == "remove";
                    foreach (var opt in ms.GetRenderableOptions())
                    {
                        if (ms.IsSelectedRaw(opt.Key) != wantSelected) continue;
                        string keyStr = FormatToken(opt.Key?.ToString() ?? "");
                        yield return new ConsoleSuggestion
                        {
                            InsertText = $"{context.BasePath} {keyStr}",
                            DisplayText = opt.Key?.ToString() ?? "",
                            Description = opt.DisplayName ?? opt.InternalName ?? ""
                        };
                    }
                }
            }
            yield break;
        }

        if (setting is ListStringSetting listSetting)
        {
            if (completedRemaining.Length <= nextOffset)
            {
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} add", DisplayText = "add", Description = "append item" };
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} remove", DisplayText = "remove", Description = "remove item" };
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} clear", DisplayText = "clear", Description = $"clear ({listSetting.Values.Count})" };
                yield break;
            }

            if (completedRemaining.Length == nextOffset + 1 &&
                string.Equals(completedRemaining[nextOffset], "remove", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < listSetting.Values.Count; i++)
                {
                    string num = (i + 1).ToString(CultureInfo.InvariantCulture);
                    yield return new ConsoleSuggestion
                    {
                        InsertText = $"{context.BasePath} {num}",
                        DisplayText = num,
                        Description = listSetting.Values[i] ?? ""
                    };
                }
            }
            else if (completedRemaining.Length == nextOffset + 1 &&
                     string.Equals(completedRemaining[nextOffset], "add", StringComparison.OrdinalIgnoreCase))
            {
                yield return Placeholder("<text: string>", $"{listSetting.Values.Count}/{listSetting.MaxCount}");
            }
            yield break;
        }

        // All remaining settings accept a value right after the setting token.
        if (completedRemaining.Length > nextOffset) yield break;

        if (setting is BoolSetting b)
        {
            foreach (var s in BuildBoolSuggestions(context, b.Value))
                yield return s;
        }
        else if (setting is CategorySetting cat)
        {
            yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} on", DisplayText = "on", Description = cat.IsExpanded ? "current" : "expand" };
            yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} off", DisplayText = "off", Description = !cat.IsExpanded ? "current" : "collapse" };
            yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} toggle", DisplayText = "toggle", Description = "flip state" };
        }
        else if (setting is IntSetting intS)
        {
            yield return Placeholder("<value: int>", $"current: {intS.Value}");
        }
        else if (setting is FloatSetting floatS)
        {
            yield return Placeholder("<value: float>", $"current: {floatS.Value.ToString("0.###", CultureInfo.InvariantCulture)}");
        }
        else if (setting is StringSetting strS)
        {
            yield return Placeholder("<value: string>", $"current: \"{strS.Value}\"");
        }
        else if (setting is ColorSetting colS)
        {
            yield return Placeholder("<#RRGGBB[AA]>", $"current: {ColorSetting.ColorToHex(colS.Value, colS.SupportAlpha)}");
        }
        else if (setting is BindSetting bindS)
        {
            yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} bind", DisplayText = "bind", Description = "press key/combo to bind" };
            yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} none", DisplayText = "none", Description = "clear keybind" };
            yield return Placeholder("<Key+Key>", $"current: {bindS.GetBindString()} (use ?key)");
        }
        else if (setting is Vector2Setting or Vector2IntSetting)
        {
            yield return Placeholder("<x, y>", $"current: {FormatCompactValue(setting)}");
        }
        else if (setting is Vector3Setting or Vector3IntSetting)
        {
            yield return Placeholder("<x, y, z>", $"current: {FormatCompactValue(setting)}");
        }
        else if (setting is BaseSelectSetting sel)
        {
            foreach (var opt in sel.GetRenderableOptions())
            {
                string keyStr = opt.Key?.ToString() ?? "";
                string desc = opt.DisplayName ?? "";
                if (sel.IsSelectedRaw(opt.Key)) desc = string.IsNullOrEmpty(desc) ? "current" : $"{desc} (current)";
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} {FormatToken(keyStr)}",
                    DisplayText = keyStr,
                    Description = desc
                };
            }
        }
        else if (setting is BaseMultiSelectSetting single && IsSingleSelectSetting(single))
        {
            if (single.AllowNone)
            {
                yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} none", DisplayText = "none", Description = single.SelectedCount == 0 ? "current" : "clear" };
            }

            foreach (var opt in single.GetRenderableOptions())
            {
                string keyStr = opt.Key?.ToString() ?? "";
                string desc = opt.DisplayName ?? opt.InternalName ?? "";
                if (single.IsSelectedRaw(opt.Key)) desc = string.IsNullOrEmpty(desc) ? "current" : $"{desc} (current)";
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} {FormatToken(keyStr)}",
                    DisplayText = keyStr,
                    Description = desc
                };
            }
        }
    }

    private static IEnumerable<ConsoleSuggestion> GetResetSuggestionsForList(
        ConsoleCommandContext context,
        List<Setting> settings,
        string[] completedRemaining,
        int offset)
    {
        if (settings == null || settings.Count == 0) yield break;

        if (completedRemaining.Length <= offset)
        {
            foreach (var entry in GetEditableEntries(settings))
            {
                if (!entry.Setting.CanReset) continue;
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{context.BasePath} {FormatToken(entry.Slug)}",
                    DisplayText = entry.Slug,
                    Description = FormatCompactValue(entry.Setting)
                };
            }
            yield break;
        }

        if (!TryFindSetting(settings, completedRemaining[offset], out SettingEntry matched))
            yield break;

        int nextOffset = offset + 1;
        if (matched.Setting is SectionSetting sec)
        {
            if (completedRemaining.Length <= nextOffset)
            {
                for (int i = 0; i < sec.Sections.Count; i++)
                {
                    string num = (i + 1).ToString(CultureInfo.InvariantCulture);
                    yield return new ConsoleSuggestion
                    {
                        InsertText = $"{context.BasePath} {num}",
                        DisplayText = num,
                        Description = sec.Sections[i].Title ?? $"Section #{num}"
                    };
                }
                yield break;
            }

            if (int.TryParse(completedRemaining[nextOffset], NumberStyles.Integer, CultureInfo.InvariantCulture, out int secNum) &&
                secNum >= 1 && secNum <= sec.Sections.Count)
            {
                foreach (var s in GetResetSuggestionsForList(context, sec.Sections[secNum - 1].ChildSettings, completedRemaining, nextOffset + 1))
                    yield return s;
            }
        }
        else if (matched.Setting is StyleSetting style)
        {
            foreach (var s in GetResetSuggestionsForList(context, style.ChildSettings, completedRemaining, nextOffset))
                yield return s;
        }
    }

    private static IEnumerable<ConsoleSuggestion> BuildBoolSuggestions(ConsoleCommandContext context, bool current)
    {
        yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} on", DisplayText = "on", Description = current ? "current" : "enable" };
        yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} off", DisplayText = "off", Description = !current ? "current" : "disable" };
        yield return new ConsoleSuggestion { InsertText = $"{context.BasePath} toggle", DisplayText = "toggle", Description = "flip state" };
    }

    private static ConsoleSuggestion Placeholder(string display, string description)
    {
        return new ConsoleSuggestion
        {
            InsertText = "",
            DisplayText = display,
            Description = description ?? "",
            IsInsertable = false
        };
    }

    #endregion

    #region Lookup & Formatting Helpers

    private static List<SettingEntry> GetEditableEntries(List<Setting> settings)
    {
        var result = new List<SettingEntry>();
        if (settings == null) return result;

        var usedSlugs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < settings.Count; i++)
        {
            Setting s = settings[i];
            if (s == null || string.IsNullOrWhiteSpace(s.Name)) continue;
            if (s is LabelSetting or EndCategorySetting or ButtonSetting or ButtonGroupSetting) continue;

            string baseSlug = ToSlug(s.Name);
            if (string.IsNullOrEmpty(baseSlug)) continue;
            if (s is CategorySetting && !baseSlug.EndsWith("_category", StringComparison.OrdinalIgnoreCase))
            {
                baseSlug += "_category";
            }

            string slug = baseSlug;
            if (!usedSlugs.Add(slug))
            {
                int counter = 2;
                while (!usedSlugs.Add($"{baseSlug}_{counter}"))
                {
                    counter++;
                }
                slug = $"{baseSlug}_{counter}";
            }

            string saveKeySlug = ToSlug(s.SaveKey);
            result.Add(new SettingEntry(s, slug, saveKeySlug));
        }
        return result;
    }

    private static bool TryFindSetting(List<Setting> settings, string input, out SettingEntry matched)
    {
        matched = default;
        if (settings == null || string.IsNullOrWhiteSpace(input)) return false;

        string normalized = input.Trim().ToLowerInvariant();
        string slugInput = ToSlug(normalized);
        string compact = normalized.Replace("_", "").Replace(" ", "");

        var entries = GetEditableEntries(settings);

        // 1. Exact disambiguated slug match (e.g. "damage_2").
        for (int i = 0; i < entries.Count; i++)
        {
            if (string.Equals(entries[i].Slug, slugInput, StringComparison.OrdinalIgnoreCase))
            {
                matched = entries[i];
                return true;
            }
        }

        // 2. Match raw Name, SaveKey, or compact (ignoring spaces/underscores).
        for (int i = 0; i < entries.Count; i++)
        {
            SettingEntry entry = entries[i];
            string rawName = entry.Setting.Name.Trim().ToLowerInvariant();
            string rawSlug = ToSlug(rawName);
            if (rawName == normalized ||
                rawSlug == slugInput ||
                rawName.Replace(" ", "") == compact ||
                entry.SaveKeySlug == slugInput ||
                string.Equals(entry.Setting.SaveKey, input.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                matched = entry;
                return true;
            }
        }

        return false;
    }

    private static bool TryResolveSelectOption(BaseSelectSetting setting, string input, out object key, out string displayName)
    {
        key = null;
        displayName = null;
        if (setting == null || string.IsNullOrWhiteSpace(input)) return false;

        string trimmed = input.Trim();
        string slug = ToSlug(trimmed);
        string compact = trimmed.ToLowerInvariant().Replace("_", "").Replace(" ", "");

        (object Key, string DisplayName)? nameMatch = null;
        foreach (var opt in setting.GetRenderableOptions())
        {
            string keyStr = opt.Key?.ToString() ?? "";
            if (string.Equals(keyStr, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                key = opt.Key;
                displayName = opt.DisplayName ?? keyStr;
                return true;
            }

            if (nameMatch == null && !string.IsNullOrEmpty(opt.DisplayName))
            {
                string optSlug = ToSlug(opt.DisplayName);
                string optCompact = opt.DisplayName.ToLowerInvariant().Replace("_", "").Replace(" ", "");
                if (string.Equals(opt.DisplayName, trimmed, StringComparison.OrdinalIgnoreCase) ||
                    optSlug == slug ||
                    optCompact == compact)
                {
                    nameMatch = opt;
                }
            }
        }

        if (nameMatch.HasValue)
        {
            key = nameMatch.Value.Key;
            displayName = nameMatch.Value.DisplayName;
            return true;
        }

        return false;
    }

    private static bool TryResolveMultiSelectOption(
        BaseMultiSelectSetting setting,
        string input,
        out object key,
        out string displayName,
        out string internalName)
    {
        key = null;
        displayName = null;
        internalName = null;
        if (setting == null || string.IsNullOrWhiteSpace(input)) return false;

        string trimmed = input.Trim();
        string slug = ToSlug(trimmed);
        string compact = trimmed.ToLowerInvariant().Replace("_", "").Replace(" ", "");

        (object Key, string DisplayName, string InternalName)? nameMatch = null;
        foreach (var opt in setting.GetRenderableOptions())
        {
            string keyStr = opt.Key?.ToString() ?? "";
            if (string.Equals(keyStr, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                key = opt.Key;
                displayName = opt.DisplayName ?? opt.InternalName ?? keyStr;
                internalName = opt.InternalName;
                return true;
            }

            if (nameMatch == null)
            {
                if (MatchesName(opt.InternalName, trimmed, slug, compact) ||
                    MatchesName(opt.DisplayName, trimmed, slug, compact))
                {
                    nameMatch = opt;
                }
            }
        }

        if (nameMatch.HasValue)
        {
            key = nameMatch.Value.Key;
            displayName = nameMatch.Value.DisplayName ?? nameMatch.Value.InternalName ?? key?.ToString() ?? "";
            internalName = nameMatch.Value.InternalName;
            return true;
        }

        return false;
    }

    private static bool MatchesName(string candidate, string raw, string slug, string compact)
    {
        if (string.IsNullOrEmpty(candidate)) return false;
        return string.Equals(candidate, raw, StringComparison.OrdinalIgnoreCase) ||
               ToSlug(candidate) == slug ||
               candidate.ToLowerInvariant().Replace("_", "").Replace(" ", "") == compact;
    }

    private static bool IsSingleSelectSetting(BaseMultiSelectSetting setting)
    {
        Type t = setting?.GetType();
        while (t != null)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(SingleSelectSetting<>))
                return true;
            t = t.BaseType;
        }
        return false;
    }

    private static string FormatOptionLabel(string displayName, object key)
    {
        string keyStr = key?.ToString() ?? "";
        if (string.IsNullOrEmpty(displayName))
            return keyStr;

        if (string.IsNullOrEmpty(keyStr) ||
            string.Equals(displayName, keyStr, StringComparison.OrdinalIgnoreCase) ||
            displayName.TrimEnd().EndsWith($"({keyStr})", StringComparison.OrdinalIgnoreCase))
        {
            return displayName;
        }

        return $"{displayName} ({keyStr})";
    }

    private static string FormatQueryResult(Setting setting, string path)
    {
        if (setting is BaseMultiSelectSetting ms && !IsSingleSelectSetting(ms))
        {
            var selected = ms.GetRenderableOptions()
                .Where(o => ms.IsSelectedRaw(o.Key))
                .Select(o => FormatOptionLabel(o.DisplayName, o.Key))
                .ToList();

            return selected.Count == 0
                ? $"{path} = [] (0 selected)"
                : $"{path} = [{string.Join(", ", selected)}]";
        }

        if (setting is ListStringSetting list)
        {
            return list.Values.Count == 0
                ? $"{path} = [] (0/{list.MaxCount})"
                : $"{path} = [{string.Join(", ", list.Values.Select((v, idx) => $"{idx + 1}:\"{v}\""))}]";
        }

        if (setting is SectionSetting sec)
        {
            var labels = sec.Sections
                .Select((s, i) => sec is SectionToggleSetting
                    ? $"{i + 1}:{s.Title}({(s.IsEnabled ? "on" : "off")})"
                    : $"{i + 1}:{s.Title}")
                .ToList();
            return $"{path} ({sec.Sections.Count} section(s)): [{string.Join(", ", labels)}]";
        }

        if (setting is StyleSetting style)
        {
            var childSlugs = GetEditableEntries(style.ChildSettings).Select(e => e.Slug);
            return $"{path} (style): [{string.Join(", ", childSlugs)}]";
        }

        return $"{path} = {FormatCompactValue(setting)}";
    }

    private static string FormatCompactValue(Setting setting)
    {
        if (setting is BoolSetting b) return b.Value ? "on" : "off";
        if (setting is IntSetting i) return i.Value.ToString(CultureInfo.InvariantCulture);
        if (setting is FloatSetting f) return f.Value.ToString($"0.{new string('0', Math.Max(0, f.DecimalPlaces))}", CultureInfo.InvariantCulture);
        if (setting is StringSetting s) return $"\"{s.Value}\"";
        if (setting is ColorSetting c) return ColorSetting.ColorToHex(c.Value, c.SupportAlpha);
        if (setting is BindSetting bind) return bind.GetBindString();
        if (setting is Vector2Setting v2) return $"({v2.Value.x.ToString("0.##", CultureInfo.InvariantCulture)}, {v2.Value.y.ToString("0.##", CultureInfo.InvariantCulture)})";
        if (setting is Vector2IntSetting v2i) return $"({v2i.Value.x}, {v2i.Value.y})";
        if (setting is Vector3Setting v3) return $"({v3.Value.x.ToString("0.##", CultureInfo.InvariantCulture)}, {v3.Value.y.ToString("0.##", CultureInfo.InvariantCulture)}, {v3.Value.z.ToString("0.##", CultureInfo.InvariantCulture)})";
        if (setting is Vector3IntSetting v3i) return $"({v3i.Value.x}, {v3i.Value.y}, {v3i.Value.z})";
        if (setting is ListStringSetting list) return $"{list.Values.Count}/{list.MaxCount} items";
        if (setting is BaseSelectSetting sel) return sel.CurrentValueDisplayName;
        if (setting is BaseMultiSelectSetting ms)
        {
            if (IsSingleSelectSetting(ms))
            {
                string primary = ms.GetPrimarySelectedDisplayName();
                return string.IsNullOrEmpty(primary) ? "None" : primary;
            }
            return $"{ms.SelectedCount} selected";
        }
        if (setting is SectionSetting sec) return $"{sec.Sections.Count} section(s)";
        if (setting is StyleSetting) return "style";
        if (setting is CategorySetting cat) return cat.IsExpanded ? "expanded" : "collapsed";
        return setting?.GetType().Name ?? "";
    }

    private static bool TryParseSectionIndex(SectionSetting sec, string token, string path, out int zeroBasedIndex, out string error)
    {
        zeroBasedIndex = -1;
        error = null;

        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num))
        {
            error = $"expected 1-based section number for {path} (1..{sec.Sections.Count}).";
            return false;
        }

        if (num < 1 || num > sec.Sections.Count)
        {
            error = $"section #{num} out of range for {path} (valid: 1..{sec.Sections.Count}).";
            return false;
        }

        zeroBasedIndex = num - 1;
        return true;
    }

    private static bool TryParseBoolAction(string token, bool current, out bool result)
    {
        result = current;
        if (string.IsNullOrWhiteSpace(token)) return false;
        switch (token.Trim().ToLowerInvariant())
        {
            case "on":
            case "true":
            case "1":
                result = true;
                return true;
            case "off":
            case "false":
            case "0":
                result = false;
                return true;
            case "toggle":
                result = !current;
                return true;
            default:
                return false;
        }
    }

    private static bool TryParseFloat(string s, out float result)
    {
        result = 0f;
        if (string.IsNullOrWhiteSpace(s)) return false;
        return float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result);
    }

    private static bool TryParseFloats(string[] args, int expectedCount, out float[] values)
    {
        values = null;
        string[] parts = string.Join(",", args).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != expectedCount) return false;

        values = new float[expectedCount];
        for (int i = 0; i < expectedCount; i++)
        {
            if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }
        return true;
    }

    private static bool TryParseInts(string[] args, int expectedCount, out int[] values)
    {
        values = null;
        string[] parts = string.Join(",", args).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != expectedCount) return false;

        values = new int[expectedCount];
        for (int i = 0; i < expectedCount; i++)
        {
            if (!int.TryParse(parts[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                return false;
        }
        return true;
    }

    private static string[] Slice(string[] source, int start)
    {
        if (source == null || start >= source.Length) return Array.Empty<string>();
        int count = source.Length - start;
        var result = new string[count];
        Array.Copy(source, start, result, 0, count);
        return result;
    }

    #endregion
}
