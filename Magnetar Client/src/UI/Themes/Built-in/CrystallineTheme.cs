namespace Magnetar_Client.UI.Themes;

public static class CrystallineTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Crystalline",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#9CC2DFA9", "#F0F8FFFF", "#F0F8FFFF"),
            new ColorState("#0C1726", "#152942", "#1B3554FF")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#5CE1E6FF", "#7CEBFFFF", "#38C6D9FF")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#F0F8FFFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#0E1B2CE6", "#18304CFF", "#1F3E61FF")
        ),
        CategoryWindow = new WindowStyleTheme("#F0F8FFFF", "#0A1420B6"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#9CC2DFFF", "#F0F8FFFF", "#F0F8FFFF"),
            new ColorState("#102033D0", "#1B3452EB", "#162B44FF")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#35B4F1", "#35B4F1", "#35B4F1")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#5CE1E6FF", "#7CEBFFFF", "#38C6D9FF")
        ),
        SettingsWindow = new WindowStyleTheme("#06131FFF", "#5CE1E6FF", "#04162CCA"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#9CC2DFFF", "#F0F8FFFF", "#F0F8FFFF"),
            new ColorState("#12235CEA", "#1D3780", "#001228")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#3E6EE8F7", "#3EBBE8F7", "#58C3E9")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#9CC2DFFF", "#F0F8FFFF", "#F0F8FFFF"),
            new ColorState("#122337DC", "#1D3754FF", "#0E1B2BFF")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#5CE1E6FF", "#7CEBFFFF", "#38C6D9FF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#F0F8FFFF", "#FFFFFFFF", "#E0F2FEFF"),
            new ColorState("#162C44DD", "#224366FF", "#102033FF")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#BAE6FDFF", "#F0F8FFFF", "#5CE1E6FF"),
            new ColorState("#122337DC", "#1D3754FF", "#0E1B2BFF")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
            new ColorState("#5CE1E6FF", "#7CEBFFFF", "#38C6D9FF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#FDA4AFFF", "#FECDD3FF", "#FB7185FF"),
            new ColorState("#2A1522DC", "#3F1D30FF", "#1E0F18FF")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#F0F8FFFF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#12263EE6", "#1C3A5CFF", "#0E1D30FF")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#BAE6FDFF", "#F0F8FFFF", "#F0F8FFFF"),
                new ColorState("#102033D8", "#1B3552FF", "#0D1928FF")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#FDA4AFFF", "#FECDD3FF", "#FB7185FF"),
                new ColorState("#2A1522DC", "#3F1D30FF", "#1E0F18FF")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#06131FFF", "#06131FFF", "#06131FFF"),
                new ColorState("#5CE1E6FF", "#7CEBFFFF", "#38C6D9FF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#A5D8F3FF",
            Label = "#E0F2FEFF",
            Author = "#6E95B8FF",
            Text = "#F0F8FFFF",
            Secondary = "#9CC2DFFF",
            HighlightText = "#06131FFF",
            HighlightBackground = "#5CE1E6FF",
            RichText = "#7CEBFFFF"
        },
        NEF = new NefTheme
        {
            LineColor = "#E0F2FEFF",
            NodeBackground = "#5CE1E6FF"
        },
        HUD = new HudTheme
        {
            TextColor = "#F0F8FFFF",
            BackgroundColor = "#0B162478"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#08121E66",
            Separator = "#7DD3FC80",
            SeparatorText = "#BAE6FDFF"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#1A2E45FF",
            TrackOn = "#5CE1E6FF",
            Thumb = "#A5F3FCFF",
            ThumbHover = "#E0F7FFFF"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#F0F8FFFF",
            BackgroundColor = "#09131FF2",
            BorderColor = "#5CE1E6FF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#5CE1E638", "#7CEBFF60"),
            BorderColor = "#5CE1E6F0"
        },
        Console = new ConsoleTheme
        {
            WindowBackground = "#06131FE6",
            TitleBarBackground = "#0E1B2CF2",
            TitleBarText = "#F0F8FFFF",
            InputBackground = "#081726F2",
            InputText = "#F0F8FFFF",
            BorderColor = "#5CE1E6CC",
            CommandText = "#7CEBFFFF",
            OutputText = "#E0F2FEFF",
            WarningText = "#FDA4AFFF"
        }
    };
}
