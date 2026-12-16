using HarmonyLib;
using Magnetar_Client.Api;
using System;
using UnityEngine.SceneManagement;

namespace Magnetar_Client.Core.ModuleManager_;

/// <summary>
/// Watches scene transitions into and out of Parallel Universe ("NewPVZ") and toggles
/// the <see cref="ModuleFilterRegistry.ParallelUniverseRuleId"/> allowlist rule.
/// </summary>
internal sealed class ParallelUniverseWatcher : IInitializable
{
    public string Name => "ParallelUniverseWatcher";
    public int Priority => ServicePriority.Modules;

    private const string ParallelUniverseSceneName = "NewPVZ";

    public void Initialize()
    {
        ModuleFilterRegistry.RegisterRule(
            ModuleFilterRegistry.ParallelUniverseRuleId,
            ModuleFilterMode.AllowList,
            ModuleFilterEffect.HideAndDisable);

        SyncWithScene(SceneManager.GetActiveScene());
        ModuleFilterRegistry.RefreshAllModuleSettingVisibility();
    }

    internal static void SyncWithScene(Scene scene)
    {
        bool isPuScene = string.Equals(scene.name, ParallelUniverseSceneName, StringComparison.Ordinal);
        ModuleFilterRegistry.SetRuleActive(ModuleFilterRegistry.ParallelUniverseRuleId, isPuScene);
    }

    [HarmonyPatch(typeof(Pu.LegacySceneLifetime), "OnSceneLoaded")]
    private static class LegacySceneLifetimeOnSceneLoadedPatch
    {
        private static void Postfix(Scene scene, LoadSceneMode mode)
        {
            SyncWithScene(scene);
        }
    }
}
