using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class BuffZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Buff Zombies";
    public override string Description { get; set; } = "Buffs the selected zombie(s) while the module is active.";
    public override string SearchHints { get; set; } = "buffzombies buffzombie bufzombie buffingzombies hpbuff healthboost " +
        "strongzombies zombiehp morehealth tankyzombies zombiefy buffzombs biffzombies buffzombes hpup extrahealth " +
        "buffedzombs healthup zombieboost buffmod buffactive buff-zombies hpplus zombiefying zombiebiff buffzom biffzom " +
        "hpp boost buffzombiez";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data
    public static BuffZombies instance;

    public SelectSetting TriggerMode;
    public EntitySelectSetting ZombieSelectedSetting;
    public EntitySelectSetting PuZombieSelectedSetting;
    public FloatSetting HpMultiplierSettig;
    public SectionToggleSetting TriggerZones;

    public override bool Active { get; set; }

    private bool _dirty;
    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();

    public BuffZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ =>
        {
            _dirty = true;
            UpdateSettingVisibility();
        });
        TriggerMode.Tooltip = "Choose whether zombies are buffed globally, inside zones, or both";

        ZombieSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Zombies that receive the health buff in global mode"
        };

        ZombieSelectedSetting.SelectAll(setDefault: true);

        PuZombieSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Parallel Universe zombies that receive the health buff in global mode"
        };

        PuZombieSelectedSetting.SelectAll(setDefault: true);

        HpMultiplierSettig = new FloatSetting("Hp Multiply", 0.1f, 100, 2, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Multiplier applied to selected zombies' health and armor in global mode"
        };

        AddSettings(TriggerMode, ZombieSelectedSetting, PuZombieSelectedSetting, HpMultiplierSettig);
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
        TriggerZones.Tooltip = "Custom zones that buff matching zombies when they enter";
        AddSettings(TriggerZones);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var hpMult = new FloatSetting("Hp Multiply", 0.1f, 100, 2, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Multiplier applied to matching zombies' health and armor in this zone"
        };

        var list = ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Zombie,
            TranslateEnum(typeof(ZombieType)),
            EntitySelectSetting.PuZombie,
            TranslateEnum(typeof(PuZombieType)),
            () =>
            {
                _dirty = true;
                ZoneHelper.SyncAllSectionVisibility(TriggerZones);
            },
            () => Active,
            includePermanent: true,
            hpMult);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is EntitySelectSetting es && es.Name == ZoneHelper.KeyEntities)
            {
                es.Blacklist = Banned.ZombieTypeBanned;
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

        ZombieSelectedSetting.IsVisible = !inPu && showGlobal;
        PuZombieSelectedSetting.IsVisible = inPu && showGlobal;
        HpMultiplierSettig.IsVisible = showGlobal;

        SetCategoryVisible("Trigger Zones", showZones);
        TriggerZones.IsVisible = showZones;
        ZoneHelper.SyncAllSectionVisibility(TriggerZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var zombieNames = TranslateEnum(typeof(ZombieType));
        var puZombieNames = TranslateEnum(typeof(PuZombieType));
        ZombieSelectedSetting.CustomNames = zombieNames;
        PuZombieSelectedSetting.CustomNames = puZombieNames;
        ZoneHelper.UpdateSectionLanguage(TriggerZones, zombieNames, puZombieNames);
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
                var zombies = GameData.ZombieList;
                for (int i = 0; i < zombies.Count; i++)
                {
                    var z = zombies[i];
                    if (z == null) continue;
                    var matched = ZoneHelper.FindMatchingZone(TriggerZones, z.transform.position, (int)z.theZombieType, false);
                    if (_zoneTracker.Update(z.Pointer, matched, out _))
                    {
                        EntityStatManager.Evaluate(z);
                    }
                }
            }

            if (!GameData.PuBoardInstanceIsNull)
            {
                var puZombies = GameData.PuZombieList;
                for (int i = 0; i < puZombies.Count; i++)
                {
                    var z = puZombies[i];
                    if (z == null || z.IsDead) continue;
                    var matched = ZoneHelper.FindMatchingZone(TriggerZones, z.transform.position, (int)z.theZombieType, true);
                    if (_puZoneTracker.Update(z.Pointer, matched, out _))
                    {
                        EntityStatManager.Evaluate(z);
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
        EntityStatManager.RemoveModifier(Name, ZombieStats.MaxHealth);
        EntityStatManager.RemoveModifier(Name, ZombieStats.Armor1Max);
        EntityStatManager.RemoveModifier(Name, ZombieStats.Armor2Max);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.MaxHealth);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Armor1Max);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Armor2Max);
    }

    private float GetZombieHpMult(Zombie z)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = _zoneTracker.GetEffective(z.Pointer);
            if (sec != null) return sec.Find<FloatSetting>("Hp Multiply")?.Value ?? 1f;
        }
        if (mode != ZoneHelper.ModeZone && ZombieSelectedSetting.IsSelected((int)z.theZombieType))
            return HpMultiplierSettig.Value;
        return 1f;
    }

    private float GetPuZombieHpMult(PuZombie z)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = _puZoneTracker.GetEffective(z.Pointer);
            if (sec != null) return sec.Find<FloatSetting>("Hp Multiply")?.Value ?? 1f;
        }
        if (mode != ZoneHelper.ModeZone && PuZombieSelectedSetting.IsSelected((int)z.theZombieType))
            return HpMultiplierSettig.Value;
        return 1f;
    }

    private void UpdateModifiers()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, ZombieStats.MaxHealth, ModifierOp.Multiply, z => GetZombieHpMult(z));
        EntityStatManager.SetModifier(Name, ZombieStats.Armor1Max, ModifierOp.Multiply, z => GetZombieHpMult(z));
        EntityStatManager.SetModifier(Name, ZombieStats.Armor2Max, ModifierOp.Multiply, z => GetZombieHpMult(z));

        EntityStatManager.SetModifier(Name, PuZombieStats.MaxHealth, ModifierOp.Multiply, z => GetPuZombieHpMult(z));
        EntityStatManager.SetModifier(Name, PuZombieStats.Armor1Max, ModifierOp.Multiply, z => GetPuZombieHpMult(z));
        EntityStatManager.SetModifier(Name, PuZombieStats.Armor2Max, ModifierOp.Multiply, z => GetPuZombieHpMult(z));
    }
}
