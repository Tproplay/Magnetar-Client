#if NIGHTLY
using Magnetar_Client.Api;
using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using UnityEngine;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core;

/// <summary>
/// Checks for a newer nightly build on GitHub at startup and hot-swaps
/// Magnetar Data files (Resources, Themes, FxData.json, TextureData.json).
/// Also stages the new DLL as 'Magnetar Client.dll.update' for the launcher.
/// </summary>
internal static class NightlyUpdater
{
    // ── Config ────────────────────────────────────────────────────────────────

    private const string Repo = "Tproplay/Magnetar-Client";
    private const string ReleaseTag = "nightly";

    // Direct public release asset URLs (no authentication required)
    private const string BuildInfoUrl = $"https://github.com/{Repo}/releases/download/{ReleaseTag}/nightly-build.txt";
    private const string ReleaseApiUrl = $"https://api.github.com/repos/{Repo}/releases/tags/{ReleaseTag}";

    private static string GetDownloadUrl()
    {
        string assetName = MagnetarInfo.Platform switch
        {
            MagnetarInfo.PlatformType.Android => "MagnetarClient-Android.zip",
            MagnetarInfo.PlatformType.BepInEx => "MagnetarClient-BepInEx.zip",
            _ => "MagnetarClient-MelonLoader.zip"
        };
        return $"https://github.com/{Repo}/releases/download/{ReleaseTag}/{assetName}";
    }

    // ── Entry Point ───────────────────────────────────────────────────────────

    /// <summary>
    /// Call once during <see cref="Main.InitializeCore"/> to kick off the
    /// background update check. Only runs in Nightly builds.
    /// </summary>
    internal static void CheckAsync()
    {
        CoroutineManager.Start(RunCheck());
    }

    // ── Coroutine ─────────────────────────────────────────────────────────────

