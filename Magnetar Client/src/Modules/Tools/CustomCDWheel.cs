using Magnetar_Client.UI.Setting;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class CustomCDWheel : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Wheel Barrow CD";
    public override string Description { get; set; } = "Modifies the Ingame Wheel Barrow's Cooldown.";
    public override string SearchHints { get; set; } = "nowheelbarrowcd wheelbarrowcooldown wheelbarrowcd wheelbarrowinstant" +
        " instantwheelbarrow cooldownhack cooldownremove wheelbarrow-cooldown wheelbarrowfix cd-remove wheelbarrowspeed " +
        "wheelbarrowcooldownfix wheelbarrowinstantcooldown wheelbarrownocd nocd wheelbarrowmod wheelbarrowutility";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data
    public static CustomCDWheel instance;

    public FloatSetting CustomCD;

    private static float originalCD = -1f;

    public BoolSetting preserveOriginal;

    public BoolSetting resetCDonEnable;

    public override bool Active { get; set; }

    public CustomCDWheel()
    {
        instance = this;

        CreateCategory("General");

        CustomCD = new FloatSetting("Custom Wheel Barrow Cooldown", 0, 60, 0, 3)
        {
            Tooltip = "Sets the wheel barrow's cooldown duration in seconds"
        };

        AddSettings(CustomCD);
        EndCategory();

        CreateCategory("Extra");

        preserveOriginal = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "Restores the wheel barrow's original cooldown when the module is disabled"
        };
        resetCDonEnable = new BoolSetting("Reset CD on Enable", false)
        {
            Tooltip = "Immediately resets the wheel barrow's current cooldown when enabling the module"
        };

        AddSettings(preserveOriginal, resetCDonEnable);
        EndCategory();
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        if (GameData.WheelInstance == null)
        {
            originalCD = -1f;
            return;
        }

        // Save Original CD
        if (originalCD == -1f) originalCD = GameData.WheelInstance.fullCD;

        if (GameData.WheelInstance.CD > CustomCD.Value)
        {
            GameData.WheelInstance.CD = CustomCD.Value;
            GameData.WheelInstance.CDUpdate();
        }

        GameData.WheelInstance.fullCD = CustomCD.Value;
    }

    public override void OnDisable()
    {
        if (GameData.WheelInstance == null) return;

        if (originalCD >= 0 && preserveOriginal.Value)
        {
            GameData.WheelInstance.fullCD = originalCD;
        }
        originalCD = -1f;
    }

    public override void OnEnable()
    {
        if (GameData.WheelInstance == null) return;
        if (resetCDonEnable.Value)
        {
            GameData.WheelInstance.CD = CustomCD.Value;
        }
    }
}
