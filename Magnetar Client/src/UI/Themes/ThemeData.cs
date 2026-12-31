using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.UI.Themes;

#region Nested Theme Data Contracts
[Serializable]
public class ColorState
{
    [JsonProperty("normal")]
    public string Normal { get; set; }

    [JsonProperty("hover", NullValueHandling = NullValueHandling.Ignore)]
    public string Hover { get; set; }

    [JsonProperty("active", NullValueHandling = NullValueHandling.Ignore)]
    public string Active { get; set; }

    public ColorState() { }
    public ColorState(string normal, string hover = null, string active = null)
    {
        Normal = normal;
        Hover = hover ?? normal;
        Active = active ?? normal;
    }
}

[Serializable]
public class ElementStyleTheme
{
    [JsonProperty("text")]
    public ColorState Text { get; set; } = new ColorState();

    [JsonProperty("background color")]
    public ColorState BackgroundColor { get; set; } = new ColorState();

    public ElementStyleTheme() { }
    public ElementStyleTheme(ColorState text, ColorState bg)
    {
        Text = text;
        BackgroundColor = bg;
    }
}

[Serializable]
public class WindowStyleTheme
{
    [JsonProperty("text")]
    public string Text { get; set; }

    [JsonProperty("background color")]
    public string BackgroundColor { get; set; }

    [JsonProperty("window background", NullValueHandling = NullValueHandling.Ignore)]
    public string WindowBackground { get; set; }

    public WindowStyleTheme() { }
    public WindowStyleTheme(string text, string bg, string windowBg = null)
    {
        Text = text;
        BackgroundColor = bg;
        WindowBackground = windowBg ?? bg;
    }
}

[Serializable]
public class TypographyTheme
{
    [JsonProperty("description")]
    public string Description { get; set; }

    [JsonProperty("label")]
    public string Label { get; set; }

    [JsonProperty("author")]
    public string Author { get; set; }

    [JsonProperty("text")]
    public string Text { get; set; }

    [JsonProperty("highlight text")]
    public string HighlightText { get; set; }

    [JsonProperty("highlight background")]
    public string HighlightBackground { get; set; }

    [JsonProperty("secondary", NullValueHandling = NullValueHandling.Ignore)]
    public string Secondary { get; set; }

    [JsonProperty("rich text", NullValueHandling = NullValueHandling.Ignore)]
    public string RichText { get; set; }

    [JsonProperty("primary", NullValueHandling = NullValueHandling.Ignore)]
    public string Primary { get => Text; set => Text = value; }
}

[Serializable]
public class NefTheme
{
    [JsonProperty("line color")]
    public string LineColor { get; set; }

    [JsonProperty("node background")]
    public string NodeBackground { get; set; }
}

[Serializable]
public class HudTheme
{
    [JsonProperty("text color")]
    public string TextColor { get; set; }

    [JsonProperty("background color", NullValueHandling = NullValueHandling.Ignore)]
    public string BackgroundColor { get; set; }
}

[Serializable]
public class MiscTheme
{
    [JsonProperty("dim background")]
    public string DimBackground { get; set; }

    [JsonProperty("separator")]
    public string Separator { get; set; }

    [JsonProperty("separator text", NullValueHandling = NullValueHandling.Ignore)]
    public string SeparatorText { get; set; }
}

[Serializable]
public class SliderTheme
{
    [JsonProperty("track off", NullValueHandling = NullValueHandling.Ignore)]
    public string TrackOff { get; set; }

    [JsonProperty("track on", NullValueHandling = NullValueHandling.Ignore)]
    public string TrackOn { get; set; }

    [JsonProperty("thumb", NullValueHandling = NullValueHandling.Ignore)]
    public string Thumb { get; set; }

    [JsonProperty("thumb hover", NullValueHandling = NullValueHandling.Ignore)]
    public string ThumbHover { get; set; }
}

[Serializable]
public class TooltipTheme
{
    [JsonProperty("text", NullValueHandling = NullValueHandling.Ignore)]
    public string Text { get; set; }

    [JsonProperty("background color", NullValueHandling = NullValueHandling.Ignore)]
    public string BackgroundColor { get; set; }

    [JsonProperty("border color", NullValueHandling = NullValueHandling.Ignore)]
    public string BorderColor { get; set; }
}

[Serializable]
public class ScreenSpaceTheme
{
    [JsonProperty("background color", NullValueHandling = NullValueHandling.Ignore)]
    public ColorState BackgroundColor { get; set; }

    [JsonProperty("border color", NullValueHandling = NullValueHandling.Ignore)]
    public string BorderColor { get; set; }
}

[Serializable]
public class ConsoleTheme
{
    [JsonProperty("window background", NullValueHandling = NullValueHandling.Ignore)]
    public string WindowBackground { get; set; }

