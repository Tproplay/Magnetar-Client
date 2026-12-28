using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Magnetar_Client.Api.PathsManager;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.UI.Themes;

/// <summary>
/// Manages the Theme colors and styles
/// </summary>
public static class ThemeManager
{
    private static string _theme = "Magnetar Default";
    public static string Theme
    {
        get => _theme;
        set
        {
            if (string.Equals(_theme, value, System.StringComparison.OrdinalIgnoreCase))
                return;

            _theme = value;
            ApplyTheme(_theme);
        }
    }

    #region Direct Accessors
    public static Color BackgroundColor => ThemeData.BackgroundColor;
    public static Color AccentColor => ThemeData.AccentColor;
    public static Color LightBackgroundColor => ThemeData.LightBackgroundColor;
    public static Color TextWhite => ThemeData.TextWhite;
    public static Color TextDim => ThemeData.TextDim;
    public static Color DimColor => ThemeData.DimColor;
    public static Color NefLineColor => ThemeData.NefLineColor;
    public static Color NefNodeColor => ThemeData.NefNodeColor;
    public static Color SettingOnColor => ThemeData.SettingOnColor;
    public static Color SettingOffColor => ThemeData.SettingOffColor;
    public static Color EntitySelectOnColor => ThemeData.EntitySelectOnColor;
    public static Color EntitySelectOffColor => ThemeData.EntitySelectOffColor;
    public static Color SeparatorColor => ThemeData.SeparatorColor;
    public static Color RichTextColor => ThemeData.RichTextColor;
    public static Color TooltipBorderColor => ThemeData.TooltipBorderColor;
    public static Color ScreenSpaceBgNormal => ThemeData.ScreenSpaceBgNormal;
    public static Color ScreenSpaceBgHover => ThemeData.ScreenSpaceBgHover;
    public static Color ScreenSpaceBorderColor => ThemeData.ScreenSpaceBorderColor;
    public static Color ConsoleWindowBg => ThemeData.ConsoleWindowBg;
    public static Color ConsoleTitleBg => ThemeData.ConsoleTitleBg;
    public static Color ConsoleTitleText => ThemeData.ConsoleTitleText;
    public static Color ConsoleInputBg => ThemeData.ConsoleInputBg;
    public static Color ConsoleInputText => ThemeData.ConsoleInputText;
    public static Color ConsoleBorderColor => ThemeData.ConsoleBorderColor;
    public static Color ConsoleCommandText => ThemeData.ConsoleCommandText;
    public static Color ConsoleOutputText => ThemeData.ConsoleOutputText;
    public static Color ConsoleWarningText => ThemeData.ConsoleWarningText;

    public static Dictionary<string, ThemeDefinition> LoadedThemes => ThemeData.LoadedThemes;
    public static ThemeDefinition InternalDefaultTheme => ThemeData.InternalDefaultTheme;
    public static ThemeDefinition MeteorPurpleTemplate => ThemeData.MeteorPurpleTemplate;
    #endregion

    #region GUIStyle Registries
    public static GUIStyle TopBarStyle { get; private set; }
    public static GUIStyle TopBarActiveStyle { get; private set; }
    public static GUIStyle CategoryWindowStyle { get; private set; }
    public static GUIStyle CategoryHeaderStyle { get; private set; }
    public static GUIStyle CategoryModuleOffStyle { get; private set; }
    public static GUIStyle CategoryModuleOnStyle { get; private set; }
    public static GUIStyle CloseButtonStyle { get; private set; }
    public static GUIStyle SettingsWndowBgStyle { get; private set; }
    public static GUIStyle SettingsWndowStyle { get; private set; }
    public static GUIStyle SettingsDescriptionStyle { get; private set; }
    public static GUIStyle SettingTextStyle { get; private set; }
    public static GUIStyle SettingAuthorStyle { get; private set; }
    public static GUIStyle SettingOff { get; private set; }
    public static GUIStyle SettingOn { get; private set; }
    public static GUIStyle EntitySelectOff { get; private set; }
    public static GUIStyle EntitySelectOn { get; private set; }
    public static GUIStyle SettingLabelStyle { get; private set; }
    public static GUIStyle ButtonSettingStyle { get; private set; }
    public static GUIStyle ResetButtonStyle { get; private set; }
    public static GUIStyle ListAddButtonStyle { get; private set; }
    public static GUIStyle ListRemoveButtonStyle { get; private set; }
    public static GUIStyle SeparatorStyle { get; private set; }
    public static GUIStyle SeparatorTextStyle { get; private set; }
    public static GUIStyle TextStyle { get; private set; }
    public static GUIStyle TextRichStyle { get; private set; }
    public static GUIStyle TextHighlightedStyle { get; private set; }
    public static GUIStyle DimBackgroundStyle { get; private set; }
    public static GUIStyle HUDElementStyle { get; private set; }
    public static GUIStyle HUDElementTextColor { get; private set; }
    public static GUIStyle HUDElementBackgroundStyle { get; private set; }
    public static GUIStyle NEFLineStyle { get; private set; }
    public static GUIStyle NEFNodeStyle { get; private set; }
    public static GUIStyle SliderTrackOffStyle { get; private set; }
    public static GUIStyle SliderTrackOnStyle { get; private set; }
    public static GUIStyle SliderThumbStyle { get; private set; }
    public static GUIStyle SectionGroupHeaderStyle { get; private set; }
    public static GUIStyle SectionHeaderStyle { get; private set; }
    public static GUIStyle SectionRemoveButtonStyle { get; private set; }
    public static GUIStyle SectionAddButtonStyle { get; private set; }
    public static GUIStyle MultiSelectCountTextStyle { get; private set; }
    public static GUIStyle TooltipStyle { get; private set; }
    public static GUIStyle TooltipBorderStyle { get; private set; }
    public static GUIStyle ConsoleWindowStyle { get; private set; }
    public static GUIStyle ConsoleTitleBarStyle { get; private set; }
    public static GUIStyle ConsoleInputStyle { get; private set; }
    public static GUIStyle ConsoleLogStyle { get; private set; }
    public static GUIStyle ConsoleBorderStyle { get; private set; }
    
