using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class FasterZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Faster Zombies";
    public override string Description { get; set; } = "Makes the selected zombie(s) faster while the module is active.";
    public override string SearchHints { get; set; } = "fasterzombies speedzombies zombieboost zombiespeed fastzombies " +
        "zombiespeedup quickzombies zombievelocity zombierun runzombies fastzombie zombiespeedmod zombiespeeder " +
        "speedupzombies rapidzombies swiftzombies turbozombies zombieagility zombiequickness zombiealacrity " +
        "zombiefast zombiesprint zombiesprinting zombieoverdrive zombiemovement fasterzombie speedyzombies " +
        "fastmovezombies zombiehurry zombierapid";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data
    public static FasterZombies instance;

    public SelectSetting TriggerMode;
    public EntitySelectSetting ZombieSelectedSetting;
    public EntitySelectSetting PuZombieSelectedSetting;
    public FloatSetting theSpeedSetting;
    public SectionToggleSetting TriggerZones;
    public override bool Active { get; set; }

    private bool _dirty;
    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();

    public FasterZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ =>
        {
            _dirty = true;
            UpdateSettingVisibility();
        });
        TriggerMode.Tooltip = "Choose whether zombies are sped up globally, inside zones, or both";

        ZombieSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Zombies whose speed is modified in global mode"
        };
        ZombieSelectedSetting.SelectAll(setDefault: true);

        PuZombieSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Parallel Universe zombies whose speed is modified in global mode"
        };
        PuZombieSelectedSetting.SelectAll(setDefault: true);

        theSpeedSetting = new FloatSetting("Speed", 0.1f, 10f, 2f, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Movement speed multiplier applied to selected zombies in global mode"
        };

        AddSettings(TriggerMode, ZombieSelectedSetting, PuZombieSelectedSetting, theSpeedSetting);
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
        TriggerZones.Tooltip = "Custom zones that modify matching zombies' speed when they enter";
        AddSettings(TriggerZones);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var speed = new FloatSetting("Speed", 0.1f, 10f, 2f, 3)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Movement speed multiplier applied to matching zombies in this zone"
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
            speed);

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
        theSpeedSetting.IsVisible = showGlobal;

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
        UpdateModifier();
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
        UpdateModifier();
    }

    public override void OnDisable()
    {
        _dirty = false;
        _zoneTracker.Clear();
        _puZoneTracker.Clear();
        EntityStatManager.RemoveModifier(Name, ZombieStats.Speed);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Speed);
    }

    private void UpdateModifier()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, ZombieStats.Speed, ModifierOp.Multiply, z =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _zoneTracker.GetEffective(z.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Speed")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && ZombieSelectedSetting.IsSelected((int)z.theZombieType))
                return theSpeedSetting.Value;
            return 1f;
        });

        EntityStatManager.SetModifier(Name, PuZombieStats.Speed, ModifierOp.Multiply, z =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _puZoneTracker.GetEffective(z.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Speed")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && PuZombieSelectedSetting.IsSelected((int)z.theZombieType))
                return theSpeedSetting.Value;
            return 1f;
        });
    }
}
