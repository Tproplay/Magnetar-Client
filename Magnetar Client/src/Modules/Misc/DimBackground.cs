using Magnetar_Client.Api;
using Magnetar_Client.UI;

namespace Magnetar_Client.Modules;

public class DimBackground : Module
{
    // Mod Info
    public override string Name { get; set; } = "Dim Background";
    public override string Description { get; set; } = "Dims the background while the module window is open.";
    public override string SearchHints { get; set; } = "dimbackground transparentbackground backgrounddim " +
        "backgroundtransparent dimmedbackground bgdim bgtransparent dimbg transparentbg darkerbackground " +
        "lowopacitybackground glassbackground clearbackground seethroughbackground dimbackround dimbackgound " +
        "transperent transparant transparents transperantbg transparantbg dimbackgorund opacitymultiplier hidebackground " +
        "nobackground backgroundopacity backgroundalpha backgroundshade backgrounddarken backgroundblur";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Misc;

    public override bool Active { get; set; } = true;
    public override bool DefaultActive { get; } = true;

    // Mod Data

    public static DimBackground instance;

    public DimBackground()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.VanillaRuleId, ModuleFilterRegistry.ParallelUniverseRuleId);
        ClientConfig.dimBg = Active;
    }

    // Mod Logic
    public override void OnEnable()
    {
        ClientConfig.dimBg = true;
        Actions.OnMenuOpen += () => LockUI.BlockCanvas = true;
        Actions.OnMenuClosed += () => LockUI.BlockCanvas = false;
        if (ClientConfig.InGUI)
        {
            LockUI.BlockCanvas = true;
        }
    }

    public override void OnDisable()
    {
        ClientConfig.dimBg = false;
        Actions.OnMenuOpen -= () => LockUI.BlockCanvas = true;
        Actions.OnMenuClosed -= () => LockUI.BlockCanvas = false;
        if (ClientConfig.InGUI)
        {
            LockUI.BlockCanvas = false;
        }
    }
}
