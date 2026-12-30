using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.Utils;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Manages global client configuration actions using ".client-config".
/// </summary>
public sealed class ClientConfigCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("client-config")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("manage client configuration")
            .Then(CommandNode.Literal("allmodulesoff")
                .Describe("disable all active modules")
                .Executes(_ => DisableAllModules()))
            .Then(CommandNode.Literal("resetallmodules")
                .Describe("reset all modules and settings to defaults")
                .Executes(_ => ResetAllModules()))
            .Then(CommandNode.Literal("resetallbinds")
                .Describe("reset all module keybinds to defaults")
                .Executes(_ => ResetAllBinds()))
            .Then(CommandNode.Literal("doautosave")
                .Describe(() => $"autosave: {(SaveLoad.AutoSaveEnabled ? "on" : "off")}")
                .Executes(_ => $"autosave is {(SaveLoad.AutoSaveEnabled ? "on" : "off")}.")
                .Then(CommandNode.Literal("on")
                    .Describe("enable automatic saves")
                    .Executes(_ => SetAutoSave(true)))
                .Then(CommandNode.Literal("off")
                    .Describe("disable automatic saves")
                    .Executes(_ => SetAutoSave(false))))
            .Then(CommandNode.Literal("consolewindow")
                .Describe(() => $"console window: {(ConsoleWindow.IsOpen ? "on" : "off")}")
                .Executes(_ => $"console window is {(ConsoleWindow.IsOpen ? "on" : "off")}.")
                .Then(CommandNode.Literal("on")
                    .Describe("show floating console window")
                    .Executes(_ => SetConsoleWindow(true)))
                .Then(CommandNode.Literal("off")
                    .Describe("hide floating console window")
                    .Executes(_ => SetConsoleWindow(false))))
            .Then(CommandNode.Literal("consolehideonmenu")
                .Describe(() => $"console hide on menu: {(ConsoleWindow.HideOnMenu ? "on" : "off")}")
                .Executes(_ => $"console hide on menu is {(ConsoleWindow.HideOnMenu ? "on" : "off")}.")
                .Then(CommandNode.Literal("on")
                    .Describe("hide console window while GUI menu is shown")
                    .Executes(_ => SetConsoleHideOnMenu(true)))
                .Then(CommandNode.Literal("off")
                    .Describe("keep console window visible while GUI menu is shown")
                    .Executes(_ => SetConsoleHideOnMenu(false))))
            .Then(CommandNode.Literal("hiddencategory")
                .Describe(() => $"hidden category: {(ClientConfig.ShowHiddenModules ? "on" : "off")}")
                .Executes(_ => $"hidden category is {(ClientConfig.ShowHiddenModules ? "on" : "off")}.")
                .Then(CommandNode.Literal("on")
                    .Describe("show hidden module category")
                    .Executes(_ => SetHiddenCategory(true)))
                .Then(CommandNode.Literal("off")
                    .Describe("hide hidden module category")
                    .Executes(_ => SetHiddenCategory(false))))
            .Then(CommandNode.Literal("resetmoduleslayout")
                .Describe("reset category window positions, fold states, and scrolls")
                .Executes(_ => ResetModulesLayout()));
    }

    private static string DisableAllModules()
    {
        var modules = ModuleManager.GetModulesSnapshot();
        int disabledCount = 0;

        for (int i = 0; i < modules.Length; i++)
        {
            var mod = modules[i];
            if (mod == null || !mod.Active) continue;

            try
            {
                mod.Toggle();
                if (!mod.Active) disabledCount++;
            }
            catch (System.Exception ex)
            {
                ConsoleCommandRegistry.EmitWarning($"Failed to disable '{mod.Name}': {ex.Message}");
            }
        }

        return disabledCount == 0
            ? "no active modules to disable."
            : $"disabled {disabledCount} module(s).";
    }

    private static string ResetAllModules()
    {
        ModuleManager.ResetToDefault();
        return "all modules reset to defaults.";
    }

    private static string ResetAllBinds()
    {
        var modules = ModuleManager.GetModulesSnapshot();
        int resetCount = 0;

        for (int i = 0; i < modules.Length; i++)
        {
            var mod = modules[i];
            if (mod?.KeyBind == null) continue;

            mod.KeyBind.Reset();
            resetCount++;
        }

        return $"reset keybinds to defaults for {resetCount} module(s).";
    }

    private static string SetAutoSave(bool enabled)
    {
        SaveLoad.AutoSaveEnabled = enabled;
        return $"autosave -> {(enabled ? "on" : "off")}";
    }

    private static string SetConsoleWindow(bool enabled)
    {
        ConsoleWindow.SetOpen(enabled);
        return $"console window -> {(enabled ? "on" : "off")}";
    }

    private static string SetConsoleHideOnMenu(bool enabled)
    {
        ConsoleWindow.HideOnMenu = enabled;
        return $"console hide on menu -> {(enabled ? "on" : "off")}";
    }

    private static string SetHiddenCategory(bool enabled)
    {
        if (PreferenceManager.ShowHiddenModulesEntry == null)
            return "hidden category preference is not initialized.";

        ClientConfig.ShowHiddenModules = enabled;
        return $"hidden category -> {(enabled ? "on" : "off")}";
    }

    private static string ResetModulesLayout()
    {
        CategoryWindowDrawer.InitializeLayout();
        return "modules layout reset to defaults.";
    }
}
