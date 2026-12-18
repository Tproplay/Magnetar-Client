using Magnetar_Client.UI.Setting;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class CustomCDHammer : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Hammer CD";
    public override string Description { get; set; } = "Modifies the Ingame Hammer's Cooldown.";
    public override string SearchHints { get; set; } = "nohammercd hammercooldown customhammercd hammercd" +
        " zerohammercd nohammercoolndown hammercooldownreset fasthammer instanthammer hammerbuff hammercdmod " +
        "hammercdchanger hammercdremover hammercolldown hammercooldon hammercooldwn hamrcd hammercooldoun " +
        "hammercdtimer hammercdreducion hammercooldownreduction hammerfast hammerready hammerunlimited hammerinfinite " +
        "hammerinterval hammerperiod hammerspeed hammerspam hammerfrequency";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data
    public static CustomCDHammer instance;

    public FloatSetting CustomCD;

    private static float originalCD = -1f;

    public BoolSetting preserveOriginal;

    public BoolSetting resetCDonEnable;

    public override bool Active { get; set; }

    public CustomCDHammer()
    {
        instance = this;

        CreateCategory("General");

        CustomCD = new FloatSetting("Custom Hammer Cooldown", 0, 60, 0, 3)
        {
            Tooltip = "Sets the hammer's cooldown duration in seconds"
        };
        AddSettings(CustomCD);

        EndCategory();

        CreateCategory("Extra");

        preserveOriginal = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "Restores the hammer's original cooldown when the module is disabled"
        };
        resetCDonEnable = new BoolSetting("Reset CD on Enable", false)
        {
            Tooltip = "Immediately resets the hammer's current cooldown when enabling the module"
        };

        AddSettings(preserveOriginal, resetCDonEnable);
        EndCategory();
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        if (Hammer.Instance == null)
        {
            originalCD = -1f;
            return;
        }

        // Save Original CD
        if (originalCD == -1f) originalCD = Hammer.Instance.fullCD;

        // BugFix: If the player has a higher CD than the one we set, we set it to our custom CD so
        // it doesn't take longer than intended to use the hammer again. This can happen if the player
        // has a CD increasing item and they enable this mod while the CD is still active.
        if (Hammer.Instance.CD > CustomCD.Value)
        {
            Hammer.Instance.CD = CustomCD.Value;
            Hammer.Instance.CDUpdate();
        }

        Hammer.Instance.fullCD = CustomCD.Value;
    }

    public override void OnDisable()
    {
        if (Hammer.Instance == null) return;

        if (originalCD >= 0 && preserveOriginal.Value)
        {
            Hammer.Instance.fullCD = originalCD;
        }
        originalCD = -1f;
    }

    public override void OnEnable()
    {
        if (Hammer.Instance == null) return;
        if (resetCDonEnable.Value)
        {
            Hammer.Instance.CD = CustomCD.Value;
        }
    }
}
