using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Magnetar_Client.Api;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Utils;
using UnityEngine;

namespace Magnetar_Client.ConsoleCommands.Client;

/// <summary>
/// Manages client profiles and saving using ".client-profile".
/// Format:
/// - .client-profile save [delay=0] [force=true]
/// - .client-profile switch {name}
/// - .client-profile create {name}
/// </summary>
public sealed class ClientProfileCommand : IConsoleCommand
{
    public char Prefix => '.';

    public CommandNode Build()
    {
        return CommandNode.Literal("client-profile")
            .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
            .Describe(() => $"current: {ProfileManager.CurrentProfile}")
            .Then(CommandNode.Literal("save")
                .Describe("save current profile")
                .Executes(_ => SaveProfile(0f, true))
                .Then(CommandNode.Arg<float>("delay", validator: RequireNonNegativeDelay)
                    .Describe("delay in seconds (default: 0)")
                    .Executes(ctx => SaveProfile(ctx.Get<float>("delay"), true))
                    .Then(CommandNode.Arg<bool>("force")
                        .Describe("ignore autosave toggle & cooldown (default: true)")
                        .Executes(ctx => SaveProfile(ctx.Get<float>("delay"), ctx.Get<bool>("force"))))))
            .Then(CommandNode.Literal("switch")
                .Describe("switch to an existing profile")
                .Then(CommandNode.Arg<string>("name")
                    .Suggest(GetProfileSuggestions)
                    .Executes(ctx => SwitchProfile(ctx.Get<string>("name")))))
            .Then(CommandNode.Literal("create")
                .Describe("create and switch to a new profile")
                .Then(CommandNode.Arg<string>("name")
                    .Executes(ctx => CreateProfile(ctx.Get<string>("name")))));
    }

    private static string RequireNonNegativeDelay(float delay)
    {
        return delay < 0f ? "delay must be non-negative." : null;
    }

    private static string SaveProfile(float delay, bool force)
    {
        if (delay <= 0f)
        {
            return ExecuteSaveNow(force);
        }

        CoroutineManager.Start(DelayedSave(delay, force));
        return $"scheduled profile save in {delay:0.##}s (force={force}).";
    }

    private static IEnumerator DelayedSave(float delay, bool force)
    {
        float elapsed = 0f;
        while (elapsed < delay)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        string msg = ExecuteSaveNow(force);
        ConsoleCommandRegistry.EmitOutput(msg);
    }

    private static string ExecuteSaveNow(bool force)
    {
        if (!force && !SaveLoad.AutoSaveEnabled)
            return "autosave is disabled; use force=true to save anyway.";

        SaveLoad.Save(force);
        return force
            ? $"saved profile '{ProfileManager.CurrentProfile}'."
            : $"save requested for '{ProfileManager.CurrentProfile}' (respects cooldown).";
    }

    private static string SwitchProfile(string rawName)
    {
        string name = rawName?.Trim() ?? "";
        if (string.IsNullOrEmpty(name))
            return "profile name cannot be empty.";

        ProfileManager.RefreshProfiles();
        string matched = ProfileManager.Profiles
            .FirstOrDefault(p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));

        if (matched == null)
            return $"unknown profile '{name}'. use '.client-profile create {name}' to create it.";

        if (string.Equals(matched, ProfileManager.CurrentProfile, StringComparison.OrdinalIgnoreCase))
            return $"already on profile '{ProfileManager.CurrentProfile}'.";

        ProfileManager.SwitchProfile(matched);
        return $"switched profile -> '{ProfileManager.CurrentProfile}'.";
    }

    private static string CreateProfile(string rawName)
    {
        string name = rawName?.Trim() ?? "";
        if (string.IsNullOrEmpty(name))
            return "profile name cannot be empty.";

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return $"invalid profile name '{name}'.";

        ProfileManager.RefreshProfiles();
        if (!ProfileManager.CreateProfile(name))
            return $"profile '{name}' already exists.";

        return $"created and switched to profile '{ProfileManager.CurrentProfile}'.";
    }

    private static IEnumerable<ConsoleSuggestion> GetProfileSuggestions(ConsoleCommandContext context)
    {
        ProfileManager.RefreshProfiles();

        foreach (string profile in ProfileManager.Profiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            bool isCurrent = string.Equals(profile, ProfileManager.CurrentProfile, StringComparison.OrdinalIgnoreCase);
            string insertArg = profile.IndexOf(' ') >= 0 ? $"\"{profile}\"" : profile;
            yield return new ConsoleSuggestion
            {
                InsertText = $"{context.BasePath} {insertArg}",
                DisplayText = profile,
                Description = isCurrent ? "current" : ""
            };
        }
    }
}
