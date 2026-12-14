using HarmonyLib;
using System.Collections.Generic;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public partial class NoRender
{
    [HarmonyPatch(typeof(Bucket))]
    public class BucketPatch
    {
        [HarmonyPatch(nameof(Bucket.Start))]
        [HarmonyPostfix]
        public static void StartPatch(Bucket __instance)
        {
            if (instance == null || !instance.Active || __instance is Fertilize ||
                !instance.GameObjectsSetting.IsSelected((int)__instance.theBucketType)) return;

            var renderers = __instance.GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                renderer.enabled = false;
            }
        }
    }

    [HarmonyPatch(typeof(Fertilize))]
    public static class FertilizePatch
    {
        [HarmonyPatch(nameof(Fertilize.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(Fertilize __instance)
        {
            if (instance == null || !instance.Active || __instance == null || !instance.OtherSetting.IsSelected(2)) return;

            var renderers = __instance.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = false;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Bullet))]
    public static class BulletPatch
    {
        public static readonly Dictionary<Bullet, Renderer[]> RendererCache = new();

        [HarmonyPatch(nameof(Bullet.InitData))]
        [HarmonyPostfix]
        public static void InitDataPatch(Bullet __instance)
        {
            if (instance == null) return;

            if (!RendererCache.TryGetValue(__instance, out var comp))
            {
                comp = __instance.GetComponentsInChildren<Renderer>(true);
                RendererCache[__instance] = comp;
            }

            bool shouldHide = instance.Active && instance.BulletSetting.IsSelected((int)__instance.theBulletType);

            foreach (var renderer in comp)
            {
                if (renderer != null)
                    renderer.enabled = !shouldHide;
            }
        }
    }

    [HarmonyPatch(typeof(IceExplodeControl))]
    public static class IceExplodeControlPatch
    {
        [HarmonyPatch(nameof(IceExplodeControl.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(IceExplodeControl __instance)
        {
            if (instance == null || !instance.Active || __instance == null || !instance.EffectSetting.IsSelected(1)) return;

            var effect = __instance.GetComponent<SpriteRenderer>();
            if (effect != null)
            {
                effect.enabled = false;
            }
        }
    }

    [HarmonyPatch(typeof(Particle_doom))]
    public static class DoomPatch
    {
        [HarmonyPatch(nameof(Particle_doom.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(Particle_doom __instance)
        {
            if (instance == null || !instance.Active) return;

            if (instance.EffectSetting.IsSelected(2))
            {
                var effect = __instance.transform.Find("sprit");
                if (effect != null)
                {
                    effect.gameObject.active = false;
                }
            }
            if (instance.EffectSetting.IsSelected(4))
            {
                for (int i = 0; i < __instance.transform.childCount; i++)
                {
                    Transform child = __instance.transform.GetChild(i);
                    if (child != null && child.gameObject != null)
                    {
                        child.gameObject.active = false;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(BoardAction))]
    public static class BoardActionPatch
    {
        [HarmonyPatch(nameof(BoardAction.CreateFireAnim))]
        [HarmonyPrefix]
        public static bool CreateFireAnim(GameObject __instance)
        {
            if (instance == null || !instance.Active || !instance.EffectSetting.IsSelected(3)) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(ScreenShake))]
    public static class ScreenShakePatch
    {
        [HarmonyPatch(nameof(ScreenShake.TriggerShake))]
        [HarmonyPrefix]
        public static bool TriggerShakePrefix()
        {
            if (instance == null || !instance.Active || !instance.ScreenShakeSetting.Value) return true;
            return false;
        }
    }

    [HarmonyPatch(typeof(ParticleManager))]
    public static class ParticleManagerPatch
    {
        [HarmonyPatch(nameof(ParticleManager.SetParticle))]
        [HarmonyPrefix]
        public static void SetParticlePrefix(ParticleType particleType, ref Vector2 position)
        {
            if (instance == null || !instance.Active || !instance.ParticleTypeSetting.IsSelected((int)particleType)) return;

            position = new Vector2(999, 999);
        }
    }

    [HarmonyPatch(typeof(CoinSun))]
    public static class CoinSunPatch
    {
        [HarmonyPatch(nameof(CoinSun.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(CoinSun __instance)
        {
            if (instance == null || !instance.Active || !instance.OtherSetting.IsSelected(0)) return;

            var comps = __instance.GetComponentsInChildren<SpriteRenderer>();
            foreach (var comp in comps)
            {
                comp.enabled = false;
            }
        }
    }

    [HarmonyPatch(typeof(CoinMoney))]
    public static class CoinMoneyPatch
    {
        [HarmonyPatch(nameof(CoinMoney.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(CoinMoney __instance)
        {
            if (instance == null || !instance.Active || !instance.OtherSetting.IsSelected(1)) return;

            var comps = __instance.GetComponentsInChildren<SpriteRenderer>();
            foreach (var comp in comps)
            {
                comp.enabled = false;
            }
        }
    }
}
