using HarmonyLib;
using Magnetar_Client.UI.Setting;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class KeepShooting : Module
{
    // Mod Info
    public override string Name { get; set; } = "Keep Shooting";
    public override string Description { get; set; } = "Makes Plants fire continuously.";
    public override string SearchHints { get; set; } = "keepshooting continuousfire autofire rapidfire" +
        " nonstopshooting endlessfire alwaysshooting holdfire automaticshooting shootingloop firingloop " +
        "fireloop keepfire shootingbot autoshot keepshotting keepshoting continousfire continuousshoot " +
        "nonstopfire rapidshooting firespam shootspam infinitieshooting infiniteshoot burstfire firingrate" +
        " firespeed shootalways perpetualfire constantfire";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static KeepShooting instance;

    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;

    public KeepShooting()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType))
        };

        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType))
        };

        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(PlantsSelectedSetting, PuPlantsSelectedSetting);

        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        PlantsSelectedSetting.IsVisible = !inPu;
        PuPlantsSelectedSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        PlantsSelectedSetting.CustomNames = TranslateEnum(typeof(PlantType));
        PuPlantsSelectedSetting.CustomNames = TranslateEnum(typeof(PuPlantType));
    }

    // Mod Logic


    [HarmonyPatch(typeof(Plant))]
    public static class PlantShootablePatch
    {
        [HarmonyPatch(nameof(Plant.Shootable))]
        [HarmonyPostfix]
        public static void ShootablePostfix(Plant __instance, ref bool __result)
        {
            if (instance == null || GameData.BoardInstanceIsNull) return;
            if (!instance.Active) return;

            if (instance.PlantsSelectedSetting.IsSelected((int)__instance.thePlantType))
                __result = true;
        }
    }

    [HarmonyPatch(typeof(Pu.EnermyDetectComponent))]
    public static class PuEnermyDetectPatch
    {
        [HarmonyPatch(nameof(Pu.EnermyDetectComponent.HandleNotice))]
        [HarmonyPrefix]
        public static bool HandleNoticePrefix(Pu.EnermyDetectComponent __instance, PuNoticeType noticeType)
        {
            if (instance == null || !instance.Active || GameData.PuBoardInstanceIsNull) return true;
            if (__instance == null || noticeType != PuNoticeType.ReadyToShoot) return true;

            var plant = __instance.Entity?.TryCast<PuPlant>();
            if (plant == null || plant.IsDead || plant.isAsleep) return true;
            if (!instance.PuPlantsSelectedSetting.IsSelected((int)plant.thePlantType)) return true;

            plant.Notice(PuNoticeType.StartShoot);
            return false;
        }
    }
}
