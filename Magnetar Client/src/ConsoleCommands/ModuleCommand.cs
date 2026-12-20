using System;
using System.Collections.Generic;
using System.Linq;
using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Modules;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.ConsoleCommands;

/// <summary>
/// Enables, disables, or toggles modules using ".module" or ".m".
/// Format: .m [module_name] on/off/toggle
/// </summary>
public sealed class ModuleCommand : IConsoleCommand
{
    public char Prefix => '.';
    public string Name => "module";
    public string[] Aliases => new[] { "m" };
    public string Description => "set module state";
    public string Usage => ".m [module_name] on/off/toggle";

    private static readonly (string Action, string Description)[] Actions =
    {
        ("on", "enable module"),
        ("off", "disable module"),
        ("toggle", "toggle module")
    };

    public void Execute(ConsoleCommandContext context)
    {
        if (context.Args.Length < 2)
        {
            DebugLogger.Warning($"[Console] usage: {Usage}");
            return;
        }

        string moduleArg = context.Args[0];
        string action = context.Args[1].Trim().ToLowerInvariant();

        Module target = FindModule(moduleArg);
        if (target == null)
        {
            DebugLogger.Warning($"[Console] unknown module: {moduleArg}");
            return;
        }

        if (!ModuleFilterRegistry.IsAllowed(target))
        {
            DebugLogger.Warning($"[Console] module not available in current mode: {ToSlug(target.Name)}");
            return;
        }

        switch (action)
        {
            case "on":
                if (!target.Active) target.Toggle();
                DebugLogger.Msg($"[Console] {ToSlug(target.Name)} -> on");
                break;

            case "off":
                if (target.Active) target.Toggle();
                DebugLogger.Msg($"[Console] {ToSlug(target.Name)} -> off");
                break;

            case "toggle":
                target.Toggle();
                DebugLogger.Msg($"[Console] {ToSlug(target.Name)} -> {(target.Active ? "on" : "off")}");
                break;

            default:
                DebugLogger.Warning($"[Console] invalid action '{action}'. usage: {Usage}");
                break;
        }
    }

    public IEnumerable<ConsoleSuggestion> GetCompletions(ConsoleCommandContext context)
    {
        string cmd = $"{context.Prefix}{context.CommandName.ToLowerInvariant()}";

        if (context.ActiveArgIndex == 0)
        {
            var modules = ModuleManager.GetModulesSnapshot()
                .Where(m => m != null && !string.IsNullOrEmpty(m.Name) && ModuleFilterRegistry.IsVisible(m))
                .OrderBy(m => ToSlug(m.Name), StringComparer.Ordinal);

            foreach (var mod in modules)
            {
                string slug = ToSlug(mod.Name);
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{cmd} {slug}",
                    DisplayText = slug,
                    Description = mod.Active ? "on" : "off"
                };
            }
            yield break;
        }

        if (context.ActiveArgIndex == 1 && context.Args.Length >= 1)
        {
            string moduleArg = context.Args[0].ToLowerInvariant();
            for (int i = 0; i < Actions.Length; i++)
            {
                yield return new ConsoleSuggestion
                {
                    InsertText = $"{cmd} {moduleArg} {Actions[i].Action}",
                    DisplayText = Actions[i].Action,
                    Description = Actions[i].Description
                };
            }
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
            if (nameLower == normalizedInput || ToSlug(nameLower) == normalizedInput || nameLower.Replace(" ", "") == compactInput)
            {
                return mod;
            }
        }

        return null;
    }

    private static string ToSlug(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "";
        return string.Join("_", name.Trim().ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
    }
}
