using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using UnityEngine;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuBoard = Il2CppNewPVZ.Board;
using PuBullet = Il2CppNewPVZ.BulletEntity;
using PuBulletType = Il2CppNewPVZ.BulletType;
using PuDamageComponent = Il2CppNewPVZ.DamageComponent;
using PuEntityManager = Il2CppNewPVZ.EntityManager;
using PuMovementComponent = Il2CppNewPVZ.MovementComponent;
#elif BEPINEX || RELEASE_BEPINEX
using PuBoard = NewPVZ.Board;
using PuBullet = NewPVZ.BulletEntity;
using PuBulletType = NewPVZ.BulletType;
using PuDamageComponent = NewPVZ.DamageComponent;
using PuEntityManager = NewPVZ.EntityManager;
using PuMovementComponent = NewPVZ.MovementComponent;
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
    public IntSetting BulletMultiplier;
    public EntitySelectSetting selectedBulletsSetting;
    public EntitySelectSetting selectedPuBulletsSetting;

    public BoolSetting AlsoAffectZombies;

    public FloatSetting VerticalSpread;

    public Volley()
    {
        instance = this;

        CreateCategory("General");

        BulletMultiplier = new IntSetting("Bullet multiplier", 1, 10, 2, 1);
        AlsoAffectZombies = new BoolSetting("Affect Zombie projectiles", false);

        selectedBulletsSetting = new EntitySelectSetting("Projectiles", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
        };

        selectedBulletsSetting.SelectAll(setDefault: true);

        selectedPuBulletsSetting = new EntitySelectSetting("PU Projectiles", EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
        };

        selectedPuBulletsSetting.SelectAll(setDefault: true);

        AddSettings(BulletMultiplier, selectedBulletsSetting, selectedPuBulletsSetting);

        EndCategory();
        CreateCategory("Bullet Spawn");

        VerticalSpread = new FloatSetting("Vertical Spread (unit)", 0, 1, 0.1f, 3);

        AddSettings(VerticalSpread);
        EndCategory();

    }

    public override void OnLanguageChanged()
    {
        selectedBulletsSetting.CustomNames = TranslateEnum(typeof(BulletType));
        selectedPuBulletsSetting.CustomNames = TranslateEnum(typeof(PuBulletType));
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
            if (!instance.selectedBulletsSetting.IsSelected((int)theBulletType)) return true;

            int n = instance.BulletMultiplier.Value;
            if (n <= 1) return true;

            float verticalSpread = instance.VerticalSpread.Value;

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
            if (!instance.selectedPuBulletsSetting.IsSelected((int)bulletType)) return true;

            int n = instance.BulletMultiplier.Value;
            if (n <= 1) return true;

            float verticalSpread = instance.VerticalSpread.Value;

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
