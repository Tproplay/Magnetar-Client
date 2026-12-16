using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class SmallerZombies : Module
{
    public override string Name { get; set; } = "Smaller Zombies";
    public override string Description { get; set; } = "Changes the size of selected zombies.\n" +
        "Note: Changing size also affects zombie's speed.";
    public override string SearchHints { get; set; } = "";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    public static SmallerZombies instance;

    public FloatSetting sizeMultiplier;
    public EntitySelectSetting selectedZombies;
    public EntitySelectSetting selectedPuZombies;

    private bool _dirty;

    public SmallerZombies()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        sizeMultiplier = new FloatSetting("Scale multiplier", 0.5f, 2f, 0.75f, 3, 0f)
        {
            OnValueChanged = _ => _dirty = true
        };

        selectedZombies = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (_, _) => _dirty = true
        };
        selectedZombies.SelectAll(setDefault: true);

        selectedPuZombies = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuZombie)
        {
            CustomNames = TranslateEnum(typeof(PuZombieType)),
            OnSelectionChanged = (_, _) => _dirty = true
        };
        selectedPuZombies.SelectAll(setDefault: true);

        AddSettings(sizeMultiplier, selectedZombies, selectedPuZombies);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        selectedZombies.IsVisible = !inPu;
        selectedPuZombies.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        selectedZombies.CustomNames = TranslateEnum(typeof(ZombieType));
        selectedPuZombies.CustomNames = TranslateEnum(typeof(PuZombieType));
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
        EntityStatManager.RemoveModifier(Name, ZombieStats.Scale);
        EntityStatManager.RemoveModifier(Name, PuZombieStats.Scale);
    }

    private void UpdateModifier()
    {
        if (!Active) return;

        EntityStatManager.SetModifier(Name, ZombieStats.Scale, ModifierOp.Multiply, sizeMultiplier.Value,
            z => selectedZombies.IsSelected((int)z.theZombieType));
        EntityStatManager.SetModifier(Name, PuZombieStats.Scale, ModifierOp.Multiply, sizeMultiplier.Value,
            z => selectedPuZombies.IsSelected((int)z.theZombieType));
    }
}
