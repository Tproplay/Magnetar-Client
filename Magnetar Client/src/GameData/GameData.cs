using HarmonyLib;
using System.Collections.Generic;
using System;
using Magnetar_Client.Api;
using Magnetar_Client.Core;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppTMPro;
#elif BEPINEX || RELEASE_BEPINEX
using TMPro;
#endif

namespace Magnetar_Client;

/// <summary>
/// Contains useful Game Stats like the plants place, zombies in the lawn, etc.
/// </summary>
public static partial class GameData
{
    #region PlantList
    /// <summary>
    /// Sorted List of the current active plants on the BoardInstance.
    /// </summary>
    public static List<Plant> PlantList => GetPlants();

    private static List<Plant> _plantList = new();
    private static HashSet<Plant> _plantSet = new();
    static int _currentPlantCheckFrame;
    static List<Plant> GetPlants()
    {
        int frame = UnityEngine.Time.frameCount;
        if (frame - _currentPlantCheckFrame < 30) return _plantList;
        _currentPlantCheckFrame = frame;

        for (int i = _plantList.Count - 1; i >= 0; i--)
        {
            Plant plant = _plantList[i];
            if (plant == null || plant.gameObject == null)
            {
                if (plant != null) _plantSet.Remove(plant);
                _plantList.RemoveAt(i);
            }
        }
        return _plantList;
    }

    [HarmonyPatch(typeof(Plant))]
    static class PlantListPatch
    {
        [HarmonyPatch(nameof(Plant.Start))]
        [HarmonyPostfix]
        public static void StartPostFix(Plant __instance)
        {
            if (_plantSet.Add(__instance))
            {
                _plantList.Add(__instance);
                Actions.OnPlantSpawned?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Plant.Die))]
        [HarmonyPrefix]
        public static void DiePreFix(Plant __instance)
        {
            if (_plantSet.Remove(__instance))
            {
                _plantList.Remove(__instance);
                Actions.OnPlantDie?.Invoke(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(CreatePlant))]
    private static class CreatePlantPatch
    {
        [HarmonyPatch(nameof(CreatePlant.SetPlant))]
        [HarmonyPostfix]
        public static void SetPlantPostfix(Plant __result)
        {
            if (_plantSet.Add(__result))
            {
                _plantList.Add(__result);
                Actions.OnPlantSpawned?.Invoke(__result);
            }
        }
    }

    #endregion 

    #region ZombieList
    /// <summary>
    /// Sorted List of the current active (non-idle) zombies on the BoardInstance.
    /// </summary>
    public static List<Zombie> ZombieList => GetZombies();

    private static List<Zombie> _zombieList = new();
    private static HashSet<Zombie> _zombieSet = new();
    static int _currentZombieCheckFrame;
    static List<Zombie> GetZombies()
    {
        int frame = UnityEngine.Time.frameCount;
        if (frame - _currentZombieCheckFrame < 30) return _zombieList;
        _currentZombieCheckFrame = frame;

        for (int i = _zombieList.Count - 1; i >= 0; i--)
        {
            Zombie zombie = _zombieList[i];
            if (zombie == null || zombie.gameObject == null)
            {
                if (zombie != null) _zombieSet.Remove(zombie);
                _zombieList.RemoveAt(i);
            }
        }
        return _zombieList;
    }

    [HarmonyPatch(typeof(Zombie))]
    private static class ZombieListPatch
    {
        [HarmonyPatch(nameof(Zombie.Start))]
        [HarmonyPostfix]
        public static void StartPostFix(Zombie __instance)
        {
            if (_zombieSet.Add(__instance))
            {
                _zombieList.Add(__instance);
                Actions.OnZombieSpawned?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Zombie.Die))]
        [HarmonyPrefix]
        public static void DiePreFix(Zombie __instance)
        {
            if (_zombieSet.Remove(__instance))
            {
                Actions.OnZombieDie?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Zombie.DestoryZombie))]
        [HarmonyPrefix]
        public static void DestoryZombiePreFix(Zombie __instance)
        {
            if (_zombieSet.Remove(__instance))
            {
                Actions.OnZombieDie?.Invoke(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(CreateZombie))]
    private static class CreateZombiePatch
    {
        [HarmonyPatch(nameof(CreateZombie.SetZombie))]
        [HarmonyPostfix]
        public static void SetZombiePostfix(Zombie __result)
        {
            if (_zombieSet.Add(__result))
            {
                _zombieList.Add(__result);
                Actions.OnZombieSpawned?.Invoke(__result);
            }
        }
    }

    #endregion

    [HarmonyPatch(typeof(Board))]
    static class BoardPatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPostfix]
        static void AwakePostFix(Board __instance)
        {
            _plantList.Clear();
            _plantSet.Clear();
            _zombieList.Clear();
            _zombieSet.Clear();
            _currentPlantCheckFrame = 0;
            _currentZombieCheckFrame = 0;
        }

