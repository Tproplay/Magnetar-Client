using System;
using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.Utils;

namespace Magnetar_Client.Modules;

public class VanillaMode : Module
{
    // Mod Info
    public override string Name { get; set; } = "Vanilla Mode";
    public override string Description { get; set; } = "Disables all the modules that provide any kind of gameplay" +
        " advantage until the level is quitted.";
    public override string SearchHints { get; set; } = "vanillamode vanilla puremode vanilla-mode disablecheats" +
        " legitmode cleanmode unmodded vanillaexperience fairplay anticheat legitclean vanilla-game baseline" +
        " disableadvantages fairmode vanilla-rules vanilla-toggle";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Misc;

    public override bool Active
    {
        get => base.Active;
        set
        {
            if (GameData.BoardInstanceIsNull && GameData.PuBoardInstanceIsNull) base.Active = value;
        }
    }

    // Mod Data
    public static VanillaMode instance;

    public const string DisabledModulesKey = "DisabledModules";

    public VanillaMode()
    {
        instance = this;
        ModuleFilterRegistry.RegisterRule(
            ModuleFilterRegistry.VanillaRuleId,
            ModuleFilterMode.AllowList,
            ModuleFilterEffect.HideAndDisable);
        AllowInMode(ModuleFilterRegistry.VanillaRuleId, ModuleFilterRegistry.ParallelUniverseRuleId);
    }

    // Mod Logic
    public override void OnEnable()
    {
        // Migrate any legacy DisabledModules saved before ModuleFilterRegistry
        var legacyList = GetSaved<List<string>>(DisabledModulesKey, null);
        if (legacyList != null && legacyList.Count > 0)
        {
            foreach (var modName in legacyList)
            {
                ModuleFilterRegistry.MarkSuppressed(modName);
            }
            legacyList.Clear();
            SetSaved(DisabledModulesKey, legacyList);
        }

        ModuleFilterRegistry.SetRuleActive(ModuleFilterRegistry.VanillaRuleId, true);
        UpdateHud();
    }

    public override void OnDisable()
    {
        if (Active) return;

        ModuleFilterRegistry.SetRuleActive(ModuleFilterRegistry.VanillaRuleId, false);
        SaveLoad.Save(force: true);
        UpdateHud();
    }

    private void UpdateHud()
    {
        if (HUDElements.VanillaMode.instance != null)
        {
            HUDElements.VanillaMode.instance.VanillaModeEnabled = Active;
            HUDElements.VanillaMode.instance.UpdateText();
        }
    }
}
