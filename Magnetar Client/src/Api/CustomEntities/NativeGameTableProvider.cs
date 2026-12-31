using System;
using System.Collections.Generic;
using Magnetar_Client.Utils;
using UnityEngine;
using SettingEntityType = Magnetar_Client.UI.Setting.EntityType;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Api.CustomEntities;

/// <summary>
/// Discovers custom modded Plants, Zombies, and Bullets directly from the game's native
/// <see cref="ResourcesManager"/> and <see cref="PlantDataManager"/> dictionaries.
/// Catches mods that register straight into game tables without going through CustomizeLib/MengxiLib.
/// </summary>
public sealed class NativeGameTableProvider : ICustomEntityProvider
{
    public string ProviderName => "NativeGameTables";

    public void Collect(CustomEntityCollector collector)
    {
        CollectPlants(collector);
        CollectZombies(collector);
        CollectBullets(collector);
    }

    private static void CollectPlants(CustomEntityCollector collector)
    {
        var seen = new HashSet<int>();

        // 1. PlantDataManager.PlantData_Default (cross-reference plantPreviews for display name if available)
        var previews = GameAPP.resourcesManager?.plantPreviews;
        try
        {
            var dataDict = PlantDataManager.PlantData_Default;
            if (dataDict != null)
            {
                foreach (var kvp in dataDict)
                {
                    int id = (int)kvp.Key;
                    if (id == -1 || Enum.IsDefined(typeof(PlantType), id)) continue;
                    if (!seen.Add(id)) continue;

                    string label = TryGetPreviewName(previews, kvp.Key);
                    collector.AddEntity(
                        SettingEntityType.Plant,
                        id,
                        string.IsNullOrWhiteSpace(label) ? $"Custom Plant #{id}" : label);
                }
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Native plant data scan failed: {ex.Message}");
        }

        // 2. ResourcesManager.plantPreviews (catches plants registered only with a preview prefab)
        try
        {
            if (previews != null)
            {
                foreach (var kvp in previews)
                {
                    int id = (int)kvp.Key;
                    if (id == -1 || Enum.IsDefined(typeof(PlantType), id)) continue;
                    if (!seen.Add(id)) continue;

                    string label = CleanPrefabName(kvp.Value?.name);
                    collector.AddEntity(
                        SettingEntityType.Plant,
                        id,
                        string.IsNullOrWhiteSpace(label) ? $"Custom Plant #{id}" : label);
                }
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Native plant preview scan failed: {ex.Message}");
        }
    }

    private static string TryGetPreviewName(Il2CppSystem.Collections.Generic.Dictionary<PlantType, GameObject> previews, PlantType key)
    {
        if (previews == null) return null;
        try
        {
            if (previews.TryGetValue(key, out GameObject obj) && obj != null)
                return CleanPrefabName(obj.name);
        }
        catch { }
        return null;
    }

    private static string CleanPrefabName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return raw.Replace("(Clone)", string.Empty).Replace("Preview", string.Empty).Trim();
    }

    private static void CollectZombies(CustomEntityCollector collector)
    {
        try
        {
            var sprites = GameAPP.resourcesManager?.zombieSprites;
            if (sprites == null) return;

            foreach (var kvp in sprites)
            {
                int id = (int)kvp.Key;
                if (id == -1 || Enum.IsDefined(typeof(ZombieType), id)) continue;

                string label = null;
                try
                {
                    if (kvp.Value != null && !string.IsNullOrWhiteSpace(kvp.Value.name))
                        label = kvp.Value.name.Trim();
                }
                catch { }

                collector.AddEntity(
                    SettingEntityType.Zombie,
                    id,
                    string.IsNullOrWhiteSpace(label) ? $"Custom Zombie #{id}" : label);
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Native zombie scan failed: {ex.Message}");
        }
    }

    private static void CollectBullets(CustomEntityCollector collector)
    {
        try
        {
            var prefabs = GameAPP.resourcesManager?.bulletPrefabs;
            if (prefabs == null) return;

            foreach (var kvp in prefabs)
            {
                int id = (int)kvp.Key;
                if (id == -1 || Enum.IsDefined(typeof(BulletType), id)) continue;

                string label = null;
                try
                {
                    if (kvp.Value != null && !string.IsNullOrWhiteSpace(kvp.Value.name))
                        label = kvp.Value.name.Replace("(Clone)", string.Empty).Trim();
                }
                catch { }

                collector.AddEntity(
                    SettingEntityType.Bullet,
                    id,
                    string.IsNullOrWhiteSpace(label) ? $"Custom Bullet #{id}" : label);
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Native bullet scan failed: {ex.Message}");
        }
    }
}
