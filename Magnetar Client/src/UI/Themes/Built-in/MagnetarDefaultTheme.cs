namespace Magnetar_Client.UI.Themes;

public static class MagnetarDefaultTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Magnetar Default",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#AEAEAEFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#1A1A1ADC", "#1C1C1CFF", "#333333FF")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#FFFFFFFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#FF3D3DFF", "#FF3D3DFF", "#FF3D3DFF")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#FFFFFFFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#1A1A1ADC", "#1C1C1CFF", "#333333FF")
        ),
        CategoryWindow = new WindowStyleTheme("#FFFFFFFF", "#1A1A1ADC"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#AEAEAEFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#1C1C1CD6", "#1C1C1CFF", "#1C1C1CFF")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
        ),
        SettingsWindow = new WindowStyleTheme("#000000FF", "#FF3D3DFF", "#1A1A1AEE"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#AEAEAEFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#242424DC", "#333333FF", "#1C1C1CFF")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#AEAEAEFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#242424DC", "#333333FF", "#1C1C1CFF")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#FFFFFFFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#2A2A2ADD", "#3A3A3AFF", "#222222FF")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#D0D0D0FF", "#FFFFFFFF", "#FF5555FF"),
            new ColorState("#242424DC", "#333333FF", "#1C1C1CFF")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#FF6B6BFF", "#FF8E8EFF", "#FF3D3DFF"),
            new ColorState("#2B1818DC", "#3D1E1EFF", "#201212FF")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#FFFFFFFF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#1A1A1ADC", "#242424FF", "#181818FF")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#AEAEAEFF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#1C1C1CD6", "#2A2A2AFF", "#161616FF")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#FF6B6BFF", "#FF8E8EFF", "#FF3D3DFF"),
                new ColorState("#2B1818DC", "#3D1E1EFF", "#201212FF")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#000000FF", "#000000FF", "#000000FF"),
                new ColorState("#FF3D3DFF", "#F03333FF", "#F03333FF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#BFBFBFFF",
            Label = "#E6E6E6FF",
            Author = "#808080FF",
            Text = "#FFFFFFFF",
            Secondary = "#FFFFFFFF",
            HighlightText = "#FFFFFFFF",
            HighlightBackground = "#FF3D3DFF",
            RichText = "#FF7878FF"
        },
        NEF = new NefTheme
        {
            LineColor = "#FFFFFFFF",
            NodeBackground = "#FF3D3DFF"
        },
        HUD = new HudTheme
        {
            TextColor = "#FFFFFFFF",
            BackgroundColor = "#1C1C1C66"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#1A1A1A66",
            Separator = "#FFFFFFFF",
            SeparatorText = "#FFFFFFFF"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#22252FFF",
            TrackOn = "#FF3D3DFF",
            Thumb = "#FF3D3DFF",
            ThumbHover = "#FF3D3DFF"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#FFFFFFFF",
            BackgroundColor = "#141414F0",
            BorderColor = "#FF3D3DFF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#FF3D3D38", "#FF3D3D60"),
            BorderColor = "#FF3D3DF0"
        },
        Console = new ConsoleTheme
        {
            WindowBackground = "#121212E6",
            TitleBarBackground = "#1E1E1EF2",
            TitleBarText = "#FFFFFFFF",
            InputBackground = "#0C0C0CF2",
            InputText = "#FFFFFFFF",
            BorderColor = "#FF3D3DCC",
            CommandText = "#9FD3FFFF",
            OutputText = "#E6E6E6FF",
            WarningText = "#FF7878FF"
        }
    };
}
