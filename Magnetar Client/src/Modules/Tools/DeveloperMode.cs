using HarmonyLib;
#if MELONLOADER
using Il2Cpp;
#endif
namespace Magnetar_Client.Modules;

public class DeveloperMode : Module
{
    // Mod Info
    public override string Name { get; set; } = "Developer Mode";
    public override string Description { get; set; } = "Developer Mode is used by game devs during game testing";
    public override string SearchHints { get; set; } = "developermode devmode devmod developer " +
        "devtools developmentmode debugmode debugdev devtesting gametesting dev-tools devfeatures" +
        " adminmode devconsole cheatsdev devsettings testingmode developeroptions devtoolsenabled" +
        " devaccess devmenu developeraccess devbuild testingtool";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    private static bool _puDevMode;

    public override bool Active
    {
        get => GameAPP.developerMode || _puDevMode;
        set
        {
            GameAPP.developerMode = value;
            _puDevMode = value;
        }
    }
    // Mod Data

    public static DeveloperMode instance;

    public DeveloperMode()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
    }

    [HarmonyPatch(typeof(PuGameAPP), nameof(PuGameAPP.developMode), MethodType.Getter)]
    public static class PuDevelopModePatch
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (_puDevMode) __result = true;
        }
    }
}
