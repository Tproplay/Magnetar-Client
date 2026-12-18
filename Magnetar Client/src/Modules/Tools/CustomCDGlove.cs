using HarmonyLib;
using Magnetar_Client.UI.Setting;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class CustomCDGlove : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Glove CD";
    public override string Description { get; set; } = "Modifies the Ingame Glove's Cooldown.";
    public override string SearchHints { get; set; } = "noglovecd glovecooldown customglovecd " +
        "glovecd zeroglovecd noglovecoolndown glovecooldownreset fastglove instantglove glovebuff " +
        "glovecdmod glovecdchanger glovecdremover glovecolldown glovecooldon glovecooldwn glovcd " +
        "glovecooldoun glovecdtimer glovecdreducion glovecooldownreduction glovefast gloveready gloveunlimited " +
        "gloveinfinite gloveinterval gloveperiod glovespeed glovespam glovefrequency";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data
    public static CustomCDGlove instance;

    public FloatSetting CustomCDSetting;

    private static float originalCD = -1f;
    private static float originalPuCD = -1f;

    public BoolSetting preserveOriginal;

    public BoolSetting resetCDonEnable;

    public override bool Active { get; set; }

    public CustomCDGlove()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        CreateCategory("General");

        CustomCDSetting = new FloatSetting("Custom Glove Cooldown", 0, 60, 0, 3)
        {
            Tooltip = "Sets the glove's cooldown duration in seconds"
        };
        AddSettings(CustomCDSetting);

        EndCategory();

        CreateCategory("Extra");

        preserveOriginal = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "Restores the glove's original cooldown when the module is disabled"
        };
        resetCDonEnable = new BoolSetting("Reset CD on Enable", false)
        {
            Tooltip = "Immediately resets the glove's current cooldown when enabling the module"
        };

        AddSettings(preserveOriginal, resetCDonEnable);
        EndCategory();
    }

    private static PuGlove GetPuGlove()
    {
        if (GameData.PuBoardInstanceIsNull || GameData.PuBoardInstance == null) return null;
        return GameData.PuBoardInstance.inGameUI?.gloveTool;
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        float targetCD = CustomCDSetting.Value;

        if (Glove.Instance != null)
        {
            if (originalCD < 0f)
            {
                originalCD = Glove.Instance.fullCD;
            }
            if (Glove.Instance.CD > targetCD)
            {
                Glove.Instance.CD = targetCD;
                Glove.Instance.CDUpdate();
            }
            Glove.Instance.fullCD = targetCD;
        }
        else
        {
            originalCD = -1f;
        }

        var puGlove = GetPuGlove();
        if (puGlove != null)
        {
            if (originalPuCD < 0f)
            {
                originalPuCD = puGlove.maxCooldown;
            }
            if (puGlove.CooldownRemaining > targetCD)
            {
                puGlove.CooldownRemaining = targetCD;
                puGlove.RefreshCooldown();
            }
            puGlove.maxCooldown = targetCD;
        }
        else
        {
            originalPuCD = -1f;
        }
    }

    public override void OnDisable()
    {
        if (Glove.Instance != null && originalCD >= 0f && preserveOriginal.Value)
        {
            Glove.Instance.fullCD = originalCD;
        }
        originalCD = -1f;

        var puGlove = GetPuGlove();
        if (puGlove != null && originalPuCD >= 0f && preserveOriginal.Value)
        {
            puGlove.maxCooldown = originalPuCD;
        }
        originalPuCD = -1f;
    }

    public override void OnEnable()
    {
        if (!resetCDonEnable.Value) return;

        float targetCD = CustomCDSetting.Value;

        if (Glove.Instance != null)
        {
            Glove.Instance.CD = targetCD;
            Glove.Instance.CDUpdate();
        }

        var puGlove = GetPuGlove();
        if (puGlove != null)
        {
            puGlove.CooldownRemaining = targetCD;
            puGlove.RefreshCooldown();
        }
    }

    [HarmonyPatch(typeof(PuInGameTool))]
    public static class PuGlovePatch
    {
        [HarmonyPatch(nameof(PuInGameTool.StartCooldown))]
        [HarmonyPrefix]
        public static void StartCooldownPrefix(PuInGameTool __instance)
        {
            if (instance == null || !instance.Active || __instance == null) return;
            var glove = __instance.TryCast<PuGlove>();
            if (glove != null)
            {
                if (originalPuCD < 0f)
                {
                    originalPuCD = glove.maxCooldown;
                }
                glove.maxCooldown = instance.CustomCDSetting.Value;
            }
        }

        [HarmonyPatch(nameof(PuInGameTool.StartCooldown))]
        [HarmonyPostfix]
        public static void StartCooldownPostfix(PuInGameTool __instance)
        {
            if (instance == null || !instance.Active || __instance == null) return;
            var glove = __instance.TryCast<PuGlove>();
            if (glove != null && glove.CooldownRemaining > instance.CustomCDSetting.Value)
            {
                glove.CooldownRemaining = instance.CustomCDSetting.Value;
                glove.RefreshCooldown();
            }
        }
    }
}
