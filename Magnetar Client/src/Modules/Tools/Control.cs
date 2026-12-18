using System.Collections.Generic;
using Magnetar_Client.UI.Setting;

using UnityEngine;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class Control : Module
{
    // Mod Info
    public override string Name { get; set; } = "Control";
    public override string Description { get; set; } = "Allows you to control any plant using the WASD keys.\n" +
        "Press the <color=yellow>Control Key</color> to control the plant at mouse position.\n" +
        "Press the <color=yellow>Control Key</color> again to remove the plant from control.";
    public override string SearchHints { get; set; } = "control wasdplant wasdcontrol moveplant plantcontrol " +
        "plantmovement wasd controller plantwasd controlmod plantmover moveplants plantsteer wasdmove driveplant" +
        " pilotplant steerplant wasdmovement plantdrive plantpilot manualcontrol plantcontrolmod movementmod" +
        " movementhack wasdmode plantcontrolmode move";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data

    public static Control instance;

    public BindSetting ControlKey;
    public BoolSetting SinglePlantMode;

    public Control()
    {
        instance = this;

        CreateCategory("General");

        ControlKey = new BindSetting("Control Key", new List<KeyCode> { KeyCode.U})
        {
            Tooltip = "Keybind to take or release control of the plant under the mouse cursor"
        };
        SinglePlantMode = new BoolSetting("Single Plant mode", false)
        {
            Tooltip = "Automatically selects the first available plant to control when none is selected"
        };

        AddSettings(ControlKey, SinglePlantMode);
        EndCategory();
    }

    // Mod Logic

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull) return;

        if (GetKeyComboDown(ControlKey))
        {
            var cast = Physics2D.Raycast(Mouse.Instance.MousePosition, new Vector2(0, 0));
            
            if (cast.collider != null)
            {
                Plant plant = cast.collider.gameObject.GetComponent<Plant>();
                if (plant!= null)
                {
                    var current_plant = GameData.BoardInstance.controledPlant;
                    if (GameData.BoardInstance.controledPlant != plant) { GameData.BoardInstance.controledPlant = plant; current_plant?.UpdateText(); }
                    else
                        GameData.BoardInstance.controledPlant = null;
                    plant.UpdateText();
                }
            }
        }

        if (SinglePlantMode.Value)
        {
            if (GameData.BoardInstance.controledPlant == null) GameData.BoardInstance.controledPlant = Lawnf.GetAllPlants()?.Count > 0 ? Lawnf.GetAllPlants()[0] : null;
        }
    }

    public override void OnDisable()
    {
        if (GameData.BoardInstanceIsNull) return;
        GameData.BoardInstance.controledPlant = null;
    }

}
