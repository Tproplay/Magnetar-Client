namespace Magnetar_Client.UI.Themes;

public static class CyberGreenTheme
{
    public static readonly ThemeDefinition Definition = new()
    {
        Name = "Cyber Green",
        TopBarOff = new ElementStyleTheme(
            new ColorState("#8CC9A8DD", "#E8FFF3FF", "#E8FFF3FF"),
            new ColorState("#08110CDC", "#102118EE", "#152B1FFF")
        ),
        TopBarActive = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        CategoryHeader = new ElementStyleTheme(
            new ColorState("#E8FFF3FF", "#FFFFFFFF", "#FFFFFFFF"),
            new ColorState("#09140EE6", "#11251BFF", "#173325FF")
        ),
        CategoryWindow = new WindowStyleTheme("#E8FFF3FF", "#060D09B8"),
        CategoryModuleOff = new ElementStyleTheme(
            new ColorState("#7FA892FF", "#E8FFF3FF", "#E8FFF3FF"),
            new ColorState("#0B1710D0", "#13281CEB", "#0F2017FF")
        ),
        CategoryModuleOn = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        CloseButton = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        SettingsWindow = new WindowStyleTheme("#03120AFF", "#00FF88FF", "#060D09B8"),
        SettingOff = new ElementStyleTheme(
            new ColorState("#7FA892FF", "#E8FFF3FF", "#E8FFF3FF"),
            new ColorState("#0D1B14DC", "#152C20FF", "#09140EFF")
        ),
        SettingOn = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        EntitySelectOff = new ElementStyleTheme(
            new ColorState("#7FA892FF", "#E8FFF3FF", "#E8FFF3FF"),
            new ColorState("#0D1B14DC", "#152C20FF", "#09140EFF")
        ),
        EntitySelectOn = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        ButtonSetting = new ElementStyleTheme(
            new ColorState("#E8FFF3FF", "#FFFFFFFF", "#A7F3D0FF"),
            new ColorState("#102219DD", "#193527FF", "#0B1811FF")
        ),
        ResetButton = new ElementStyleTheme(
            new ColorState("#A7F3D0FF", "#E8FFF3FF", "#00FF88FF"),
            new ColorState("#0D1B14DC", "#152C20FF", "#09140EFF")
        ),
        ListAddButton = new ElementStyleTheme(
            new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
            new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
        ),
        ListRemoveButton = new ElementStyleTheme(
            new ColorState("#FF7A8AFF", "#FFA6B0FF", "#FF4D64FF"),
            new ColorState("#261015DC", "#3A161EFF", "#1A0A0EFF")
        ),
        Section = new SectionSettingTheme
        {
            GroupHeader = new ElementStyleTheme(
                new ColorState("#E8FFF3FF", "#FFFFFFFF", "#FFFFFFFF"),
                new ColorState("#0B1A12E6", "#132B1EFF", "#08140EFF")
            ),
            SectionHeader = new ElementStyleTheme(
                new ColorState("#A7F3D0FF", "#E8FFF3FF", "#E8FFF3FF"),
                new ColorState("#0B1710D8", "#13281CFF", "#08120CFF")
            ),
            RemoveButton = new ElementStyleTheme(
                new ColorState("#FF7A8AFF", "#FFA6B0FF", "#FF4D64FF"),
                new ColorState("#261015DC", "#3A161EFF", "#1A0A0EFF")
            ),
            AddButton = new ElementStyleTheme(
                new ColorState("#03120AFF", "#03120AFF", "#03120AFF"),
                new ColorState("#00FF88FF", "#3BFFAAFF", "#00CC6EFF")
            )
        },
        Typography = new TypographyTheme
        {
            Description = "#6EE7B7FF",
            Label = "#D1FAE5FF",
            Author = "#5B8570FF",
            Text = "#E8FFF3FF",
            Secondary = "#7FA892FF",
            HighlightText = "#03120AFF",
            HighlightBackground = "#00FF88FF",
            RichText = "#3BFFAAFF"
        },
        NEF = new NefTheme
        {
            LineColor = "#D1FAE5FF",
            NodeBackground = "#00FF88FF"
        },
        HUD = new HudTheme
        {
            TextColor = "#E8FFF3FF",
            BackgroundColor = "#060E0978"
        },
        Misc = new MiscTheme
        {
            DimBackground = "#040A0766",
            Separator = "#00FF8880",
            SeparatorText = "#A7F3D0FF"
        },
        Slider = new SliderTheme
        {
            TrackOff = "#12261BFF",
            TrackOn = "#00FF88FF",
            Thumb = "#6EE7B7FF",
            ThumbHover = "#D1FAE5FF"
        },
        Tooltip = new TooltipTheme
        {
            Text = "#E8FFF3FF",
            BackgroundColor = "#050B08F2",
            BorderColor = "#00FF88FF"
        },
        ScreenSpace = new ScreenSpaceTheme
        {
            BackgroundColor = new ColorState("#00FF8838", "#3BFFAA60"),
            BorderColor = "#00FF88F0"
        },
        Console = new ConsoleTheme
        {
            WindowBackground = "#040A07E6",
            TitleBarBackground = "#09140EF2",
            TitleBarText = "#E8FFF3FF",
            InputBackground = "#050D09F2",
            InputText = "#E8FFF3FF",
            BorderColor = "#00FF88CC",
            CommandText = "#3BFFAAFF",
            OutputText = "#D1FAE5FF",
            WarningText = "#FF7A8AFF"
        }
    };
}
