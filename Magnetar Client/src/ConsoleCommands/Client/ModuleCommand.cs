using System;
using System.Collections.Generic;
using System.Linq;
using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.Modules;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Enables, disables, toggles, resets, and configures module settings using ".m".
/// Format:
///   .m {module} on|off|toggle|resetall
///   .m {module} resetsetting {setting} [{section#} {child}]
///   .m {module} {setting} [value]
///   .m {module} {multiselect} add|remove|clear [key|name]
///   .m {module} {section} {section#} {setting} [value]
/// </summary>
public sealed class ModuleCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("m")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe("set module state or configure settings")
            .Then(CommandNode.Arg<string>("module")
                .Suggest(GetModuleSuggestions)
                .Then(CommandNode.Literal("on")
                    .Describe("enable module")
                    .Executes(ctx => SetModuleState(ctx.Get<string>("module"), "on")))
                .Then(CommandNode.Literal("off")
                    .Describe("disable module")
                    .Executes(ctx => SetModuleState(ctx.Get<string>("module"), "off")))
                .Then(CommandNode.Literal("toggle")
                    .Describe("toggle module")
                    .Executes(ctx => SetModuleState(ctx.Get<string>("module"), "toggle")))
                .Then(CommandNode.Literal("resetall")
                    .Describe("reset module and settings to defaults")
                    .Executes(ctx => ResetSingleModule(ctx.Get<string>("module"))))
                .Then(CommandNode.Literal("resetsetting")
                    .Describe("reset a single setting to default")
                    .SuggestTail((ctx, remaining) =>
                    {
                        Module target = FindModule(ctx.Get<string>("module"));
                        return target != null && ModuleFilterRegistry.IsAllowed(target)
                            ? ModuleSettingCommandHelper.GetResetSuggestions(ctx, target, remaining)
                            : Enumerable.Empty<ConsoleSuggestion>();
                    })
                    .ExecutesTail((ctx, remaining) => ResetSingleSetting(ctx.Get<string>("module"), remaining)))
                .SuggestTail((ctx, remaining) =>
                {
                    Module target = FindModule(ctx.Get<string>("module"));
                    return target != null && ModuleFilterRegistry.IsAllowed(target)
                        ? ModuleSettingCommandHelper.GetTailSuggestions(ctx, target, remaining)
                        : Enumerable.Empty<ConsoleSuggestion>();
                })
                .ExecutesTail((ctx, remaining) => HandleSettingCommand(ctx.Get<string>("module"), remaining)));
    }

    private static string HandleSettingCommand(string moduleArg, string[] remaining)
    {
        Module target = FindModule(moduleArg);
        if (target == null)
            return $"unknown module: {moduleArg}";

        if (!ModuleFilterRegistry.IsAllowed(target))
            return $"module not available in current mode: {ModuleSettingCommandHelper.ToSlug(target.Name)}";

        return ModuleSettingCommandHelper.HandleSettingTail(target, remaining);
    }

    private static string ResetSingleSetting(string moduleArg, string[] remaining)
    {
        Module target = FindModule(moduleArg);
        if (target == null)
            return $"unknown module: {moduleArg}";

        if (!ModuleFilterRegistry.IsAllowed(target))
            return $"module not available in current mode: {ModuleSettingCommandHelper.ToSlug(target.Name)}";

        return ModuleSettingCommandHelper.HandleResetSetting(target, remaining);
    }

    private static string SetModuleState(string moduleArg, string action)
    {
        Module target = FindModule(moduleArg);
        if (target == null)
            return $"unknown module: {moduleArg}";

        if (!ModuleFilterRegistry.IsAllowed(target))
            return $"module not available in current mode: {ModuleSettingCommandHelper.ToSlug(target.Name)}";

        switch (action)
        {
            case "on":
                if (!target.Active) target.Toggle();
                return $"{ModuleSettingCommandHelper.ToSlug(target.Name)} -> on";

            case "off":
                if (target.Active) target.Toggle();
                return $"{ModuleSettingCommandHelper.ToSlug(target.Name)} -> off";

            case "toggle":
                target.Toggle();
                return $"{ModuleSettingCommandHelper.ToSlug(target.Name)} -> {(target.Active ? "on" : "off")}";

            default:
                return $"invalid action '{action}'.";
        }
    }

    private static string ResetSingleModule(string moduleArg)
    {
        Module target = FindModule(moduleArg);
        if (target == null)
            return $"unknown module: {moduleArg}";

        ModuleManager.ResetModule(target);
        return $"{ModuleSettingCommandHelper.ToSlug(target.Name)} -> reset to defaults";
    }

    private static IEnumerable<ConsoleSuggestion> GetModuleSuggestions(ConsoleCommandContext context)
    {
        var modules = ModuleManager.GetModulesSnapshot()
            .Where(m => m != null && !string.IsNullOrEmpty(m.Name) && ModuleFilterRegistry.IsVisible(m))
            .OrderBy(m => ModuleSettingCommandHelper.ToSlug(m.Name), StringComparer.Ordinal);

        foreach (var mod in modules)
        {
            string slug = ModuleSettingCommandHelper.ToSlug(mod.Name);
            yield return new ConsoleSuggestion
            {
                InsertText = $"{context.BasePath} {slug}",
                DisplayText = slug,
                Description = mod.Active ? "on" : "off"
            };
        }
    }

    private static Module FindModule(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;

        string normalizedInput = input.Trim().ToLowerInvariant();
        string compactInput = normalizedInput.Replace("_", "").Replace(" ", "");

        var modules = ModuleManager.GetModulesSnapshot();
        for (int i = 0; i < modules.Length; i++)
        {
            Module mod = modules[i];
            if (mod == null || string.IsNullOrEmpty(mod.Name)) continue;

            string nameLower = mod.Name.Trim().ToLowerInvariant();
            if (nameLower == normalizedInput ||
                ModuleSettingCommandHelper.ToSlug(nameLower) == normalizedInput ||
                nameLower.Replace(" ", "") == compactInput)
            {
                return mod;
            }
        }

        return null;
    }
}
