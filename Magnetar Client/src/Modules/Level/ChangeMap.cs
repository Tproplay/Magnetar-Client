using System.Linq;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;


#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class ChangeMap : Module
{
    public override string Name { get; set; } = "Change Map";
    public override string Description { get; set; } = "Allows you to change the background of the level.\n" +
        "This only changes the background map and won't change lanes.";
    public override string SearchHints { get; set; } = "changemap mapchanger levelbackground backgroundchanger" +
        " mapselector levelmap backgroundswitcher mapswap custommap backgroundmod mapmod stagechanger leveltheme" +
        " backgroundpicker mapoverride stagetheme levelchanger mapeditor environmentchanger backgroundmanager";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    public static ChangeMap instance;

    public MultiSelectSetting MapSetting;
    public ButtonSetting ChangeMapButton;

    public ChangeMap()
    {
        instance = this;

        CreateCategory("General");

        MapSetting = new MultiSelectSetting("Map", typeof(SceneType))
        {
            MaxSelection = 1,
            CustomNames = TranslateEnum(typeof(SceneType)),
            Tooltip = "Select the map change to",
        };

        ChangeMapButton = new ButtonSetting("Change Map Now", ChangeMapButtonCallBack)
        {
            Tooltip = "Changes the current lawn's map to the selected map in above option",
            IsDisabled = true,
        };

        AddSettings(MapSetting, ChangeMapButton);
        EndCategory();
    }

    public override void OnLanguageChanged()
    {
        MapSetting.CustomNames = TranslateEnum(typeof(SceneType));
    }

    public override void OnEnable()
    {
        ChangeMapButton.IsDisabled = false;
    }

    public override void OnDisable()
    {
        ChangeMapButton.IsDisabled = true;
    }

    public void ChangeMapButtonCallBack()
    {
        if (!Active) return;
        if (GameData.BoardInstanceIsNull)
        {
            Magnetar_Logger.DebugLogger.Warning("[Change Map] Cannot change the Map! No Board Instance Found");
            return;
        }

        if (MapSetting.SelectedValues.Count != 1)
        {
            Magnetar_Logger.DebugLogger.Warning("[Change Map] Cannot change the Map! Select a Map First");
            return;
        }

        int map = MapSetting.SelectedValues.First();
        GameData.BoardInstance.StartCoroutine(
            GameData.BoardInstance.SmoothlyChangeMap((SceneType)map));

    }
}