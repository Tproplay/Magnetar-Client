namespace Magnetar_Client.UI.Themes;

public static class HoneycombTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Honeycomb",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#BAA986DD", "#E8DFCCFF", "#E8DFCCFF"),
            new ColorState("#18130BC8", "#261E11E0", "#302615F0")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#E8DFCCFF", "#F5EFE0FF", "#F5EFE0FF"),
            new ColorState("#1C160CD8", "#292012E8", "#362B18F0")
        ),
        CategoryWindow = new WindowStyleTheme("#E8DFCCFF", "#141009B8"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#A69676FF", "#E8DFCCFF", "#E8DFCCFF"),
            new ColorState("#1E180EC0", "#2C2314DC", "#241C10EC")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        SettingsWindow = new WindowStyleTheme("#1A1307FF", "#D4A44BFF", "#141009B8"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#A69676FF", "#E8DFCCFF", "#E8DFCCFF"),
            new ColorState("#211A0FC8", "#302617E8", "#1A140CE8")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#A69676FF", "#E8DFCCFF", "#E8DFCCFF"),
            new ColorState("#211A0FC8", "#302617E8", "#1A140CE8")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#E8DFCCFF", "#F5EFE0FF", "#DDD0B3FF"),
            new ColorState("#261E11CC", "#382C1AE8", "#1D160CE8")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#DDD0B3FF", "#E8DFCCFF", "#D4A44BFF"),
            new ColorState("#211A0FC8", "#302617E8", "#1A140CE8")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
            new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#E08A82FF", "#F0A69FFF", "#D66B62FF"),
            new ColorState("#2A1715CC", "#3D211DE8", "#1F110FE8")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#E8DFCCFF", "#F5EFE0FF", "#F5EFE0FF"),
                new ColorState("#241C10D8", "#332817E8", "#1C160CE8")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#DDD0B3FF", "#E8DFCCFF", "#E8DFCCFF"),
                new ColorState("#1E180EC8", "#2C2314E0", "#17120AE0")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#E08A82FF", "#F0A69FFF", "#D66B62FF"),
                new ColorState("#2A1715CC", "#3D211DE8", "#1F110FE8")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#1A1307FF", "#1A1307FF", "#1A1307FF"),
                new ColorState("#D4A44BFF", "#E0B562FF", "#B88B38FF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#C9B27AFF",
            Label = "#DDD0B3FF",
            Author = "#85785CFF",
            Text = "#E8DFCCFF",
            Secondary = "#A69676FF",
            HighlightText = "#1A1307FF",
            HighlightBackground = "#D4A44BFF",
            RichText = "#D9AE5BFF"
        },
        NEF = new NefTheme
        {
            LineColor = "#DDD0B3FF",
            NodeBackground = "#D4A44BFF"
        },
        HUD = new HudTheme
        {
            TextColor = "#E8DFCCFF",
            BackgroundColor = "#1611086E"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#100C065C",
            Separator = "#D4A44B66",
            SeparatorText = "#C9B27AFF"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#292116FF",
            TrackOn = "#D4A44BFF",
            Thumb = "#E0BA70FF",
            ThumbHover = "#E8CFA0FF"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#E8DFCCFF",
            BackgroundColor = "#141009EC",
            BorderColor = "#D4A44BFF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#D4A44B30", "#E0B56250"),
            BorderColor = "#D4A44BD8"
        },
        Console = new ConsoleTheme
        {
            WindowBackground = "#120E08E6",
            TitleBarBackground = "#1C160CF2",
            TitleBarText = "#E8DFCCFF",
            InputBackground = "#0E0B06F2",
            InputText = "#E8DFCCFF",
            BorderColor = "#D4A44BCC",
            CommandText = "#E0BA70FF",
            OutputText = "#E8DFCCFF",
            WarningText = "#E08A82FF"
        }
    };
}
