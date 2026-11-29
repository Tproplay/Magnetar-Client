using HarmonyLib;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuGrid = Il2CppNewPVZ.Grid;
using PuPlantType = Il2CppNewPVZ.PlantType;
#elif BEPINEX || RELEASE_BEPINEX
using PuGrid = NewPVZ.Grid;
using PuPlantType = NewPVZ.PlantType;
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
        [HarmonyPatch(nameof(PuGrid.CanPlace), new[] { typeof(PuPlantType) })]
        [HarmonyPrefix]
        public static bool CanPlacePrefix(ref bool __result)
        {
            if (instance != null && instance.Active)
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

}