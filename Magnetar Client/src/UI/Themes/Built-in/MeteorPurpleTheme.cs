namespace Magnetar_Client.UI.Themes;

public static class MeteorPurpleTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Meteor Purple",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#e8e8e8", "#e8e8e8", "#e8e8e8"),
            new ColorState("#11141b94", "#131721ca", "#131721ca")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#e8e8e8", "#e8e8e8", "#e8e8e8"),
            new ColorState("#131721ca", "#131721ca", "#131721ca")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#E6EDF3FF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#7d00f1", "#9a2eff", "#9a2eff")
        ),
        CategoryWindow = new WindowStyleTheme("#FFFFFFFF", "#100c14c0"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#8B949EFF", "#e6e6e6ea", "#e6e6e6ea"),
            new ColorState("#00000000", "#22142594", "#22142594")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#8B949EFF", "#e6e6e6ea", "#e6e6e6ea"),
            new ColorState("#22142594", "#22142594", "#22142594")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#7d00f1", "#A855F7FF", "#A855F7FF")
        ),
        SettingsWindow = new WindowStyleTheme("#FFFFFFFF", "#7d00f1", "#11141bb6"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#8B949EFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#02010271", "#0000009d", "#0000009d")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#8B0FFFFF", "#992cff", "#8B0FFFFF")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#8B949EFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#02010271", "#0000009d", "#0000009d")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#000000FF", "#000000FF", "#000000FF"),
            new ColorState("#8B0FFFFF", "#992cff", "#8B0FFFFF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#FFFFFFFF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#2A123DCC", "#441D63FF", "#1F0A2FFF")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#D4C2F0FF", "#FFFFFFFF", "#A855F7FF"),
            new ColorState("#1D1226CC", "#2C173DFF", "#150B1EFF")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#E6EDF3FF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#1E1128CC", "#2F1940FF", "#140A1CFF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#FF77BCFF", "#FFA6D2FF", "#E11D48FF"),
            new ColorState("#2D1022CC", "#4A1835FF", "#1F0A17FF")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#E6EDF3FF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#7d00f1", "#9a2eff", "#9a2eff")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#8B949EFF", "#e6e6e6ea", "#e6e6e6ea"),
                new ColorState("#1D1226CC", "#2C173DFF", "#22142594")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#FF77BCFF", "#FFA6D2FF", "#E11D48FF"),
                new ColorState("#2D1022CC", "#4A1835FF", "#1F0A17FF")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#000000FF", "#000000FF", "#000000FF"),
                new ColorState("#8B0FFFFF", "#992cff", "#8B0FFFFF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#ec45ff",
            Label = "#E6E6E6FF",
            Author = "#808080FF",
            Text = "#E6EDF3FF",
            Secondary = "#8B949EFF",
            HighlightText = "#FFFFFFFF",
            HighlightBackground = "#203e6ec4",
            RichText = "#7D00F1FF"
        },
        NEF = new NefTheme
        {
            LineColor = "#FFFFFFFF",
            NodeBackground = "#8B0FFFFF"
        },
        HUD = new HudTheme
        {
            TextColor = "#FFFFFFFF",
            BackgroundColor = "#11141B66"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#1a1a1a5c",
            Separator = "#ffffff",
            SeparatorText = "#ffffff"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#1D212BFF",
            TrackOn = "#00ff9d",
            Thumb = "#00ff9d",
            ThumbHover = "#00ff9d"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#E6EDF3FF",
            BackgroundColor = "#11141BF0",
            BorderColor = "#8B0FFFFF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#8B0FFF38", "#8B0FFF60"),
            BorderColor = "#8B0FFFF0"
        },
        Console = new ConsoleTheme
        {
            WindowBackground = "#0E0A14E6",
            TitleBarBackground = "#1A1026F2",
            TitleBarText = "#E6EDF3FF",
            InputBackground = "#0A070EF2",
            InputText = "#E6EDF3FF",
            BorderColor = "#8B0FFFCC",
            CommandText = "#C084FCFF",
            OutputText = "#E6EDF3FF",
            WarningText = "#FF77BCFF"
        }
    };
}
