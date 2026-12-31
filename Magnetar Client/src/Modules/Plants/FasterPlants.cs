using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;



#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class FasterPlants : Module
{
    // Mod Info
    public override string Name { get; set; } = "Faster Plants";
    public override string Description { get; set; } = "Makes the selected plant(s) faster while the module is active.";
    public override string SearchHints { get; set; } = "fasterplants speedplants plantattack speedup plantspeed " +
        "fastplant plantspeedup plantcooldown plantrate quickplants plantfast plantaccelerator plantboost " +
        "attackspeed fire-rate plantspeeder fasterplantsmod plantvelocity fasterplantsup fasterplantspeed " +
        "faster-plants plantrapid plantswift plantspeedy plantturbo plantoverdrive plantbuff plantagility " +
        "plantquickness plantalacrity fastattack";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data
    public static FasterPlants instance;

    public SelectSetting TriggerMode;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;
    public FloatSetting AttackIntervalMultiplierSetting;
    public FloatSetting AnimationSpeedMultiplierSetting;
    public FloatSetting ProduceSpeedMultiplierSetting;
    public SectionToggleSetting TriggerZones;

    public LabelSetting AdvancedLabel;
    public SectionSetting IndividualPlantsSectionSetting;
    private bool _dirty;
    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();

    public FasterPlants()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ =>
        {
            _dirty = true;
            UpdateSettingVisibility();
        });
        TriggerMode.Tooltip = "Choose whether speed multipliers apply globally, only inside trigger zones, or both";

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Select which plants receive the global speed multipliers"
        };
        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Select which Parallel Universe plants receive the global speed multipliers"
        };
        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        AttackIntervalMultiplierSetting = new FloatSetting("Attack Interval", 0.01f, 50f, 50f, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Multiplier applied to plant attack speed"
        };
        AnimationSpeedMultiplierSetting = new FloatSetting("Animation Speed", 0.01f, 50f, 2f, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Multiplier applied to plant animation playback speed"
        };
        ProduceSpeedMultiplierSetting = new FloatSetting("Produce Speed", 0.01f, 50f, 50f, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Multiplier applied to plant sun or resource production speed"
        };

        AddSettings(TriggerMode, PlantsSelectedSetting, PuPlantsSelectedSetting, AttackIntervalMultiplierSetting,
            AnimationSpeedMultiplierSetting, ProduceSpeedMultiplierSetting
        );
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
        TriggerZones.Tooltip = "Manage spatial trigger zones with per-zone speed multipliers";
        AddSettings(TriggerZones);
        EndCategory();

        CreateCategory("Advanced", false);

        AdvancedLabel = new("Modifications done here are preferred over Global modifications");

        IndividualPlantsSectionSetting = new SectionSetting("Individual Plant",
            (index) => new List<Setting>
            {
                new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
                {
                    Blacklist = Banned.PlantTypeBanned,
                    CustomNames = TranslateEnum(typeof(PlantType)),
                    OnSelectionChanged = (_, _) => _dirty = true,
                    Tooltip = "Select plants that use these custom speed overrides instead of global values"
                },
                new FloatSetting("Attack Interval", 0.01f, 50f, 1f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Override attack speed multiplier for the selected plants" },
                new FloatSetting("Animation Speed", 0.01f, 50f, 1f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Override animation speed multiplier for the selected plants" },
                new FloatSetting("Produce Speed", 0.01f, 50f, 1f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Override production speed multiplier for the selected plants" },
            }, 0)
        {
            OnSectionsChanged = () => _dirty = true,
            Tooltip = "Define per-plant speed multiplier overrides that take priority over global settings"
        };

        AddSettings(AdvancedLabel, IndividualPlantsSectionSetting);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var atk = new FloatSetting("Attack Interval", 0.01f, 50f, 50f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Attack speed multiplier applied to plants inside this zone" };
        var anim = new FloatSetting("Animation Speed", 0.01f, 50f, 2f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Animation speed multiplier applied to plants inside this zone" };
        var prod = new FloatSetting("Produce Speed", 0.01f, 50f, 50f, 3) { OnValueChanged = _ => _dirty = true, Tooltip = "Production speed multiplier applied to plants inside this zone" };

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
            atk,
            anim,
            prod);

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
        AttackIntervalMultiplierSetting.IsVisible = showGlobal;
        AnimationSpeedMultiplierSetting.IsVisible = showGlobal;
        ProduceSpeedMultiplierSetting.IsVisible = showGlobal;
        SetCategoryVisible("Advanced", showGlobal);

        SetCategoryVisible("Trigger Zones", showZones);
        TriggerZones.IsVisible = showZones;
        ZoneHelper.SyncAllSectionVisibility(TriggerZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored()
    {
        UpdateSettingVisibility();
        if (Active)
        {
            _dirty = true;
            UpdateModifiers();
        }
    }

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

    private bool TryGetPlantMultipliers(int plantId, out float attackMult, out float animMult, out float produceMult)
    {
        var sections = IndividualPlantsSectionSetting.Sections;
        for (int i = sections.Count - 1; i >= 0; i--)
        {
            var sec = sections[i];
            if (sec.Find<MultiSelectSetting>("Entities", out var secMulti) && secMulti.IsSelected(plantId))
            {
                var atk = sec.Find<FloatSetting>("Attack Interval");
                var anim = sec.Find<FloatSetting>("Animation Speed");
                var prod = sec.Find<FloatSetting>("Produce Speed");

                attackMult = atk != null ? atk.Value : 1f;
                animMult = anim != null ? anim.Value : 1f;
                produceMult = prod != null ? prod.Value : 1f;
                return true;
            }
        }

        if (PlantsSelectedSetting.IsSelected(plantId))
        {
            attackMult = AttackIntervalMultiplierSetting.Value;
            animMult = AnimationSpeedMultiplierSetting.Value;
            produceMult = ProduceSpeedMultiplierSetting.Value;
            return true;
        }

        attackMult = 1f;
        animMult = 1f;
        produceMult = 1f;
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
        EntityStatManager.RemoveModifier(Name, PlantStats.AttackInterval);
        EntityStatManager.RemoveModifier(Name, PlantStats.AnimationSpeed);
        EntityStatManager.RemoveModifier(Name, PlantStats.ProduceInterval);
        EntityStatManager.RemoveModifier(Name, PuPlantStats.AttackInterval);
        EntityStatManager.RemoveModifier(Name, PuPlantStats.AnimationSpeed);
        EntityStatManager.RemoveModifier(Name, PuPlantStats.ProduceInterval);
    }

    private bool TryGetEffectivePlantMultipliers(Plant p, out float attackMult, out float animMult, out float produceMult)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = _zoneTracker.GetEffective(p.Pointer);
            if (sec != null)
            {
                attackMult = sec.Find<FloatSetting>("Attack Interval")?.Value ?? 1f;
                animMult = sec.Find<FloatSetting>("Animation Speed")?.Value ?? 1f;
                produceMult = sec.Find<FloatSetting>("Produce Speed")?.Value ?? 1f;
                return true;
            }
        }

        if (mode != ZoneHelper.ModeZone)
        {
            return TryGetPlantMultipliers((int)p.thePlantType, out attackMult, out animMult, out produceMult);
        }

        attackMult = 1f;
        animMult = 1f;
        produceMult = 1f;
        return false;
    }

    private bool TryGetEffectivePuPlantMultipliers(PuPlant p, out float attackMult, out float animMult, out float produceMult)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = _puZoneTracker.GetEffective(p.Pointer);
            if (sec != null)
            {
                attackMult = sec.Find<FloatSetting>("Attack Interval")?.Value ?? 1f;
                animMult = sec.Find<FloatSetting>("Animation Speed")?.Value ?? 1f;
                produceMult = sec.Find<FloatSetting>("Produce Speed")?.Value ?? 1f;
                return true;
            }
        }

        if (mode != ZoneHelper.ModeZone && PuPlantsSelectedSetting.IsSelected((int)p.thePlantType))
        {
            attackMult = AttackIntervalMultiplierSetting.Value;
            animMult = AnimationSpeedMultiplierSetting.Value;
            produceMult = ProduceSpeedMultiplierSetting.Value;
            return true;
        }

        attackMult = 1f;
        animMult = 1f;
        produceMult = 1f;
        return false;
    }

    private void UpdateModifiers()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, PlantStats.AttackInterval, ModifierOp.Multiply, p =>
            TryGetEffectivePlantMultipliers(p, out float atk, out _, out _) && atk > 0f ? atk : 1f);

        EntityStatManager.SetModifier(Name, PlantStats.AnimationSpeed, ModifierOp.Multiply, p =>
            TryGetEffectivePlantMultipliers(p, out _, out float anim, out _) ? anim : 1f);

        EntityStatManager.SetModifier(Name, PlantStats.ProduceInterval, ModifierOp.Multiply, p =>
            TryGetEffectivePlantMultipliers(p, out _, out _, out float prod) && prod > 0f ? prod : 1f);

        EntityStatManager.SetModifier(Name, PuPlantStats.AttackInterval, ModifierOp.Multiply, p =>
            TryGetEffectivePuPlantMultipliers(p, out float atk, out _, out _) && atk > 0f ? atk : 1f);

        EntityStatManager.SetModifier(Name, PuPlantStats.AnimationSpeed, ModifierOp.Multiply, p =>
            TryGetEffectivePuPlantMultipliers(p, out _, out float anim, out _) ? anim : 1f);

        EntityStatManager.SetModifier(Name, PuPlantStats.ProduceInterval, ModifierOp.Multiply, p =>
            TryGetEffectivePuPlantMultipliers(p, out _, out _, out float prod) && prod > 0f ? prod : 1f);
    }

    [HarmonyPatch(typeof(Plant))]
    public class PlantPatch
    {
        [HarmonyPatch(nameof(Plant.FixedUpdate))]
        [HarmonyPrefix]
        public static bool UpdatePrefix(Plant __instance)
        {
            if (__instance.thePlantProduceCountDown > __instance.thePlantProduceInterval)
            {
                __instance.thePlantProduceCountDown = __instance.thePlantProduceInterval;
            }

            if (__instance.thePlantAttackCountDown > __instance.thePlantAttackInterval)
            {
                __instance.thePlantAttackCountDown = __instance.thePlantAttackInterval;
            }

            return true;
        }
    }
}
