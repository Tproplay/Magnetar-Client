using HarmonyLib;
using Magnetar_Client.UI.Setting;
using static Magnetar_Client.Utils.Magnetar_Logger;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppGameLevel.RogueShooting;
#elif BEPINEX || RELEASE_BEPINEX
using GameLevel.RogueShooting;
#endif

namespace Magnetar_Client.Modules;

public class UnlimitedModifierReroll : Module
{
    // Mod Info
    public override string Name { get; set; } = "Unlimited Modifier Reroll";
    public override string Description { get; set; } = "Allows unlimited rerolls of modifiers";
    public override string SearchHints { get; set; } = "unlimitedmodifierreroll modifierreroll infinite reroll" +
        " buffs rerollbuffs buffreroll rerollmods modreroll modreroller unlimitedreroll infinitereoll " +
        "rerollunlimited randombuff rerollability rerolloptions buffmod rerollcheat betterbuffs buffrandomizer " +
        "freeroll endlessreroll modchange rerollpower rerollstats rerollfix modifierchange rerollanybuff" +
        " infinitestats modrerollcheat";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod Data

    public static UnlimitedModifierReroll instance;
    public static MultipleChoiceMenu multipleChoiceMenu;
    public static TravelRefresh travelRefresh;
    public static TravelStore travelStore;
    public static ShootingManager shootingManager;

    public IntSetting rerollCount;
    private int originalRerollCount = -1;
    public BoolSetting preserveOriginal;

    public UnlimitedModifierReroll()
    {
        instance = this;

        CreateCategory("General");

        rerollCount = new IntSetting("Reroll Count", 0, 50, 50, 0)
        {
            Tooltip = "Number of modifier rerolls to maintain"
        };
        preserveOriginal = new BoolSetting("Preserve Original Count", true)
        {
            Tooltip = "If true, restores the original reroll count when disabling"
        };

        Settings.Add(rerollCount);
        Settings.Add(preserveOriginal);

        EndCategory();
    }

    // Mod Logic

    public override void OnUpdateActive()
    {
        if (multipleChoiceMenu != null)
        {
            if (originalRerollCount == -1)
            {
                originalRerollCount = multipleChoiceMenu.refreshCount;
            }

            if (multipleChoiceMenu.refreshCount != rerollCount.Value)
            {
                multipleChoiceMenu.refreshCount = rerollCount.Value;
            }
        }

        if (travelRefresh != null)
        {
            if (originalRerollCount == -1)
            {
                originalRerollCount = travelRefresh.refreshTimes;
            }

            if (travelRefresh.refreshTimes != rerollCount.Value)
            {
                travelRefresh.SetRefrashTimes(rerollCount.Value);
                travelRefresh.UpdateText();
            }
        }

        if (travelStore != null)
        {
            if (originalRerollCount == -1)
            {
                originalRerollCount = travelStore.refreshCount;
            }

            if (travelStore.refreshCount > 0)
            {
                travelStore.refreshCount = 0;
            }
        }

        if (shootingManager != null)
        {
            if (originalRerollCount == -1 && shootingManager.refreshCount>0)
            {
                originalRerollCount = shootingManager.refreshCount;
            }

            if (originalRerollCount != -1 && shootingManager.refreshCount != rerollCount.Value)
            {
                shootingManager.refreshCount = rerollCount.Value;
            }
        }
    }

    public override void OnDisable()
    {
        if (preserveOriginal.Value && originalRerollCount != -1)
        {
            if (multipleChoiceMenu != null)
                multipleChoiceMenu.refreshCount = originalRerollCount;
            if (travelRefresh != null)
                travelRefresh.SetRefrashTimes(originalRerollCount);
            if (travelStore != null)
                travelStore.refreshCount = originalRerollCount;
            if (shootingManager != null)
                shootingManager.refreshCount = originalRerollCount;
        }
        originalRerollCount = -1;
    }


    [HarmonyPatch(typeof(MultipleChoiceMenu))]
    public static class MultipleChoiceMenuPatch
    {
        [HarmonyPatch(nameof(MultipleChoiceMenu.Start))]
        [HarmonyPostfix]
        public static void OnEnablePostfix(MultipleChoiceMenu __instance)
        {
            if (__instance == null) return;
            multipleChoiceMenu = __instance;
        }

        [HarmonyPatch(nameof(MultipleChoiceMenu.OnSelect))]
        [HarmonyPostfix]
        public static void OnSelectPostfix()
        {
            multipleChoiceMenu = null;
        }

        [HarmonyPatch(nameof(MultipleChoiceMenu.Cancel))]
        [HarmonyPostfix]
        public static void CancelPostfix()
        {
            multipleChoiceMenu = null;
        }

        [HarmonyPatch(nameof(MultipleChoiceMenu.SetRefreshable))]
        [HarmonyPrefix]
        public static void SetRefreshablePrefix(ref int refreshCount)
        {
            if (instance == null || !instance.Active) return;
            refreshCount = instance.rerollCount.Value;
        }
    }

    [HarmonyPatch(typeof(TravelRefresh))]
    public static class TravelRefreshPatch
    {
        [HarmonyPatch(nameof(TravelRefresh.Awake))]
        [HarmonyPostfix]
        public static void RefreshPostfix(TravelRefresh __instance)
        {
            travelRefresh = __instance;
        }

        [HarmonyPatch(nameof(TravelRefresh.ModifyRefrashTimes))]
        [HarmonyPrefix]
        public static bool ModifyRefreshTimesPrefix()
        {
            if (instance != null && instance.Active)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(TravelStore))]
    public static class TravelStorePatch
    {
        [HarmonyPatch(nameof(TravelStore.Awake))]
        [HarmonyPostfix]
        public static void AwakePostfix(TravelStore __instance)
        {
            travelStore = __instance;
        }

        [HarmonyPatch(nameof(TravelStore.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(TravelStore __instance)
        {
            travelStore = __instance;
        }

        [HarmonyPatch(nameof(TravelStore.Exit))]
        [HarmonyPostfix]
        public static void ExitPostfix()
        {
            travelStore = null;
        }
    }

    [HarmonyPatch(typeof(ShootingManager))]
    public static class ShootingManagerPatch
    {
        [HarmonyPatch(nameof(ShootingManager.Awake))]
        [HarmonyPostfix]
        public static void AwakePostfix(ShootingManager __instance)
        {
            shootingManager = __instance;
        }

        [HarmonyPatch(nameof(ShootingManager.Start))]
        [HarmonyPostfix]
        public static void StartPostfix(ShootingManager __instance)
        {
            shootingManager = __instance;
        }
    }
}