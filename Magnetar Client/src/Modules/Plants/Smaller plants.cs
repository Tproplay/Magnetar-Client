using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class SmallerPlants : Module
{
    // Mod Info
    public override string Name { get; set; } = "Smaller Plants";
    public override string Description { get; set; } = "Changes the size of selected plants.";
    public override string SearchHints { get; set; } = "smallerplants miniplants tinyplants plantscale " +
        "plantresize plantscaler minatureplants scaleplants compactplants microplants plantsize plantshrinker " +
        "shrinkplants resizeplants miniplantmod plantzoom scaledplants tinyplantmod microplantmod sizechanger";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data
    public static SmallerPlants instance;

    public FloatSetting plantSize;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;

    public LabelSetting AdvancedLabel;
    public SectionSetting IndividualPlantsSectionSetting;
    private bool _dirty;

    public SmallerPlants()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        plantSize = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f)
        {
            OnValueChanged = _ => _dirty = true
        };

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            OnSelectionChanged = (_, _) => _dirty = true
        };
        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            OnSelectionChanged = (_, _) => _dirty = true
        };
        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(plantSize, PlantsSelectedSetting, PuPlantsSelectedSetting);

        EndCategory();

        CreateCategory("Advanced");

        AdvancedLabel = new("Modifications done here are preferred over Global modifications");

        IndividualPlantsSectionSetting = new SectionSetting("Individual Plant",
            (index) => new List<Setting>
            {
                new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
                {
                    Blacklist = Banned.PlantTypeBanned,
                    CustomNames = TranslateEnum(typeof(PlantType)),
                    OnSelectionChanged = (_, _) => _dirty = true
                },
                new FloatSetting("Scale multiplier", 0.5f, 2f, 1f, 3, 0f) { OnValueChanged = _ => _dirty = true },
            }, 0)
        {
            OnSectionsChanged = () => _dirty = true
        };

        AddSettings(AdvancedLabel, IndividualPlantsSectionSetting);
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
        foreach (var section in IndividualPlantsSectionSetting.Sections)
        {
            if (section.Find<MultiSelectSetting>("Entities", out var setting))
            {
                setting.CustomNames = TranslateEnum(typeof(PlantType));
            }
        }
    }

    // Mod Logic
    private bool TryGetPlantMultipliers(int plantId, out float scaleMult)
    {
        var sections = IndividualPlantsSectionSetting.Sections;
        for (int i = sections.Count - 1; i >= 0; i--)
        {
            var sec = sections[i];
            if (sec.Find<MultiSelectSetting>("Entities", out var secMulti) && secMulti.IsSelected(plantId))
            {
                var scale = sec.Find<FloatSetting>("Scale multiplier");
                scaleMult = scale != null ? scale.Value : 1f;
                return true;
            }
        }

        if (PlantsSelectedSetting.IsSelected(plantId))
        {
            scaleMult = plantSize.Value;
            return true;
        }

        scaleMult = 1f;
        return false;
    }

    public override void OnEnable()
    {
        _dirty = false;
        UpdateModifiers();
    }

    public override void OnUpdateActive()
    {
        if (!_dirty) return;
        _dirty = false;
        UpdateModifiers();
    }

    public override void OnDisable()
    {
        _dirty = false;
        EntityStatManager.RemoveModifier(Name, PlantStats.Scale);
        EntityStatManager.RemoveModifier(Name, PuPlantStats.Scale);
    }

    private void UpdateModifiers()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, PlantStats.Scale, ModifierOp.Multiply,
            p => TryGetPlantMultipliers((int)p.thePlantType, out float m) ? m : 1f);
        EntityStatManager.SetModifier(Name, PuPlantStats.Scale, ModifierOp.Multiply,
            p => PuPlantsSelectedSetting.IsSelected((int)p.thePlantType) ? plantSize.Value : 1f);
    }
}
