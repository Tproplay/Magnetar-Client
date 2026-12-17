using System.Collections.Generic;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

namespace Magnetar_Client.Modules;

public class KillPlants : Module
{
    // Mod Info
    public override string Name { get; set; } = "Kill All Plants";
    public override string Description { get; set; } = "Kills the selected plant(s) globally or inside custom Kill Zones while the module is active.";
    public override string SearchHints { get; set; } = "killallplants killplants plantkiller removeplants " +
        "deleteplants plantremoval plantslayer destroyplants exterminateplants plantexterminator plantclear " +
        "clearplants wipeplants plantwipe plantdeath deathplants killallplant killalplants kilallplants " +
        "killallplantes killallplantts plantdestructor plantdestroyer plantdeleter plantsmasher plantpurger " +
        "plantexecutioner plantelimination plantterminator plantender planteraser plantvanisher killzone";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static KillPlants instance;

    public SelectSetting KillMode;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;
    public SectionToggleSetting KillZones;

    public bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    private float _deltaTime;

    public KillPlants()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        KillMode = KillZoneHelper.CreateKillModeSetting(_ => UpdateSettingVisibility());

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

        AddSettings(KillMode, PlantsSelectedSetting, PuPlantsSelectedSetting);

        EndCategory();

        CreateCategory("Kill Zones");

        KillZones = KillZoneHelper.CreateKillZonesSetting(
            "KillZones",
            CreateKillZoneTemplate,
            () => KillZoneHelper.SyncAllSectionVisibility(KillZones));
        AddSettings(KillZones);

        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse);
        AddSettings(AutoTurnOff);

        EndCategory();
    }

    private List<Setting> CreateKillZoneTemplate(int index)
    {
        var list = KillZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Plant,
            TranslateEnum(typeof(PlantType)),
            EntitySelectSetting.PuPlant,
            TranslateEnum(typeof(PuPlantType)),
            () => KillZoneHelper.SyncAllSectionVisibility(KillZones),
            () => Active);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is EntitySelectSetting es && es.Name == KillZoneHelper.KeyEntities)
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
        bool showGlobal = KillMode.Value != KillZoneHelper.ModeKillZones;
        bool showZones = KillMode.Value != KillZoneHelper.ModeGlobal;
        PlantsSelectedSetting.IsVisible = !inPu && showGlobal;
        PuPlantsSelectedSetting.IsVisible = inPu && showGlobal;
        SetCategoryVisible("Kill Zones", showZones);
        KillZones.IsVisible = showZones;
        bool showExtra = KillMode.Value == KillZoneHelper.ModeGlobal;
        SetCategoryVisible("Extra", showExtra);
        AutoTurnOff.IsVisible = showExtra;
        KillZoneHelper.SyncAllSectionVisibility(KillZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var plantNames = TranslateEnum(typeof(PlantType));
        var puPlantNames = TranslateEnum(typeof(PuPlantType));
        PlantsSelectedSetting.CustomNames = plantNames;
        PuPlantsSelectedSetting.CustomNames = puPlantNames;
        KillZoneHelper.UpdateSectionLanguage(KillZones, plantNames, puPlantNames);
    }

    public override void OnEnable()
    {
        _deltaTime = 0f;
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        int mode = KillMode.Value;

        // Handle auto turn off only in Global mode
        if (AutoTurnOff.Value && mode == KillZoneHelper.ModeGlobal)
        {
            _deltaTime += Time.deltaTime;
            if (_deltaTime > 0.3f)
            {
                Active = false;
                _deltaTime = 0f;
            }
        }

        bool runGlobal = mode == KillZoneHelper.ModeGlobal || mode == KillZoneHelper.ModeBoth;
        bool runZones = mode == KillZoneHelper.ModeKillZones || mode == KillZoneHelper.ModeBoth;

        if (!BoardInstanceIsNull)
        {
            for (int i = PlantList.Count - 1; i >= 0; i--)
            {
                Plant plant = PlantList[i];
                if (plant == null) continue;

                bool kill = (runGlobal && PlantsSelectedSetting.IsSelected((int)plant.thePlantType))
                    || (runZones && ShouldKillPlantInZones(plant));

                if (kill)
                {
                    plant.Die(Plant.DieReason.BySelf);
                }
            }
        }

        if (!PuBoardInstanceIsNull)
        {
            var puPlants = PuPlantList;
            for (int i = puPlants.Count - 1; i >= 0; i--)
            {
                PuPlant plant = puPlants[i];
                if (plant == null || plant.IsDead) continue;

                bool kill = (runGlobal && PuPlantsSelectedSetting.IsSelected((int)plant.thePlantType))
                    || (runZones && ShouldKillPuPlantInZones(plant));

                if (kill)
                {
                    plant.Die();
                }
            }
        }
    }

    private bool ShouldKillPlantInZones(Plant plant)
    {
        if (KillZones?.Sections == null || KillZones.Sections.Count == 0) return false;
        Vector2 pos = plant.transform.position;
        int typeId = (int)plant.thePlantType;

        for (int i = 0; i < KillZones.Sections.Count; i++)
        {
            var sec = KillZones.Sections[i];
            if (!sec.IsEnabled) continue;
            if (!sec.Find<EntitySelectSetting>(KillZoneHelper.KeyEntities, out var entities) || !entities.IsSelected(typeId))
                continue;
            if (KillZoneHelper.IsHit(sec, pos))
                return true;
        }
        return false;
    }

    private bool ShouldKillPuPlantInZones(PuPlant plant)
    {
        if (KillZones?.Sections == null || KillZones.Sections.Count == 0) return false;
        Vector2 pos = plant.transform.position;
        int typeId = (int)plant.thePlantType;

        for (int i = 0; i < KillZones.Sections.Count; i++)
        {
            var sec = KillZones.Sections[i];
            if (!sec.IsEnabled) continue;
            if (!sec.Find<EntitySelectSetting>(KillZoneHelper.KeyPuEntities, out var entities) || !entities.IsSelected(typeId))
                continue;
            if (KillZoneHelper.IsHit(sec, pos))
                return true;
        }
        return false;
    }
}
