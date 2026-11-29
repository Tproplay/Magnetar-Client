using HarmonyLib;
using System.Collections.Generic;
using System;
using Magnetar_Client.Api;
using Magnetar_Client.Core;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppTMPro;
using PuBoard = Il2CppNewPVZ.Board;
using PuBoardStatus = Il2CppNewPVZ.BoardStatus;
using PuEntityManager = Il2CppNewPVZ.EntityManager;
using PuGameEntity = Il2CppNewPVZ.GameEntity;
using PuInGameUI = Il2CppNewPVZ.InGameUI;
using PuPlant = Il2CppNewPVZ.PlantEntity;
using PuZombie = Il2CppNewPVZ.ZombieEntity;
using PuZombieType = Il2CppNewPVZ.ZombieType;
using PuGameAPP = Il2CppNewPVZ.GameAPP;
#elif BEPINEX || RELEASE_BEPINEX
using TMPro;
using PuBoard = NewPVZ.Board;
using PuBoardStatus = NewPVZ.BoardStatus;
using PuEntityManager = NewPVZ.EntityManager;
using PuGameEntity = NewPVZ.GameEntity;
using PuInGameUI = NewPVZ.InGameUI;
using PuPlant = NewPVZ.PlantEntity;
using PuZombie = NewPVZ.ZombieEntity;
using PuZombieType = NewPVZ.ZombieType;
using PuGameAPP = NewPVZ.GameAPP;
#endif

namespace Magnetar_Client;

