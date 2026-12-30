using System;
using System.Collections.Generic;

namespace Magnetar_Client.Api;

/// <summary>
/// Determines whether a filter rule acts as an allowlist or a blocklist.
/// </summary>
public enum RuleFilterMode
{
    /// <summary>Only registered items are allowed/visible when the rule is active.</summary>
    AllowList,

    /// <summary>Registered items are hidden/blocked when the rule is active.</summary>
    BlockList
}

/// <summary>
/// Determines what happens to affected items when a filter rule is active.
/// </summary>
public enum RuleFilterEffect
{
    /// <summary>Hides affected items from UI/autocomplete without disabling or blocking execution.</summary>
    HideOnly,

    /// <summary>Hides affected items and disables/blocks them until the rule is deactivated.</summary>
    HideAndDisable
}

/// <summary>
/// Shared global active-state store for mode/filter rule IDs (e.g. "vanilla", "parallel_universe")
/// used across modules, commands, and future systems such as Code scripts.
/// Keeps every filter registry synchronized from a single source of truth.
/// </summary>
public static class FilterRuleState
{
    public const string VanillaRuleId = "vanilla";
    public const string ParallelUniverseRuleId = "parallel_universe";

    private static readonly HashSet<string> _activeRules = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Monotonically incremented whenever any rule transitions active/inactive.
    /// </summary>
    public static int Version { get; private set; }

    /// <summary>
    /// Raised after a rule's active state changes. Arguments: (ruleId, isActive).
    /// </summary>
    public static event Action<string, bool> OnRuleActiveChanged;

    /// <summary>
    /// Returns true if the given rule ID is currently active.
    /// </summary>
    public static bool IsActive(string ruleId)
    {
        return !string.IsNullOrWhiteSpace(ruleId) && _activeRules.Contains(ruleId.Trim());
    }

    /// <summary>
    /// Sets a rule ID's active state. Returns true if the state changed.
    /// </summary>
    public static bool SetActive(string ruleId, bool active)
    {
        if (string.IsNullOrWhiteSpace(ruleId)) return false;

        string key = ruleId.Trim();
        bool changed = active ? _activeRules.Add(key) : _activeRules.Remove(key);
        if (!changed) return false;

        Version++;
        OnRuleActiveChanged?.Invoke(key, active);
        return true;
    }
}

/// <summary>
/// Represents a named membership rule managed by a <see cref="FilterRegistryBase{TItem}"/>.
/// Active state is always read from <see cref="FilterRuleState"/>.
/// </summary>
/// <typeparam name="TItem">The filtered domain item type (e.g. Module, CommandNode, Code item).</typeparam>
public sealed class FilterRule<TItem> where TItem : class
{
    private readonly Func<TItem, Type> _typeSelector;

    public string Id { get; }
    public RuleFilterMode Mode { get; }
    public RuleFilterEffect Effect { get; }
    public bool Active => FilterRuleState.IsActive(Id);

    internal readonly HashSet<Type> Types = new();
    internal readonly HashSet<TItem> Instances = new();
    internal readonly HashSet<string> Keys = new(StringComparer.OrdinalIgnoreCase);

    internal readonly HashSet<Type> BlockedTypes = new();
    internal readonly HashSet<TItem> BlockedInstances = new();
    internal readonly HashSet<string> BlockedKeys = new(StringComparer.OrdinalIgnoreCase);

    internal FilterRule(string id, RuleFilterMode mode, RuleFilterEffect effect, Func<TItem, Type> typeSelector = null)
    {
        Id = id;
        Mode = mode;
        Effect = effect;
        _typeSelector = typeSelector ?? (item => item?.GetType());
    }

    /// <summary>
    /// Returns true if the item or optional key is included in this rule's membership set.
    /// </summary>
    public bool Matches(TItem item, string key = null)
    {
        if (item != null)
        {
            if (Instances.Contains(item)) return true;

            Type type = _typeSelector(item);
            if (type != null && Types.Contains(type)) return true;
        }

        return !string.IsNullOrEmpty(key) && Keys.Contains(key);
    }

    /// <summary>
    /// Returns true if the item or optional key was explicitly denied on this rule
    /// (takes precedence over <see cref="RuleFilterMode.AllowList"/> membership).
    /// </summary>
    public bool IsExplicitlyBlocked(TItem item, string key = null)
    {
        if (item != null)
        {
            if (BlockedInstances.Contains(item)) return true;

            Type type = _typeSelector(item);
            if (type != null && BlockedTypes.Contains(type)) return true;
        }

        return !string.IsNullOrEmpty(key) && BlockedKeys.Contains(key);
    }
}

