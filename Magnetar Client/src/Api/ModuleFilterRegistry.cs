using Magnetar_Client.Core;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.Modules;
using System;
using System.Collections.Generic;

namespace Magnetar_Client.Api;

/// <summary>
/// Determines whether a filter rule acts as an allowlist or a blocklist.
/// </summary>
public enum ModuleFilterMode
{
    /// <summary>Only registered modules are allowed/visible when the rule is active.</summary>
    AllowList,

    /// <summary>Registered modules are hidden/blocked when the rule is active.</summary>
    BlockList
}

/// <summary>
/// Determines what happens to affected modules when a filter rule is active.
/// </summary>
public enum ModuleFilterEffect
{
    /// <summary>Hides affected modules from the UI without disabling them.</summary>
    HideOnly,

    /// <summary>Hides affected modules from the UI, blocks toggling/hotkeys, and disables active ones until the rule is deactivated.</summary>
    HideAndDisable
}

/// <summary>
/// Represents a named module visibility/restriction rule registered in <see cref="ModuleFilterRegistry"/>.
/// </summary>
public sealed class ModuleFilterRule
{
    public string Id { get; }
    public ModuleFilterMode Mode { get; }
    public ModuleFilterEffect Effect { get; }
    public bool Active { get; internal set; }

    internal readonly HashSet<Type> Types = new();
    internal readonly HashSet<Module> Instances = new();

    internal ModuleFilterRule(string id, ModuleFilterMode mode, ModuleFilterEffect effect)
    {
        Id = id;
        Mode = mode;
        Effect = effect;
    }

    public bool Matches(Module mod)
    {
        if (mod == null) return false;
        return Instances.Contains(mod) || Types.Contains(mod.GetType());
    }
}

/// <summary>
/// String-keyed rule registry for hiding and/or suppressing modules across client modes and addons.
/// </summary>
public static class ModuleFilterRegistry
{
    public const string VanillaRuleId = "vanilla";
    public const string ParallelUniverseRuleId = "parallel_universe";

    private static readonly Dictionary<string, ModuleFilterRule> _rules = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> _suppressedModuleNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Monotonically incremented whenever a rule's active state or membership changes.
    /// </summary>
    public static int FilterVersion { get; private set; }

    /// <summary>
    /// Registers a filter rule by string ID, or returns the existing rule if already registered.
    /// </summary>
    public static ModuleFilterRule RegisterRule(
        string id,
        ModuleFilterMode mode = ModuleFilterMode.AllowList,
        ModuleFilterEffect effect = ModuleFilterEffect.HideAndDisable)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Rule ID cannot be null or empty.", nameof(id));

        string key = id.Trim();
        if (_rules.TryGetValue(key, out var existing))
            return existing;

