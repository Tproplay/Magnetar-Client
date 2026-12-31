using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using UnityEngine;
using SettingEntityType = Magnetar_Client.UI.Setting.EntityType;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Api.CustomEntities;

/// <summary>
/// Reflection-based adapter for <c>ChairLib</c> (both <c>ChairLib.MelonLoader</c> and
/// <c>ChairLib.BepInEx</c>). Reads registered plants, zombies, bullets, skin bullets, and
/// fusion recipes from <c>ChairLib.Core</c> without taking a hard assembly reference.
/// </summary>
public sealed class ChairLibProvider : ICustomEntityProvider
{
    public string ProviderName => "ChairLib";

    private Type _cachedCoreType;
    private bool _attemptedDiscovery;

    public void Collect(CustomEntityCollector collector)
    {
        Type coreType = ResolveCoreType();
        if (coreType == null) return;

        object plantsRegistry = GetStaticPropertyValue(coreType, "Plants");
        object zombiesRegistry = GetStaticPropertyValue(coreType, "Zombies");
        object fusionsRegistry = GetStaticPropertyValue(coreType, "Fusions");
        object bulletsRegistry = GetStaticPropertyValue(coreType, "Bullets");

        CollectPlants(collector, plantsRegistry);
        CollectZombies(collector, zombiesRegistry);
        CollectBullets(collector, bulletsRegistry);
        CollectFusions(collector, fusionsRegistry, plantsRegistry);
    }

    private Type ResolveCoreType()
    {
        if (_cachedCoreType != null) return _cachedCoreType;
        if (_attemptedDiscovery) return null;

        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a =>
            {
                string n = a.GetName().Name ?? string.Empty;
                return n.IndexOf("ChairLib", StringComparison.OrdinalIgnoreCase) >= 0;
            });

            if (asm == null) return null;

