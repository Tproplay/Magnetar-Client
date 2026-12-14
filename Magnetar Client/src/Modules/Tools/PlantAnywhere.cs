using HarmonyLib;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class PlantAnywhere : Module
{
    // Mod Info
    public override string Name { get; set; } = "Plant Anywhere";
    public override string Description { get; set; } = "Allows you to place plants in illegal positions.";
    public override string SearchHints { get; set; } = "plantanywhere placeanywhere illegalplacement ignoreposition " +
        "anywheremode freeplant plantcheat placeeverywhere plantfreedom freeplacement placementfix ignoregrid " +
        "plantlimit overridegrid nodistriction placeanygrid anygrid plantgrid ignoreplacerules freebuild plantany " +
        "unrestrictedplant placeanywherecheat plantanywherehack placementcheat bypassgrid placeanywhereon gridfix";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data

    public static PlantAnywhere instance;

    public PlantAnywhere()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
    }

    [HarmonyPatch(typeof(CreatePlant))]
    public static class CreatePlantPatch
    {
        [HarmonyPatch(nameof(CreatePlant.CheckBox))]
        [HarmonyPrefix]
        public static bool CheckBoxPrefix(ref bool __result)
        {
            if (instance != null && instance.Active)
            {
                __result = true;
                return false;
            }
            return true;
        }

    }

    [HarmonyPatch(typeof(PuGrid))]
    public static class PuGridPatch
    {
        [HarmonyPatch(nameof(PuGrid.TryResolvePlantPlacement))]
        [HarmonyPrefix]
        public static bool TryResolvePlantPlacementPrefix(
            PuGrid __instance,
            PuPlantType plantType,
            ref PuPlantType result,
            ref PuPlant replaced,
            ref bool __result)
        {
            if (instance == null || !instance.Active || __instance == null) return true;
            if (__instance.column < 0 || __instance.row < 0 || __instance.board == null) return true;

            result = plantType;
            replaced = null;
            __result = true;
            return false;
        }
    }

}