    #endregion

    #region Base Sizing Constants
    private const int TopBarFontSize = 14;
    private const int TopBarPaddingLR = 10;
    private const int TopBarPaddingTB = 5;

    private const int ModuleFontSize = 12;
    private const int ModulePaddingLeft = 10;

    private const int ModuleWindowFontSize = 21;
    private const int ModuleWindowPaddingTop = 3;

    private const int SettingsWindowFontSize = 21;

    private const int SettingFontSize = 12;
    private const int SettingPaddingLeft = 10;

    private const int DescriptionFontSize = 14;
    private const int DescriptionPaddingLR = 5;
    private const int DescriptionPaddingTB = 2;

    private const int SettingDescriptionFontSize = 14;
    private const int SettingDescriptionPaddingLR = 5;
    private const int SettingDescriptionPaddingTB = 2;

    private const int AuthorFontSize = 15;
    private const int AuthorPaddingLeft = 10;

    private const float SeparatorFixedHeight = 1f;
    private const int HUDElementFontSize = 18;

    private const int NEFNodePaddingLR = 2;
    private const int NEFNodePaddingTop = 2;
    private const int NEFNodePaddingBottom = 5;

    private const int TextFontSize = 13;
    private const int TooltipFontSize = 12;
    private const int TooltipPaddingLR = 8;
    private const int TooltipPaddingTB = 5;
    private const int ConsoleTitleFontSize = 13;
    private const int ConsoleLogFontSize = 12;
    #endregion

    private static float _lastScale = -1f;
    private static float _lastElementScale = -1f;

    private static bool _initialized;
    

    public static void Init()
    {
        _initialized = true;
        BuildEmptyStyles();
        LoadThemes();
        ApplyTheme(Theme);

        _lastScale = -1f;
        _lastElementScale = -1f;

        ServiceRegistry.Register(new ThemeService());
    }

