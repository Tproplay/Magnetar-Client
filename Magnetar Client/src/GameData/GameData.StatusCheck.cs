#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#elif BEPINEX || RELEASE_BEPINEX
using TMPro;
#endif

namespace Magnetar_Client;

public static partial class GameData
{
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
}