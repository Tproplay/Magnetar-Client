using HarmonyLib;
using System.Linq;
using UnityEngine;

using System.Collections.Generic;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuLawnMower = Il2CppNewPVZ.LawnMower;
#elif BEPINEX || RELEASE_BEPINEX
using PuLawnMower = NewPVZ.LawnMower;
#endif

namespace Magnetar_Client.Modules;

public class UnlimitedLawnMowers : Module
{
    // Mod Info
    public override string Name { get; set; } = "Unlimited Lawn Mowers";
    public override string Description { get; set; } = "Also provides cover against flying ships somehow";
    public override string SearchHints { get; set; } = "unlimitedlawnmowers lawnmoverhack lawnmoverunlimited" +
        " infinitelawnmowers multimower mowercheat mowerdefense flyingmower mowerprotection shipdefense unlimitedmovers " +
        "lawnmovermod mowerfix antimower mowerunlimited flyingdefense lawnmovers unlimitedmover covermovers " +
        "mowerbufflawnmoverunlimited infinite-mowers lawnmover-godmode mower-spam " +
        "endless-mowers lawn-cleaner-unlimited ship-protection mower-respawn instant-mover lawn-saver all-lane-defense " +
        "mower-cheat-code unlimited-lawn-protection ship-shield mower-unlimited-use";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod Data

    public static UnlimitedLawnMowers instance;


    public UnlimitedLawnMowers()
    {
        instance = this;
    }

    // Mod Logic

    public override void OnEnable()
    {
        if (GameData.BoardInstanceIsNull || CreateMower.Instance == null || GameData.BoardInstance == null || GameData.BoardInstance.mowerArray == null)
            return;
        bool[] rowHasMower = new bool[GameData.BoardInstance.rowNum];

        for (int i = 0; i < GameData.BoardInstance.mowerArray.Count; i++)
        {
            Mower m = GameData.BoardInstance.mowerArray[i];
            if (m != null && m.theMowerRow >= 0 && m.theMowerRow < GameData.BoardInstance.rowNum)
            {
                rowHasMower[m.theMowerRow] = true;
            }
        }
        for (int i = 0; i < GameData.BoardInstance.rowNum; i++)
        {
            if (!rowHasMower[i])
            {
                CreateMower.Instance.SetMowerOnRoad(GameData.BoardInstance.roadType[i], i);
                for (int j = 0; j < GameData.BoardInstance.mowerArray.Count; j++)
                {
                    Mower newMower = GameData.BoardInstance.mowerArray[j];
                    if (newMower != null && newMower.theMowerRow == i && !newMower.started)
                    {
                        newMower.transform.position = new UnityEngine.Vector3(
                            -6f,
                            newMower.transform.position.y,
                            newMower.transform.position.z
                        );
                        break;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Board))]
    public static class BoardMowerCentralPatch
    {
        private static HashSet<int> processedMowerIDs = new();

        [HarmonyPatch(nameof(Board.Update))]
        [HarmonyPostfix] 
        public static void BoardUpdatePostfix(Board __instance)
        {
            if (instance == null || !instance.Active || __instance == null || __instance.mowerArray == null)
                return;

            for (int i = 0; i < __instance.mowerArray.Count; i++)
            {
                Mower mower = __instance.mowerArray[i];
                if (mower == null) continue;
                if (mower.started)
                {
                    int mowerId = mower.GetInstanceID();

                    if (!processedMowerIDs.Contains(mowerId))
                    {
                        processedMowerIDs.Add(mowerId);

                        int row = mower.theMowerRow;
                        CreateMower.Instance.SetMowerOnRoad(__instance.roadType[row], row);

                        Mower replacementMower = __instance.mowerArray.ToArray()
                            .Where(m => m != null && m.theMowerRow == row && !m.started)
                            .FirstOrDefault();

                        if (replacementMower != null)
                        {
                            replacementMower.transform.position = new Vector3(
                                -6f,
                                replacementMower.transform.position.y,
                                replacementMower.transform.position.z
                            );
                            replacementMower.started = false;
                        }
                    }
                }
            }
        }

        [HarmonyPatch(nameof(Board.Die))]
        [HarmonyPrefix]
        public static void DiePrefix()
        {
            processedMowerIDs.Clear();
        }
    }

    [HarmonyPatch(typeof(PuLawnMower))]
    public static class PuLawnMowerPatch
    {
        private static readonly HashSet<int> processedPuMowerIDs = new();

        [HarmonyPatch("Update")]
        [HarmonyPostfix]
        public static void UpdatePostfix(PuLawnMower __instance)
        {
            if (instance == null || !instance.Active || __instance == null || !__instance.started) return;

            int id = __instance.GetInstanceID();
            if (processedPuMowerIDs.Contains(id)) return;
            processedPuMowerIDs.Add(id);

            if (__instance.board == null) return;

            var cloneGo = UnityEngine.Object.Instantiate(__instance.gameObject, __instance.transform.parent);
            if (cloneGo == null) return;
            var cloneMower = cloneGo.GetComponent<PuLawnMower>();
            if (cloneMower != null)
            {
                cloneMower.started = false;
                cloneMower.Initialize(__instance.board, __instance.row);
            }
        }

        static PuLawnMowerPatch()
        {
            GameData.Actions.OnPuBoardDestroyed += () => processedPuMowerIDs.Clear();
            GameData.Actions.OnPuBoardDied += () => processedPuMowerIDs.Clear();
        }
    }
}
