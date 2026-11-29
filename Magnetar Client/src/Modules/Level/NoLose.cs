using HarmonyLib;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuBoard = Il2CppNewPVZ.Board;
using PuZombie = Il2CppNewPVZ.ZombieEntity;
#elif BEPINEX || RELEASE_BEPINEX
using PuBoard = NewPVZ.Board;
using PuZombie = NewPVZ.ZombieEntity;
#endif
namespace Magnetar_Client.Modules;

public class NoLose : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Lose";
    public override string Description { get; set; } = "'Please turn off that' - sincerely ZomBoss";
    public override string SearchHints { get; set; } = "nolose nodefeat winalways neverlose antigameover godmode cheat " +
        "no-lose indestructible cantlose alwayswin winmod losefix stoplose no-die nodie wincheat easywin nolosemod " +
        "eternal survival unkillable endlesswin victoryalways neverdefeat flawless runwon antilose";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod Data

    public static NoLose instance;


    public NoLose() { instance = this; }

    // Mod Logic


    [HarmonyPatch(typeof(GameLose), nameof(GameLose.Update))]
    public static class ConstantStateLockPatch
    {
        [HarmonyPostfix]
        public static void Postfix(GameLose __instance)
        {
            if (__instance == null) return;

            if (instance == null || !instance.Active)
            {
                // Run Game Logic Normally
                if (!__instance.canTriggerLose)
                {
                    __instance.canTriggerLose = true;
                }
                return;
            }

            // Don't Trigger lose
            __instance.canTriggerLose = false;
        }
    }

    [HarmonyPatch(typeof(PuBoard), nameof(PuBoard.TryLoseFromZombie))]
    public static class NewPvzNoLosePatch
    {
        [HarmonyPrefix]
        public static bool Prefix(PuZombie zombie, ref bool __result)
        {
            if (instance == null || !instance.Active) return true;

            __result = false;
            return false;
        }
    }
}
