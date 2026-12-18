using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using UnityEngine;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class Volley : Module
{
    // Mod Info
    public override string Name { get; set; } = "Volley";
    public override string Description { get; set; } = "Makes Plants fire multiple rounds of bullets.";
    public override string SearchHints { get; set; } = "homingbullets homingrounds trackingbullets targetingsystem " +
        "trackingrounds smartbullets seekerbullets seekershells seekerprojectiles bullettracking homingmod " +
        "homingplugin homingattack hommingbullets hommingrounds hominbullets homingbulits homingbullits " +
        "targetbullets targettingbullets autobullets guidedbullets guidedrounds missilebullets curvebullets " +
        "magneticbullets stickybullets lockonbullets lockonrounds precisionbullets";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static Volley instance;
    public SelectSetting TriggerMode;
    public IntSetting BulletMultiplier;
    public EntitySelectSetting selectedBulletsSetting;
    public EntitySelectSetting selectedPuBulletsSetting;
    public SectionToggleSetting TriggerZones;

    public BoolSetting AlsoAffectZombies;

    public FloatSetting VerticalSpread;

    public Volley()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ => UpdateSettingVisibility());
        TriggerMode.Tooltip = "Choose whether volley firing applies globally, only inside trigger zones, or both";
        BulletMultiplier = new IntSetting("Bullet multiplier", 1, 10, 2, 1)
        {
            Tooltip = "Number of projectiles fired per shot"
        };
        AlsoAffectZombies = new BoolSetting("Affect Zombie projectiles", false)
        {
            Tooltip = "Also multiply projectiles fired by zombies"
        };

        selectedBulletsSetting = new EntitySelectSetting("Projectiles", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            Tooltip = "Select which bullet types fire in a volley"
        };

        selectedBulletsSetting.SelectAll(setDefault: true);

        selectedPuBulletsSetting = new EntitySelectSetting("PU Projectiles", EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            Tooltip = "Select which Parallel Universe bullet types fire in a volley"
        };

        selectedPuBulletsSetting.SelectAll(setDefault: true);

        AddSettings(TriggerMode, BulletMultiplier, selectedBulletsSetting, selectedPuBulletsSetting);

        EndCategory();
        CreateCategory("Bullet Spawn");

        VerticalSpread = new FloatSetting("Vertical Spread (unit)", 0, 1, 0.1f, 3)
        {
            Tooltip = "Vertical spacing in world units between projectiles in a volley"
        };

        AddSettings(VerticalSpread);
        EndCategory();

        CreateCategory("Trigger Zones");

        TriggerZones = ZoneHelper.CreateZonesSetting(
            "Trigger Zones",
            "TriggerZones",
            "Trigger Zone",
            CreateTriggerZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones));
        TriggerZones.Tooltip = "Manage spatial trigger zones with per-zone volley multiplier and spread";
        AddSettings(TriggerZones);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        return ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Bullet,
            TranslateEnum(typeof(BulletType)),
            EntitySelectSetting.PuBullet,
            TranslateEnum(typeof(PuBulletType)),
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones),
            () => Active,
            includePermanent: false,
            new IntSetting("Bullet multiplier", 1, 10, 2, 1) { Tooltip = "Number of projectiles fired per shot inside this zone" },
            new FloatSetting("Vertical Spread (unit)", 0, 1, 0.1f, 3) { Tooltip = "Vertical spacing in world units between volley projectiles in this zone" });
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        bool showGlobal = TriggerMode.Value != ZoneHelper.ModeZone;
        bool showZones = TriggerMode.Value != ZoneHelper.ModeGlobal;

        BulletMultiplier.IsVisible = showGlobal;
        selectedBulletsSetting.IsVisible = !inPu && showGlobal;
        selectedPuBulletsSetting.IsVisible = inPu && showGlobal;
        SetCategoryVisible("Bullet Spawn", showGlobal);
        VerticalSpread.IsVisible = showGlobal;

        SetCategoryVisible("Trigger Zones", showZones);
        TriggerZones.IsVisible = showZones;
        ZoneHelper.SyncAllSectionVisibility(TriggerZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var bulletNames = TranslateEnum(typeof(BulletType));
        var puBulletNames = TranslateEnum(typeof(PuBulletType));
        selectedBulletsSetting.CustomNames = bulletNames;
        selectedPuBulletsSetting.CustomNames = puBulletNames;
        ZoneHelper.UpdateSectionLanguage(TriggerZones, bulletNames, puBulletNames);
    }

    private bool TryGetVolleyParams(Vector2 spawnPos, int bulletTypeId, bool isPu, out int multiplier, out float verticalSpread)
    {
        int mode = TriggerMode.Value;
        if (mode != ZoneHelper.ModeGlobal)
        {
            var sec = ZoneHelper.FindMatchingZone(TriggerZones, spawnPos, bulletTypeId, isPu);
            if (sec != null)
            {
                multiplier = sec.Find<IntSetting>("Bullet multiplier")?.Value ?? 1;
                verticalSpread = sec.Find<FloatSetting>("Vertical Spread (unit)")?.Value ?? 0.1f;
                return multiplier > 1;
            }
        }

        if (mode != ZoneHelper.ModeZone)
        {
            bool selected = isPu
                ? selectedPuBulletsSetting.IsSelected(bulletTypeId)
                : selectedBulletsSetting.IsSelected(bulletTypeId);
            if (selected)
            {
                multiplier = BulletMultiplier.Value;
                verticalSpread = VerticalSpread.Value;
                return multiplier > 1;
            }
        }

        multiplier = 1;
        verticalSpread = 0f;
        return false;
    }


    // Mod Logic

    [HarmonyPatch(typeof(CreateBullet))]
    public static class CreateBulletPatch
    {
        [ThreadStatic]
        public static bool SpawnedByMod = false;

        [HarmonyPatch(nameof(CreateBullet.SetBullet))]
        [HarmonyPrefix]
        public static bool SetBulletPrefix(
            CreateBullet __instance,
            ref Bullet __result,
            float x,
            float y,
            int theRow,
            BulletType theBulletType,
            BulletMoveWay theMovingWay,
            bool fromEnermy = false)
        {
            if (SpawnedByMod) return true;
            if (instance == null || !instance.Active) return true;
            if (fromEnermy && !instance.AlsoAffectZombies.Value) return true;
            if (!instance.TryGetVolleyParams(new Vector2(x, y), (int)theBulletType, false, out int n, out float verticalSpread)) return true;

            SpawnedByMod = true;
            try
            {
                float centerOffset = (n - 1) / 2f;
                int centerIndex = Mathf.FloorToInt(n / 2f);

                Bullet primaryBullet = null;
                List<Bullet> extraBullets = new();

                for (int i = 0; i < n; i++)
                {
                    float step = i - centerOffset;
                    float deltay = step * verticalSpread;

                    Bullet bullet = __instance.SetBullet(x, y + deltay, theRow, theBulletType, theMovingWay, fromEnermy);
                    if (bullet == null) continue;

                    if (i == centerIndex)
                    {
                        primaryBullet = bullet;
                    }
                    else
                    {
                        extraBullets.Add(bullet);
                    }
                }

                __result = primaryBullet;

                // bugfix: Wait 1 frame to synchronize the damage to fix 0 damage bullets
                if (primaryBullet != null && extraBullets.Count > 0)
                {
                    CoroutineManager.Start(SyncBulletDamageRoutine(primaryBullet, extraBullets));
                }
            }
            finally
            {
                SpawnedByMod = false;
            }

            return false;
        }

        private static System.Collections.IEnumerator SyncBulletDamageRoutine(Bullet source, List<Bullet> targets)
        {
            yield return new WaitForEndOfFrame();

            if (source == null) yield break;

            int damage = source.Damage;

            for (int i = 0; i < targets.Count; i++)
            {
                Bullet target = targets[i];
                if (target != null && target.gameObject != null)
                {
                    target.Damage = damage;
                }
            }
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuEntityManagerPatch
    {
        [ThreadStatic]
        public static bool SpawnedByMod = false;

        [HarmonyPatch(nameof(PuEntityManager.CreateBullet))]
        [HarmonyPrefix]
        public static bool CreateBulletPrefix(
            PuEntityManager __instance,
            ref PuBullet __result,
            PuBoard board,
            PuBulletType bulletType,
            int theRow,
            Vector3 position)
        {
            if (SpawnedByMod) return true;
            if (instance == null || !instance.Active) return true;
            if (!instance.TryGetVolleyParams(position, (int)bulletType, true, out int n, out float verticalSpread)) return true;

            SpawnedByMod = true;
            try
            {
                float centerOffset = (n - 1) / 2f;
                int centerIndex = Mathf.FloorToInt(n / 2f);

                PuBullet primaryBullet = null;
                List<PuBullet> extraBullets = new();

                for (int i = 0; i < n; i++)
                {
                    float step = i - centerOffset;
                    float deltaY = step * verticalSpread;
                    Vector3 spawnPos = new Vector3(position.x, position.y + deltaY, position.z);

                    PuBullet bullet = __instance.CreateBullet(board, bulletType, theRow, spawnPos);
                    if (bullet == null) continue;

                    if (i == centerIndex)
                    {
                        primaryBullet = bullet;
                    }
                    else
                    {
                        extraBullets.Add(bullet);
                    }
                }

                __result = primaryBullet;

                if (primaryBullet != null && extraBullets.Count > 0)
                {
                    CoroutineManager.Start(SyncPuBulletRoutine(primaryBullet, extraBullets));
                }
            }
            finally
            {
                SpawnedByMod = false;
            }

            return false;
        }

        private static System.Collections.IEnumerator SyncPuBulletRoutine(PuBullet source, List<PuBullet> targets)
        {
            yield return new WaitForEndOfFrame();

            if (source == null || source.IsDead) yield break;

            var srcDmg = source.GetEntityComponent<PuDamageComponent>();
            var srcMove = source.GetEntityComponent<PuMovementComponent>();

            for (int i = 0; i < targets.Count; i++)
            {
                PuBullet target = targets[i];
                if (target == null || target.gameObject == null || target.IsDead) continue;

                target.team = source.team;

                if (srcDmg != null)
                {
                    var dstDmg = target.GetEntityComponent<PuDamageComponent>();
                    if (dstDmg != null) dstDmg.attackDamage = srcDmg.attackDamage;
                }

                if (srcMove != null)
                {
                    var dstMove = target.GetEntityComponent<PuMovementComponent>();
                    if (dstMove != null)
                    {
                        dstMove.velocity = srcMove.velocity;
                        dstMove.acceleration = srcMove.acceleration;
                    }
                }
            }
        }
    }

}
