using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public partial class NoRender
{
    [HarmonyPatch(typeof(PuCameraControl))]
    public static class PuCameraControlPatch
    {
        [HarmonyPatch(nameof(PuCameraControl.Shake))]
        [HarmonyPrefix]
        public static bool ShakePrefix()
        {
            if (instance == null || !instance.Active || !instance.ScreenShakeSetting.Value) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuBulletRenderPatch
    {
        public static readonly Dictionary<PuBullet, Renderer[]> RendererCache = new();

        [HarmonyPatch(nameof(PuEntityManager.CreateBullet))]
        [HarmonyPostfix]
        public static void Postfix(PuBullet __result)
        {
            if (instance == null || __result == null) return;

            if (!RendererCache.TryGetValue(__result, out var comps))
            {
                comps = __result.GetComponentsInChildren<Renderer>(true);
                RendererCache[__result] = comps;
            }

            bool shouldHide = instance.Active && instance.PuBulletSetting.IsSelected((int)__result.bulletType);
            foreach (var comp in comps)
            {
                if (comp != null) comp.enabled = !shouldHide;
            }
        }
    }

    [HarmonyPatch(typeof(PuSun))]
    public static class PuSunRenderPatch
    {
        [HarmonyPatch(nameof(PuSun.BeginDrop))]
        [HarmonyPostfix]
        public static void BeginDropPostfix(PuSun __instance) => HideSun(__instance);

        [HarmonyPatch(nameof(PuSun.BeginThrow))]
        [HarmonyPostfix]
        public static void BeginThrowPostfix(PuSun __instance) => HideSun(__instance);

        private static void HideSun(PuSun sun)
        {
            if (instance == null || !instance.Active || sun == null || !instance.OtherSetting.IsSelected(0)) return;
            var comps = sun.GetComponentsInChildren<SpriteRenderer>();
            foreach (var comp in comps)
            {
                if (comp != null) comp.enabled = false;
            }
        }
    }
}
