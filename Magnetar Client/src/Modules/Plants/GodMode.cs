using System.Collections.Generic;
using HarmonyLib;
using Magnetar_Client.UI.Setting;
using UnityEngine;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
namespace Magnetar_Client.Modules;

public class GodMode : Module
{
    // Mod Info
    public override string Name { get; set; } = "God Mode";
    public override string Description { get; set; } = "Makes Plants Invincible.";
    public override string SearchHints { get; set; } = "godmode godmod invincibilty invinsible invincabel unkillable " +
        "nodamage immortal immortel invincibillity goddmode godmdoe invuln invulnerable invunrable invun invinc plantgod " +
        "plantinvincibility invensible invonceable invinci godmodecheat no-die infinitelife god-mode invinciblity godmodde";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static GodMode instance;

    public SelectSetting TriggerMode;
    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;

    public BoolSetting ImmuneToDamage;
    public BoolSetting ImmuneToVehicle;
    public BoolSetting ImmuneToShovel;
    public SectionToggleSetting TriggerZones;

    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();


    public GodMode()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ => UpdateSettingVisibility());
        TriggerMode.Tooltip = "Choose whether invincibility applies globally, only inside trigger zones, or both";

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            Tooltip = "Select which plants receive global invincibility"
        };

        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            Tooltip = "Select which Parallel Universe plants receive global invincibility"
        };

        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        ImmuneToDamage = new BoolSetting("Immune To Damage", true)
        {
            Tooltip = "Prevent selected plants from taking zombie and projectile damage"
        };
        ImmuneToVehicle = new BoolSetting("Immune To Vehicle", true)
        {
            Tooltip = "Prevent selected plants from being crushed by vehicles"
        };
        ImmuneToShovel = new BoolSetting("Immune To Shovel", true)
        {
            Tooltip = "Prevent selected plants from being dug up by non-player shovel actions"
        };

        AddSettings(TriggerMode, PlantsSelectedSetting, PuPlantsSelectedSetting, ImmuneToDamage, ImmuneToVehicle, ImmuneToShovel);

        EndCategory();

        CreateCategory("Trigger Zones");

        TriggerZones = ZoneHelper.CreateZonesSetting(
            "Trigger Zones",
            "TriggerZones",
            "Trigger Zone",
            CreateTriggerZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones));
        TriggerZones.Tooltip = "Manage spatial trigger zones with per-zone plant immunities";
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
            includePermanent: true,
            new BoolSetting("Immune To Damage", true) { Tooltip = "Prevent plants inside this zone from taking damage" },
            new BoolSetting("Immune To Vehicle", true) { Tooltip = "Prevent plants inside this zone from being crushed by vehicles" },
            new BoolSetting("Immune To Shovel", true) { Tooltip = "Prevent plants inside this zone from being dug up by non-player shovel actions" });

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
        ImmuneToDamage.IsVisible = showGlobal;
        ImmuneToVehicle.IsVisible = showGlobal;
        ImmuneToShovel.IsVisible = showGlobal;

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

    public override void OnEnable()
    {
        _zoneTracker.Clear();
        _puZoneTracker.Clear();
    }

    public override void OnDisable()
    {
        _zoneTracker.Clear();
        _puZoneTracker.Clear();
    }

    public override void OnUpdateActive()
    {
        if (TriggerMode.Value == ZoneHelper.ModeGlobal) return;

        if (!GameData.BoardInstanceIsNull)
        {
            var plants = GameData.PlantList;
            for (int i = 0; i < plants.Count; i++)
            {
                Plant p = plants[i];
                if (p == null) continue;
                var matched = ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, false);
                _zoneTracker.Update(p.Pointer, matched, out _);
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
                _puZoneTracker.Update(p.Pointer, matched, out _);
            }
        }
    }

    private bool IsPlantImmune(Plant p, string immunityKey, bool globalImmunity)
    {
        if (p == null) return false;
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, false)
                ?? _zoneTracker.GetEffective(p.Pointer);
            if (sec != null)
            {
                return sec.Find<BoolSetting>(immunityKey)?.Value ?? false;
            }
        }

        return mode != ZoneHelper.ModeZone
            && globalImmunity
            && PlantsSelectedSetting.IsSelected((int)p.thePlantType);
    }

    private bool IsPuPlantImmune(PuPlant p, string immunityKey, bool globalImmunity)
    {
        if (p == null) return false;
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = ZoneHelper.FindMatchingZone(TriggerZones, p.transform.position, (int)p.thePlantType, true)
                ?? _puZoneTracker.GetEffective(p.Pointer);
            if (sec != null)
            {
                return sec.Find<BoolSetting>(immunityKey)?.Value ?? false;
            }
        }

        return mode != ZoneHelper.ModeZone
            && globalImmunity
            && PuPlantsSelectedSetting.IsSelected((int)p.thePlantType);
    }


    // Mod Logic


    [HarmonyPatch(typeof(Plant))]
    public static class PlantGodModePatch
    {
        [HarmonyPatch(nameof(Plant.RealTakeDamage))]
        [HarmonyPrefix]
        public static bool RealTakeDamagePrefix(Plant __instance, int damage)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active) return true;

            if (instance.IsPlantImmune(__instance, "Immune To Damage", instance.ImmuneToDamage.Value))
                return false;

            return true;
        }

        [HarmonyPatch(nameof(Plant.TakeDamage))]
        [HarmonyPrefix]
        public static bool TakeDamagePrefix(Plant __instance, int damage, int damageType)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active) return true;

            if (instance.IsPlantImmune(__instance, "Immune To Damage", instance.ImmuneToDamage.Value))
                return false;

            return true;
        }
        
        [HarmonyPatch(nameof(Plant.Crashed))]
        [HarmonyPrefix]
        public static bool CrashedPatch(Plant __instance, int level, int soundID, Zombie zombie)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active) return true;

            if (instance.IsPlantImmune(__instance, "Immune To Vehicle", instance.ImmuneToVehicle.Value))
                return false;

            return true;
        }

        [HarmonyPatch(nameof(Plant.Die))]
        [HarmonyPrefix]
        public static bool DiePatch(Plant __instance, Plant.DieReason reason)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active) return true;

            if (reason == Plant.DieReason.ByShovel &&
                instance.IsPlantImmune(__instance, "Immune To Shovel", instance.ImmuneToShovel.Value))
            {
                Shovel shovel = Shovel.Instance;

                if (shovel == null) return false;
                if (!shovel.isActiveAndEnabled || shovel.isPickUp) return false;

                // Only works if the shovel is used by Player
                if (shovel.mouse.theMouseColumn == __instance.thePlantColumn &&
                    shovel.mouse.theMouseRow == __instance.thePlantRow) return true;
                if (TypeMgr.FlyingPlants(__instance.thePlantType))
                {
                    if (shovel.mouse.theMouseColumn == __instance.thePlantColumn &&
                    shovel.mouse.theMouseRow == (__instance.thePlantRow - 1)) return true;
                }
                
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PuHealthComponent))]
    public static class PuPlantGodModePatch
    {
        [HarmonyPatch(nameof(PuHealthComponent.TakeDamage))]
        [HarmonyPrefix]
        public static bool TakeDamagePrefix(PuHealthComponent __instance)
        {
            if (instance == null || GameData.PuBoardInstanceIsNull || !instance.Active) return true;

            var plant = __instance?.Entity?.TryCast<PuPlant>();
            if (plant != null && instance.IsPuPlantImmune(plant, "Immune To Damage", instance.ImmuneToDamage.Value))
            {
                return false;
            }

            return true;
        }
    }
    
}
