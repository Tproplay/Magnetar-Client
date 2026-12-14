using System.Reflection;
using Magnetar_Client.Api;
using Magnetar_Client.Utils;

namespace AdvancedSpawner;

/// <summary>
/// Main addon lifecycle entrypoint discovered and loaded by Magnetar Client.
/// </summary>
public class Main : IMagnetarAddon
{
    public static Main Instance { get; private set; }

    public string Name => "Advanced Spawner";
    public string Version => "1.0.0";
    public string Author => "Tproplay";

    public Main()
    {
        Instance = this;
    }

    public void OnLoad()
    {
        Actions.OnInitializeHarmony += SafePatchAll;
        MagnetarApi.LogMsg($"[{Name}] Loaded v{Version}");
    }

    private void SafePatchAll()
    {
        var patchInfo = HarmonyManager.HarmonyPatchAll(Assembly.GetExecutingAssembly(), Magnetar_Client.Core.Main.HarmonyInstance);

        foreach (var failure in patchInfo.Failures)
        {
            MagnetarApi.LogWarning($"[{Name}] Failed to apply patch '{failure.ClassName}': {failure.Exception.Message}");
        }
    }

    public void OnUnload()
    {
        Actions.OnInitializeHarmony -= SafePatchAll;
        AdvancedSpawnerModule.Instance?.SpawnerWindow?.Close();
    }
}