    [JsonProperty("title bar background", NullValueHandling = NullValueHandling.Ignore)]
    public string TitleBarBackground { get; set; }

    [JsonProperty("title bar text", NullValueHandling = NullValueHandling.Ignore)]
    public string TitleBarText { get; set; }

    [JsonProperty("input background", NullValueHandling = NullValueHandling.Ignore)]
    public string InputBackground { get; set; }

    [JsonProperty("input text", NullValueHandling = NullValueHandling.Ignore)]
    public string InputText { get; set; }

    [JsonProperty("border color", NullValueHandling = NullValueHandling.Ignore)]
    public string BorderColor { get; set; }

    [JsonProperty("command text", NullValueHandling = NullValueHandling.Ignore)]
    public string CommandText { get; set; }

    [JsonProperty("output text", NullValueHandling = NullValueHandling.Ignore)]
    public string OutputText { get; set; }

    [JsonProperty("warning text", NullValueHandling = NullValueHandling.Ignore)]
    public string WarningText { get; set; }
}

[Serializable]
public class SectionSettingTheme
{
    [JsonProperty("group header", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme GroupHeader { get; set; }

    [JsonProperty("section header", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme SectionHeader { get; set; }

    [JsonProperty("remove button", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme RemoveButton { get; set; }

    [JsonProperty("add button", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme AddButton { get; set; }
}

[Serializable]
public class ThemeDefinition
{
    [JsonProperty("name")]
    public string Name { get; set; } = "Magnetar Default";

    [JsonProperty("TopBarOff")]
    public ElementStyleTheme TopBarOff { get; set; } = new ElementStyleTheme();

    [JsonProperty("TopBarActive")]
    public ElementStyleTheme TopBarActive { get; set; } = new ElementStyleTheme();

    [JsonProperty("CategoryHeader")]
    public ElementStyleTheme CategoryHeader { get; set; } = new ElementStyleTheme();

    [JsonProperty("CategoryWindow")]
    public WindowStyleTheme CategoryWindow { get; set; } = new WindowStyleTheme();

    [JsonProperty("CategoryModuleOff")]
    public ElementStyleTheme CategoryModuleOff { get; set; } = new ElementStyleTheme();

    [JsonProperty("CategoryModuleOn")]
    public ElementStyleTheme CategoryModuleOn { get; set; } = new ElementStyleTheme();

    [JsonProperty("SettingsWindow")]
    public WindowStyleTheme SettingsWindow { get; set; } = new WindowStyleTheme();

    [JsonProperty("CloseButton")]
    public ElementStyleTheme CloseButton { get; set; } = new ElementStyleTheme();

    [JsonProperty("SettingOff")]
    public ElementStyleTheme SettingOff { get; set; } = new ElementStyleTheme();

    [JsonProperty("SettingOn")]
    public ElementStyleTheme SettingOn { get; set; } = new ElementStyleTheme();

    [JsonProperty("ButtonSetting", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme ButtonSetting { get; set; }

    [JsonProperty("EntitySelectOff", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme EntitySelectOff { get; set; }

    [JsonProperty("EntitySelectOn", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme EntitySelectOn { get; set; }

    [JsonProperty("ResetButton", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme ResetButton { get; set; }

    [JsonProperty("ListAddButton", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme ListAddButton { get; set; }

    [JsonProperty("ListRemoveButton", NullValueHandling = NullValueHandling.Ignore)]
    public ElementStyleTheme ListRemoveButton { get; set; }

    [JsonProperty("Typography")]
    public TypographyTheme Typography { get; set; } = new TypographyTheme();

    [JsonProperty("NEF")]
    public NefTheme NEF { get; set; } = new NefTheme();

    [JsonProperty("HUD")]
    public HudTheme HUD { get; set; } = new HudTheme();

    [JsonProperty("Misc")]
    public MiscTheme Misc { get; set; } = new MiscTheme();

    [JsonProperty("Slider", NullValueHandling = NullValueHandling.Ignore)]
    public SliderTheme Slider { get; set; }

    [JsonProperty("Section", NullValueHandling = NullValueHandling.Ignore)]
    public SectionSettingTheme Section { get; set; }

    [JsonProperty("Tooltip", NullValueHandling = NullValueHandling.Ignore)]
    public TooltipTheme Tooltip { get; set; }

    [JsonProperty("ScreenSpace", NullValueHandling = NullValueHandling.Ignore)]
    public ScreenSpaceTheme ScreenSpace { get; set; }

    [JsonProperty("Console", NullValueHandling = NullValueHandling.Ignore)]
    public ConsoleTheme Console { get; set; }
}
#endregion

public static class ThemeData
{
    // Resolved Runtime Colors per Style
    public static Color BackgroundColor { get; set; }
    public static Color AccentColor { get; set; }
    public static Color AccentHoverColor { get; set; }
    public static Color LightBackgroundColor { get; set; }
    public static Color TextWhite { get; set; }
    public static Color TextDim { get; set; }
    public static Color HoverColor { get; set; }
    public static Color ActiveColor { get; set; }
    public static Color DimColor { get; set; }
    public static Color NefLineColor { get; set; }
    public static Color NefNodeColor { get; set; }
    public static Color SettingOnColor { get; set; }
    public static Color SettingOffColor { get; set; }
    public static Color EntitySelectOnColor { get; set; }
    public static Color EntitySelectOffColor { get; set; }
    public static Color SeparatorColor { get; set; }
    public static Color RichTextColor { get; set; }
    public static Color TooltipBorderColor { get; set; }
    public static Color ScreenSpaceBgNormal { get; set; }
    public static Color ScreenSpaceBgHover { get; set; }
    public static Color ScreenSpaceBorderColor { get; set; }

    // Console Window Colors
    public static Color ConsoleWindowBg { get; set; }
    public static Color ConsoleTitleBg { get; set; }
    public static Color ConsoleTitleText { get; set; }
    public static Color ConsoleInputBg { get; set; }
    public static Color ConsoleInputText { get; set; }
    public static Color ConsoleBorderColor { get; set; }
    public static Color ConsoleCommandText { get; set; }
    public static Color ConsoleOutputText { get; set; }
    public static Color ConsoleWarningText { get; set; }

    // --- Built-in Themes (defined in Themes/Built-in/) ---
    public static ThemeDefinition InternalDefaultTheme => MagnetarDefaultTheme.Definition;
    public static ThemeDefinition MeteorPurpleTemplate => MeteorPurpleTheme.Definition;

    public static readonly ThemeDefinition[] BuiltInTemplates =
    {
        MeteorPurpleTheme.Definition,
        CrystallineTheme.Definition,
        CyberGreenTheme.Definition,
        HoneycombTheme.Definition
    };

    public static readonly Dictionary<string, ThemeDefinition> LoadedThemes = new(StringComparer.OrdinalIgnoreCase);

    #region Color Parsing & Texture Cache Helpers
    public static (Color normal, Color hover, Color active) ResolveState(ColorState state, ColorState fallback)
    {
        string normHex = !string.IsNullOrEmpty(state?.Normal) ? state.Normal : fallback?.Normal;
        string hovHex = !string.IsNullOrEmpty(state?.Hover) ? state.Hover : (!string.IsNullOrEmpty(state?.Normal) ? state.Normal : fallback?.Hover);
        string actHex = !string.IsNullOrEmpty(state?.Active) ? state.Active : (!string.IsNullOrEmpty(state?.Normal) ? state.Normal : fallback?.Active);

        Color normal = ParseColor(normHex, fallback?.Normal ?? "#FFFFFFFF");
        Color hover = ParseColor(hovHex, fallback?.Hover ?? normHex);
        Color active = ParseColor(actHex, fallback?.Active ?? normHex);

        return (normal, hover, active);
    }

    public static Color ParseColor(string hex, string defaultHex)
    {
        if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color col))
            return col;

        ColorUtility.TryParseHtmlString(defaultHex, out Color defCol);
        return defCol;
    }

    /// <summary>
    /// Converts a UnityEngine Color to an HTML hex color string.
    /// </summary>
    public static string ColorToHex(Color color, bool includeAlpha = true)
    {
        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255);
        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255);
        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255);
        if (!includeAlpha) return $"#{r:X2}{g:X2}{b:X2}";
        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(color.a * 255f), 0, 255);
        return $"#{r:X2}{g:X2}{b:X2}{a:X2}";
    }

    private static readonly Dictionary<Color, Texture2D> _texCache = new();

    public static Texture2D GetTex(Color col)
    {
        if (_texCache.TryGetValue(col, out var tex) && tex != null)
            return tex;

        Texture2D newTex = new(2, 2, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat,
            hideFlags = HideFlags.DontSave
        };
        Color[] pixels = new Color[4] { col, col, col, col };
        newTex.SetPixels(pixels);
        newTex.Apply(false, false);

        _texCache[col] = newTex;
        return newTex;
    }

    private static readonly Dictionary<string, Texture2D> _circleTextureCache = new();

    public static Texture2D GetCircleTex(Color color, int size = 64)
    {
        string key = $"{color.r}_{color.g}_{color.b}_{color.a}_{size}";
        if (_circleTextureCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        Texture2D tex = new(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        float center = (size - 1) / 2f;
        float radius = size / 2f;
        float edgeThickness = 1.25f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01((radius - dist) / edgeThickness);
                Color pixelColor = new(color.r, color.g, color.b, color.a * alpha);
                tex.SetPixel(x, y, pixelColor);
            }
        }

        tex.Apply(false, false);
        _circleTextureCache[key] = tex;
        return tex;
    }
    #endregion
}