using System.Collections.Generic;
using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class KillZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Kill All Zombies";
    public override string Description { get; set; } = "Kills the selected zombie(s) globally or inside custom Kill Zones while the module is active.";
    public override string SearchHints { get; set; } = "killallzombies killzombies zombiekiller removezombies " +
        "deletezombies zombieremoval zombieslayer destroyzombies exterminatezombies zombieexterminator " +
        "zombieclear clearzombies wipezombies zombiewipe zombiedeath deathzombies killallzombie killalzoombies " +
        "kilallzombies killallzombiees killallzombis zombiedestructor zombiedestroyer zombiedeleter zombiesmasher " +
        "zombiepurger zombieexecutioner zombieelimination zombieterminator zombieender zombieeraser zombievanisher killzone";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data

    public static KillZombies instance;

    public SelectSetting KillMode;
    public EntitySelectSetting ZombiesSelectedSetting;
    public EntitySelectSetting HypnoZombiesSelectedSetting;
    public EntitySelectSetting PuZombiesSelectedSetting;
    public SectionToggleSetting KillZones;

    public bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    private float _deltaTime;

    public KillZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        KillMode = ZoneHelper.CreateModeSetting("Kill Mode", "Kill Zones", _ => UpdateSettingVisibility());
        KillMode.Tooltip = "Choose whether zombies are killed globally, inside zones, or both";

        ZombiesSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            Tooltip = "Zombies to kill in global mode",
        };
        ZombiesSelectedSetting.SelectAll(setDefault: true);

        HypnoZombiesSelectedSetting = new EntitySelectSetting("Hypnotized Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            Tooltip = "Hypnotized zombies to kill in global mode",
        };
        HypnoZombiesSelectedSetting.SelectAll(setDefault: true);

        PuZombiesSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            Tooltip = "Parallel Universe zombies to kill in global mode",
        };
        PuZombiesSelectedSetting.SelectAll(setDefault: true);

        AddSettings(KillMode, ZombiesSelectedSetting, HypnoZombiesSelectedSetting, PuZombiesSelectedSetting);
        EndCategory();

        CreateCategory("Kill Zones");

        KillZones = ZoneHelper.CreateZonesSetting(
            "Kill Zones",
            "KillZones",
            "Kill Zone",
            CreateKillZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(KillZones));
        KillZones.Tooltip = "Custom zones that kill matching zombies when they enter";
        AddSettings(KillZones);

        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse)
        {
            Tooltip = "Automatically turns off the module after 0.3s in global mode"
        };

        AddSettings(AutoTurnOff);
        EndCategory();
    }

    private List<Setting> CreateKillZoneTemplate(int index)
    {
        var list = ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Zombie,
            TranslateEnum(typeof(ZombieType)),
            EntitySelectSetting.PuZombie,
            TranslateEnum(typeof(PuZombieType)),
            () => ZoneHelper.SyncAllSectionVisibility(KillZones),
            () => Active);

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
        bool showGlobal = KillMode.Value != ZoneHelper.ModeZone;
        bool showZones = KillMode.Value != ZoneHelper.ModeGlobal;
        ZombiesSelectedSetting.IsVisible = !inPu && showGlobal;
        HypnoZombiesSelectedSetting.IsVisible = !inPu && showGlobal;
        PuZombiesSelectedSetting.IsVisible = inPu && showGlobal;
        SetCategoryVisible("Kill Zones", showZones);
        KillZones.IsVisible = showZones;
        bool showExtra = KillMode.Value == ZoneHelper.ModeGlobal;
        SetCategoryVisible("Extra", showExtra);
        AutoTurnOff.IsVisible = showExtra;
        ZoneHelper.SyncAllSectionVisibility(KillZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var zombieNames = TranslateEnum(typeof(ZombieType));
        var puZombieNames = TranslateEnum(typeof(PuZombieType));
        HypnoZombiesSelectedSetting.CustomNames = zombieNames;
        ZombiesSelectedSetting.CustomNames = zombieNames;
        PuZombiesSelectedSetting.CustomNames = puZombieNames;
        ZoneHelper.UpdateSectionLanguage(KillZones, zombieNames, puZombieNames);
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
        if (AutoTurnOff.Value && mode == ZoneHelper.ModeGlobal)
        {
            _deltaTime += Time.deltaTime;
            if (_deltaTime > 0.3f)
            {
                Active = false;
                _deltaTime = 0f;
            }
        }

        bool runGlobal = mode == ZoneHelper.ModeGlobal || mode == ZoneHelper.ModeBoth;
        bool runZones = mode == ZoneHelper.ModeZone || mode == ZoneHelper.ModeBoth;

        if (!BoardInstanceIsNull)
        {
            var zombies = ZombieList;
            for (int i = zombies.Count - 1; i >= 0; i--)
            {
                var zombie = zombies[i];
                if (zombie == null) continue;

                int typeId = (int)zombie.theZombieType;
                bool kill = (runGlobal && (ZombiesSelectedSetting.IsSelected(typeId) || HypnoZombiesSelectedSetting.IsSelected(typeId)))
                    || (runZones && ShouldKillZombieInZones(zombie));

                if (kill)
                {
                    zombie.theHealth = 0;
                }
            }
        }

        if (!PuBoardInstanceIsNull)
        {
            var puZombies = PuZombieList;
            for (int i = puZombies.Count - 1; i >= 0; i--)
            {
                var zombie = puZombies[i];
                if (zombie == null || zombie.IsDead) continue;

                bool kill = (runGlobal && PuZombiesSelectedSetting.IsSelected((int)zombie.theZombieType))
                    || (runZones && ShouldKillPuZombieInZones(zombie));

                if (kill)
                {
                    zombie.Die();
                }
            }
        }
    }

    private bool ShouldKillZombieInZones(Zombie zombie)
    {
        return ZoneHelper.FindMatchingZone(KillZones, zombie.transform.position, (int)zombie.theZombieType, false) != null;
    }

    private bool ShouldKillPuZombieInZones(PuZombie zombie)
    {
        return ZoneHelper.FindMatchingZone(KillZones, zombie.transform.position, (int)zombie.theZombieType, true) != null;
    }
}
