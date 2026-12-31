using System;
using System.Collections.Generic;
using System.Linq;
using Magnetar_Client.UI;
using UnityEngine;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Captures a single key or key combination chord pressed after running "?key"
/// and reports the exact Unity <see cref="KeyCode"/> name(s) to the console.
/// </summary>
public static class ConsoleKeyCapture
{
    private static readonly List<KeyCode> _capturedKeys = new();
    private static readonly HashSet<KeyCode> _suppressHeldKeys = new();
    private static readonly List<KeyCode> _releasedScratch = new();
    private static readonly Func<bool> _tabGuard = () => !IsActive;
    private static bool _skipInitialEnter;
    private static Action<List<KeyCode>> _onCaptured;

    public static bool IsActive { get; private set; }
    public static bool IsSuppressingTextInput => IsActive || _suppressHeldKeys.Count > 0;

    /// <summary>
    /// Begins listening for the next key or key combination.
    /// If <paramref name="onCaptured"/> is provided, it receives the captured key list instead of printing the default "?key" message.
    /// </summary>
    public static void Start(Action<List<KeyCode>> onCaptured = null)
    {
        _capturedKeys.Clear();
        _suppressHeldKeys.Clear();
        _skipInitialEnter = true;
        _onCaptured = onCaptured;

        if (!IsActive)
        {
            IsActive = true;
            SafeToCloseManager.RegisterTabGuard(_tabGuard);
        }
    }

    /// <summary>
    /// Cancels key capture without emitting output.
    /// </summary>
    public static void Cancel()
    {
        if (!IsActive) return;
        IsActive = false;
        _skipInitialEnter = false;
        _onCaptured = null;
        _capturedKeys.Clear();
        _suppressHeldKeys.Clear();
        SafeToCloseManager.UnregisterTabGuard(_tabGuard);
    }

    /// <summary>
    /// Intercepts IMGUI key events while capture is active and emits the pressed key/combo on release.
    /// Also drains key-repeat events from chord keys still held right after capture ends.
    /// Call before console or menu key handling so captured keys do not leak.
    /// </summary>
    public static void ProcessEvent(Event e)
    {
        if (!IsActive)
        {
            DrainSuppressedHeldKeys(e);
            return;
        }

        LockUI.BlockKeys = true;

        // Tab can be swallowed before IMGUI dispatches a normal KeyDown with KeyCode.Tab.
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            RecordKey(KeyCode.Tab);
            if (e != null && e.type == EventType.KeyDown && (e.keyCode == KeyCode.Tab || e.character == '\t'))
            {
                e.Use();
            }
        }

        if (Input.GetKeyUp(KeyCode.Tab) && _capturedKeys.Contains(KeyCode.Tab))
        {
            FinishCapture();
            if (e != null && e.type == EventType.KeyUp && (e.keyCode == KeyCode.Tab || e.character == '\t'))
            {
                e.Use();
            }
            return;
        }

        if (e == null) return;
        bool isKeyDown = e.type == EventType.KeyDown;
        bool isKeyUp = e.type == EventType.KeyUp;
        if (!isKeyDown && !isKeyUp) return;

        KeyCode key = e.keyCode;
        if (key == KeyCode.None && e.character == '\t')
        {
            key = KeyCode.Tab;
        }

        // Consume character-only events (e.g. KeyCode.None with e.character = 'p') so held keys never type into the console field.
        if (key == KeyCode.None)
        {
            e.Use();
            return;
        }

        if (isKeyDown)
        {
            // Ignore repeat/spillover from the Enter key that submitted "?key" until it is released once.
            if (_skipInitialEnter && (key == KeyCode.Return || key == KeyCode.KeypadEnter))
            {
                e.Use();
                return;
            }

            _skipInitialEnter = false;
            RecordKey(key);
            e.Use();
        }
        else
        {
            if (_skipInitialEnter && (key == KeyCode.Return || key == KeyCode.KeypadEnter))
            {
                _skipInitialEnter = false;
                e.Use();
                return;
            }

            if (_capturedKeys.Contains(key))
            {
                FinishCapture();
            }
            e.Use();
        }
    }

    private static void DrainSuppressedHeldKeys(Event e)
    {
        if (_suppressHeldKeys.Count == 0) return;

        if (e == null) return;

        if (e.type == EventType.KeyUp && _suppressHeldKeys.Remove(e.keyCode))
        {
            e.Use();
            return;
        }

        if (e.type == EventType.Repaint || e.type == EventType.KeyDown)
        {
            _releasedScratch.Clear();
            foreach (KeyCode held in _suppressHeldKeys)
            {
                if (!Input.GetKey(held))
                {
                    _releasedScratch.Add(held);
                }
            }
            for (int i = 0; i < _releasedScratch.Count; i++)
            {
                _suppressHeldKeys.Remove(_releasedScratch[i]);
            }
            if (_suppressHeldKeys.Count == 0) return;
        }

        if (e.type != EventType.KeyDown) return;

        // Suppress repeats for still-held chord keys and their companion character-only events (KeyCode.None).
        if (_suppressHeldKeys.Contains(e.keyCode) || (e.keyCode == KeyCode.None && e.character != '\0'))
        {
            e.Use();
        }
    }

    private static void RecordKey(KeyCode key)
    {
        if (key == KeyCode.None || _capturedKeys.Contains(key)) return;
        _capturedKeys.Add(key);
    }

    private static void FinishCapture()
    {
        var captured = new List<KeyCode>(_capturedKeys);
        Action<List<KeyCode>> callback = _onCaptured;

        _suppressHeldKeys.Clear();
        for (int i = 0; i < captured.Count; i++)
        {
            if (Input.GetKey(captured[i]))
            {
                _suppressHeldKeys.Add(captured[i]);
            }
        }

        IsActive = false;
        _skipInitialEnter = false;
        _onCaptured = null;
        _capturedKeys.Clear();
        SafeToCloseManager.UnregisterTabGuard(_tabGuard);

        if (callback != null)
        {
            callback(captured);
            return;
        }

        string combo = string.Join("+", captured.Select(k => k.ToString()));
        string label = captured.Count == 1 ? "key" : "combo";
        ConsoleCommandRegistry.EmitOutput($"{label}: {combo}");
    }
}
