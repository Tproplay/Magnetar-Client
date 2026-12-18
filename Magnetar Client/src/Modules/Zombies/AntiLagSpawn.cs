#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
using UnityEngine;
using System.Collections.Generic;

using HarmonyLib;
using Magnetar_Client.UI.Setting;

namespace Magnetar_Client.Modules;

#if !Android
public class AntiLagSpawns : Module
{
    // Mod Info
    public override string Name { get; set; } = "Anti-Lag Spawns";
    public override string Description { get; set; } = "Staggers mass zombie spawns over time to prevent lag spikes.";
    public override string SearchHints { get; set; } = "antilag antilagspawns lagspawn fixlag lagfix countersmasher stagger spawns " +
        "staggerzombies staggeredspawns massspawn lagspike nolag spawnerlag zombielag lagprevent performanceboost spawnfix breakcounter" +
        " counterbreak zombiecounter smoothspawn logicbreak massspawnfix antilagmod lagspawns antispawnlag laglessspawns";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    public static AntiLagSpawns instance;

    public IntSetting FrameDelaySetting;

    public static Queue<Zombie> staggerQueue = new();
    public static Queue<PuZombie> puStaggerQueue = new();
    public static int framesSinceLastSpawn;

    public static int lastFrameCount;
    public static int spawnsThisFrame;

    public EntitySelectSetting UnaffectedZombies;
    public EntitySelectSetting PuUnaffectedZombies;

    public AntiLagSpawns()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.VanillaRuleId, Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        FrameDelaySetting = new IntSetting("Frames Between Spawns", 1, 10, 1)
        {
            Tooltip = "Number of frames to wait before activating each queued zombie"
        };
        AddSettings(FrameDelaySetting);

        UnaffectedZombies = new EntitySelectSetting("Unaffected Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            SelectedValues = new HashSet<int>
            {
                (int)ZombieType.ImpKing,
                (int)ZombieType.ImpZombie,
                (int)ZombieType.ObsidianImpZombie,
            },
            Blacklist = Banned.ZombieTypeBanned,
            Tooltip = "Zombies that spawn immediately without being queued",
        };

        UnaffectedZombies.SetCurrentAsDefault();

        PuUnaffectedZombies = new EntitySelectSetting("PU Unaffected Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            Tooltip = "Parallel Universe zombies that spawn immediately without being queued",
        };
        PuUnaffectedZombies.SetCurrentAsDefault();

        AddSettings(UnaffectedZombies, PuUnaffectedZombies);
        GameData.Actions.OnPuZombieSpawned += OnPuZombieSpawned;
        GameData.Actions.OnPuBoardInstantiated += _ => ResetPuQueue();
        GameData.Actions.OnPuBoardDestroyed += ResetPuQueue;
        GameData.Actions.OnPuBoardDied += ResetPuQueue;

        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        UnaffectedZombies.IsVisible = !inPu;
        PuUnaffectedZombies.IsVisible = inPu;
    }

    private static void ResetPuQueue()
    {
        puStaggerQueue.Clear();
        spawnsThisFrame = 0;
        lastFrameCount = Time.frameCount;
    }

    private static void OnPuZombieSpawned(PuZombie zombie)
    {
        if (instance == null || !instance.Active || zombie == null) return;
        if (instance.PuUnaffectedZombies.IsSelected((int)zombie.theZombieType)) return;

        if (Time.frameCount != lastFrameCount)
        {
            lastFrameCount = Time.frameCount;
            spawnsThisFrame = 0;
        }

        spawnsThisFrame++;

        if (spawnsThisFrame > 2)
        {
            zombie.gameObject.SetActive(false);
            puStaggerQueue.Enqueue(zombie);
        }
    }

    public override void OnLanguageChanged()
    {
        UnaffectedZombies.CustomNames = TranslateEnum(typeof(ZombieType));
        PuUnaffectedZombies.CustomNames = TranslateEnum(typeof(PuZombieType));
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        if (!GameData.BoardInstanceIsNull)
        {
            framesSinceLastSpawn++;

            if (staggerQueue.Count > 0 && framesSinceLastSpawn >= FrameDelaySetting.Value)
            {
                Zombie nextZombie = staggerQueue.Dequeue();

                if (nextZombie != null && nextZombie.gameObject != null)
                {
                    nextZombie.gameObject.SetActive(true);
                }

                framesSinceLastSpawn = 0;
            }
        }

        if (!GameData.PuBoardInstanceIsNull)
        {
            framesSinceLastSpawn++;

            if (puStaggerQueue.Count > 0 && framesSinceLastSpawn >= FrameDelaySetting.Value)
            {
                PuZombie nextZombie = puStaggerQueue.Dequeue();

                if (nextZombie != null && nextZombie.gameObject != null)
                {
                    nextZombie.gameObject.SetActive(true);
                }

                framesSinceLastSpawn = 0;
            }
        }
    }

    public override void OnDisable()
    {
        while (staggerQueue.Count > 0)
        {
            Zombie z = staggerQueue.Dequeue();
            if (z != null && z.gameObject != null)
            {
                z.gameObject.SetActive(true);
            }
        }

        while (puStaggerQueue.Count > 0)
        {
            PuZombie z = puStaggerQueue.Dequeue();
            if (z != null && z.gameObject != null)
            {
                z.gameObject.SetActive(true);
            }
        }
    }

    [HarmonyPatch(typeof(CreateZombie))]
    public static class CreateZombiePatch
    {
        [HarmonyPatch(nameof(CreateZombie.SetZombie))]
        [HarmonyPostfix] 
        public static void Postfix(ref Zombie __result)
        {
            if (instance == null || !instance.Active || __result == null) return;

            if (instance.UnaffectedZombies.IsSelected((int)__result.theZombieType))
                return;

            if (Time.frameCount != lastFrameCount)
            {
                lastFrameCount = Time.frameCount;
                spawnsThisFrame = 0;
            }

            spawnsThisFrame++;

            if (spawnsThisFrame > 2)
            {
                __result.gameObject.SetActive(false);
                staggerQueue.Enqueue(__result);
            }
        }
    }

    [HarmonyPatch(typeof(Board))]
    public static class BoardPatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPrefix]
        public static void Prefix()
        {
            if (instance == null) return;

            staggerQueue.Clear();
            spawnsThisFrame = 0;
            lastFrameCount = Time.frameCount;
        }
    }

    [HarmonyPatch(typeof(PauseMenu_Btn))]
    public static class PauseMenuRestartPatch
    {
        [HarmonyPatch(nameof(PauseMenu_Btn.Restart))]
        [HarmonyPrefix]
        public static void Prefix()
        {
            if (staggerQueue == null) return;
            staggerQueue.Clear();

            spawnsThisFrame = 0;
            lastFrameCount = Time.frameCount;
        }
    }
}
#endif
