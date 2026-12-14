using HarmonyLib;
using AdvancedDifficulty.Config;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#elif BEPINEX || RELEASE_BEPINEX
#endif

namespace AdvancedDifficulty.Patches.Gameplay;

[HarmonyPatch(typeof(ConveyManager))]
public static class ConveyManagerPatch
{
    private static int _lastDifficulty = -1;

    [HarmonyPatch("Awake")]
    [HarmonyPostfix]
    public static void AwakePostfix(ConveyManager __instance)
    {
        ApplyConveyInterval(__instance);
    }

    [HarmonyPatch("Start")]
    [HarmonyPostfix]
    public static void StartPostfix(ConveyManager __instance)
    {
        ApplyConveyInterval(__instance);
    }

    [HarmonyPatch("Update")]
    [HarmonyPrefix]
    public static void UpdatePrefix(ConveyManager __instance)
    {
        if (GameAPP.config == null) return;
        int currentDiff = GameAPP.config.difficulty;
        if (_lastDifficulty != currentDiff)
        {
            _lastDifficulty = currentDiff;
            ApplyConveyInterval(__instance);
        }
    }

    public static void ApplyConveyInterval(ConveyManager manager = null)
    {
        if (AdvancedDifficulties.instance == null || !AdvancedDifficulties.instance.Active) return;
        if (GameAPP.config == null) return;

        manager ??= ConveyManager.Instance;
        if (manager == null) return;

        var config = DifficultyConfigManager.GetBoardConfig(GameAPP.config.difficulty);
        if (config.conveyInterval >= 0)
        {
            manager.interval = config.conveyInterval;
            if (Board.Instance != null && Board.Instance.config != null)
            {
                Board.Instance.config.conveyInterval = config.conveyInterval;
            }
        }
    }
}
