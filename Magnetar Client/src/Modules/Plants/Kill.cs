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
    public override string Description { get; set; } = "Kills the selected plant(s) while the module is active.";
    public override string SearchHints { get; set; } = "killallplants killplants plantkiller removeplants " +
        "deleteplants plantremoval plantslayer destroyplants exterminateplants plantexterminator plantclear " +
        "clearplants wipeplants plantwipe plantdeath deathplants killallplant killalplants kilallplants " +
        "killallplantes killallplantts plantdestructor plantdestroyer plantdeleter plantsmasher plantpurger " +
        "plantexecutioner plantelimination plantterminator plantender planteraser plantvanisher";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static KillPlants instance;

    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;

    public bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    public static float deltaTime;

    public KillPlants()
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
        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse);
        AddSettings(AutoTurnOff);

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
    public override void OnUpdateActive()
    {
        // Handle auto turn off
        if (AutoTurnOff.Value)
        {
            deltaTime += Time.deltaTime;
            if (deltaTime > 0.3f)
            {
                Active = false;
                deltaTime = 0;
            }
        }

        if (!BoardInstanceIsNull)
        {
            for (int i = PlantList.Count - 1; i >= 0; i--)
            {
                Plant plant = PlantList[i];
                if (plant != null)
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
                if (plant != null && !plant.IsDead && PuPlantsSelectedSetting.IsSelected((int)plant.thePlantType))
                {
                    plant.Die();
                }
            }
        }
    }
}