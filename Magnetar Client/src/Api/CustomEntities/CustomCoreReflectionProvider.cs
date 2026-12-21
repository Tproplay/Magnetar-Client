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
/// Reflection-based adapter for modding libraries exposing a <c>CustomCore</c> static registry
/// (such as <c>CustomizeLib.BepInEx</c> / <c>YueDongCore</c> and <c>MengxiLib.BepInEx</c> / <c>SubspeciesEntry</c>).
/// </summary>
public sealed class CustomCoreReflectionProvider : ICustomEntityProvider
{
    public string ProviderName { get; }

    private readonly Func<Assembly, bool> _assemblyMatcher;
    private readonly string _coreTypeName;

    private Type _cachedCoreType;
    private bool _attemptedDiscovery;

    public CustomCoreReflectionProvider(string providerName, Func<Assembly, bool> assemblyMatcher, string coreTypeName)
    {
        ProviderName = providerName;
        _assemblyMatcher = assemblyMatcher;
        _coreTypeName = coreTypeName;
    }

    public void Collect(CustomEntityCollector collector)
    {
        Type coreType = ResolveCoreType();
        if (coreType == null) return;

        var plantNames = ReadNameDictionary(coreType, "CustomPlantNames");
        var zombieNames = ReadNameDictionary(coreType, "CustomZombieNames");
        var customSprites = ReadObjectDictionary(coreType, "CustomSprites");

        // Plants
        CollectNamesAndTypes(
            collector,
            SettingEntityType.Plant,
            plantNames,
            ReadIdEnumerable(coreType, "CustomPlantTypes"),
            typeof(PlantType),
            customSprites);

        // Zombies
        CollectNamesAndTypes(
            collector,
            SettingEntityType.Zombie,
            zombieNames,
            ReadIdEnumerable(coreType, "CustomZombieTypes"),
            typeof(ZombieType),
            customSprites);

        // Bullets
        CollectBullets(collector, coreType, customSprites);

        // Fusions
        CollectFusions(collector, coreType);
    }

    private Type ResolveCoreType()
    {
        if (_cachedCoreType != null) return _cachedCoreType;
        if (_attemptedDiscovery) return null;

        try
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(_assemblyMatcher);
            if (asm == null) return null;

            _cachedCoreType = asm.GetType(_coreTypeName, throwOnError: false);
            _attemptedDiscovery = true;
            return _cachedCoreType;
        }
        catch (Exception ex)
        {
            _attemptedDiscovery = true;
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Failed to inspect '{ProviderName}': {ex.Message}");
            return null;
        }
    }

    private void CollectNamesAndTypes(
        CustomEntityCollector collector,
        SettingEntityType kind,
        Dictionary<int, string> names,
        IEnumerable<int> ids,
        Type fallbackEnumType,
        Dictionary<int, object> customSprites)
    {
        var seen = new HashSet<int>();

        foreach (var kvp in names)
        {
            if (kvp.Key == -1 || !seen.Add(kvp.Key)) continue;
            string label = !string.IsNullOrWhiteSpace(kvp.Value)
                ? kvp.Value
                : FormatFallbackName(kind, fallbackEnumType, kvp.Key);
            collector.AddEntity(kind, kvp.Key, label, BuildSpriteTextureFactory(customSprites, kvp.Key));
        }

        foreach (int id in ids)
        {
            if (id == -1 || !seen.Add(id)) continue;
            string label = FormatFallbackName(kind, fallbackEnumType, id);
            collector.AddEntity(kind, id, label, BuildSpriteTextureFactory(customSprites, id));
        }
    }

    private void CollectBullets(CustomEntityCollector collector, Type coreType, Dictionary<int, object> customSprites)
    {
        var bulletDict = ReadObjectDictionary(coreType, "CustomBullets");
        if (bulletDict.Count == 0) return;

        foreach (var kvp in bulletDict)
        {
            int id = kvp.Key;
            if (id == -1) continue;

            string label = Enum.IsDefined(typeof(BulletType), id)
                ? ((BulletType)id).ToString()
                : $"Custom Bullet #{id}";

            collector.AddEntity(SettingEntityType.Bullet, id, label, BuildSpriteTextureFactory(customSprites, id));
        }
    }

    private void CollectFusions(CustomEntityCollector collector, Type coreType)
    {
        try
        {
            var prop = coreType.GetProperty("CustomFusions", BindingFlags.Public | BindingFlags.Static);
            if (prop?.GetValue(null) is not IEnumerable fusions) return;

            foreach (var fusion in fusions)
            {
                if (fusion == null) continue;
                Type t = fusion.GetType();
                var f1 = t.GetField("Item1");
                var f2 = t.GetField("Item2");
                var f3 = t.GetField("Item3");
                if (f1 == null || f2 == null || f3 == null) continue;

                if (!TryToInt32(f1.GetValue(fusion), out int target) ||
                    !TryToInt32(f2.GetValue(fusion), out int item1) ||
                    !TryToInt32(f3.GetValue(fusion), out int item2))
                    continue;
                collector.AddFusion(target, item1, item2);
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.DebugLogger.Warning($"[CustomEntityRegistry] Error reading CustomFusions from '{ProviderName}': {ex.Message}");
        }
    }

    private static Func<Texture2D> BuildSpriteTextureFactory(Dictionary<int, object> customSprites, int id)
    {
        if (customSprites == null || !customSprites.TryGetValue(id, out object raw) || raw == null)
            return null;

        return () =>
        {
            try
            {
                if (raw is Sprite spr && spr != null) return spr.texture;
                if (raw is Texture2D tex && tex != null) return tex;
            }
            catch { }
            return null;
        };
    }

    private static string FormatFallbackName(SettingEntityType kind, Type enumType, int id)
    {
        if (enumType != null && Enum.IsDefined(enumType, id))
            return Enum.GetName(enumType, id);

        return $"Custom {kind} #{id}";
    }

    private static Dictionary<int, string> ReadNameDictionary(Type coreType, string propName)
    {
        var result = new Dictionary<int, string>();
        try
        {
            var prop = coreType.GetProperty(propName, BindingFlags.Public | BindingFlags.Static);
            if (prop?.GetValue(null) is not IDictionary dict) return result;

            foreach (DictionaryEntry entry in dict)
            {
                if (!TryToInt32(entry.Key, out int id) || id == -1 || entry.Value == null) continue;
                result[id] = entry.Value.ToString();
            }
        }
        catch { }
        return result;
    }

    private static Dictionary<int, object> ReadObjectDictionary(Type coreType, string propName)
    {
        var result = new Dictionary<int, object>();
        try
        {
            var prop = coreType.GetProperty(propName, BindingFlags.Public | BindingFlags.Static);
            if (prop?.GetValue(null) is not IDictionary dict) return result;

            foreach (DictionaryEntry entry in dict)
            {
                if (!TryToInt32(entry.Key, out int id) || id == -1) continue;
                result[id] = entry.Value;
            }
        }
        catch { }
        return result;
    }

    private static List<int> ReadIdEnumerable(Type coreType, string propName)
    {
        var result = new List<int>();
        try
        {
            var prop = coreType.GetProperty(propName, BindingFlags.Public | BindingFlags.Static);
            if (prop?.GetValue(null) is not IEnumerable list) return result;

            foreach (var item in list)
            {
                if (TryToInt32(item, out int id) && id != -1) result.Add(id);
            }
        }
        catch { }
        return result;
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
