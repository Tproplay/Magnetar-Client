#if NIGHTLY
using Magnetar_Client.Api;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core;

/// <summary>
/// Checks for a newer nightly build on GitHub at startup and hot-swaps
/// Magnetar Data files (Resources, Themes, FxData.json, TextureData.json).
/// Stages locked DLLs (including Magnetar Client.dll) as '.update' files and
/// spawns a cleanup updater batch script on exit to apply them once the game closes.
/// </summary>
internal static class NightlyUpdater
{
    private static readonly List<(string StagedPath, string DestPath)> _pendingSwaps = new();
    private static bool _quitHooked;
    // ── Config ────────────────────────────────────────────────────────────────

    private const string Repo = "Tproplay/Magnetar-Client";
    private const string ReleaseTag = "nightly";

    // Direct public release asset URLs (no authentication required)
    private const string BuildInfoUrl = $"https://github.com/{Repo}/releases/download/{ReleaseTag}/nightly-build.txt";
    private const string ReleaseApiUrl = $"https://api.github.com/repos/{Repo}/releases/tags/{ReleaseTag}";

    private static string GetDownloadUrl()
    {
        string assetName = MagnetarInfo.Platform == MagnetarInfo.PlatformType.BepInEx
            ? "MagnetarClient-BepInEx.zip"
            : "MagnetarClient-MelonLoader.zip";
        return $"https://github.com/{Repo}/releases/download/{ReleaseTag}/{assetName}";
    }

    // ── Entry Point ───────────────────────────────────────────────────────────

    /// <summary>
    /// Call once during <see cref="Main.InitializeCore"/> to kick off the
    /// background update check. Only runs in Nightly builds.
    /// </summary>
    internal static void CheckAsync()
    {
#if !ANDROID
        if (!_quitHooked)
        {
            _quitHooked = true;
            Actions.OnApplicationQuit += ApplyPendingUpdatesOnQuit;
        }
#endif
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

                // Stage main Magnetar Client DLL for post-exit swap
                if (fileName.Equals("Magnetar Client.dll", StringComparison.OrdinalIgnoreCase))
                {
                    string destDllPath = Path.Combine(modsDir, "Magnetar Client.dll");
                    string updatePath = destDllPath + ".update";
                    entry.ExtractToFile(updatePath, overwrite: true);
                    RegisterPendingSwap(updatePath, destDllPath);
                    DebugLogger.Msg("[NightlyUpdater] New DLL staged as 'Magnetar Client.dll.update'. It will be applied automatically after the game closes.");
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
                    try
                    {
                        string stagedPath = destPath + ".update";
                        entry.ExtractToFile(stagedPath, overwrite: true);
                        RegisterPendingSwap(stagedPath, destPath);
                        DebugLogger.Msg($"[NightlyUpdater] Staged locked file '{entryName}' as '.update' to apply after exit.");
                    }
                    catch (Exception stageEx)
                    {
                        DebugLogger.Warning($"[NightlyUpdater] Skipped locked file '{entryName}': {ex.Message} (stage failed: {stageEx.Message})");
                    }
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

    private static void RegisterPendingSwap(string stagedPath, string destPath)
    {
        lock (_pendingSwaps)
        {
            for (int i = 0; i < _pendingSwaps.Count; i++)
            {
                if (string.Equals(_pendingSwaps[i].DestPath, destPath, StringComparison.OrdinalIgnoreCase))
                {
                    _pendingSwaps[i] = (stagedPath, destPath);
                    return;
                }
            }
            _pendingSwaps.Add((stagedPath, destPath));
        }
    }

#if !ANDROID
    private static void ApplyPendingUpdatesOnQuit()
    {
        if (!OperatingSystem.IsWindows()) return;

        List<(string StagedPath, string DestPath)> swaps;
        lock (_pendingSwaps)
        {
            if (_pendingSwaps.Count == 0) return;
            swaps = new List<(string StagedPath, string DestPath)>(_pendingSwaps);
            _pendingSwaps.Clear();
        }

        try
        {
            int pid = Process.GetCurrentProcess().Id;
            string batPath = Path.Combine(Path.GetTempPath(), $"magnetar_updater_{pid}.bat");

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("setlocal enableextensions");
            sb.AppendLine($"set \"TARGET_PID={pid}\"");
            sb.AppendLine("set /a RETRIES=0");
            sb.AppendLine(":wait_exit");
            sb.AppendLine("tasklist /FI \"PID eq %TARGET_PID%\" 2>nul | find /I \"%TARGET_PID%\" >nul");
            sb.AppendLine("if not errorlevel 1 (");
            sb.AppendLine("    set /a RETRIES+=1");
            sb.AppendLine("    if %RETRIES% LSS 30 (");
            sb.AppendLine("        timeout /t 1 /nobreak >nul");
            sb.AppendLine("        goto wait_exit");
            sb.AppendLine("    )");
            sb.AppendLine(")");
            sb.AppendLine("timeout /t 1 /nobreak >nul");

            foreach (var (stagedPath, destPath) in swaps)
            {
                string src = stagedPath.Replace("\"", "");
                string dst = destPath.Replace("\"", "");
                sb.AppendLine($"if exist \"{src}\" (");
                sb.AppendLine($"    move /Y \"{src}\" \"{dst}\" >nul 2>&1");
                sb.AppendLine("    if errorlevel 1 (");
                sb.AppendLine("        timeout /t 1 /nobreak >nul");
                sb.AppendLine($"        move /Y \"{src}\" \"{dst}\" >nul 2>&1");
                sb.AppendLine("    )");
                sb.AppendLine(")");
            }

            sb.AppendLine("(goto) 2>nul & del \"%~f0\"");

            File.WriteAllText(batPath, sb.ToString(), Encoding.ASCII);

            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"\"{batPath}\"\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            };

            Process.Start(psi);
            DebugLogger.Msg($"[NightlyUpdater] Scheduled post-exit updater script for {swaps.Count} file(s).");
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[NightlyUpdater] Failed to launch post-exit updater script: {ex.Message}");
        }
    }
#endif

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
