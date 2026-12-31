using System;
using System.Collections.Generic;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using UnityEngine;
using SettingEntityType = Magnetar_Client.UI.Setting.EntityType;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Api.CustomEntities;

/// <summary>
/// Centralized registry of runtime-registered modded entities (Plants, Zombies, Bullets) and
/// fusion recipes discovered from optional external modding libraries via reflection.
/// </summary>
public static class CustomEntityRegistry
{
    private static readonly List<ICustomEntityProvider> _providers = new();
    private static readonly Dictionary<SettingEntityType, Dictionary<int, CustomEntityEntry>> _entities = new()
    {
        [SettingEntityType.Plant] = new Dictionary<int, CustomEntityEntry>(),
        [SettingEntityType.Zombie] = new Dictionary<int, CustomEntityEntry>(),
        [SettingEntityType.Bullet] = new Dictionary<int, CustomEntityEntry>()
    };
    private static readonly List<CustomFusionEntry> _fusions = new();
    private static readonly HashSet<(int, int, int)> _fusionKeys = new();

    /// <summary>
    /// Incremented whenever new custom entities or fusions are discovered during <see cref="SyncAll"/>.
    /// </summary>
    public static int Version { get; private set; }

    /// <summary>
    /// Invoked whenever <see cref="SyncAll"/> discovers new custom entities or fusion recipes.
    /// </summary>
    public static event Action OnEntitiesUpdated;

    public static IReadOnlyList<CustomFusionEntry> CustomFusions => _fusions;

    static CustomEntityRegistry()
    {
        // Covers CustomizeLib.BepInEx and YueDongCore.BepInEx (which registers through CustomizeLib.CustomCore).
        RegisterProvider(new CustomCoreReflectionProvider(
            "CustomizeLib",
            a =>
            {
                string n = a.GetName().Name ?? string.Empty;
                return n == "PVZCustomization" || n.IndexOf("CustomizeLib", StringComparison.OrdinalIgnoreCase) >= 0;
            },
            "CustomizeLib.BepInEx.CustomCore"));

        // Covers MengxiLib.BepInEx and SubspeciesEntry.BepInEx (which registers through MengxiLib.CustomCore).
        RegisterProvider(new CustomCoreReflectionProvider(
            "MengxiLib",
            a =>
            {
                string n = a.GetName().Name ?? string.Empty;
                return n.IndexOf("MengxiLib", StringComparison.OrdinalIgnoreCase) >= 0;
            },
            "MengxiLib.BepInEx.CustomCore"));

        // Covers ChairLib (both ChairLib.MelonLoader and ChairLib.BepInEx).
        RegisterProvider(new ChairLibProvider());

        // Fallback scan of native game dictionaries to catch any custom entities registered directly.
        RegisterProvider(new NativeGameTableProvider());
    }

    public static void RegisterProvider(ICustomEntityProvider provider)
    {
        if (provider == null) return;
        _providers.Add(provider);
    }

    /// <summary>
    /// Queries all registered providers and merges newly discovered custom entities and fusions.
    /// </summary>
    public static void SyncAll()
    {
        bool changed = false;

        for (int i = 0; i < _providers.Count; i++)
        {
            var provider = _providers[i];
            var collector = new CustomEntityCollector(
                provider.ProviderName,
                entry =>
                {
                    if (!_entities.TryGetValue(entry.Kind, out var map)) return;
                    if (!map.TryGetValue(entry.Id, out var existing))
                    {
                        map[entry.Id] = entry;
                        changed = true;
                    }
                    else if (IsPlaceholderName(existing.Name) && !IsPlaceholderName(entry.Name))
                    {
                        map[entry.Id] = entry;
                        changed = true;
                    }
                },
                fusion =>
                {
                    if (_fusionKeys.Add((fusion.ResultId, fusion.IngredientA, fusion.IngredientB)))
                    {
                        _fusions.Add(fusion);
                        changed = true;
                    }
                });

            try
            {
                provider.Collect(collector);
            }
            catch (Exception ex)
            {
                Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Provider '{provider.ProviderName}' failed: {ex.Message}");
            }
        }

        if (changed)
        {
            Version++;
            Magnetar_Logger.DebugLogger.Msg(
                $"[CustomEntityRegistry] Synced {Count(SettingEntityType.Plant)} custom plants, " +
                $"{Count(SettingEntityType.Zombie)} custom zombies, {Count(SettingEntityType.Bullet)} custom bullets, " +
                $"{_fusions.Count} custom fusions.");
            OnEntitiesUpdated?.Invoke();
        }
    }

    public static int Count(SettingEntityType kind) =>
        _entities.TryGetValue(kind, out var map) ? map.Count : 0;

    public static IEnumerable<CustomEntityEntry> GetEntries(SettingEntityType kind) =>
        _entities.TryGetValue(kind, out var map) ? map.Values : Array.Empty<CustomEntityEntry>();

    public static bool TryGetEntry(SettingEntityType kind, int id, out CustomEntityEntry entry)
    {
        if (_entities.TryGetValue(kind, out var map))
            return map.TryGetValue(id, out entry);

        entry = null;
        return false;
    }

    public static bool TryGetTexture(SettingEntityType kind, int id, out Texture2D texture)
    {
        texture = null;
        if (!TryGetEntry(kind, id, out var entry) || entry.TextureFactory == null)
            return false;

        texture = entry.TextureFactory();
        return texture != null;
    }

    /// <summary>
    /// Merges discovered custom entity names into <paramref name="target"/> without overwriting
    /// existing non-placeholder entries.
    /// </summary>
    public static void MergeNames(SettingEntityType kind, Dictionary<int, string> target, bool appendId = false)
    {
        if (target == null || !_entities.TryGetValue(kind, out var map) || map.Count == 0)
            return;

        foreach (var kvp in map)
        {
            string formatted = appendId ? $"{kvp.Value.Name} ({kvp.Key})" : kvp.Value.Name;
            if (!target.ContainsKey(kvp.Key) || string.IsNullOrWhiteSpace(target[kvp.Key]))
            {
                target[kvp.Key] = formatted;
            }
        }
    }

    public static SettingEntityType? MapEnumType(Type enumType)
    {
        if (enumType == typeof(PlantType)) return SettingEntityType.Plant;
        if (enumType == typeof(ZombieType)) return SettingEntityType.Zombie;
        if (enumType == typeof(BulletType)) return SettingEntityType.Bullet;
        return null;
    }

    private static bool IsPlaceholderName(string name) =>
        string.IsNullOrWhiteSpace(name) || name.StartsWith("Custom ", StringComparison.Ordinal);
}
