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

    public SelectSetting TriggerMode;
    public FloatSetting plantSize;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;
    public SectionToggleSetting TriggerZones;

    public LabelSetting AdvancedLabel;
    public SectionSetting IndividualPlantsSectionSetting;
    private bool _dirty;
    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();

    public SmallerPlants()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ =>
        {
            _dirty = true;
            UpdateSettingVisibility();
        });
        TriggerMode.Tooltip = "Choose whether plant scaling applies globally, only inside trigger zones, or both";

        plantSize = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Scale multiplier applied to selected plants"
        };

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Select which plants are resized globally"
        };
        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Select which Parallel Universe plants are resized globally"
        };
        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(TriggerMode, plantSize, PlantsSelectedSetting, PuPlantsSelectedSetting);

        EndCategory();

        CreateCategory("Trigger Zones");

        TriggerZones = ZoneHelper.CreateZonesSetting(
            "Trigger Zones",
            "TriggerZones",
            "Trigger Zone",
            CreateTriggerZoneTemplate,
            () =>
            {
                _dirty = true;
                ZoneHelper.SyncAllSectionVisibility(TriggerZones);
            });
        TriggerZones.Tooltip = "Manage spatial trigger zones with per-zone plant scale multipliers";
        AddSettings(TriggerZones);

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
                    OnSelectionChanged = (_, _) => _dirty = true,
                    Tooltip = "Select plants that use this custom scale override instead of the global value"
                },
                new FloatSetting("Scale multiplier", 0.5f, 2f, 1f, 3, 0f) { OnValueChanged = _ => _dirty = true, Tooltip = "Override scale multiplier for the selected plants" },
            }, 0)
        {
            OnSectionsChanged = () => _dirty = true,
            Tooltip = "Define per-plant scale overrides that take priority over global settings"
        };

        AddSettings(AdvancedLabel, IndividualPlantsSectionSetting);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var scale = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f) { OnValueChanged = _ => _dirty = true, Tooltip = "Scale multiplier applied to plants inside this zone" };

        var list = ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Plant,
            TranslateEnum(typeof(PlantType)),
            EntitySelectSetting.PuPlant,
            TranslateEnum(typeof(PuPlantType)),
            () =>
            {
                _dirty = true;
                ZoneHelper.SyncAllSectionVisibility(TriggerZones);
            },
            () => Active,
            includePermanent: true,
            scale);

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

        plantSize.IsVisible = showGlobal;
        PlantsSelectedSetting.IsVisible = !inPu && showGlobal;
        PuPlantsSelectedSetting.IsVisible = inPu && showGlobal;
        SetCategoryVisible("Advanced", showGlobal);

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
        foreach (var section in IndividualPlantsSectionSetting.Sections)
        {
            if (section.Find<MultiSelectSetting>("Entities", out var setting))
            {
                setting.CustomNames = plantNames;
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
        _zoneTracker.Clear();
        _puZoneTracker.Clear();
        UpdateModifiers();
    }

    public override void OnUpdateActive()
    {
        if (TriggerMode.Value != ZoneHelper.ModeGlobal)
        {
            if (!GameData.BoardInstanceIsNull)
            {
                var plants = GameData.PlantList;
                for (int i = 0; i < plants.Count; i++)
                {
                    Plant p = plants[i];
                    if (p == null) continue;
                    var matched = ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, false);
                    if (_zoneTracker.Update(p.Pointer, matched, out _))
                    {
                        EntityStatManager.Evaluate(p);
                    }
                }
            }

            if (!GameData.PuBoardInstanceIsNull)
            {
                var puPlants = GameData.PuPlantList;
                for (int i = 0; i < puPlants.Count; i++)
                {
                    PuPlant p = puPlants[i];
                    if (p == null || p.IsDead) continue;
                    var matched = ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, true);
                    if (_puZoneTracker.Update(p.Pointer, matched, out _))
                    {
                        EntityStatManager.Evaluate(p);
                    }
                }
            }
        }

        if (!_dirty) return;
        _dirty = false;
        UpdateModifiers();
    }

    public override void OnDisable()
    {
        _dirty = false;
        _zoneTracker.Clear();
        _puZoneTracker.Clear();
        EntityStatManager.RemoveModifier(Name, PlantStats.Scale);
        EntityStatManager.RemoveModifier(Name, PuPlantStats.Scale);
    }

    private void UpdateModifiers()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, PlantStats.Scale, ModifierOp.Multiply, p =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _zoneTracker.GetEffective(p.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Scale multiplier")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && TryGetPlantMultipliers((int)p.thePlantType, out float m))
                return m;
            return 1f;
        });

        EntityStatManager.SetModifier(Name, PuPlantStats.Scale, ModifierOp.Multiply, p =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _puZoneTracker.GetEffective(p.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Scale multiplier")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && PuPlantsSelectedSetting.IsSelected((int)p.thePlantType))
                return plantSize.Value;
            return 1f;
        });
    }
}
