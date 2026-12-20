namespace Magnetar_Client.UI.Themes;

public static class HoneycombTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Honeycomb",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#D4BE8EDD", "#FFF8E7FF", "#FFF8E7FF"),
            new ColorState("#181208DC", "#271E0DEE", "#332711FF")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#FFF8E7FF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#1B1409E6", "#2B200FFF", "#382914FF")
        ),
        CategoryWindow = new WindowStyleTheme("#FFF8E7FF", "#140F07DC"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#C4AF80FF", "#FFF8E7FF", "#FFF8E7FF"),
            new ColorState("#1E160BD0", "#2F2312EB", "#261C0EFF")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        SettingsWindow = new WindowStyleTheme("#1A1102FF", "#FFB800FF", "#140F07EE"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#C4AF80FF", "#FFF8E7FF", "#FFF8E7FF"),
            new ColorState("#22190CDC", "#332614FF", "#1A1309FF")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#C4AF80FF", "#FFF8E7FF", "#FFF8E7FF"),
            new ColorState("#22190CDC", "#332614FF", "#1A1309FF")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#FFF8E7FF", "#FFFFFFFF", "#FDE68AFF"),
            new ColorState("#291E0FDD", "#3D2D17FF", "#1F170BFF")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#FDE68AFF", "#FFF8E7FF", "#FFB800FF"),
            new ColorState("#22190CDC", "#332614FF", "#1A1309FF")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
            new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#FF8A80FF", "#FFB3ACFF", "#FF5252FF"),
            new ColorState("#2E1412DC", "#451D1AFF", "#210E0CFF")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#FFF8E7FF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#241B0CE6", "#362813FF", "#1C1509FF")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#FDE68AFF", "#FFF8E7FF", "#FFF8E7FF"),
                new ColorState("#1E160BD8", "#2E2211FF", "#171108FF")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#FF8A80FF", "#FFB3ACFF", "#FF5252FF"),
                new ColorState("#2E1412DC", "#451D1AFF", "#210E0CFF")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#1A1102FF", "#1A1102FF", "#1A1102FF"),
                new ColorState("#FFB800FF", "#FFD13BFF", "#E5A200FF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#FCD34DFF",
            Label = "#FEF3C7FF",
            Author = "#9E8B64FF",
            Text = "#FFF8E7FF",
            Secondary = "#C4AF80FF",
            HighlightText = "#1A1102FF",
            HighlightBackground = "#FFB800FF",
            RichText = "#FFD13BFF"
        },
        NEF = new NefTheme
        {
            LineColor = "#FEF3C7FF",
            NodeBackground = "#FFB800FF"
        },
        HUD = new HudTheme
        {
            TextColor = "#FFF8E7FF",
            BackgroundColor = "#16100778"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#100C0566",
            Separator = "#FFB80080",
            SeparatorText = "#FDE68AFF"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#2E2312FF",
            TrackOn = "#FFB800FF",
            Thumb = "#FDE68AFF",
            ThumbHover = "#FFF8E7FF"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#FFF8E7FF",
            BackgroundColor = "#120D06F2",
            BorderColor = "#FFB800FF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#FFB80038", "#FFD13B60"),
            BorderColor = "#FFB800F0"
        }
    };
}
