using System.Collections.Generic;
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

    public SelectSetting TriggerMode;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;
    public SectionToggleSetting TriggerZones;

    public KeepShooting()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ => UpdateSettingVisibility());
        TriggerMode.Tooltip = "Choose whether continuous shooting applies globally, only inside trigger zones, or both";

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            Tooltip = "Select which plants shoot continuously"
        };

        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            Tooltip = "Select which Parallel Universe plants shoot continuously"
        };

        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(TriggerMode, PlantsSelectedSetting, PuPlantsSelectedSetting);

        EndCategory();

        CreateCategory("Trigger Zones");

        TriggerZones = ZoneHelper.CreateZonesSetting(
            "Trigger Zones",
            "TriggerZones",
            "Trigger Zone",
            CreateTriggerZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones));
        TriggerZones.Tooltip = "Manage spatial trigger zones where selected plants shoot continuously";
        AddSettings(TriggerZones);

        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var list = ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Plant,
            TranslateEnum(typeof(PlantType)),
            EntitySelectSetting.PuPlant,
            TranslateEnum(typeof(PuPlantType)),
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones),
            () => Active,
            includePermanent: false);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is EntitySelectSetting es && es.Name == ZoneHelper.KeyEntities)
            {
                es.Blacklist = Banned.PlantTypeBanned;
                break;
            }
        }
        return list;
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        bool showGlobal = TriggerMode.Value != ZoneHelper.ModeZone;
        bool showZones = TriggerMode.Value != ZoneHelper.ModeGlobal;

        PlantsSelectedSetting.IsVisible = !inPu && showGlobal;
        PuPlantsSelectedSetting.IsVisible = inPu && showGlobal;

        SetCategoryVisible("Trigger Zones", showZones);
        TriggerZones.IsVisible = showZones;
        ZoneHelper.SyncAllSectionVisibility(TriggerZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var plantNames = TranslateEnum(typeof(PlantType));
        var puPlantNames = TranslateEnum(typeof(PuPlantType));
        PlantsSelectedSetting.CustomNames = plantNames;
        PuPlantsSelectedSetting.CustomNames = puPlantNames;
        ZoneHelper.UpdateSectionLanguage(TriggerZones, plantNames, puPlantNames);
    }

    private bool ShouldKeepShooting(Plant p)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal &&
            ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, false) != null)
        {
            return true;
        }
        return mode != ZoneHelper.ModeZone && PlantsSelectedSetting.IsSelected((int)p.thePlantType);
    }

    private bool ShouldPuKeepShooting(PuPlant p)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal &&
            ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, true) != null)
        {
            return true;
        }
        return mode != ZoneHelper.ModeZone && PuPlantsSelectedSetting.IsSelected((int)p.thePlantType);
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

            if (instance.ShouldKeepShooting(__instance))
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
            if (!instance.ShouldPuKeepShooting(plant)) return true;

            plant.Notice(PuNoticeType.StartShoot);
            return false;
        }
    }
}
