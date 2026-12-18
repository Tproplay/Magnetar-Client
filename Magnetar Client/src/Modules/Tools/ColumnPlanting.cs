using System.Collections.Generic;
using Magnetar_Client.UI.Setting;
using HarmonyLib;

using UnityEngine;
using System.Linq;
using System;
using Magnetar_Client.Utils;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class MultiPlanting : Module
{
    // Mod Info
    public override string Name { get; set; } = "Column Planting";
    public override string Description { get; set; } = "Columns' Like you See 'Em.";
    public override string SearchHints { get; set; } = "multiplanting columnplanting multiplant " +
        "columnplant multiplants columnplants multiplantingmod columnplantingmod multiplantingplugin " +
        "multiplantingtool multiplantinghack multiplantingcheat multiplaning multiplantin multiplantting " +
        "multiplantting columplanting columnplaning columnplantting columnplanter multiplanter rowplanting " +
        "gridplanting massplanting batchplanting fastplanting autoplanter plantmultiplier plantcolumn plantrows " +
        "areaofeffectplanting";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data

    public static MultiPlanting instance;

    public SelectSetting Mode;

    public MultiPlanting()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        var strings = new string[]
        {
            "Column", "Row", "Rook", "3x3", "Full Lawn",
        };

        RegisterTranslations(Translator.CreateDictionary(strings));

        CreateCategory("General");

        Mode = new SelectSetting("Mode", 0)
        {
            Options = new Dictionary<int, string>
            {
                { 0 , "Column" },
                { 1 , "Row" },
                { 2 , "Rook" },
                { 3 , "3x3" },
                { 4 , "Full Lawn" },
            },
            Tooltip = "Selects the pattern used to duplicate planted seeds across the lawn"
        };
        AddSettings( Mode );
        EndCategory();
    }

    public override void OnLanguageChanged()
    {
        Mode.CustomNames = Mode.Options
            .ToDictionary(kvp => kvp.Key, kvp => Translate(kvp.Value));
    }

    // Mod Logic

    [HarmonyPatch(typeof(CreatePlant))]
    public static class CreatePlantPatch
    {
        [ThreadStatic] static bool spawnByMod;

        [HarmonyPatch(nameof(CreatePlant.SetPlant))]
        [HarmonyPostfix]
        public static void SetPlantPrefix(CreatePlant __instance, Plant __result, int newColumn, int newRow, PlantType theSeedType)
        {
            if (spawnByMod) return;
            if (__result == null || instance == null || !instance.Active) return;
            if (theSeedType != Mouse.Instance.thePlantTypeOnMouse) return;
            if (ColumnGlove.MouseGlovePatch.IsMovedByGlove) return;

            spawnByMod = true;

            switch (instance.Mode.Value)
            {
                case 0: // Column
                    for (int i = 0; i < GameData.BoardInstance.rowNum; i++)
                    {
                        if (i == newRow) continue;
                        __instance.SetPlant(newColumn, i, theSeedType);
                    }
                    break;
                case 1: // Row
                    for (int i = 0; i < GameData.BoardInstance.columnNum; i++)
                    {
                        if (i == newColumn) continue;
                        __instance.SetPlant(i, newRow, theSeedType);
                    }
                    break;
                case 2: // Rook
                    for (int i = 0; i < GameData.BoardInstance.rowNum; i++)
                    {
                        if (i == newRow) continue;
                        __instance.SetPlant(newColumn, i, theSeedType);
                    }
                    for (int i = 0; i < GameData.BoardInstance.columnNum; i++)
                    {
                        if (i == newColumn) continue;
                        __instance.SetPlant(i, newRow, theSeedType);
                    }
                    break;
                case 3: // 3x3
                    for (int i = 0; i<9; i++)
                    {
                        int col = newColumn - 1 + i % 3;
                        int row = newRow - 1 + Mathf.FloorToInt(i / 3);
                        if (col == newColumn && row == newRow) continue;
                        __instance.SetPlant(col, row, theSeedType);
                    }
                    break;
                case 4: // Full Lawn

                    int r_num = GameData.BoardInstance.rowNum;
                    int c_num = GameData.BoardInstance.columnNum;

                    int n = r_num * c_num;

                    for (int i = 0; i<n; i++)
                    {
                        int col = i % c_num;
                        int row = Mathf.FloorToInt(i / c_num);
                        if (col == newColumn && row == newRow) continue;
                        __instance.SetPlant(col, row, theSeedType);
                    }

                    break;
            }

            spawnByMod = false;
        }
    }

    [HarmonyPatch(typeof(PuInputPlanting))]
    public static class PuInputPlantingPatch
    {
        private static int _plantingDepth;
        public static bool IsPlantingByPlayer => _plantingDepth > 0;

        [HarmonyPatch(nameof(PuInputPlanting.MouseLeftDown))]
        [HarmonyPrefix]
        public static void MouseLeftDownPrefix() => _plantingDepth++;

        [HarmonyPatch(nameof(PuInputPlanting.MouseLeftDown))]
        [HarmonyPostfix]
        public static void MouseLeftDownPostfix()
        {
            if (_plantingDepth > 0) _plantingDepth--;
        }

        [HarmonyPatch(nameof(PuInputPlanting.PlaceAtScreenPoint))]
        [HarmonyPrefix]
        public static void Prefix() => _plantingDepth++;

        [HarmonyPatch(nameof(PuInputPlanting.PlaceAtScreenPoint))]
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (_plantingDepth > 0) _plantingDepth--;
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuEntityManagerPatch
    {
        [ThreadStatic] static bool spawnByMod;

        private static void TryCreate(PuEntityManager mgr, PuBoard board, PuPlantType plantType, int col, int row)
        {
            if (board == null) return;
            if (col < 0 || col >= board.ColumNum || row < 0 || row >= board.RowNum) return;
            mgr.CreatePlant(board, plantType, col, row);
        }

        [HarmonyPatch(nameof(PuEntityManager.CreatePlant))]
        [HarmonyPostfix]
        public static void CreatePlantPostfix(PuEntityManager __instance, PuPlant __result, PuBoard board, PuPlantType thePlantType, int theColumn, int theRow)
        {
            if (spawnByMod || __result == null || instance == null || !instance.Active) return;
            if (!PuInputPlantingPatch.IsPlantingByPlayer || board == null) return;

            spawnByMod = true;
            try
            {
                int rowNum = board.RowNum;
                int colNum = board.ColumNum;

                switch (instance.Mode.Value)
                {
                    case 0: // Column
                        for (int r = 0; r < rowNum; r++)
                        {
                            if (r == theRow) continue;
                            TryCreate(__instance, board, thePlantType, theColumn, r);
                        }
                        break;
                    case 1: // Row
                        for (int c = 0; c < colNum; c++)
                        {
                            if (c == theColumn) continue;
                            TryCreate(__instance, board, thePlantType, c, theRow);
                        }
                        break;
                    case 2: // Rook
                        for (int r = 0; r < rowNum; r++)
                        {
                            if (r == theRow) continue;
                            TryCreate(__instance, board, thePlantType, theColumn, r);
                        }
                        for (int c = 0; c < colNum; c++)
                        {
                            if (c == theColumn) continue;
                            TryCreate(__instance, board, thePlantType, c, theRow);
                        }
                        break;
                    case 3: // 3x3
                        for (int i = 0; i < 9; i++)
                        {
                            int col = theColumn - 1 + i % 3;
                            int row = theRow - 1 + Mathf.FloorToInt(i / 3f);
                            if (col == theColumn && row == theRow) continue;
                            TryCreate(__instance, board, thePlantType, col, row);
                        }
                        break;
                    case 4: // Full Lawn
                        for (int r = 0; r < rowNum; r++)
                        {
                            for (int c = 0; c < colNum; c++)
                            {
                                if (c == theColumn && r == theRow) continue;
                                TryCreate(__instance, board, thePlantType, c, r);
                            }
                        }
                        break;
                }
            }
            finally
            {
                spawnByMod = false;
            }
        }
    }

}