    private static IEnumerator RunCheck()
    {
        // Small delay so the rest of the client finishes loading first
        yield return new WaitForSecondsRealtime(3f);

        DebugLogger.Msg($"[NightlyUpdater] Checking for nightly updates (v{MagnetarInfo.Version}, build {MagnetarInfo.BuildNumber})...");

        int remoteBuild = -1;
        bool checkDone = false;
        Exception checkError = null;

        var tCheck = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                using var client = MakeClient();

                // Method 1: Fetch static build number file (direct CDN download, zero rate limits)
                try
                {
                    string text = await client.GetStringAsync(BuildInfoUrl);
                    if (!string.IsNullOrWhiteSpace(text) && int.TryParse(text.Trim(), out int b))
                    {
                        remoteBuild = b;
                        return;
                    }
                }
                catch { }

                // Method 2: Public GitHub Release API fallback
                try
                {
                    string json = await client.GetStringAsync(ReleaseApiUrl);
                    var match = Regex.Match(json, @"Build:?\s*(\d+)", RegexOptions.IgnoreCase);
                    if (match.Success && int.TryParse(match.Groups[1].Value, out int b))
                    {
                        remoteBuild = b;
                        return;
                    }
                }
                catch (Exception ex) { checkError = ex; }
            }
            catch (Exception ex) { checkError = ex; }
            finally { checkDone = true; }
        });

        while (!checkDone)
            yield return null;

        if (remoteBuild <= 0)
        {
            if (checkError != null)
                DebugLogger.Warning($"[NightlyUpdater] Could not check nightly build: {checkError.Message}");
            yield break;
        }

        // Compare internal build numbers
        if (remoteBuild <= MagnetarInfo.BuildNumber)
        {
            DebugLogger.Msg($"[NightlyUpdater] Up to date (Current build: {MagnetarInfo.BuildNumber}, Latest build: {remoteBuild}). No update needed.");
            yield break;
        }

        DebugLogger.Msg($"[NightlyUpdater] Newer nightly available: Build {remoteBuild} (current: Build {MagnetarInfo.BuildNumber}). Downloading...");

        // Download zip
        bool downloadDone = false;
        Exception downloadError = null;
        string tempZipPath = Path.Combine(Path.GetTempPath(), $"magnetar_nightly_b{remoteBuild}.zip");

        string downloadUrl = GetDownloadUrl();
        var tDownload = System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                using var client = MakeClient();
                byte[] data = await client.GetByteArrayAsync(downloadUrl);
                await File.WriteAllBytesAsync(tempZipPath, data);
            }
            catch (Exception ex) { downloadError = ex; }
            finally { downloadDone = true; }
        });

        while (!downloadDone)
            yield return null;

        if (downloadError != null)
        {
            DebugLogger.Warning($"[NightlyUpdater] Download failed: {downloadError.Message}");
            yield break;
        }

        // Extract package
        try
        {
            string modsDir = PathsManager.ModsDir;
            string loaderRootDir = Directory.GetParent(modsDir)?.FullName ?? modsDir;

            using var zip = ZipFile.OpenRead(tempZipPath);
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    continue;

                string entryName = entry.FullName.Replace('\\', '/');
                string fileName = Path.GetFileName(entryName);

                // Skip non-runtime package metadata/docs
                if (fileName.Equals("How to install.txt", StringComparison.OrdinalIgnoreCase) ||
                    entryName.Equals("icon.png", StringComparison.OrdinalIgnoreCase) ||
                    entryName.Equals("modpack.json", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Stage main Magnetar Client DLL (Android replaces directly; PC stages .update for Launch_Game.bat)
                if (fileName.Equals("Magnetar Client.dll", StringComparison.OrdinalIgnoreCase))
                {
                    string updatePath = Path.Combine(modsDir, "Magnetar Client.dll.update");
                    entry.ExtractToFile(updatePath, overwrite: true);

                    if (MagnetarInfo.Platform == MagnetarInfo.PlatformType.Android)
                    {
                        string livePath = Path.Combine(modsDir, "Magnetar Client.dll");
                        try
                        {
                            File.Move(updatePath, livePath, overwrite: true);
                            DebugLogger.Msg("[NightlyUpdater] Android DLL updated directly. Restart the game to load the new build.");
                        }
                        catch (Exception ex)
                        {
                            DebugLogger.Warning($"[NightlyUpdater] Direct Android DLL replace failed ({ex.Message}); kept 'Magnetar Client.dll.update'.");
                        }
                    }
                    else
                    {
                        DebugLogger.Msg("[NightlyUpdater] New DLL staged as 'Magnetar Client.dll.update'. It will be applied automatically on next launch.");
                    }
                    continue;
                }

                string destPath = ResolveDestinationPath(entryName, modsDir, loaderRootDir);
                if (string.IsNullOrEmpty(destPath))
                    continue;

                string destDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                    Directory.CreateDirectory(destDir);

                try
                {
                    entry.ExtractToFile(destPath, overwrite: true);
                }
                catch (IOException ex)
                {
                    // Loaded dependency DLLs (e.g. DiscordRPC, Newtonsoft.Json, AudioImportLib) may be locked while running
                    DebugLogger.Warning($"[NightlyUpdater] Skipped locked file '{entryName}': {ex.Message}");
                }
            }

            DebugLogger.Msg($"[NightlyUpdater] Data files updated to Build {remoteBuild}! Changes take effect on next launch.");
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[NightlyUpdater] Extraction failed: {ex.Message}");
        }
        finally
        {
            try { File.Delete(tempZipPath); } catch { }
        }
    }

    private static string ResolveDestinationPath(string entryName, string modsDir, string loaderRootDir)
    {
        // MelonLoader: Mods/... -> modsDir, UserLibs/... -> loaderRootDir/UserLibs/...
        if (entryName.StartsWith("Mods/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(modsDir, entryName.Substring("Mods/".Length));

        if (entryName.StartsWith("UserLibs/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(loaderRootDir, entryName);

        // BepInEx (PC): BepInEx/plugins/... -> modsDir, BepInEx/core/... -> loaderRootDir/core/...
        if (entryName.StartsWith("BepInEx/plugins/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(modsDir, entryName.Substring("BepInEx/plugins/".Length));

        if (entryName.StartsWith("BepInEx/core/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(Path.Combine(loaderRootDir, "core"), entryName.Substring("BepInEx/core/".Length));

        // Android: plugins/... -> modsDir, core/... -> loaderRootDir/core/...
        if (entryName.StartsWith("plugins/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(modsDir, entryName.Substring("plugins/".Length));

        if (entryName.StartsWith("core/", StringComparison.OrdinalIgnoreCase))
            return CombineRelative(Path.Combine(loaderRootDir, "core"), entryName.Substring("core/".Length));

        return CombineRelative(modsDir, entryName);
    }

    private static string CombineRelative(string baseDir, string relativeUnixPath)
    {
        return Path.Combine(baseDir, relativeUnixPath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static HttpClient MakeClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            ServerCertificateCustomValidationCallback = (_, _, _, _) => true
        };
        var client = new HttpClient(handler);
        client.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("MagnetarClient", MagnetarInfo.Version));
        client.DefaultRequestHeaders.Accept.Add(
            new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        client.Timeout = TimeSpan.FromSeconds(45);
        return client;
    }
}
#endif