            _cachedCoreType = asm.GetType("ChairLib.Core", throwOnError: false);
            _attemptedDiscovery = true;
            return _cachedCoreType;
        }
        catch (Exception ex)
        {
            _attemptedDiscovery = true;
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Failed to inspect 'ChairLib': {ex.Message}");
            return null;
        }
    }

    private static void CollectPlants(CustomEntityCollector collector, object plantsRegistry)
    {
        if (plantsRegistry == null) return;
        if (GetInstancePropertyValue(plantsRegistry, "All") is not IEnumerable plants) return;

        foreach (var def in plants)
        {
            if (def == null) continue;
            if (!TryReadIntProperty(def, "AssignedId", out int id) || id == -1) continue;

            string displayName = GetInstancePropertyValue(def, "DisplayName") as string;
            string key = GetInstancePropertyValue(def, "Key") as string;
            string label = !string.IsNullOrWhiteSpace(displayName)
                ? displayName
                : (!string.IsNullOrWhiteSpace(key) ? key : $"Custom Plant #{id}");

            collector.AddEntity(SettingEntityType.Plant, id, label);
        }
    }

    private static void CollectZombies(CustomEntityCollector collector, object zombiesRegistry)
    {
        if (zombiesRegistry == null) return;
        if (GetInstancePropertyValue(zombiesRegistry, "All") is not IEnumerable zombies) return;

        foreach (var def in zombies)
        {
            if (def == null) continue;
            if (!TryReadIntProperty(def, "AssignedId", out int id) || id == -1) continue;

            string displayName = GetInstancePropertyValue(def, "DisplayName") as string;
            string key = GetInstancePropertyValue(def, "Key") as string;
            string label = !string.IsNullOrWhiteSpace(displayName)
                ? displayName
                : (!string.IsNullOrWhiteSpace(key) ? key : $"Custom Zombie #{id}");

            Func<Texture2D> textureFactory = null;
            var spriteFactory = GetInstancePropertyValue(def, "SpriteFactory") as Func<Sprite>;
            if (spriteFactory != null)
            {
                textureFactory = () =>
                {
                    try
                    {
                        var spr = spriteFactory();
                        return spr != null ? spr.texture : null;
                    }
                    catch
                    {
                        return null;
                    }
                };
            }

            collector.AddEntity(SettingEntityType.Zombie, id, label, textureFactory);
        }
    }

    private static void CollectBullets(CustomEntityCollector collector, object bulletsRegistry)
    {
        if (bulletsRegistry == null) return;

        if (GetInstancePropertyValue(bulletsRegistry, "Bullets") is IDictionary bullets)
        {
            foreach (DictionaryEntry entry in bullets)
            {
                if (!TryToInt32(entry.Key, out int id) || id == -1) continue;
                string label = FormatBulletLabel(id);
                collector.AddEntity(SettingEntityType.Bullet, id, label);
            }
        }

        if (GetInstancePropertyValue(bulletsRegistry, "SkinBullets") is IDictionary skinBuckets)
        {
            foreach (DictionaryEntry entry in skinBuckets)
            {
                if (entry.Value is not IEnumerable list) continue;
                foreach (var skinDef in list)
                {
                    if (skinDef == null) continue;
                    if (!TryReadIntProperty(skinDef, "SkinBulletType", out int id) || id == -1) continue;
                    collector.AddEntity(SettingEntityType.Bullet, id, FormatBulletLabel(id));
                }
            }
        }
    }

    private static void CollectFusions(CustomEntityCollector collector, object fusionsRegistry, object plantsRegistry)
    {
        if (fusionsRegistry == null) return;
        if (GetInstancePropertyValue(fusionsRegistry, "All") is not IEnumerable recipes) return;

        MethodInfo resolveId = plantsRegistry?.GetType().GetMethod("ResolveId", new[] { typeof(string), typeof(int?) });

        foreach (var recipe in recipes)
        {
            if (recipe == null) continue;

            try
            {
                string parentAKey = GetInstancePropertyValue(recipe, "ParentAKey") as string;
                int? parentAId = GetNullableIntProperty(recipe, "ParentAId");
                string parentBKey = GetInstancePropertyValue(recipe, "ParentBKey") as string;
                int? parentBId = GetNullableIntProperty(recipe, "ParentBId");
                string resultKey = GetInstancePropertyValue(recipe, "ResultKey") as string;
                int? resultId = GetNullableIntProperty(recipe, "ResultId");

                if (!TryResolvePlantId(plantsRegistry, resolveId, parentAKey, parentAId, out int a)) continue;
                if (!TryResolvePlantId(plantsRegistry, resolveId, parentBKey, parentBId, out int b)) continue;
                if (!TryResolvePlantId(plantsRegistry, resolveId, resultKey, resultId, out int r)) continue;

                collector.AddFusion(r, a, b);
            }
            catch
            {
                // Skip recipes referencing unregistered keys or incomplete definitions.
            }
        }
    }

    private static bool TryResolvePlantId(
        object plantsRegistry,
        MethodInfo resolveId,
        string key,
        int? fallbackId,
        out int resolved)
    {
        resolved = -1;

        if (plantsRegistry != null && resolveId != null)
        {
            try
            {
                object value = resolveId.Invoke(plantsRegistry, new object[] { key, fallbackId });
                return TryToInt32(value, out resolved) && resolved != -1;
            }
            catch
            {
                return false;
            }
        }

        if (fallbackId.HasValue && fallbackId.Value != -1)
        {
            resolved = fallbackId.Value;
            return true;
        }

        return false;
    }

    private static string FormatBulletLabel(int id) =>
        Enum.IsDefined(typeof(BulletType), id)
            ? ((BulletType)id).ToString()
            : $"Custom Bullet #{id}";

    private static object GetStaticPropertyValue(Type type, string name)
    {
        try
        {
            return type.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
        }
        catch
        {
            return null;
        }
    }

    private static object GetInstancePropertyValue(object instance, string name)
    {
        try
        {
            return instance.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)?.GetValue(instance);
        }
        catch
        {
            return null;
        }
    }

    private static bool TryReadIntProperty(object instance, string name, out int value)
    {
        value = 0;
        object raw = GetInstancePropertyValue(instance, name);
        return TryToInt32(raw, out value);
    }

    private static int? GetNullableIntProperty(object instance, string name)
    {
        object raw = GetInstancePropertyValue(instance, name);
        if (raw == null) return null;
        return TryToInt32(raw, out int value) ? value : null;
    }

    private static bool TryToInt32(object value, out int result)
    {
        result = 0;
        if (value == null) return false;
        try
        {
            result = Convert.ToInt32(value);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