    public static void LoadThemes()
    {
        ThemeData.LoadedThemes.Clear();

        // Internal Theme
        ThemeData.LoadedThemes[ThemeData.InternalDefaultTheme.Name] = ThemeData.InternalDefaultTheme;

        try
        {
            // Dump built-in theme templates if their files do not exist
            foreach (var builtIn in ThemeData.BuiltInTemplates)
            {
                string templatePath = Path.Combine(ThemesDir, $"{builtIn.Name}.json");
                if (!File.Exists(templatePath))
                {
                    string json = JsonConvert.SerializeObject(builtIn, Formatting.Indented);
                    File.WriteAllText(templatePath, json);
                    ThemeData.LoadedThemes[builtIn.Name] = builtIn;
                    GUILogger.Msg($"Dumped '{builtIn.Name}.json' template to {ThemesDir}");
                }
            }

            // Load all themes from the Themes directory
            string[] files = Directory.GetFiles(ThemesDir, "*.json");
            foreach (var file in files)
            {
                try
                {
                    string json = File.ReadAllText(file);
                    var def = JsonConvert.DeserializeObject<ThemeDefinition>(json);
                    if (def != null && !string.IsNullOrWhiteSpace(def.Name))
                    {
                        string themeKey = def.Name.Trim();
                        if (string.Equals(themeKey, ThemeData.InternalDefaultTheme.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            GUILogger.Warning($"Ignoring '{Path.GetFileName(file)}': 'Magnetar Default' is hardcoded and cannot be modified.");
                            continue;
                        }

                        ThemeData.LoadedThemes[themeKey] = def;
                    }
                }
                catch (Exception ex)
                {
                    GUILogger.Error($"Error loading theme file '{Path.GetFileName(file)}': {ex.Message}");
                }
            }

            // Fallback ensure all built-in themes are registered even if disk loading failed
            foreach (var builtIn in ThemeData.BuiltInTemplates)
            {
                if (!ThemeData.LoadedThemes.ContainsKey(builtIn.Name))
                {
                    ThemeData.LoadedThemes[builtIn.Name] = builtIn;
                }
            }
        }
        catch (Exception ex)
        {
            GUILogger.Error($"Error handling Themes directory: {ex.Message}");
            foreach (var builtIn in ThemeData.BuiltInTemplates)
            {
                ThemeData.LoadedThemes[builtIn.Name] = builtIn;
            }
        }
    }

    public static void RegisterTheme(ThemeDefinition theme, bool applyImmediately = false)
    {
        if (theme == null || string.IsNullOrWhiteSpace(theme.Name))
        {
            DebugLogger.Error("[ThemeManager] Cannot register a null or unnamed theme.");
            return;
        }

        string themeKey = theme.Name.Trim();

        if (string.Equals(themeKey, ThemeData.InternalDefaultTheme.Name, StringComparison.OrdinalIgnoreCase))
        {
            DebugLogger.Warning("[ThemeManager] 'Magnetar Default' is immutable and cannot be overwritten.");
            return;
        }

        ThemeData.LoadedThemes[themeKey] = theme;

        if (GUIManager.ThemeSetting != null)
        {
            GUIManager.RefreshThemeOptions();
        }

        if (applyImmediately)
        {
            ApplyTheme(themeKey);
        }

        DebugLogger.Msg($"[ThemeManager] Registered theme: '{themeKey}'");
    }

    public static void ApplyTheme(string themeName)
    {
        if (!_initialized) return;

        if (!ThemeData.LoadedThemes.TryGetValue(themeName, out var theme))
        {
            theme = ThemeData.InternalDefaultTheme;
            themeName = ThemeData.InternalDefaultTheme.Name;
        }

        var d = ThemeData.InternalDefaultTheme;

        void ApplyElement(GUIStyle style, ElementStyleTheme t, ElementStyleTheme fallback)
        {
            var text = ThemeData.ResolveState(t?.Text, fallback?.Text);
            var bg = ThemeData.ResolveState(t?.BackgroundColor, fallback?.BackgroundColor);

            Texture2D normBg = ThemeData.GetTex(bg.normal);
            Texture2D hovBg = ThemeData.GetTex(bg.hover);
            Texture2D actBg = ThemeData.GetTex(bg.active);

            style.normal.textColor = text.normal;
            style.hover.textColor = text.hover;
            style.active.textColor = text.active;
            style.focused.textColor = text.hover;
            style.onNormal.textColor = text.normal;
            style.onHover.textColor = text.hover;
            style.onActive.textColor = text.active;
            style.onFocused.textColor = text.hover;

            style.normal.background = normBg;
            style.hover.background = hovBg;
            style.active.background = actBg;
            style.focused.background = hovBg;
            style.onNormal.background = normBg;
            style.onHover.background = hovBg;
            style.onActive.background = actBg;
            style.onFocused.background = hovBg;
        }

        void ApplyWindow(GUIStyle style, WindowStyleTheme w, WindowStyleTheme fallback)
        {
            Color txt = ThemeData.ParseColor(w?.Text, fallback?.Text);
            Color bg = ThemeData.ParseColor(w?.BackgroundColor, fallback?.BackgroundColor);
            Texture2D bgTex = ThemeData.GetTex(bg);

            style.normal.textColor = txt;
            style.hover.textColor = txt;
            style.active.textColor = txt;
            style.focused.textColor = txt;
            style.onNormal.textColor = txt;
            style.onHover.textColor = txt;
            style.onActive.textColor = txt;
            style.onFocused.textColor = txt;

            style.normal.background = bgTex;
            style.hover.background = bgTex;
            style.active.background = bgTex;
            style.focused.background = bgTex;
            style.onNormal.background = bgTex;
            style.onHover.background = bgTex;
            style.onActive.background = bgTex;
            style.onFocused.background = bgTex;
        }

        // 1. Top Bar
        ApplyElement(TopBarStyle, theme.TopBarOff, d.TopBarOff);
        ApplyElement(TopBarActiveStyle, theme.TopBarActive, d.TopBarActive);

        // 2. Category Windows
        ApplyWindow(CategoryWindowStyle, theme.CategoryWindow, d.CategoryWindow);
        ApplyElement(CategoryHeaderStyle, theme.CategoryHeader, d.CategoryHeader);
        ApplyElement(CategoryModuleOffStyle, theme.CategoryModuleOff, d.CategoryModuleOff);
        ApplyElement(CategoryModuleOnStyle, theme.CategoryModuleOn, d.CategoryModuleOn);

        // 3. Settings Window & Close Button
        ApplyElement(CloseButtonStyle, theme.CloseButton, d.CloseButton);

        string rawWindowBg = theme.SettingsWindow?.WindowBackground
                             ?? theme.CategoryWindow?.BackgroundColor
                             ?? d.SettingsWindow.WindowBackground;
        Texture2D winBgTex = ThemeData.GetTex(ThemeData.ParseColor(rawWindowBg, d.SettingsWindow.WindowBackground));
        SettingsWndowBgStyle.normal.background = winBgTex;
        SettingsWndowBgStyle.hover.background = winBgTex;
        SettingsWndowBgStyle.active.background = winBgTex;
        SettingsWndowBgStyle.focused.background = winBgTex;
        SettingsWndowBgStyle.onNormal.background = winBgTex;
        SettingsWndowBgStyle.onHover.background = winBgTex;
        SettingsWndowBgStyle.onActive.background = winBgTex;
        SettingsWndowBgStyle.onFocused.background = winBgTex;

        ApplyWindow(SettingsWndowStyle, theme.SettingsWindow, d.SettingsWindow);

        // 4. Setting Toggles
        ApplyElement(SettingOff, theme.SettingOff, d.SettingOff);
        ApplyElement(SettingOn, theme.SettingOn, d.SettingOn);
        ApplyElement(EntitySelectOff, theme.EntitySelectOff, d.EntitySelectOff ?? d.SettingOff);
        ApplyElement(EntitySelectOn, theme.EntitySelectOn, d.EntitySelectOn ?? d.SettingOn);

        // 5. Action Buttons
        ApplyElement(ButtonSettingStyle, theme.ButtonSetting, d.ButtonSetting);
        ApplyElement(ResetButtonStyle, theme.ResetButton, d.ResetButton);
        ApplyElement(ListAddButtonStyle, theme.ListAddButton, d.ListAddButton);
        ApplyElement(ListRemoveButtonStyle, theme.ListRemoveButton, d.ListRemoveButton);

        // 6. Section Settings
        ApplyElement(SectionGroupHeaderStyle, theme.Section?.GroupHeader, d.Section?.GroupHeader ?? d.CategoryHeader);
        ApplyElement(SectionHeaderStyle, theme.Section?.SectionHeader, d.Section?.SectionHeader ?? d.CategoryModuleOff);
        ApplyElement(SectionRemoveButtonStyle, theme.Section?.RemoveButton, d.Section?.RemoveButton ?? d.ListRemoveButton ?? d.SettingOff);
        ApplyElement(SectionAddButtonStyle, theme.Section?.AddButton, d.Section?.AddButton ?? d.SettingOn);

        // 7. Typography
        SettingsDescriptionStyle.normal.textColor = ThemeData.ParseColor(theme.Typography?.Description, d.Typography.Description);
        SettingLabelStyle.normal.textColor = ThemeData.ParseColor(theme.Typography?.Label, d.Typography.Label);
        MultiSelectCountTextStyle.normal.textColor = SettingLabelStyle.normal.textColor;
        SettingAuthorStyle.normal.textColor = ThemeData.ParseColor(theme.Typography?.Author, d.Typography.Author);

        Color baseText = ThemeData.ParseColor(theme.Typography?.Text, d.Typography.Text);
        SettingTextStyle.normal.textColor = baseText;
        TextStyle.normal.textColor = baseText;
        TextRichStyle.normal.textColor = baseText;
        TextRichStyle.hover.textColor = baseText;

        TextHighlightedStyle.normal.textColor = ThemeData.ParseColor(theme.Typography?.HighlightText, d.Typography.HighlightText);
        Texture2D hiBgTex = ThemeData.GetTex(ThemeData.ParseColor(theme.Typography?.HighlightBackground, d.Typography.HighlightBackground));
        TextHighlightedStyle.normal.background = hiBgTex;
        TextHighlightedStyle.hover.background = hiBgTex;

        // 8. Separators & HUD
        SeparatorStyle.normal.background = ThemeData.GetTex(ThemeData.ParseColor(theme.Misc?.Separator, d.Misc.Separator));
        Color sepTextColor = ThemeData.ParseColor(theme.Misc?.SeparatorText ?? theme.Typography?.Secondary, d.Typography.Secondary);
        SeparatorTextStyle.normal.textColor = sepTextColor;
        DimBackgroundStyle.normal.background = ThemeData.GetTex(ThemeData.ParseColor(theme.Misc?.DimBackground, d.Misc.DimBackground));
        HUDElementTextColor.normal.textColor = ThemeData.ParseColor(theme.HUD?.TextColor, d.HUD.TextColor);
        HUDElementStyle.normal.textColor = HUDElementTextColor.normal.textColor;
        Color hudBgColor = ThemeData.ParseColor(
            theme.HUD?.BackgroundColor ?? theme.CategoryModuleOff?.BackgroundColor?.Normal,
            d.HUD?.BackgroundColor ?? d.CategoryModuleOff.BackgroundColor.Normal);
        HUDElementBackgroundStyle.normal.background = ThemeData.GetTex(hudBgColor);

        // 9. NEF
        NEFLineStyle.normal.background = ThemeData.GetTex(ThemeData.ParseColor(theme.NEF?.LineColor, d.NEF.LineColor));
        NEFNodeStyle.normal.background = ThemeData.GetTex(ThemeData.ParseColor(theme.NEF?.NodeBackground, d.NEF.NodeBackground));

        // 10. Slider
        Color trackOffColor = ThemeData.ParseColor(theme.Slider?.TrackOff ?? theme.SettingOff?.BackgroundColor?.Normal, d.Slider.TrackOff);
        Color trackOnColor = ThemeData.ParseColor(theme.Slider?.TrackOn ?? theme.SettingOn?.BackgroundColor?.Normal, d.Slider.TrackOn);
        Color thumbColor = ThemeData.ParseColor(theme.Slider?.Thumb ?? theme.SettingOn?.BackgroundColor?.Normal, d.Slider.Thumb);
        Color thumbHoverColor = ThemeData.ParseColor(theme.Slider?.ThumbHover ?? theme.Slider?.Thumb ?? theme.SettingOn?.BackgroundColor?.Hover, d.Slider.ThumbHover);

        SliderTrackOffStyle.normal.background = ThemeData.GetTex(trackOffColor);
        SliderTrackOnStyle.normal.background = ThemeData.GetTex(trackOnColor);

        SliderThumbStyle.normal.background = ThemeData.GetCircleTex(thumbColor);
        SliderThumbStyle.hover.background = ThemeData.GetCircleTex(thumbHoverColor);
        SliderThumbStyle.active.background = ThemeData.GetCircleTex(thumbHoverColor);

        // 11. Tooltip
        Color tooltipText = ThemeData.ParseColor(theme.Tooltip?.Text ?? theme.Typography?.Text, d.Tooltip.Text);
        Color tooltipBg = ThemeData.ParseColor(theme.Tooltip?.BackgroundColor ?? theme.SettingsWindow?.WindowBackground, d.Tooltip.BackgroundColor);
        Color tooltipBorder = ThemeData.ParseColor(theme.Tooltip?.BorderColor ?? theme.CategoryModuleOn?.BackgroundColor?.Normal, d.Tooltip.BorderColor);

        Texture2D tooltipBgTex = ThemeData.GetTex(tooltipBg);
        Texture2D tooltipBorderTex = ThemeData.GetTex(tooltipBorder);

        TooltipStyle.normal.textColor = tooltipText;
        TooltipStyle.hover.textColor = tooltipText;
        TooltipStyle.normal.background = tooltipBgTex;
        TooltipStyle.hover.background = tooltipBgTex;
        TooltipBorderStyle.normal.background = tooltipBorderTex;
        ThemeData.TooltipBorderColor = tooltipBorder;

        // 12. ScreenSpace
        var ssBg = ThemeData.ResolveState(theme.ScreenSpace?.BackgroundColor, d.ScreenSpace.BackgroundColor);
        Color ssBorder = ThemeData.ParseColor(theme.ScreenSpace?.BorderColor ?? theme.CategoryModuleOn?.BackgroundColor?.Normal, d.ScreenSpace.BorderColor);
        ThemeData.ScreenSpaceBgNormal = ssBg.normal;
        ThemeData.ScreenSpaceBgHover = ssBg.hover;
        ThemeData.ScreenSpaceBorderColor = ssBorder;

        // 13. Console Window
        var dc = d.Console;
        var tc = theme.Console;
        Color consoleWinBg = ThemeData.ParseColor(tc?.WindowBackground ?? theme.SettingsWindow?.WindowBackground, dc.WindowBackground);
        Color consoleTitleBg = ThemeData.ParseColor(tc?.TitleBarBackground ?? theme.CategoryHeader?.BackgroundColor?.Normal, dc.TitleBarBackground);
        Color consoleTitleText = ThemeData.ParseColor(tc?.TitleBarText ?? theme.CategoryHeader?.Text?.Normal, dc.TitleBarText);
        Color consoleInputBg = ThemeData.ParseColor(tc?.InputBackground ?? theme.SettingOff?.BackgroundColor?.Normal, dc.InputBackground);
        Color consoleInputText = ThemeData.ParseColor(tc?.InputText ?? theme.Typography?.Text, dc.InputText);
        Color consoleBorder = ThemeData.ParseColor(tc?.BorderColor ?? theme.CategoryModuleOn?.BackgroundColor?.Normal, dc.BorderColor);
        Color consoleCmdText = ThemeData.ParseColor(tc?.CommandText ?? theme.Typography?.RichText, dc.CommandText);
        Color consoleOutText = ThemeData.ParseColor(tc?.OutputText ?? theme.Typography?.Text, dc.OutputText);
        Color consoleWarnText = ThemeData.ParseColor(tc?.WarningText ?? theme.ListRemoveButton?.Text?.Normal, dc.WarningText);

        ThemeData.ConsoleWindowBg = consoleWinBg;
        ThemeData.ConsoleTitleBg = consoleTitleBg;
        ThemeData.ConsoleTitleText = consoleTitleText;
        ThemeData.ConsoleInputBg = consoleInputBg;
        ThemeData.ConsoleInputText = consoleInputText;
        ThemeData.ConsoleBorderColor = consoleBorder;
        ThemeData.ConsoleCommandText = consoleCmdText;
        ThemeData.ConsoleOutputText = consoleOutText;
        ThemeData.ConsoleWarningText = consoleWarnText;

        Texture2D consoleWinTex = ThemeData.GetTex(consoleWinBg);
        Texture2D consoleTitleTex = ThemeData.GetTex(consoleTitleBg);
        Texture2D consoleInputTex = ThemeData.GetTex(consoleInputBg);
        Texture2D consoleBorderTex = ThemeData.GetTex(consoleBorder);

        ConsoleWindowStyle.normal.background = consoleWinTex;
        ConsoleWindowStyle.hover.background = consoleWinTex;
        ConsoleWindowStyle.active.background = consoleWinTex;
        ConsoleWindowStyle.focused.background = consoleWinTex;
        ConsoleWindowStyle.onNormal.background = consoleWinTex;
        ConsoleWindowStyle.onHover.background = consoleWinTex;
        ConsoleWindowStyle.onActive.background = consoleWinTex;
        ConsoleWindowStyle.onFocused.background = consoleWinTex;

        ConsoleTitleBarStyle.normal.background = consoleTitleTex;
        ConsoleTitleBarStyle.normal.textColor = consoleTitleText;
        ConsoleTitleBarStyle.hover.background = consoleTitleTex;
        ConsoleTitleBarStyle.hover.textColor = consoleTitleText;

        ConsoleInputStyle.normal.background = consoleInputTex;
        ConsoleInputStyle.normal.textColor = consoleInputText;
        ConsoleInputStyle.focused.background = consoleInputTex;
        ConsoleInputStyle.focused.textColor = consoleInputText;

        ConsoleLogStyle.normal.textColor = consoleOutText;
        ConsoleBorderStyle.normal.background = consoleBorderTex;

        // Update Runtime Colors on ThemeData
        var catModOffBg = ThemeData.ResolveState(theme.CategoryModuleOff?.BackgroundColor, d.CategoryModuleOff.BackgroundColor);
        var catModOnBg = ThemeData.ResolveState(theme.CategoryModuleOn?.BackgroundColor, d.CategoryModuleOn.BackgroundColor);
        var catModOffText = ThemeData.ResolveState(theme.CategoryModuleOff?.Text, d.CategoryModuleOff.Text);
        var tbOffBg = ThemeData.ResolveState(theme.TopBarOff?.BackgroundColor, d.TopBarOff.BackgroundColor);

        ThemeData.AccentColor = catModOnBg.normal;
        ThemeData.AccentHoverColor = catModOnBg.hover;
        ThemeData.BackgroundColor = ThemeData.ParseColor(theme.CategoryWindow?.BackgroundColor, d.CategoryWindow.BackgroundColor);
        ThemeData.LightBackgroundColor = catModOffBg.normal;
        ThemeData.TextWhite = baseText;
        ThemeData.TextDim = catModOffText.normal;
        ThemeData.HoverColor = catModOffBg.hover;
        ThemeData.ActiveColor = tbOffBg.active;
        ThemeData.DimColor = ThemeData.ParseColor(theme.Misc?.DimBackground, d.Misc.DimBackground);
        ThemeData.NefLineColor = ThemeData.ParseColor(theme.NEF?.LineColor, d.NEF.LineColor);
        ThemeData.NefNodeColor = ThemeData.ParseColor(theme.NEF?.NodeBackground, d.NEF.NodeBackground);
        ThemeData.SettingOnColor = catModOnBg.normal;
        ThemeData.SettingOffColor = catModOffBg.normal;
        ThemeData.EntitySelectOnColor = ThemeData.ParseColor(theme.EntitySelectOn?.BackgroundColor?.Normal, d.EntitySelectOn?.BackgroundColor?.Normal ?? d.SettingOn.BackgroundColor.Normal);
        ThemeData.EntitySelectOffColor = ThemeData.ParseColor(theme.EntitySelectOff?.BackgroundColor?.Normal, d.EntitySelectOff?.BackgroundColor?.Normal ?? d.SettingOff.BackgroundColor.Normal);
        ThemeData.SeparatorColor = ThemeData.ParseColor(theme.Misc?.Separator, d.Misc.Separator);
        ThemeData.RichTextColor = ThemeData.ParseColor(theme.Typography?.RichText, d.Typography.RichText);

        _lastScale = -1f;
        _lastElementScale = -1f;
        Rescale();

        ServiceRegistry.NotifyThemeChanged();
    }

    private static void SetOffset(RectOffset ro, int left, int right, int top, int bottom)
    {
        if (ro == null) return;
        ro.left = left;
        ro.right = right;
        ro.top = top;
        ro.bottom = bottom;
    }

    private static void BuildEmptyStyles()
    {
        TopBarStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        TopBarActiveStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        CategoryWindowStyle = new GUIStyle { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
        CategoryHeaderStyle = new GUIStyle { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
        CategoryModuleOffStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft };
        CategoryModuleOnStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft };
        CloseButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        SettingsWndowBgStyle = new GUIStyle();
        SettingsWndowStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        SettingOff = new GUIStyle { alignment = TextAnchor.MiddleLeft };
        SettingOn = new GUIStyle { alignment = TextAnchor.MiddleLeft };
        EntitySelectOff = new GUIStyle { alignment = TextAnchor.LowerCenter, wordWrap = false, clipping = TextClipping.Clip };
        EntitySelectOn = new GUIStyle { alignment = TextAnchor.LowerCenter, wordWrap = false, clipping = TextClipping.Clip };

        ButtonSettingStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        ResetButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        ListAddButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        ListRemoveButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

        SettingsDescriptionStyle = new GUIStyle { wordWrap = true, alignment = TextAnchor.UpperLeft, richText = true };
        SettingLabelStyle = new GUIStyle { wordWrap = true, alignment = TextAnchor.UpperLeft, richText = true };
        SettingAuthorStyle = new GUIStyle { fontStyle = FontStyle.Italic, alignment = TextAnchor.MiddleLeft, richText = true };
        SettingTextStyle = new GUIStyle { wordWrap = false, alignment = TextAnchor.MiddleLeft, richText = true, clipping = TextClipping.Clip };
        TextStyle = new GUIStyle { wordWrap = false, alignment = TextAnchor.MiddleLeft, richText = false, clipping = TextClipping.Clip };
        TextRichStyle = new GUIStyle { wordWrap = false, alignment = TextAnchor.MiddleLeft, richText = true, clipping = TextClipping.Clip };
        TextHighlightedStyle = new GUIStyle { wordWrap = false, alignment = TextAnchor.MiddleLeft, richText = false, clipping = TextClipping.Clip };

        SeparatorStyle = new GUIStyle();
        SeparatorTextStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = true, clipping = TextClipping.Overflow };
        HUDElementStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = false, richText = true };
        HUDElementTextColor = new GUIStyle();
        HUDElementTextColor.normal.textColor = HUDElementStyle.normal.textColor;
        HUDElementBackgroundStyle = new GUIStyle();