/// <summary>
/// Contains useful Game Stats like the plants place, zombies in the lawn, etc.
/// </summary>
public static class GameData
{
    #region PlantList
    /// <summary>
    /// Sorted List of the current active plants on the BoardInstance.
    /// </summary>
    public static List<Plant> PlantList => GetPlants();
    /// <summary>
    /// Invoked when a <see cref="Plant"/> is spawned/created
    /// </summary>
    public static Action<Plant> OnPlantSpawned;
    /// <summary>
    /// Invoked when a <see cref="Plant"/> is about to die, after it has been removed from <see cref="PlantList"/>.
    /// </summary>
    public static Action<Plant> OnPlantDie;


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
                OnPlantSpawned?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Plant.Die))]
        [HarmonyPrefix]
        public static void DiePreFix(Plant __instance)
        {
            if (_plantSet.Remove(__instance))
            {
                _plantList.Remove(__instance);
                OnPlantDie?.Invoke(__instance);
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
                OnPlantSpawned?.Invoke(__result);
            }
        }
    }

    #endregion 

    #region ZombieList
    /// <summary>
    /// Sorted List of the current active (non-idle) zombies on the BoardInstance.
    /// </summary>
    public static List<Zombie> ZombieList => GetZombies();
    /// <summary>
    /// Invoked when a <see cref="Zombie"/> is spawned/created
    /// </summary>
    public static Action<Zombie> OnZombieSpawned;
    /// <summary>
    /// Invoked when a <see cref="Zombie"/> is about to die, after it has been removed from <see cref="ZombieList"/>.
    /// </summary>
    public static Action<Zombie> OnZombieDie;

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
                OnZombieSpawned?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Zombie.Die))]
        [HarmonyPrefix]
        public static void DiePreFix(Zombie __instance)
        {
            if (_zombieSet.Remove(__instance))
            { 
                OnZombieDie?.Invoke(__instance);
            }
        }

        [HarmonyPatch(nameof(Zombie.DestoryZombie))]
        [HarmonyPrefix]
        public static void DestoryZombiePreFix(Zombie __instance)
        {
            if (_zombieSet.Remove(__instance))
            {
                OnZombieDie?.Invoke(__instance);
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
                OnZombieSpawned?.Invoke(__result);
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

    /// <summary>Invoked when a NewPVZ PlantEntity is spawned/registered.</summary>
    public static Action<PuPlant> OnPuPlantSpawned;

    /// <summary>Invoked when a NewPVZ PlantEntity dies.</summary>
    public static Action<PuPlant> OnPuPlantDie;

    /// <summary>Invoked when a NewPVZ ZombieEntity is spawned/registered.</summary>
    public static Action<PuZombie> OnPuZombieSpawned;

    /// <summary>Invoked when a NewPVZ ZombieEntity dies.</summary>
    public static Action<PuZombie> OnPuZombieDie;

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
            if (__result != null) OnPuPlantSpawned?.Invoke(__result);
        }

        [HarmonyPatch(nameof(PuEntityManager.CreateZombie), new[] { typeof(PuBoard), typeof(PuZombieType), typeof(float), typeof(int) })]
        [HarmonyPostfix]
        static void CreateZombiePosPostfix(PuZombie __result)
        {
            if (__result != null) OnPuZombieSpawned?.Invoke(__result);
        }

        [HarmonyPatch(nameof(PuEntityManager.CreateZombie), new[] { typeof(PuBoard), typeof(PuZombieType), typeof(int), typeof(int) })]
        [HarmonyPostfix]
        static void CreateZombieGridPostfix(PuZombie __result)
        {
            if (__result != null) OnPuZombieSpawned?.Invoke(__result);
        }
    }

    [HarmonyPatch(typeof(PuPlant))]
    static class PuPlantDeathPatch
    {
        [HarmonyPatch("OnDeath")]
        [HarmonyPrefix]
        static void OnDeathPrefix(PuPlant __instance)
        {
            if (__instance != null) OnPuPlantDie?.Invoke(__instance);
        }
    }

    [HarmonyPatch(typeof(PuZombie))]
    static class PuZombieDeathPatch
    {
        [HarmonyPatch("OnDeath")]
        [HarmonyPrefix]
        static void OnDeathPrefix(PuZombie __instance)
        {
            if (__instance != null) OnPuZombieDie?.Invoke(__instance);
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

    #region Status

    /// <summary>
    /// Helper that is used to check for the current game status.
    /// </summary>
    public static class StatusCheck
    {
        #region Menu
        /// <summary>
        /// Checks if the player is in the Normal MainMenu
        /// </summary>
        public static bool InMainMenuNormal
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return (GameAPP.canvas.Find("MainMenu(Clone)") != null);
            }
        }
        /// <summary>
        /// Checks if the player is specifically on the Normal MainMenu
        /// </summary>
        public static bool OnMainMenuNormal => InMainMenuNormal && !InAlmanac;

        /// <summary>
        /// Checks if the player is in the Odyssey MainMenu
        /// </summary>
        public static bool InMainMenuTravel
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return (GameAPP.canvas.Find("MainMenu_travel(Clone)") != null);
            }
        }
        /// <summary>
        /// Checks if the player is specifically on the Odyssey MainMenu
        /// </summary>
        public static bool OnMainMenuTravel => InMainMenuTravel && !InAlmanac;

        /// <summary>
        /// Checks if the player is in the MainMenu (both Normal and Odyssey)
        /// </summary>
        public static bool InMainMenu => InMainMenuNormal || InMainMenuTravel;

        /// <summary>
        /// Checks if the player is specifically on the MainMenu (both Normal and Odyssey)
        /// </summary>
        public static bool OnMainMenu => OnMainMenuNormal || OnMainMenuTravel;

        #region Menus Normal

        // MainMenu is destroyed if the player is in these menus

        /// <summary>
        /// Checks if the player is in the Challenges menu of the Normal MainMenu
        /// </summary>
        public static bool InChallenge
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("ChallengeMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is in the Super Level Editor menu of the Normal MainMenu
        /// </summary>
        public static bool InCustomLevelEditor
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("CustomMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is in the I Zombie Challenges menu of the Normal MainMenu
        /// </summary>
        public static bool InIZMenu
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("IZMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Survival Challenges menu of the Normal MainMenu
        /// </summary>
        public static bool InSurvivalMenu
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("SurvivalMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Fusion Showcase menu of the Normal MainMenu
        /// </summary>
        public static bool InExploreMenu
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("ExploreMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Recommended Levels menu of the Normal MainMenu
        /// </summary>
        public static bool InRecommendedMenu
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("HotLevelMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Harvest Mode menu of the Normal MainMenu
        /// </summary>
        public static bool InTreasureMenu
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("TreasureMainMenu(Clone)") != null;
            }
        }

        #endregion

        #region Menus Travel

        // MainMenu Travel is destroyed if the player is in these menus

        /// <summary>
        /// Checks if the player is in the Odyssey Mode Survival menu of the Odyssey MainMenu
        /// </summary>
        public static bool InTravelSurvival
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("TravelMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Adventure menu of the Odyssey MainMenu
        /// </summary>
        public static bool InTravelAdventure
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("TravelAdvantureMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Minigame menu of the Odyssey MainMenu
        /// </summary>
        public static bool InTravelMinigame
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("TravelGameMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the Challenge menu of the Odyssey MainMenu
        /// </summary>
        public static bool InTravelChallenge
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("TravelChallengeMenu(Clone)") != null;
            }
        }

        #endregion

        #region Settings

        // Main Menu is not destroyed in these
        /// <summary>
        /// Checks if the player is in the Help section menu of the Normal MainMenu
        /// </summary>
        public static bool InHelpMenu
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("Thanks(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player is in the MainMenu Settings window
        /// </summary>
        public static bool InMenuSettingMenu
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("PauseMenu_mainMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is in the Advanced Settings window
        /// </summary>
        public static bool InAdvancedSettings
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("OptionMenu(Clone)") != null;
            }
        }

        #endregion

        #endregion

        #region Alamanc
        /// <summary>
        /// Checks if the player is checking the Almanac
        /// </summary>
        public static bool InAlmanac
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                // Remains active if OnAlamacPlant/Zombie is active
                return GameAPP.canvasUp.Find("AlmanacMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player on Almanac Plant
        /// </summary>
        public static bool OnAlmanacPlant
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("AlmanacPlantMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player on Almanac Zombie
        /// </summary>
        public static bool OnAlmanacZombie
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("AlmanacZombieMenu(Clone)") != null;
            }
        }
        /// <summary>
        /// Checks if the player on Almanac Shooting
        /// </summary>
        public static bool OnAlmanacShooting
        {
            get
            {
                if (GameAPP.canvasUp == null) return false;
                return GameAPP.canvasUp.Find("AlmanacShootingMenu(Clone)") != null;
            }
        }
        #endregion

        #region ZenGarden

        // MainMenu is destroyed if the player is in Zen Garden menus

        /// <summary>
        /// Checks if the player is in the ZenGarden
        /// </summary>
        public static bool InZenGarden
        {
            get
            {
                if (GameAPP.canvas == null) return false;
                return GameAPP.canvas.Find("GardenUI(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is in the Big ZenGarden
        /// </summary>
        public static bool InBigZenGarden => Garden.Instance != null;

        #endregion

        #region Game

        /// <summary>
        /// Checks if the player is in the Level enter / Map switch in odyssey mode translation
        /// </summary>
        public static bool OnGameEnterAnimation => GameAPP.theGameStatus == GameStatus.InInterlude;

        /// <summary>
        /// Checks if the player is in a level
        /// </summary>
        public static bool InGameLevel => !BoardInstanceIsNull || !PuBoardInstanceIsNull;

        /// <summary>
        /// Checks if the player is in a level's seed selection
        /// </summary>
        public static bool InGamePickingSeeds =>
            (!BoardInstanceIsNull && GameAPP.theGameStatus == GameStatus.Selecting) ||
            (!PuBoardInstanceIsNull && PuBoardInstance.theStatus == PuBoardStatus.Selecting);

        /// <summary>
        /// Checks if the player is in a level and has paused the game
        /// </summary>
        public static bool InGamePaused
        {
            get
            {
                if (!PuBoardInstanceIsNull && PuBoardInstance.theStatus == PuBoardStatus.Pause) return true;
                if (GameAPP.canvasUp == null) return false;
                return InGameLevel && GameAPP.canvasUp.Find("PauseMenu(Clone)") != null;
            }
        }

        #endregion

        #region Parallel Universe

        /// <summary>
        /// Checks if the player is in the Parallel Universe MainMenu
        /// </summary>
        public static bool InPUMainMenu
        {
            get
            {
                if (PuGameAPP.UIManager == null || PuGameAPP.UIManager.canvas == null) return false;
                return (PuGameAPP.UIManager.canvas.Find("MainMenu(Clone)") != null);
            }
        }

        /// <summary>
        /// Checks if the player is checking the Parallel Universe Almanac
        /// </summary>
        public static bool InPUAlmanac
        {
            get
            {
                if (PuGameAPP.UIManager == null || PuGameAPP.UIManager.canvas == null) return false;
                return PuGameAPP.UIManager.canvas.Find("AlmanacMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is checking the Parallel Universe Adventure Mode
        /// </summary>
        public static bool InPUAdventureMenu
        {
            get
            {
                if (PuGameAPP.UIManager == null || PuGameAPP.UIManager.canvas == null) return false;
                return PuGameAPP.UIManager.canvas.Find("AdventureMenu(Clone)") != null;
            }
        }

        /// <summary>
        /// Checks if the player is specifically on the Parallel Universe MainMenu
        /// </summary>
        public static bool OnPUMainMenu => InPUMainMenu && !InPUAlmanac && !InPUAdventureMenu;

        #endregion
    }

    #endregion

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

    #region Actions

    public static class Actions
    {
        public static event Action<Board> OnBoardInstantiated;
        public static event Action<Board> OnBoardDestroy;
        public static event Action OnBoardDestroyed;
        public static event Action<Board> OnBoardDie;
        public static event Action OnBoardDied;

        public static event Action<PuBoard> OnPuBoardInstantiated;
        public static event Action<PuBoard> OnPuBoardDestroy;
        public static event Action OnPuBoardDestroyed;
        public static event Action<PuBoard> OnPuBoardDie;
        public static event Action OnPuBoardDied;

        internal static void Invoke_OnPuBoardInstantiated(PuBoard b) => OnPuBoardInstantiated?.Invoke(b);
        internal static void Invoke_OnPuBoardDestroy(PuBoard b) => OnPuBoardDestroy?.Invoke(b);
        internal static void Invoke_OnPuBoardDestroyed() => OnPuBoardDestroyed?.Invoke();
        internal static void Invoke_OnPuBoardDie(PuBoard b) => OnPuBoardDie?.Invoke(b);
        internal static void Invoke_OnPuBoardDied() => OnPuBoardDied?.Invoke();

        [HarmonyPatch(typeof(Board))]
        static class BoardPatch
        {
            [HarmonyPatch(nameof(Board.Start))]
            [HarmonyPostfix]
            static void StartPostfix(Board __instance)
            {
                OnBoardInstantiated?.Invoke(__instance);
            }
            [HarmonyPatch(nameof(Board.OnDestroy))]
            [HarmonyPrefix]
            static void DestroyPrefix(Board __instance)
            {
                OnBoardDestroy?.Invoke(__instance);
            }
            [HarmonyPatch(nameof(Board.OnDestroy))]
            [HarmonyPostfix]
            static void DestroyPostfix()
            {
                OnBoardDestroyed?.Invoke();
            }
            [HarmonyPatch(nameof(Board.Die))]
            [HarmonyPrefix]
            static void DiePrefix(Board __instance)
            {
                OnBoardDie?.Invoke(__instance);
            }
            [HarmonyPatch(nameof(Board.Die))]
            [HarmonyPostfix]
            static void DiePostfix()
            {
                OnBoardDied?.Invoke();
            }
        }
        public static event Action<InGameUI> OnInGameUIInstantiated;
        public static event Action<InGameUI> OnInGameUIDestroy;
        public static event Action OnInGameUIDestroyed;

        [HarmonyPatch(typeof(InGameUI))]
        static class InGameUIPatch
        {
            [HarmonyPatch(nameof(InGameUI.Start))]
            [HarmonyPostfix]
            static void StartPostfix(InGameUI __instance)
            {
                OnInGameUIInstantiated?.Invoke(__instance);
            }
            [HarmonyPatch("OnDestroy")]
            [HarmonyPrefix]
            static void DiePrefix(InGameUI __instance)
            {
                OnInGameUIDestroy?.Invoke(__instance);
            }
            [HarmonyPatch("OnDestroy")]
            [HarmonyPostfix]
            static void DiePostfix()
            {
                OnInGameUIDestroyed?.Invoke();
            }
        }

        
    }

    #endregion
}