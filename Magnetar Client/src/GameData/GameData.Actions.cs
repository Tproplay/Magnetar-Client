using HarmonyLib;
using System;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#elif BEPINEX || RELEASE_BEPINEX
using TMPro;
#endif

namespace Magnetar_Client;

public static partial class GameData
{
    #region Actions

    public static class Actions
    {
    /// <summary>
    /// Invoked when a <see cref="Plant"/> is spawned/created
    /// </summary>
    public static Action<Plant> OnPlantSpawned;
    /// <summary>
    /// Invoked when a <see cref="Plant"/> is about to die, after it has been removed from <see cref="PlantList"/>.
    /// </summary>
    public static Action<Plant> OnPlantDie;
    /// <summary>
    /// Invoked when a <see cref="Zombie"/> is spawned/created
    /// </summary>
    public static Action<Zombie> OnZombieSpawned;
    /// <summary>
    /// Invoked when a <see cref="Zombie"/> is about to die, after it has been removed from <see cref="ZombieList"/>.
    /// </summary>
    public static Action<Zombie> OnZombieDie;

    /// <summary>Invoked when a NewPVZ PlantEntity is spawned/registered.</summary>
    public static Action<PuPlant> OnPuPlantSpawned;

    /// <summary>Invoked when a NewPVZ PlantEntity dies.</summary>
    public static Action<PuPlant> OnPuPlantDie;

    /// <summary>Invoked when a NewPVZ ZombieEntity is spawned/registered.</summary>
    public static Action<PuZombie> OnPuZombieSpawned;

    /// <summary>Invoked when a NewPVZ ZombieEntity dies.</summary>
    public static Action<PuZombie> OnPuZombieDie;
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