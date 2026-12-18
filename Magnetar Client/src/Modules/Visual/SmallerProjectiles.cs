using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using UnityEngine;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class SmallerProjectiles : Module
{
    // Mod Info
    public override string Name { get; set; } = "Smaller Projectiles";
    public override string Description { get; set; } = "Reduces the visual size of selected Projectile(s) to reduce screen clutter.";
    public override string SearchHints { get; set; } = "smallerprojectiles smallprojectiles projectile size visual reduce screen clutter " +
        "tiny peas bullet bulletsize smallpea lessclutter screenclutter projectile size visualreduce projectileclutter shrinking " +
        "projectilesize projectil smallbullet clear screen projectilevisual smallammo ammoclutter pea size hitclutter tinyprojectiles " +
        "lagclutter projectils";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Visual;

    public static SmallerProjectiles instance;

    // Mod Data
    public EntitySelectSetting BulletTypeSetting;
    public EntitySelectSetting PuBulletTypeSetting;
    public FloatSetting ScaleSetting;

    public SmallerProjectiles()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.VanillaRuleId, Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        BulletTypeSetting = new EntitySelectSetting("Bullet Types", EntitySelectSetting.Bullet)
        {
            Tooltip = "Selects which projectiles are resized",
            CustomNames = TranslateEnum(typeof(BulletType)),
        };

        BulletTypeSetting.SelectAll(setDefault: true);

        PuBulletTypeSetting = new EntitySelectSetting("PU Bullet Types", EntitySelectSetting.PuBullet)
        {
            Tooltip = "Selects which Parallel Universe projectiles are resized",
            CustomNames = TranslateEnum(typeof(PuBulletType)),
        };

        PuBulletTypeSetting.SelectAll(setDefault: true);

        AddSettings(BulletTypeSetting, PuBulletTypeSetting);

        ScaleSetting = new FloatSetting("Scale Multiplier", 0.1f, 2f, 0.5f, 3, 0)
        {
            Tooltip = "Sets the size multiplier applied to selected projectiles"
        };
        AddSettings(ScaleSetting);

        EndCategory();

    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        BulletTypeSetting.IsVisible = !inPu;
        PuBulletTypeSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        BulletTypeSetting.CustomNames = TranslateEnum(typeof(BulletType));
        PuBulletTypeSetting.CustomNames = TranslateEnum(typeof(PuBulletType));
    }


    // Mod Logic

    public override void OnEnable()
    {
        var Bullets = UnityEngine.Object.FindObjectsOfType<Bullet>();

        foreach (var __instance in Bullets)
        {
            if (__instance == null) continue;
            IntPtr ptr = __instance.Pointer;

            if (!originalScales.TryGetValue(ptr, out Vector3 orig))
            {
                orig = __instance.transform.localScale;
                originalScales[ptr] = orig;
            }

            if (instance != null && instance.Active && instance.BulletTypeSetting.IsSelected((int)__instance.theBulletType))
            {
                float mult = instance.ScaleSetting.Value;
                __instance.transform.localScale = new Vector3(orig.x * mult, orig.y * mult, orig.z);
            }
            else
            {
                __instance.transform.localScale = orig;
            }
        }
    }

    public override void OnDisable()
    {
        var allBullets = Resources.FindObjectsOfTypeAll<Bullet>();

        foreach (var bullet in allBullets)
        {
            if (bullet != null && originalScales.TryGetValue(bullet.Pointer, out Vector3 origScale))
            {
                bullet.transform.localScale = origScale;
            }
        }
        originalScales.Clear();

        var allPuBullets = Resources.FindObjectsOfTypeAll<PuBullet>();
        foreach (var bullet in allPuBullets)
        {
            if (bullet != null && puOriginalScales.TryGetValue(bullet.Pointer, out Vector3 origScale))
            {
                bullet.transform.localScale = origScale;
            }
        }
        puOriginalScales.Clear();
    }

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull) originalScales.Clear();
        if (GameData.PuBoardInstanceIsNull) puOriginalScales.Clear();
    }

    public static Dictionary<IntPtr, Vector3> originalScales = new();
    public static Dictionary<IntPtr, Vector3> puOriginalScales = new();

    [HarmonyPatch(typeof(Bullet))]
    public static class BulletSpawnPatch
    {
        [HarmonyPatch(nameof(Bullet.InitData))]
        [HarmonyPostfix]
        public static void Postfix(Bullet __instance)
        {
            if (__instance == null) return;

            IntPtr ptr = __instance.Pointer;

            if (!originalScales.TryGetValue(ptr, out Vector3 orig))
            {
                orig = __instance.transform.localScale;
                originalScales[ptr] = orig;
            }

            if (instance != null && instance.Active && instance.BulletTypeSetting.IsSelected((int)__instance.theBulletType))
            {
                float mult = instance.ScaleSetting.Value;
                __instance.transform.localScale = new Vector3(orig.x * mult, orig.y * mult, orig.z);
            }
            else
            {
                __instance.transform.localScale = orig;
            }
        }
    }

    [HarmonyPatch(typeof(Board))]
    public static class BoardAwakePatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPostfix]
        public static void AwakePostfix()
        {
            originalScales.Clear();
        }

        [HarmonyPatch(nameof(Board.OnDestroy))]
        [HarmonyPostfix]
        public static void OnDestroyPostfix()
        {
            originalScales.Clear();
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuBulletSpawnPatch
    {
        [HarmonyPatch(nameof(PuEntityManager.CreateBullet))]
        [HarmonyPostfix]
        public static void Postfix(PuBullet __result)
        {
            if (__result == null) return;

            IntPtr ptr = __result.Pointer;

            if (!puOriginalScales.TryGetValue(ptr, out Vector3 orig))
            {
                orig = __result.transform.localScale;
                puOriginalScales[ptr] = orig;
            }

            if (instance != null && instance.Active && instance.PuBulletTypeSetting.IsSelected((int)__result.bulletType))
            {
                float mult = instance.ScaleSetting.Value;
                __result.transform.localScale = new Vector3(orig.x * mult, orig.y * mult, orig.z);
            }
            else
            {
                __result.transform.localScale = orig;
            }
        }
    }
}