        var rule = new ModuleFilterRule(key, mode, effect);
        _rules[key] = rule;
        return rule;
    }

    public static bool TryGetRule(string id, out ModuleFilterRule rule)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            rule = null;
            return false;
        }
        return _rules.TryGetValue(id.Trim(), out rule);
    }

    public static bool IsRuleActive(string id)
        => TryGetRule(id, out var rule) && rule.Active;

    /// <summary>
    /// Registers a module instance into an AllowList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Allow(string ruleId, Module mod)
    {
        if (mod == null) return;
        var rule = RegisterRule(ruleId, ModuleFilterMode.AllowList, ModuleFilterEffect.HideAndDisable);
        if (rule.Instances.Add(mod))
        {
            FilterVersion++;
        }
    }

    /// <summary>
    /// Registers a module type into an AllowList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Allow<T>(string ruleId) where T : Module
    {
        var rule = RegisterRule(ruleId, ModuleFilterMode.AllowList, ModuleFilterEffect.HideAndDisable);
        if (rule.Types.Add(typeof(T)))
        {
            FilterVersion++;
        }
    }

    /// <summary>
    /// Registers a module instance into a BlockList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Block(string ruleId, Module mod)
    {
        if (mod == null) return;
        var rule = RegisterRule(ruleId, ModuleFilterMode.BlockList, ModuleFilterEffect.HideAndDisable);
        if (rule.Instances.Add(mod))
        {
            FilterVersion++;
        }
    }

    /// <summary>
    /// Registers a module type into a BlockList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Block<T>(string ruleId) where T : Module
    {
        var rule = RegisterRule(ruleId, ModuleFilterMode.BlockList, ModuleFilterEffect.HideAndDisable);
        if (rule.Types.Add(typeof(T)))
        {
            FilterVersion++;
        }
    }

    /// <summary>
    /// Returns true if the module should be visible in the module list UI.
    /// </summary>
    public static bool IsVisible(Module mod) => CheckRules(mod, requireDisableEffect: false);

    /// <summary>
    /// Returns true if the module is allowed to be enabled/toggled/configured under all active rules.
    /// </summary>
    public static bool IsAllowed(Module mod) => CheckRules(mod, requireDisableEffect: true);

    private static bool CheckRules(Module mod, bool requireDisableEffect)
    {
        if (mod == null) return false;

        foreach (var rule in _rules.Values)
        {
            if (!rule.Active) continue;
            if (requireDisableEffect && rule.Effect != ModuleFilterEffect.HideAndDisable) continue;

            bool inSet = rule.Matches(mod);
            if (rule.Mode == ModuleFilterMode.AllowList && !inSet) return false;
            if (rule.Mode == ModuleFilterMode.BlockList && inSet) return false;
        }

        return true;
    }

    /// <summary>
    /// Activates or deactivates a registered rule, reconciling suppressed modules and invalidating UI caches.
    /// </summary>
    public static void SetRuleActive(string ruleId, bool active)
    {
        if (!TryGetRule(ruleId, out var rule) || rule.Active == active) return;

        rule.Active = active;
        FilterVersion++;
        ReconcileSuppressedModules();
        RefreshAllModuleSettingVisibility();
        CategoryWindowDrawer.InvalidateModuleCache();
        SettingsWindowDrawer.InvalidateTargetWidths();
    }

    /// <summary>
    /// Invokes <see cref="Module.UpdateSettingVisibility"/> on every registered module.
    /// </summary>
    public static void RefreshAllModuleSettingVisibility()
    {
        var snapshot = ModuleManager.GetModulesSnapshot();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var mod = snapshot[i];
            if (mod == null) continue;
            try { mod.UpdateSettingVisibility(); } catch { }
        }
    }

    public static bool IsSuppressed(string moduleName)
        => !string.IsNullOrEmpty(moduleName) && _suppressedModuleNames.Contains(moduleName);

    public static void MarkSuppressed(string moduleName)
    {
        if (!string.IsNullOrEmpty(moduleName))
            _suppressedModuleNames.Add(moduleName);
    }

    public static void ClearSuppressed()
        => _suppressedModuleNames.Clear();

    /// <summary>
    /// Disables newly disallowed active modules and restores previously suppressed modules
    /// once all active rules allow them again.
    /// </summary>
    public static void ReconcileSuppressedModules()
    {
        var snapshot = ModuleManager.GetModulesSnapshot();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var mod = snapshot[i];
            if (mod == null) continue;

            if (!IsAllowed(mod))
            {
                if (mod.Active)
                {
                    mod.Active = false;
                    try { mod.OnDisable(); } catch { }
                    Actions.Invoke_OnModuleDisabled(mod);
                    if (!string.IsNullOrEmpty(mod.Name))
                        _suppressedModuleNames.Add(mod.Name);
                }
            }
            else if (!string.IsNullOrEmpty(mod.Name) && _suppressedModuleNames.Remove(mod.Name) && !mod.Active)
            {
                mod.Active = true;
                try { mod.OnEnable(); } catch { }
                Actions.Invoke_OnModuleEnabled(mod);
            }
        }

        if (ModuleManager.ActiveSettingsModule != null && !IsVisible(ModuleManager.ActiveSettingsModule))
        {
            ModuleManager.CloseModuleSettings();
        }
    }
}
