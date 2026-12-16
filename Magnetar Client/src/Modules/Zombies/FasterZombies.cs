using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class FasterZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Faster Zombies";
    public override string Description { get; set; } = "Makes the selected zombie(s) faster while the module is active.";
    public override string SearchHints { get; set; } = "fasterzombies speedzombies zombieboost zombiespeed fastzombies " +
        "zombiespeedup quickzombies zombievelocity zombierun runzombies fastzombie zombiespeedmod zombiespeeder " +
        "speedupzombies rapidzombies swiftzombies turbozombies zombieagility zombiequickness zombiealacrity " +
        "zombiefast zombiesprint zombiesprinting zombieoverdrive zombiemovement fasterzombie speedyzombies " +
        "fastmovezombies zombiehurry zombierapid";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data
    public static FasterZombies instance;

    public EntitySelectSetting ZombieSelectedSetting;
    public EntitySelectSetting PuZombieSelectedSetting;
    public FloatSetting theSpeedSetting;
    public override bool Active { get; set; }

    private bool _dirty;

    public FasterZombies()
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

        theSpeedSetting = new FloatSetting("Speed", 0.1f, 10f, 2f, 3)
        {
            OnValueChanged = _ => _dirty = true
        };

        AddSettings(ZombieSelectedSetting, PuZombieSelectedSetting, theSpeedSetting);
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
        UpdateModifier();
    }

    public override void OnUpdateActive()
    {
        if (!_dirty) return;
        _dirty = false;
        UpdateModifier();
    }

    public override void OnDisable()
    {
        _dirty = false;
        EntityStatManager.RemoveModifier(Name, ZombieStats.Speed);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Speed);
    }

    private void UpdateModifier()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, ZombieStats.Speed, ModifierOp.Multiply, theSpeedSetting.Value,
            z => ZombieSelectedSetting.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, PuZombieStats.Speed, ModifierOp.Multiply, theSpeedSetting.Value,
            z => PuZombieSelectedSetting.IsSelected((int)z.theZombieType));
    }
}
