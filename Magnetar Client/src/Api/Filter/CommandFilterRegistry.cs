using System;
using System.Collections.Generic;
using System.Text;

namespace Magnetar_Client.Api;

/// <summary>
/// String-keyed rule registry for hiding and/or blocking console commands and sub-commands
/// across client modes (such as Parallel Universe) and addons.
/// Reuses <see cref="FilterRegistryBase{TItem}"/> and shares active rule states with
/// <see cref="ModuleFilterRegistry"/> via <see cref="FilterRuleState"/>.
/// </summary>
public static class CommandFilterRegistry
{
    public const string VanillaRuleId = FilterRuleState.VanillaRuleId;
    public const string ParallelUniverseRuleId = FilterRuleState.ParallelUniverseRuleId;

    private static readonly FilterRegistryBase<CommandNode> _store =
        new(typeSelector: node => node?.OwnerCommandType);

    /// <summary>
    /// Combined version bumped whenever command rule membership or global active rule state changes.
    /// </summary>
    public static int FilterVersion => _store.FilterVersion;

    static CommandFilterRegistry()
    {
        _store.RegisterRule(
            ParallelUniverseRuleId,
            RuleFilterMode.AllowList,
            RuleFilterEffect.HideAndDisable);
    }

    /// <summary>
    /// Registers a command filter rule by ID, or returns the existing rule if already registered.
    /// </summary>
    public static FilterRule<CommandNode> RegisterRule(
        string id,
        RuleFilterMode mode = RuleFilterMode.AllowList,
        RuleFilterEffect effect = RuleFilterEffect.HideAndDisable)
    {
        return _store.RegisterRule(id, mode, effect);
    }

    public static bool TryGetRule(string id, out FilterRule<CommandNode> rule) => _store.TryGetRule(id, out rule);

    public static bool IsRuleActive(string id) => FilterRuleState.IsActive(id);

    /// <summary>
    /// Activates or deactivates a rule across the shared <see cref="FilterRuleState"/>.
    /// </summary>
    public static void SetRuleActive(string ruleId, bool active) => _store.SetRuleActive(ruleId, active);

    /// <summary>
    /// Marks a specific <see cref="CommandNode"/> as allowed under the given rule.
    /// </summary>
    public static void Allow(string ruleId, CommandNode node) => _store.Allow(ruleId, node);

    /// <summary>
    /// Marks an <see cref="IConsoleCommand"/> type as allowed under the given rule.
    /// </summary>
    public static void Allow<T>(string ruleId) where T : IConsoleCommand => _store.AllowType(ruleId, typeof(T));

    /// <summary>
    /// Marks a canonical command path (e.g. prefix '.', path "m" or "board sun") as allowed under the given rule.
    /// </summary>
    public static void AllowPath(string ruleId, char prefix, string commandPath)
    {
        string normalized = NormalizePath(prefix, commandPath);
        if (!string.IsNullOrEmpty(normalized))
            _store.AllowKey(ruleId, normalized);
    }

    /// <summary>
    /// Marks a specific <see cref="CommandNode"/> as blocked under the given rule.
    /// Overrides ancestor allowlist inheritance when applied to a child node.
    /// </summary>
    public static void Block(string ruleId, CommandNode node) => _store.Block(ruleId, node);

    /// <summary>
    /// Marks an <see cref="IConsoleCommand"/> type as blocked under the given rule.
    /// </summary>
    public static void Block<T>(string ruleId) where T : IConsoleCommand => _store.BlockType(ruleId, typeof(T));

    /// <summary>
    /// Marks a canonical command path (e.g. prefix '/', path "board" or "client-config resetallbinds") as blocked under the given rule.
    /// </summary>
    public static void BlockPath(string ruleId, char prefix, string commandPath)
    {
        string normalized = NormalizePath(prefix, commandPath);
        if (!string.IsNullOrEmpty(normalized))
            _store.BlockKey(ruleId, normalized);
    }

    /// <summary>
    /// Returns true if the command node path should appear in autocomplete suggestions.
    /// </summary>
    public static bool IsVisible(IReadOnlyList<CommandNode> nodeChain, char prefix)
        => EvaluateChain(nodeChain, prefix, requireDisableEffect: false);

    /// <summary>
    /// Returns true if the command node path is allowed to execute under all active rules.
    /// </summary>
    public static bool IsAllowed(IReadOnlyList<CommandNode> nodeChain, char prefix)
        => EvaluateChain(nodeChain, prefix, requireDisableEffect: true);

    /// <summary>
    /// Evaluates a single root or standalone node with its canonical path key.
    /// </summary>
    public static bool IsVisible(CommandNode node, char prefix, string commandPath = null)
        => _store.IsVisible(node, NormalizePath(prefix, commandPath ?? node?.Name));

    /// <summary>
    /// Evaluates execution permission for a single root or standalone node with its canonical path key.
    /// </summary>
    public static bool IsAllowed(CommandNode node, char prefix, string commandPath = null)
        => _store.IsAllowed(node, NormalizePath(prefix, commandPath ?? node?.Name));

    private static bool EvaluateChain(IReadOnlyList<CommandNode> chain, char prefix, bool requireDisableEffect)
    {
        if (chain == null || chain.Count == 0) return false;

        // Build canonical paths once per node in the chain (e.g. "/board", "/board sun").
        string[] paths = new string[chain.Count];
        var sb = new StringBuilder();
        sb.Append(prefix);
        for (int i = 0; i < chain.Count; i++)
        {
            CommandNode node = chain[i];
            if (node == null) return false;
            if (i > 0) sb.Append(' ');
            sb.Append(node.Name);
            paths[i] = sb.ToString();
        }

        foreach (var rule in _store.Rules)
        {
            if (!rule.Active) continue;
            if (requireDisableEffect && rule.Effect != RuleFilterEffect.HideAndDisable) continue;

            bool matchedOnChain = false;
            for (int i = 0; i < chain.Count; i++)
            {
                CommandNode node = chain[i];
                string path = paths[i];

                if (rule.IsExplicitlyBlocked(node, path))
                    return false;

                if (rule.Matches(node, path))
                    matchedOnChain = true;
            }

            if (rule.Mode == RuleFilterMode.AllowList && !matchedOnChain)
                return false;

            if (rule.Mode == RuleFilterMode.BlockList && matchedOnChain)
                return false;
        }

        return true;
    }

    internal static string NormalizePath(char prefix, string commandPath)
    {
        if (string.IsNullOrWhiteSpace(commandPath)) return "";

        string trimmed = commandPath.Trim();
        if (trimmed.Length > 0 && trimmed[0] == prefix)
        {
            trimmed = trimmed.Substring(1).Trim();
        }

        if (trimmed.Length == 0) return "";
        string[] parts = trimmed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        return prefix + string.Join(" ", parts);
    }
}
