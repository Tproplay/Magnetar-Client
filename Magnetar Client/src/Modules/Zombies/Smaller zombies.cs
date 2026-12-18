using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class SmallerZombies : Module
{
    public override string Name { get; set; } = "Smaller Zombies";
    public override string Description { get; set; } = "Changes the size of selected zombies.\n" +
        "Note: Changing size also affects zombie's speed.";
    public override string SearchHints { get; set; } = "";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    public static SmallerZombies instance;

    public SelectSetting TriggerMode;
    public FloatSetting sizeMultiplier;
    public EntitySelectSetting selectedZombies;
    public EntitySelectSetting selectedPuZombies;
    public SectionToggleSetting TriggerZones;

    private bool _dirty;
    private readonly ZoneTracker _zoneTracker = new();
    private readonly ZoneTracker _puZoneTracker = new();

    public SmallerZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ =>
        {
            _dirty = true;
            UpdateSettingVisibility();
        });
        TriggerMode.Tooltip = "Choose whether zombie size is changed globally, inside zones, or both";

        sizeMultiplier = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Scale multiplier applied to selected zombies in global mode"
        };

        selectedZombies = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Zombies whose size is modified in global mode"
        };
        selectedZombies.SelectAll(setDefault: true);

        selectedPuZombies = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            OnSelectionChanged = (_, _) => _dirty = true,
            Tooltip = "Parallel Universe zombies whose size is modified in global mode"
        };
        selectedPuZombies.SelectAll(setDefault: true);

        AddSettings(TriggerMode, sizeMultiplier, selectedZombies, selectedPuZombies);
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
        TriggerZones.Tooltip = "Custom zones that resize matching zombies when they enter";
        AddSettings(TriggerZones);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var scale = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f)
        {
            OnValueChanged = _ => _dirty = true,
            Tooltip = "Scale multiplier applied to matching zombies in this zone"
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
            scale);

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

        sizeMultiplier.IsVisible = showGlobal;
        selectedZombies.IsVisible = !inPu && showGlobal;
        selectedPuZombies.IsVisible = inPu && showGlobal;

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
        selectedZombies.CustomNames = zombieNames;
        selectedPuZombies.CustomNames = puZombieNames;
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
        EntityStatManager.RemoveModifier(Name, ZombieStats.Scale);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Scale);
    }

    private void UpdateModifier()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, ZombieStats.Scale, ModifierOp.Multiply, z =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _zoneTracker.GetEffective(z.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Scale multiplier")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && selectedZombies.IsSelected((int)z.theZombieType))
                return sizeMultiplier.Value;
            return 1f;
        });

        EntityStatManager.SetModifier(Name, PuZombieStats.Scale, ModifierOp.Multiply, z =>
        {
            int mode = TriggerMode.Value;
            if (mode != ZoneHelper.ModeGlobal)
            {
                var sec = _puZoneTracker.GetEffective(z.Pointer);
                if (sec != null) return sec.Find<FloatSetting>("Scale multiplier")?.Value ?? 1f;
            }
            if (mode != ZoneHelper.ModeZone && selectedPuZombies.IsSelected((int)z.theZombieType))
                return sizeMultiplier.Value;
            return 1f;
        });
    }
}
