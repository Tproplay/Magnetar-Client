using System.Collections.Generic;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

namespace Magnetar_Client.Modules;

public class KillBullets : Module
{
    private const int TeamAll = 0;
    private const int TeamPlant = 1;
    private const int TeamZombie = 2;
    private const string KeyTeamFilter = "Team Filter";

    // Mod Info
    public override string Name { get; set; } = "Kill All Bullets";
    public override string Description { get; set; } = "Kills the selected bullet(s) globally or inside custom Kill Zones while the module is active.";
    public override string SearchHints { get; set; } = "killallbullets killbullets bulletkiller removebullets " +
        "deletebullets bulletremoval bulletslayer destroybullets exterminatebullets bulletexterminator bulletclear " +
        "clearbullets wipebullets bulletwipe bulletdeath deathbullets killprojectiles destroyprojectiles " +
        "clearprojectiles removeprojectiles killzone zombiebullet";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data

    public static KillBullets instance;

    public SelectSetting KillMode;
    public SelectSetting GlobalTeamFilter;
    public EntitySelectSetting BulletsSelectedSetting;
    public EntitySelectSetting PuBulletsSelectedSetting;
    public SectionToggleSetting KillZones;

    public bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    private float _deltaTime;
    private readonly Dictionary<int, Vector2> _prevPositions = new();

    public KillBullets()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        KillMode = ZoneHelper.CreateModeSetting("Kill Mode", "Kill Zones", _ => UpdateSettingVisibility());
        KillMode.Tooltip = "Selects whether bullets are killed globally, in Kill Zones, or both";
        GlobalTeamFilter = new SelectSetting(KeyTeamFilter, new[] { "All", "Plant", "Zombie" }, TeamAll)
        {
            Tooltip = "Filters which team's bullets are killed in Global mode"
        };

        BulletsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            Tooltip = "Selects which standard bullet types are killed in Global mode"
        };
        BulletsSelectedSetting.SelectAll(setDefault: true);

        PuBulletsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            Tooltip = "Selects which Parallel Universe bullet types are killed in Global mode"
        };
        PuBulletsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(KillMode, GlobalTeamFilter, BulletsSelectedSetting, PuBulletsSelectedSetting);
        EndCategory();

        CreateCategory("Kill Zones");

        KillZones = ZoneHelper.CreateZonesSetting(
            "Kill Zones",
            "KillZones",
            "Kill Zone",
            CreateKillZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(KillZones));
        KillZones.Tooltip = "Configures custom world-space zones that destroy matching bullets";
        AddSettings(KillZones);

        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse)
        {
            Tooltip = "Automatically turns off the module after 0.3s in Global mode"
        };
        AddSettings(AutoTurnOff);
        EndCategory();
    }

    private List<Setting> CreateKillZoneTemplate(int index)
    {
        var teamFilter = new SelectSetting(KeyTeamFilter, new[] { "All", "Plant", "Zombie" }, TeamAll)
        {
            Tooltip = "Filters which team's bullets are killed inside this zone"
        };
        return ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Bullet,
            TranslateEnum(typeof(BulletType)),
            EntitySelectSetting.PuBullet,
            TranslateEnum(typeof(PuBulletType)),
            () => ZoneHelper.SyncAllSectionVisibility(KillZones),
            () => Active,
            includePermanent: false,
            teamFilter);
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        bool showGlobal = KillMode.Value != ZoneHelper.ModeZone;
        bool showZones = KillMode.Value != ZoneHelper.ModeGlobal;
        GlobalTeamFilter.IsVisible = showGlobal;
        BulletsSelectedSetting.IsVisible = !inPu && showGlobal;
        PuBulletsSelectedSetting.IsVisible = inPu && showGlobal;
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
        var bulletNames = TranslateEnum(typeof(BulletType));
        var puBulletNames = TranslateEnum(typeof(PuBulletType));
        BulletsSelectedSetting.CustomNames = bulletNames;
        PuBulletsSelectedSetting.CustomNames = puBulletNames;
        ZoneHelper.UpdateSectionLanguage(KillZones, bulletNames, puBulletNames);
    }

    public override void OnEnable()
    {
        _deltaTime = 0f;
        _prevPositions.Clear();
    }

    public override void OnDisable()
    {
        _prevPositions.Clear();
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

        if (BoardInstanceIsNull && PuBoardInstanceIsNull)
        {
            if (_prevPositions.Count > 0) _prevPositions.Clear();
            return;
        }

        bool runGlobal = mode == ZoneHelper.ModeGlobal || mode == ZoneHelper.ModeBoth;
        bool runZones = mode == ZoneHelper.ModeZone || mode == ZoneHelper.ModeBoth;

        if (!BoardInstanceIsNull && BoardInstance != null && BoardInstance.boardEntity != null && BoardInstance.boardEntity.bulletArray != null)
        {
            var bullets = BoardInstance.boardEntity.bulletArray;
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                Bullet bullet = bullets[i];
                if (bullet == null) continue;

                int typeId = (int)bullet.theBulletType;
                bool isZombieBullet = bullet.shootByZombie;
                bool kill = runGlobal
                    && MatchesTeamFilter(GlobalTeamFilter.Value, isZombieBullet)
                    && BulletsSelectedSetting.IsSelected(typeId);

                int instanceId = 0;
                Vector2 pos = default;
                if (!kill && runZones)
                {
                    instanceId = bullet.GetInstanceID();
                    pos = bullet.transform.position;
                    Vector2? prev = _prevPositions.TryGetValue(instanceId, out var p) ? p : null;
                    kill = ShouldKillBulletInZones(typeId, isZombieBullet, pos, prev, isPu: false);
                }

                if (kill)
                {
                    if (runZones) _prevPositions.Remove(bullet.GetInstanceID());
                    bullet.Die();
                }
                else if (runZones)
                {
                    _prevPositions[instanceId] = pos;
                }
            }
        }

        if (!PuBoardInstanceIsNull && PuBoardInstance != null && PuBoardInstance.bullets != null)
        {
            var puBullets = PuBoardInstance.bullets;
            for (int i = puBullets.Count - 1; i >= 0; i--)
            {
                PuBullet bullet = puBullets[i]?.TryCast<PuBullet>();
                if (bullet == null || bullet.IsDead) continue;

                int typeId = (int)bullet.bulletType;
                bool isZombieBullet = bullet.team == Pu.Team.AI;
                bool kill = runGlobal
                    && MatchesTeamFilter(GlobalTeamFilter.Value, isZombieBullet)
                    && PuBulletsSelectedSetting.IsSelected(typeId);

                int instanceId = 0;
                Vector2 pos = default;
                if (!kill && runZones)
                {
                    instanceId = bullet.GetInstanceID();
                    pos = bullet.transform.position;
                    Vector2? prev = _prevPositions.TryGetValue(instanceId, out var p) ? p : null;
                    kill = ShouldKillBulletInZones(typeId, isZombieBullet, pos, prev, isPu: true);
                }

                if (kill)
                {
                    if (runZones) _prevPositions.Remove(bullet.GetInstanceID());
                    bullet.Die();
                }
                else if (runZones)
                {
                    _prevPositions[instanceId] = pos;
                }
            }
        }
    }

    private static bool MatchesTeamFilter(int filterValue, bool isZombieBullet)
    {
        return filterValue switch
        {
            TeamPlant => !isZombieBullet,
            TeamZombie => isZombieBullet,
            _ => true
        };
    }

    private bool ShouldKillBulletInZones(int typeId, bool isZombieBullet, Vector2 pos, Vector2? prevPos, bool isPu)
    {
        if (KillZones?.Sections == null || KillZones.Sections.Count == 0) return false;
        string entityKey = isPu ? ZoneHelper.KeyPuEntities : ZoneHelper.KeyEntities;

        for (int i = 0; i < KillZones.Sections.Count; i++)
        {
            var sec = KillZones.Sections[i];
            if (!sec.IsEnabled) continue;

            if (sec.Find<SelectSetting>(KeyTeamFilter, out var teamFilter) &&
                !MatchesTeamFilter(teamFilter.Value, isZombieBullet))
            {
                continue;
            }

            if (!sec.Find<EntitySelectSetting>(entityKey, out var entities) || !entities.IsSelected(typeId))
                continue;

            if (ZoneHelper.IsHit(sec, pos, prevPos))
                return true;
        }
        return false;
    }
}