/// <summary>
/// Reusable rule storage and evaluation engine for filtering any domain type
/// (modules, commands, future Code items) against shared rules in <see cref="FilterRuleState"/>.
/// </summary>
/// <typeparam name="TItem">The filtered domain item type.</typeparam>
public class FilterRegistryBase<TItem> where TItem : class
{
    private readonly Dictionary<string, FilterRule<TItem>> _rules = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<TItem, Type> _typeSelector;
    private int _localVersion;

    /// <summary>
    /// Combined version bumped on either membership changes or global <see cref="FilterRuleState"/> changes.
    /// </summary>
    public int FilterVersion => _localVersion + FilterRuleState.Version;

    /// <summary>
    /// Read-only view of registered rules.
    /// </summary>
    public IEnumerable<FilterRule<TItem>> Rules => _rules.Values;

    public FilterRegistryBase(Func<TItem, Type> typeSelector = null)
    {
        _typeSelector = typeSelector;
    }

    /// <summary>
    /// Registers a rule by ID, or returns the existing rule if already registered.
    /// </summary>
    public FilterRule<TItem> RegisterRule(
        string id,
        RuleFilterMode mode = RuleFilterMode.AllowList,
        RuleFilterEffect effect = RuleFilterEffect.HideAndDisable)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Rule ID cannot be null or empty.", nameof(id));

        string key = id.Trim();
        if (_rules.TryGetValue(key, out var existing))
            return existing;

        var rule = new FilterRule<TItem>(key, mode, effect, _typeSelector);
        _rules[key] = rule;
        _localVersion++;
        return rule;
    }

    public bool TryGetRule(string id, out FilterRule<TItem> rule)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            rule = null;
            return false;
        }
        return _rules.TryGetValue(id.Trim(), out rule);
    }

    public bool IsRuleActive(string id) => FilterRuleState.IsActive(id);

    public bool SetRuleActive(string id, bool active)
    {
        if (!TryGetRule(id, out _)) return false;
        return FilterRuleState.SetActive(id, active);
    }

    public void Allow(string ruleId, TItem item)
    {
        if (item == null) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.AllowList, RuleFilterEffect.HideAndDisable);
        bool added = rule.Instances.Add(item);
        bool unblocked = rule.BlockedInstances.Remove(item);
        if (added || unblocked) _localVersion++;
    }

    public void AllowType(string ruleId, Type type)
    {
        if (type == null) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.AllowList, RuleFilterEffect.HideAndDisable);
        bool added = rule.Types.Add(type);
        bool unblocked = rule.BlockedTypes.Remove(type);
        if (added || unblocked) _localVersion++;
    }

    public void AllowKey(string ruleId, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.AllowList, RuleFilterEffect.HideAndDisable);
        bool added = rule.Keys.Add(key);
        bool unblocked = rule.BlockedKeys.Remove(key);
        if (added || unblocked) _localVersion++;
    }

    public void Block(string ruleId, TItem item)
    {
        if (item == null) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.BlockList, RuleFilterEffect.HideAndDisable);
        bool changed = rule.Mode == RuleFilterMode.AllowList
            ? rule.BlockedInstances.Add(item)
            : rule.Instances.Add(item);
        if (changed) _localVersion++;
    }

    public void BlockType(string ruleId, Type type)
    {
        if (type == null) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.BlockList, RuleFilterEffect.HideAndDisable);
        bool changed = rule.Mode == RuleFilterMode.AllowList
            ? rule.BlockedTypes.Add(type)
            : rule.Types.Add(type);
        if (changed) _localVersion++;
    }

    public void BlockKey(string ruleId, string key)
    {
        if (string.IsNullOrWhiteSpace(key)) return;
        var rule = RegisterRule(ruleId, RuleFilterMode.BlockList, RuleFilterEffect.HideAndDisable);
        bool changed = rule.Mode == RuleFilterMode.AllowList
            ? rule.BlockedKeys.Add(key)
            : rule.Keys.Add(key);
        if (changed) _localVersion++;
    }

    public bool IsVisible(TItem item, string key = null) => CheckRules(item, key, requireDisableEffect: false);

    public bool IsAllowed(TItem item, string key = null) => CheckRules(item, key, requireDisableEffect: true);

    protected virtual bool CheckRules(TItem item, string key, bool requireDisableEffect)
    {
        if (item == null && string.IsNullOrEmpty(key)) return false;

        foreach (var rule in _rules.Values)
        {
            if (!rule.Active) continue;
            if (requireDisableEffect && rule.Effect != RuleFilterEffect.HideAndDisable) continue;

            if (rule.IsExplicitlyBlocked(item, key)) return false;

            bool inSet = rule.Matches(item, key);
            if (rule.Mode == RuleFilterMode.AllowList && !inSet) return false;
            if (rule.Mode == RuleFilterMode.BlockList && inSet) return false;
        }

        return true;
    }
}
