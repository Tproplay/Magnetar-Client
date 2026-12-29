using System;
using System.Diagnostics;
using UnityEngine;

namespace Magnetar_Client.ConsoleCommands.Help;

internal static class HelpLinkOpener
{
    public static string Open(string url, string label)
    {
        try
        {
#if !ANDROID
            Process.Start(new ProcessStartInfo
            {
                FileName = url,
                UseShellExecute = true
            });
#else
            Application.OpenURL(url);
#endif
            return $"opened {label}: {url}";
        }
        catch (Exception ex)
        {
            return $"failed to open {label} ({url}): {ex.Message}";
        }
    }
}
