using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class KillZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Kill All Zombies";
    public override string Description { get; set; } = "Kills the selected zombie(s) while the module is active.";
    public override string SearchHints { get; set; } = "killallzombies killzombies zombiekiller removezombies " +
        "deletezombies zombieremoval zombieslayer destroyzombies exterminatezombies zombieexterminator " +
        "zombieclear clearzombies wipezombies zombiewipe zombiedeath deathzombies killallzombie killalzoombies " +
        "kilallzombies killallzombiees killallzombis zombiedestructor zombiedestroyer zombiedeleter zombiesmasher " +
        "zombiepurger zombieexecutioner zombieelimination zombieterminator zombieender zombieeraser zombievanisher";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data

    public static KillZombies instance;

    public EntitySelectSetting ZombiesSelectedSetting;
    public EntitySelectSetting HypnoZombiesSelectedSetting;
    public EntitySelectSetting PuZombiesSelectedSetting;

    public bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    public static float deltaTime;

    public KillZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        ZombiesSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
        };
        ZombiesSelectedSetting.SelectAll(setDefault: true);

        HypnoZombiesSelectedSetting = new EntitySelectSetting("Hypnotized Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
        };
        HypnoZombiesSelectedSetting.SelectAll(setDefault: true);

        PuZombiesSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
        };
        PuZombiesSelectedSetting.SelectAll(setDefault: true);

        AddSettings(ZombiesSelectedSetting, HypnoZombiesSelectedSetting, PuZombiesSelectedSetting);
        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse);

        AddSettings(AutoTurnOff);
        EndCategory();

    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        ZombiesSelectedSetting.IsVisible = !inPu;
        HypnoZombiesSelectedSetting.IsVisible = !inPu;
        PuZombiesSelectedSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        HypnoZombiesSelectedSetting.CustomNames = TranslateEnum(typeof(ZombieType));
        ZombiesSelectedSetting.CustomNames = TranslateEnum(typeof(ZombieType));
        PuZombiesSelectedSetting.CustomNames = TranslateEnum(typeof(PuZombieType));
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        // Handle auto turn off
        if (AutoTurnOff.Value)
        {
            deltaTime += Time.deltaTime;
            if (deltaTime > 0.3f)
            {
                Active = false;
                deltaTime = 0;
            }
        }

        if (!BoardInstanceIsNull)
        {
            foreach (var zombie in ZombieList)
            {
                if (ZombiesSelectedSetting.IsSelected((int)zombie.theZombieType)
                    || HypnoZombiesSelectedSetting.IsSelected((int)zombie.theZombieType))
                {
                    zombie.theHealth = 0;
                }
            }
        }

        if (!PuBoardInstanceIsNull)
        {
            var puZombies = PuZombieList;
            for (int i = puZombies.Count - 1; i >= 0; i--)
            {
                var zombie = puZombies[i];
                if (zombie != null && !zombie.IsDead && PuZombiesSelectedSetting.IsSelected((int)zombie.theZombieType))
                {
                    zombie.Die();
                }
            }
        }
        
    }
}
