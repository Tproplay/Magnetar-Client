
using System;
using Magnetar_Client.UI.Setting;
using HarmonyLib;
using System.Collections;
using UnityEngine;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#elif BEPINEX || RELEASE_BEPINEX
using BepInEx.Unity.IL2CPP.Utils;
#endif

namespace Magnetar_Client.Modules;

public class WaveHack : Module
{
    // Mod Info
    public override string Name { get; set; } = "Wave Hack";
    public override string Description { get; set; } = "Allows you to modify wave spawn logic.";
    public override string SearchHints { get; set; } = "wavehack wavemod wavespawn wavemodify wavespawnlogic " +
        "spawnlogic waveeditor wavemanager customwaves waveconfig wavespawnrate wavecontrol wavespawnsettings" +
        " modifyspawn wavespawncontrol wavecheat wavespawner wavechanger wavesize wavemanager wavebypass " +
        "waveflow dontsendzombies pause zombiespause wavepause pausewave removewave";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data

    public static WaveHack instance;

    // Cooldown
    public BoolSetting Active_WaveCooldownSetting;
    public FloatSetting WaveCooldownSetting;
    public BoolSetting FreezeWaveSetting;

    // Spawn Rate
    public IntSetting ZombiesCountMultiplier;
    public FloatSetting SpawnDelay;

    // Extra
    public BoolSetting TotalClearance;

    public WaveHack()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("Cooldown");

        Active_WaveCooldownSetting = new BoolSetting("Custom Wave Cooldown", false)
        {
            Tooltip = "Cap the time until the next wave to the configured cooldown"
        };
        WaveCooldownSetting = new FloatSetting("Wave Cooldown", 0, 60, 30, 3, 0)
        {
            Tooltip = "Maximum wait time in seconds before the next wave spawns"
        };
        FreezeWaveSetting = new BoolSetting("Freeze Wave Timer", false)
        {
            Tooltip = "Freeze the wave countdown timer so new waves do not advance"
        };

        AddSettings(Active_WaveCooldownSetting, WaveCooldownSetting,FreezeWaveSetting);
        EndCategory();

        CreateCategory("Spawn Rate");

        ZombiesCountMultiplier = new IntSetting("Zombies count multiplier", 1, 10, 1, 0)
        {
            Tooltip = "Number of times each wave's zombie spawn is repeated"
        };
        SpawnDelay = new FloatSetting("Spawn Delay", 0, 3, 0.5f, 3)
        {
            Tooltip = "Delay in seconds between repeated wave spawns"
        };

        AddSettings(ZombiesCountMultiplier,SpawnDelay);
        EndCategory();

        CreateCategory("Extra");

        TotalClearance = new("Total Clearance Mode", false)
        {
            Tooltip = "Keep wave spawn health threshold at zero to trigger waves immediately"
        };

        AddSettings(TotalClearance);
        EndCategory();

        GameData.Actions.OnBoardInstantiated += (board) =>
        {
            if (!Active_WaveCooldownSetting.Value) 
                WaveCooldownSetting.Value = board.config.waveInterval;
        };

        GameData.Actions.OnPuBoardInstantiated += (board) =>
        {
            if (!Active_WaveCooldownSetting.Value && board.boardSpawner != null)
                WaveCooldownSetting.Value = board.boardSpawner.waveInterval;
        };
    }

    public static float last_val;

    public override void OnUpdateActive()
    {
        if (!GameData.BoardInstanceIsNull)
        {
            if (instance.FreezeWaveSetting.Value)
            {
                if (last_val <= 0) last_val = 1f;
                GameData.BoardInstance.timeUntilNextWave = last_val;
            }

            if (instance.Active_WaveCooldownSetting.Value)
            {
                if (GameData.BoardInstance.timeUntilNextWave > Math.Min(last_val, instance.WaveCooldownSetting.Value))
                    GameData.BoardInstance.timeUntilNextWave = instance.WaveCooldownSetting.Value;
            }

            last_val = GameData.BoardInstance.timeUntilNextWave;

            if (TotalClearance.Value) GameData.BoardInstance.zombieSpawnHealth = 0;
        }

        if (!GameData.PuBoardInstanceIsNull && GameData.PuBoardInstance.boardSpawner != null)
        {
            var spawner = GameData.PuBoardInstance.boardSpawner;

            if (instance.FreezeWaveSetting.Value)
            {
                if (last_val <= 0) last_val = 1f;
                spawner.timeTillNextWave = last_val;
            }

            if (instance.Active_WaveCooldownSetting.Value)
            {
                if (spawner.timeTillNextWave > Math.Min(last_val, instance.WaveCooldownSetting.Value))
                    spawner.timeTillNextWave = instance.WaveCooldownSetting.Value;
            }

            last_val = spawner.timeTillNextWave;

            if (TotalClearance.Value) spawner.currentSpawnHealth = 0;
        }
    }

    [HarmonyPatch(typeof(BoardSpawner))]
    public static class BoardSpawnerPatch
    {
        static bool spawnedByMod;

        [HarmonyPatch(nameof(BoardSpawner.SummonZombies))]
        [HarmonyPrefix]
        public static bool SummonZombiesPrefix(int wave, BoardSpawner __instance)
        {
            if (spawnedByMod) return true;

            if (instance == null || !instance.Active || instance.ZombiesCountMultiplier.Value == 1) return true;
            if (instance.ZombiesCountMultiplier.Value == 0) return false;

            CoroutineManager.Start(SpawnZombies(__instance, wave));
            return false;
        }

        public static IEnumerator SpawnZombies(BoardSpawner __instance, int wave)
        {

            for (int currentSpawnCount = 0; currentSpawnCount < instance.ZombiesCountMultiplier.Value; currentSpawnCount++)
            {
                if (__instance == null) yield break;
                yield return new WaitForSeconds(instance.SpawnDelay.Value);
                if (__instance == null) yield break;

                spawnedByMod = true;

                try
                {
                    __instance.SummonZombies(wave);
                }
                finally
                {
                    spawnedByMod = false;
                }
            }
        }


    }

    [HarmonyPatch(typeof(PuBoardSpawner))]
    public static class PuBoardSpawnerPatch
    {
        static bool spawnedByMod;

        [HarmonyPatch(nameof(PuBoardSpawner.SpawnWaveZombies))]
        [HarmonyPostfix]
        public static void SpawnWaveZombiesPostfix(int wave, PuBoardSpawner __instance)
        {
            if (spawnedByMod) return;
            if (instance == null || !instance.Active || instance.ZombiesCountMultiplier.Value <= 1) return;

            CoroutineManager.Start(SpawnPuZombies(__instance, wave, instance.ZombiesCountMultiplier.Value - 1));
        }

        public static IEnumerator SpawnPuZombies(PuBoardSpawner __instance, int wave, int extraCount)
        {
            for (int i = 0; i < extraCount; i++)
            {
                if (__instance == null) yield break;
                yield return new WaitForSeconds(instance.SpawnDelay.Value);
                if (__instance == null) yield break;

                spawnedByMod = true;
                try
                {
                    __instance.SpawnWaveZombies(wave);
                }
                finally
                {
                    spawnedByMod = false;
                }
            }
        }
    }



}