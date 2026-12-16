using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class BuffZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Buff Zombies";
    public override string Description { get; set; } = "Buffs the selected zombie(s) while the module is active.";
    public override string SearchHints { get; set; } = "buffzombies buffzombie bufzombie buffingzombies hpbuff healthboost " +
        "strongzombies zombiehp morehealth tankyzombies zombiefy buffzombs biffzombies buffzombes hpup extrahealth " +
        "buffedzombs healthup zombieboost buffmod buffactive buff-zombies hpplus zombiefying zombiebiff buffzom biffzom " +
        "hpp boost buffzombiez";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data
    public static BuffZombies instance;

    public EntitySelectSetting ZombieSelectedSetting;
    public EntitySelectSetting PuZombieSelectedSetting;
    public FloatSetting HpMultiplierSettig;

    public override bool Active { get; set; }

    private bool _dirty;

    public BuffZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        ZombieSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (_, _) => _dirty = true
        };

        ZombieSelectedSetting.SelectAll(setDefault: true);

        PuZombieSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            OnSelectionChanged = (_, _) => _dirty = true
        };

        PuZombieSelectedSetting.SelectAll(setDefault: true);

        HpMultiplierSettig = new FloatSetting("Hp Multiply", 0.1f, 100, 2, 3)
        {
            OnValueChanged = _ => _dirty = true
        };

        AddSettings(ZombieSelectedSetting, PuZombieSelectedSetting, HpMultiplierSettig);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        ZombieSelectedSetting.IsVisible = !inPu;
        PuZombieSelectedSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        ZombieSelectedSetting.CustomNames = TranslateEnum(typeof(ZombieType));
        PuZombieSelectedSetting.CustomNames = TranslateEnum(typeof(PuZombieType));
    }

    public override void OnEnable()
    {
        _dirty = false;
        UpdateModifiers();
    }

    public override void OnUpdateActive()
    {
        if (!_dirty) return;
        _dirty = false;
        UpdateModifiers();
    }

    public override void OnDisable()
    {
        _dirty = false;
        EntityStatManager.RemoveModifier(Name, ZombieStats.MaxHealth);
        EntityStatManager.RemoveModifier(Name, ZombieStats.Armor1Max);
        EntityStatManager.RemoveModifier(Name, ZombieStats.Armor2Max);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.MaxHealth);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Armor1Max);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Armor2Max);
    }

    private void UpdateModifiers()
    {
        if (!Active) return;

        float multiplier = HpMultiplierSettig.Value;
        EntityStatManager.SetModifier(Name, ZombieStats.MaxHealth, ModifierOp.Multiply, multiplier,
            z => ZombieSelectedSetting.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, ZombieStats.Armor1Max, ModifierOp.Multiply, multiplier,
            z => ZombieSelectedSetting.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, ZombieStats.Armor2Max, ModifierOp.Multiply, multiplier,
            z => ZombieSelectedSetting.IsSelected((int)z.theZombieType));

        EntityStatManager.SetModifier(Name, PuZombieStats.MaxHealth, ModifierOp.Multiply, multiplier,
            z => PuZombieSelectedSetting.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, PuZombieStats.Armor1Max, ModifierOp.Multiply, multiplier,
            z => PuZombieSelectedSetting.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, PuZombieStats.Armor2Max, ModifierOp.Multiply, multiplier,
            z => PuZombieSelectedSetting.IsSelected((int)z.theZombieType));
    }
}
