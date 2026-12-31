using System;
using System.Collections.Generic;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Shared in-memory command history shared between the bottom console bar and floating console window.
/// </summary>
public static class ConsoleHistoryStore
{
    public const int MaxHistoryCount = 50;

    private static readonly List<string> _entries = new();

    public static int Count => _entries.Count;

    public static string GetAt(int index)
    {
        if (index < 0 || index >= _entries.Count) return "";
        return _entries[index];
    }

    public static void Record(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return;

        string trimmed = command.Trim();
        if (_entries.Count > 0 && string.Equals(_entries[_entries.Count - 1], trimmed, StringComparison.Ordinal))
            return;

        _entries.Add(trimmed);
        if (_entries.Count > MaxHistoryCount)
        {
            _entries.RemoveAt(0);
        }
    }
}