        [HarmonyPatch(nameof(Board.Die))]
        [HarmonyPostfix]
        static void DiePostFix(Board __instance)
        {
            _plantList.Clear();
            _plantSet.Clear();
            _zombieList.Clear();
            _zombieSet.Clear();
            _currentPlantCheckFrame = 0;
            _currentZombieCheckFrame = 0;
        }
    }

    #region Board Instance

    /// <summary>
    /// Instance of Board Active.
    /// </summary>
    public static Board BoardInstance;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
    public static bool BoardInstanceIsNull = true;
#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member

    /// <summary>
    /// Active NewPVZ (Parallel Universe) Board instance.
    /// </summary>
    public static PuBoard PuBoardInstance;

    /// <summary>
    /// True when no NewPVZ Board is currently active.
    /// </summary>
    public static bool PuBoardInstanceIsNull = true;

    /// <summary>
    /// True when either a legacy Board or a NewPVZ Board is active.
    /// </summary>
    public static bool InAnyBoard => !BoardInstanceIsNull || !PuBoardInstanceIsNull;

    /// <summary>Returns a snapshot list of active NewPVZ plants on the current board.</summary>
    public static List<PuPlant> PuPlantList
    {
        get
        {
            var result = new List<PuPlant>();
            if (PuBoardInstanceIsNull || PuBoardInstance == null || PuBoardInstance.plants == null) return result;
            var entities = PuBoardInstance.plants;
            for (int i = 0; i < entities.Count; i++)
            {
                var p = entities[i]?.TryCast<PuPlant>();
                if (p != null) result.Add(p);
            }
            return result;
        }
    }

    /// <summary>Returns a snapshot list of active NewPVZ zombies on the current board.</summary>
    public static List<PuZombie> PuZombieList
    {
        get
        {
            var result = new List<PuZombie>();
            if (PuBoardInstanceIsNull || PuBoardInstance == null || PuBoardInstance.zombies == null) return result;
            var entities = PuBoardInstance.zombies;
            for (int i = 0; i < entities.Count; i++)
            {
                var z = entities[i]?.TryCast<PuZombie>();
                if (z != null) result.Add(z);
            }
            return result;
        }
    }

    [HarmonyPatch(typeof(PuBoard))]
    static class PuBoardInstancePatch
    {
        [HarmonyPatch("Awake")]
        [HarmonyPostfix]
        static void AwakePostfix(PuBoard __instance)
        {
            PuBoardInstance = __instance;
            PuBoardInstanceIsNull = false;
        }

        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        static void StartPostfix(PuBoard __instance)
        {
            Actions.Invoke_OnPuBoardInstantiated(__instance);
        }

        [HarmonyPatch("OnDestroy")]
        [HarmonyPrefix]
        static void OnDestroyPrefix(PuBoard __instance)
        {
            if (PuBoardInstance != null && PuBoardInstance.Pointer == __instance.Pointer)
            {
                PuBoardInstance = null;
                PuBoardInstanceIsNull = true;
            }
            Actions.Invoke_OnPuBoardDestroy(__instance);
        }

        [HarmonyPatch("OnDestroy")]
        [HarmonyPostfix]
        static void OnDestroyPostfix()
        {
            Actions.Invoke_OnPuBoardDestroyed();
        }

        [HarmonyPatch(nameof(PuBoard.Die))]
        [HarmonyPrefix]
        static void DiePrefix(PuBoard __instance)
        {
            Actions.Invoke_OnPuBoardDie(__instance);
        }

        [HarmonyPatch(nameof(PuBoard.Die))]
        [HarmonyPostfix]
        static void DiePostfix()
        {
            PuBoardInstance = null;
            PuBoardInstanceIsNull = true;
            Actions.Invoke_OnPuBoardDied();
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    static class PuEntityManagerPatch
    {
        [HarmonyPatch(nameof(PuEntityManager.CreatePlant))]
        [HarmonyPostfix]
        static void CreatePlantPostfix(PuPlant __result)
        {
            if (__result != null) Actions.OnPuPlantSpawned?.Invoke(__result);
        }

        [HarmonyPatch(nameof(PuEntityManager.CreateZombie), new[] { typeof(PuBoard), typeof(PuZombieType), typeof(float), typeof(int) })]
        [HarmonyPostfix]
        static void CreateZombiePosPostfix(PuZombie __result)
        {
            if (__result != null) Actions.OnPuZombieSpawned?.Invoke(__result);
        }

        [HarmonyPatch(nameof(PuEntityManager.CreateZombie), new[] { typeof(PuBoard), typeof(PuZombieType), typeof(int), typeof(int) })]
        [HarmonyPostfix]
        static void CreateZombieGridPostfix(PuZombie __result)
        {
            if (__result != null) Actions.OnPuZombieSpawned?.Invoke(__result);
        }
    }

    [HarmonyPatch(typeof(PuPlant))]
    static class PuPlantDeathPatch
    {
        [HarmonyPatch("OnDeath")]
        [HarmonyPrefix]
        static void OnDeathPrefix(PuPlant __instance)
        {
            if (__instance != null) Actions.OnPuPlantDie?.Invoke(__instance);
        }
    }

    [HarmonyPatch(typeof(PuZombie))]
    static class PuZombieDeathPatch
    {
        [HarmonyPatch("OnDeath")]
        [HarmonyPrefix]
        static void OnDeathPrefix(PuZombie __instance)
        {
            if (__instance != null) Actions.OnPuZombieDie?.Invoke(__instance);
        }
    }

    [HarmonyPatch(typeof(Board))]
    static class BoardInstancePatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPostfix]
        static void AwakePostfix(Board __instance)
        {
            GameData.BoardInstance = __instance;
            GameData.BoardInstanceIsNull = false;
        }

        [HarmonyPatch(nameof(Board.OnDestroy))]
        [HarmonyPrefix]
        static void OnDestroyPrefix(Board __instance)
        {
            if (GameData.BoardInstance != null && GameData.BoardInstance.Pointer == __instance.Pointer)
            {
                GameData.BoardInstance = null;
                GameData.BoardInstanceIsNull = true;
            }
        }
    }

    #endregion

    #region Wheel Barrow

    /// <summary>
    /// Instance of Wheel Barrow.
    /// </summary>
    public static Wheel WheelInstance;

    [HarmonyPatch(typeof(InGameTool))]
    static class WheelPatch
    {
        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        static void StartPostfix(InGameTool __instance)
        {
            if (__instance == null) return;

            var wheelInstance = __instance.TryCast<Wheel>();
            if (wheelInstance != null)
            {
                GameData.WheelInstance = wheelInstance;
            }
        }
    }

    #endregion

    /// <summary>
    /// Get the Name of the level being played. Returns Unknown if name was not found.
    /// </summary>
    public static string GetLevelName()
    {
        // Text extraction from IngameUI
        var ui = InGameUI.Instance;
        if (ui != null)
        {
            if (ui.LevelName2 != null && !string.IsNullOrWhiteSpace(ui.LevelName2.text))
                return ui.LevelName2.text.Trim();

            if (ui.levelNameText != null)
            {
                foreach (var t in ui.levelNameText)
                {
                    if (t != null && !string.IsNullOrWhiteSpace(t.text))
                        return t.text.Trim();
                }
            }

            if (ui.LevelName1 != null && !string.IsNullOrWhiteSpace(ui.LevelName1.text))
                return ui.LevelName1.text.Trim();
            if (ui.LevelName3 != null && !string.IsNullOrWhiteSpace(ui.LevelName3.text))
                return ui.LevelName3.text.Trim();
        }

        // I Zombie
        if (IZBottomMenu.Instance != null && IZBottomMenu.Instance.levelName != null)
        {
            foreach (var t in IZBottomMenu.Instance.levelName)
            {
                if (t != null && !string.IsNullOrWhiteSpace(t.text))
                    return t.text.Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(GameAPP.theIZLevelName))
            return GameAPP.theIZLevelName.Trim();

        return "Unknown";
    }

    #region Service Lifecycle

    internal static void Init()
    {
        ServiceRegistry.Register(new GameDataService());
    }

    private class GameDataService : IClientService, IUpdatable
    {
        public string Name => "GameData";
        public int Priority => ServicePriority.Highest;

        public void OnUpdate() { }
    }

    #endregion
}