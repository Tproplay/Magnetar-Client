using HarmonyLib;
using UnityEngine;
#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class NoTrophy : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Trophy";
    public override string Description { get; set; } = "Destroys existing trophies and prevents them from spawning.";
    public override string SearchHints { get; set; } = "notrophy removetrophy destroytrophy blocktrophy hidetrophy " +
        "trophyremover notrophies trophyblocker preventtrophy cleartrophy disabletrophy trophyfix trophysuppression " +
        "trophykiller cupremover levelendtrophy notrophyreward trophycleaner trophyhider";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod Data
    public static NoTrophy instance;

    public NoTrophy()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
    }

    // Mod Logic

    public override void OnEnable()
    {
        DestroyExistingTrophies();
    }

    private static void DestroyExistingTrophies()
    {
        var prizes = Object.FindObjectsOfType<PrizeMgr>();
        if (prizes != null)
        {
            for (int i = prizes.Length - 1; i >= 0; i--)
            {
                if (prizes[i] != null && prizes[i].gameObject != null)
                {
                    Object.Destroy(prizes[i].gameObject);
                }
            }
        }

        var puTrophies = Object.FindObjectsOfType<Pu.LevelTrophy>();
        if (puTrophies != null)
        {
            for (int i = puTrophies.Length - 1; i >= 0; i--)
            {
                if (puTrophies[i] != null && puTrophies[i].gameObject != null)
                {
                    Object.Destroy(puTrophies[i].gameObject);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Lawnf), nameof(Lawnf.SetAward))]
    public static class LawnfSetAwardPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref PrizeMgr __result)
        {
            if (instance == null || !instance.Active) return true;

            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(PrizeMgr), "Start")]
    public static class PrizeMgrStartPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(PrizeMgr __instance)
        {
            if (instance == null || !instance.Active || __instance == null) return true;

            Object.Destroy(__instance.gameObject);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pu.LevelTrophy), nameof(Pu.LevelTrophy.Initialize))]
    public static class PuLevelTrophyInitializePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(Pu.LevelTrophy __instance)
        {
            if (instance == null || !instance.Active || __instance == null) return true;

            Object.Destroy(__instance.gameObject);
            return false;
        }
    }
}
