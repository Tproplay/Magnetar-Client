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
/// Thin facade over <see cref="FilterRule{TItem}"/> for backwards compatibility.
/// </summary>
public sealed class ModuleFilterRule
{
    private readonly FilterRule<Module> _inner;

    public string Id => _inner.Id;
    public ModuleFilterMode Mode => (ModuleFilterMode)_inner.Mode;
    public ModuleFilterEffect Effect => (ModuleFilterEffect)_inner.Effect;
    public bool Active => _inner.Active;

    internal ModuleFilterRule(FilterRule<Module> inner)
    {
        _inner = inner;
    }

    public bool Matches(Module mod) => _inner.Matches(mod);
}

/// <summary>
/// String-keyed rule registry for hiding and/or suppressing modules across client modes and addons.
/// Backed by <see cref="FilterRegistryBase{TItem}"/> and <see cref="FilterRuleState"/>.
/// </summary>
public static class ModuleFilterRegistry
{
    public const string VanillaRuleId = FilterRuleState.VanillaRuleId;
    public const string ParallelUniverseRuleId = FilterRuleState.ParallelUniverseRuleId;

    private static readonly FilterRegistryBase<Module> _store = new();
    private static readonly Dictionary<string, ModuleFilterRule> _ruleFacades = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> _suppressedModuleNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Monotonically incremented whenever a rule's active state or membership changes.
    /// </summary>
    public static int FilterVersion => _store.FilterVersion;

    static ModuleFilterRegistry()
    {
        FilterRuleState.OnRuleActiveChanged += (ruleId, isActive) =>
        {
            if (!_store.TryGetRule(ruleId, out _)) return;

            ReconcileSuppressedModules();
            RefreshAllModuleSettingVisibility();
            CategoryWindowDrawer.InvalidateModuleCache();
            SettingsWindowDrawer.InvalidateTargetWidths();
        };
    }

    /// <summary>
    /// Registers a filter rule by string ID, or returns the existing rule if already registered.
    /// </summary>
    public static ModuleFilterRule RegisterRule(
        string id,
        ModuleFilterMode mode = ModuleFilterMode.AllowList,
        ModuleFilterEffect effect = ModuleFilterEffect.HideAndDisable)
    {
        var inner = _store.RegisterRule(id, (RuleFilterMode)mode, (RuleFilterEffect)effect);
        if (!_ruleFacades.TryGetValue(inner.Id, out var facade))
        {
            facade = new ModuleFilterRule(inner);
            _ruleFacades[inner.Id] = facade;
        }
        return facade;
    }

    public static bool TryGetRule(string id, out ModuleFilterRule rule)
    {
        if (!_store.TryGetRule(id, out var inner))
        {
            rule = null;
            return false;
        }

        if (!_ruleFacades.TryGetValue(inner.Id, out rule))
        {
            rule = new ModuleFilterRule(inner);
            _ruleFacades[inner.Id] = rule;
        }
        return true;
    }

    public static bool IsRuleActive(string id) => FilterRuleState.IsActive(id);

    /// <summary>
    /// Registers a module instance into an AllowList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Allow(string ruleId, Module mod) => _store.Allow(ruleId, mod);

    /// <summary>
    /// Registers a module type into an AllowList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Allow<T>(string ruleId) where T : Module => _store.AllowType(ruleId, typeof(T));

    /// <summary>
    /// Registers a module instance into a BlockList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Block(string ruleId, Module mod) => _store.Block(ruleId, mod);

    /// <summary>
    /// Registers a module type into a BlockList rule (auto-creating the rule if not yet registered).
    /// </summary>
    public static void Block<T>(string ruleId) where T : Module => _store.BlockType(ruleId, typeof(T));

    /// <summary>
    /// Returns true if the module should be visible in the module list UI.
    /// </summary>
    public static bool IsVisible(Module mod) => _store.IsVisible(mod);

    /// <summary>
    /// Returns true if the module is allowed to be enabled/toggled/configured under all active rules.
    /// </summary>
    public static bool IsAllowed(Module mod) => _store.IsAllowed(mod);

    /// <summary>
    /// Activates or deactivates a registered rule, reconciling suppressed modules and invalidating UI caches.
    /// </summary>
    public static void SetRuleActive(string ruleId, bool active) => _store.SetRuleActive(ruleId, active);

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
