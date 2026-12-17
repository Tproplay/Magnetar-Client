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

        KillMode = KillZoneHelper.CreateKillModeSetting(_ => UpdateSettingVisibility());

        ZombiesSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
        };
        ZombiesSelectedSetting.SelectAll(setDefault: true);

        HypnoZombiesSelectedSetting = new EntitySelectSetting("Hypnotized Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
        };
        HypnoZombiesSelectedSetting.SelectAll(setDefault: true);

        PuZombiesSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
        };
        PuZombiesSelectedSetting.SelectAll(setDefault: true);

        AddSettings(KillMode, ZombiesSelectedSetting, HypnoZombiesSelectedSetting, PuZombiesSelectedSetting);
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
            EntitySelectSetting.Zombie,
            TranslateEnum(typeof(ZombieType)),
            EntitySelectSetting.PuZombie,
            TranslateEnum(typeof(PuZombieType)),
            () => KillZoneHelper.SyncAllSectionVisibility(KillZones),
            () => Active);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is EntitySelectSetting es && es.Name == KillZoneHelper.KeyEntities)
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
        bool showGlobal = KillMode.Value != KillZoneHelper.ModeKillZones;
        bool showZones = KillMode.Value != KillZoneHelper.ModeGlobal;
        ZombiesSelectedSetting.IsVisible = !inPu && showGlobal;
        HypnoZombiesSelectedSetting.IsVisible = !inPu && showGlobal;
        PuZombiesSelectedSetting.IsVisible = inPu && showGlobal;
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
        var zombieNames = TranslateEnum(typeof(ZombieType));
        var puZombieNames = TranslateEnum(typeof(PuZombieType));
        HypnoZombiesSelectedSetting.CustomNames = zombieNames;
        ZombiesSelectedSetting.CustomNames = zombieNames;
        PuZombiesSelectedSetting.CustomNames = puZombieNames;
        KillZoneHelper.UpdateSectionLanguage(KillZones, zombieNames, puZombieNames);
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
        if (KillZones?.Sections == null || KillZones.Sections.Count == 0) return false;
        Vector2 pos = zombie.transform.position;
        int typeId = (int)zombie.theZombieType;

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

    private bool ShouldKillPuZombieInZones(PuZombie zombie)
    {
        if (KillZones?.Sections == null || KillZones.Sections.Count == 0) return false;
        Vector2 pos = zombie.transform.position;
        int typeId = (int)zombie.theZombieType;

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