        NEFLineStyle = new GUIStyle();
        NEFNodeStyle = new GUIStyle { alignment = TextAnchor.LowerCenter };
        DimBackgroundStyle = new GUIStyle();

        SliderTrackOffStyle = new GUIStyle();
        SliderTrackOnStyle = new GUIStyle();
        SliderThumbStyle = new GUIStyle();

        SectionGroupHeaderStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        SectionHeaderStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft };
        SectionRemoveButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        SectionAddButtonStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter };
        MultiSelectCountTextStyle = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip };
        TooltipStyle = new GUIStyle { wordWrap = true, alignment = TextAnchor.UpperLeft, richText = true };
        TooltipBorderStyle = new GUIStyle();

        ConsoleWindowStyle = new GUIStyle();
        ConsoleTitleBarStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, clipping = TextClipping.Clip };
        ConsoleInputStyle = new GUIStyle { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
        ConsoleLogStyle = new GUIStyle { alignment = TextAnchor.UpperLeft, wordWrap = true, richText = false, clipping = TextClipping.Clip };
        ConsoleBorderStyle = new GUIStyle();
    }

    public static void Rescale()
    {
        if (!_initialized) return;

        float scale = GUIManager.ScaleSetting.Value;
        float elementScale = GUIManager.ElementScaleSetting.Value;

        if (Mathf.Approximately(scale, _lastScale) && Mathf.Approximately(elementScale, _lastElementScale))
            return;

        _lastScale = scale;
        _lastElementScale = elementScale;

        int S(int baseValue) => Mathf.Max(1, Mathf.RoundToInt(GUIManager.S(baseValue)));
        float Sf(float baseValue) => Mathf.Max(0f, GUIManager.S(baseValue));

        // TopBar
        TopBarStyle.fontSize = S(TopBarFontSize);
        SetOffset(TopBarStyle.padding, S(TopBarPaddingLR), S(TopBarPaddingLR), S(TopBarPaddingTB), S(TopBarPaddingTB));

        TopBarActiveStyle.fontSize = S(TopBarFontSize);
        SetOffset(TopBarActiveStyle.padding, S(TopBarPaddingLR), S(TopBarPaddingLR), S(TopBarPaddingTB), S(TopBarPaddingTB));

        // Category Modules
        CategoryHeaderStyle.fontSize = S(ModuleWindowFontSize);
        SetOffset(CategoryHeaderStyle.padding, 0, 0, S(ModuleWindowPaddingTop), 0);

        CategoryModuleOnStyle.fontSize = S(ModuleFontSize);
        SetOffset(CategoryModuleOnStyle.padding, S(ModulePaddingLeft), 0, 0, 0);

        CloseButtonStyle.fontSize = S(ModuleFontSize);

        CategoryModuleOffStyle.fontSize = S(ModuleFontSize);
        SetOffset(CategoryModuleOffStyle.padding, S(ModulePaddingLeft), 0, 0, 0);

        // Windows
        CategoryWindowStyle.fontSize = S(ModuleWindowFontSize);
        SetOffset(CategoryWindowStyle.padding, 0, 0, S(ModuleWindowPaddingTop), 0);

        SettingsWndowStyle.fontSize = S(SettingsWindowFontSize);
        SetOffset(SettingsWndowStyle.padding, 0, 0, 0, 0);

        // Controls
        SettingOn.fontSize = S(SettingFontSize);
        SetOffset(SettingOn.padding, S(SettingPaddingLeft), 0, 0, 0);

        SettingOff.fontSize = S(SettingFontSize);
        SetOffset(SettingOff.padding, S(SettingPaddingLeft), 0, 0, 0);

        ButtonSettingStyle.fontSize = S(SettingFontSize);
        ResetButtonStyle.fontSize = S(SettingFontSize);
        ListAddButtonStyle.fontSize = S(SettingFontSize);
        ListRemoveButtonStyle.fontSize = S(SettingFontSize);

        // Typography
        SettingsDescriptionStyle.fontSize = S(DescriptionFontSize);
        SetOffset(SettingsDescriptionStyle.padding, S(DescriptionPaddingLR), S(DescriptionPaddingLR), S(DescriptionPaddingTB), S(DescriptionPaddingTB));

        SettingLabelStyle.fontSize = S(SettingDescriptionFontSize);
        SetOffset(SettingLabelStyle.padding, S(SettingDescriptionPaddingLR), S(SettingDescriptionPaddingLR), S(SettingDescriptionPaddingTB), S(SettingDescriptionPaddingTB));

        MultiSelectCountTextStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(S(SettingDescriptionFontSize) * 0.7f));

        SettingAuthorStyle.fontSize = S(AuthorFontSize);
        SetOffset(SettingAuthorStyle.padding, S(AuthorPaddingLeft), 0, 0, 0);

        SettingTextStyle.fontSize = S(TextFontSize);
        TextStyle.fontSize = S(TextFontSize);
        TextRichStyle.fontSize = S(TextFontSize);
        TextHighlightedStyle.fontSize = TextStyle.fontSize;

        // Separators & HUD
        SeparatorStyle.fixedHeight = Sf(SeparatorFixedHeight);
        SeparatorTextStyle.fontSize = S(SettingFontSize);
        HUDElementStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(HUDElementFontSize * elementScale));

        SetOffset(NEFNodeStyle.padding, S(NEFNodePaddingLR), S(NEFNodePaddingLR), S(NEFNodePaddingTop), S(NEFNodePaddingBottom));
        EntitySelectOff.fontSize = S(10);
        SetOffset(EntitySelectOff.padding, S(NEFNodePaddingLR), S(NEFNodePaddingLR), S(NEFNodePaddingTop), S(6));
        EntitySelectOn.fontSize = S(10);
        SetOffset(EntitySelectOn.padding, S(NEFNodePaddingLR), S(NEFNodePaddingLR), S(NEFNodePaddingTop), S(6));

        // Section Settings
        SectionGroupHeaderStyle.fontSize = S(SettingDescriptionFontSize);
        SetOffset(SectionGroupHeaderStyle.padding, S(SettingDescriptionPaddingLR), S(SettingDescriptionPaddingLR), 0, 0);

        SectionHeaderStyle.fontSize = S(SettingFontSize);
        SetOffset(SectionHeaderStyle.padding, S(SettingPaddingLeft), 0, 0, 0);

        SectionRemoveButtonStyle.fontSize = S(SettingFontSize);
        SectionAddButtonStyle.fontSize = S(SettingFontSize);

        // Tooltip
        TooltipStyle.fontSize = S(TooltipFontSize);
        SetOffset(TooltipStyle.padding, S(TooltipPaddingLR), S(TooltipPaddingLR), S(TooltipPaddingTB), S(TooltipPaddingTB));

        // Console Window
        ConsoleTitleBarStyle.fontSize = S(ConsoleTitleFontSize);
        SetOffset(ConsoleTitleBarStyle.padding, S(8), S(8), 0, 0);
        ConsoleInputStyle.fontSize = S(ConsoleLogFontSize);
        SetOffset(ConsoleInputStyle.padding, S(6), S(6), 0, 0);
        ConsoleLogStyle.fontSize = S(ConsoleLogFontSize);
        SetOffset(ConsoleLogStyle.padding, 0, 0, 0, 0);
    }

    private class ThemeService : IWarmUp
    {
        public string Name => "ThemeManager";
        public int Priority => ServicePriority.Highest;

        public void OnWarmUp() => ThemeManager.Rescale();
    }
}