using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// A setting module representing a customizable key combination or hotkey shortcut.
/// </summary>
public class BindSetting : Setting
{
    private List<KeyCode> _bindKeys = new();
    private readonly Func<bool> _tabGuard;

    /// <summary>
    /// The default key combination restored when <see cref="Reset"/> is executed.
    /// </summary>
    public List<KeyCode> DefaultKeys { get; private set; } = new();

    /// <summary>
    /// Indicates whether this setting is actively listening for keyboard input to bind.
    /// </summary>
    public bool IsBinding;

    /// <summary>
    /// Event invoked immediately before <see cref="BindKeys"/> changes, passing the new candidate keys.
    /// </summary>
    public Action<List<KeyCode>> OnValueChanging { get; set; }

    /// <summary>
    /// Event invoked after <see cref="BindKeys"/> changes.
    /// </summary>
    public Action<List<KeyCode>> OnValueChanged { get; set; }

    /// <summary>
    /// Gets or sets the list of bound keys forming the shortcut chord.
    /// </summary>
    public List<KeyCode> BindKeys
    {
        get => _bindKeys;
        set
        {
            if (IsDisabled) return;
            value ??= new List<KeyCode>();
            if (!_bindKeys.SequenceEqual(value))
            {
                OnValueChanging?.Invoke(value);
                _bindKeys = value;
                OnValueChanged?.Invoke(_bindKeys);
            }
        }
    }
    /// <summary>
    /// Alias for <see cref="BindKeys"/>
    /// </summary>
    public List<KeyCode> Value
    {
        get => BindKeys;
        set => BindKeys = value;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="BindSetting"/> with a name and optional default key list.
    /// </summary>
    /// <param name="name">The display name of the setting.</param>
    /// <param name="defaultKeys">The initial key combination.</param>
    public BindSetting(string name, List<KeyCode> defaultKeys = null)
    {
        Name = name;
        _tabGuard = () => !IsBinding;
        if (defaultKeys != null)
        {
            DefaultKeys = new List<KeyCode>(defaultKeys);
            _bindKeys = new List<KeyCode>(defaultKeys);
        }
    }

    /// <summary>
    /// Starts capturing keybind inputs and registers a tab guard to prevent GUI tab cycling.
    /// </summary>
    public void StartBinding()
    {
        if (IsDisabled) return;
        if (DrawSetting.ActiveBindSetting != null && !ReferenceEquals(DrawSetting.ActiveBindSetting, this))
        {
            DrawSetting.ActiveBindSetting.CancelBinding();
        }
        IsBinding = true;
        DrawSetting.ActiveBindSetting = this;
        SafeToCloseManager.RegisterTabGuard(_tabGuard);
        BindKeys.Clear();
    }

    /// <summary>
    /// Stops capturing keybind inputs and unregisters the tab guard.
    /// </summary>
    public void StopBinding()
    {
        IsBinding = false;
        if (ReferenceEquals(DrawSetting.ActiveBindSetting, this))
        {
            DrawSetting.ActiveBindSetting = null;
        }
        SafeToCloseManager.UnregisterTabGuard(_tabGuard);
    }

    /// <summary>
    /// Clears any in-progress key sequence and stops listening for keybind inputs.
    /// </summary>
    public void CancelBinding()
    {
        BindKeys.Clear();
        StopBinding();
    }

    internal void ProcessBindingInput(Event e)
    {
        if (!IsBinding || e == null) return;

        // Direct Tab detection (fallback for when IMGUI event is consumed or not dispatched as isKey)
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            if (!BindKeys.Contains(KeyCode.Tab))
            {
                BindKeys.Add(KeyCode.Tab);
            }
            if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Tab || e.character == '\t'))
            {
                e.Use();
            }
        }

        if (Input.GetKeyUp(KeyCode.Tab) && BindKeys.Count > 0)
        {
            StopBinding();
            if (e.type == EventType.KeyUp && (e.keyCode == KeyCode.Tab || e.character == '\t'))
            {
                e.Use();
            }
        }

        if (IsBinding && e.isKey)
        {
            KeyCode key = e.keyCode;
            if (key == KeyCode.None && e.character == '\t')
            {
                key = KeyCode.Tab;
            }

            if (key != KeyCode.None)
            {
                if (e.type == EventType.KeyDown)
                {
                    if (key == KeyCode.Escape || key == ClientConfig.MenuOpenKey)
                    {
                        CancelBinding();
                        if (key == KeyCode.Escape)
                        {
                            DrawSetting.MarkEscapeConsumed();
                        }
                    }
                    else if (!BindKeys.Contains(key))
                    {
                        BindKeys.Add(key);
                    }
                    e.Use();
                }
                else if (e.type == EventType.KeyUp && BindKeys.Count > 0)
                {
                    StopBinding();
                    e.Use();
                }
            }
        }
    }

    /// <summary>
    /// Formats the current keybind combination into a user-readable string (e.g., "LeftControl + F").
    /// </summary>
    /// <returns>A formatted representation of the bound keys, or "None" if empty.</returns>
    public string GetBindString()
    {
        if (BindKeys == null || BindKeys.Count == 0) return "None";
        return string.Join(" + ", BindKeys.Select(k => k.ToString()).ToArray());
    }

    /// <summary>
    /// Restores the keybinds to <see cref="DefaultKeys"/> and cancels active listening.
    /// </summary>
    public override void Reset()
    {
        if (IsDisabled) return;
        BindKeys = new List<KeyCode>(DefaultKeys);
        StopBinding();
    }

    /// <summary>
    /// Indicates whether this keybind setting is currently listening for keypresses.
    /// </summary>
    public override bool IsFocused => IsBinding || base.IsFocused;

    /// <summary>
    /// Renders the keybind button, handles key capture listening, and draws the reset button in IMGUI layout.
    /// </summary>
    /// <param name="y">Reference to the vertical layout offset.</param>
    /// <param name="width">The total available layout width.</param>
    public override void Draw(ref float y, float width)
    {
        bool prevGUIEnabled = GUI.enabled;
        if (IsDisabled)
        {
            if (IsBinding) StopBinding();
            GUI.enabled = false;
        }
        try
        {
            Event e = Event.current;
            bool isLeftClick = e.type == EventType.MouseDown && e.button == 0;

            float indent = ClientConfig.indent;
            float gap = SettingValues.Gap;
            float resetBtnW = SettingValues.ResetButtonW;
            float settingW = ClientConfig.SettingWidth;

            // Label: occupies remaining width on the left
            float labelW = width - (indent * 2f) - settingW - gap - resetBtnW;
            Rect labelRect = new(indent, y, labelW, ClientConfig.elementHeight);
            GUI.Label(labelRect, DisplayName, ThemeManager.SettingLabelStyle);

            // Right-aligned elements: [Control Button] [gap] [Reset Button]
            float resetStartX = width - indent - resetBtnW;
            float bindStartX = resetStartX - gap - settingW;

            Rect bindRect = new(bindStartX, y, settingW, ClientConfig.elementHeight);
            Rect resetRect = new(resetStartX, y, resetBtnW, ClientConfig.elementHeight);

            string bindText = IsBinding ? "[...]" : GetBindString();
            GUI.Box(bindRect, bindText, IsBinding ? ThemeManager.SettingOn : ThemeManager.SettingOff);

            if (!IsDisabled && bindRect.Contains(e.mousePosition) && isLeftClick)
            {
                if (!IsBinding)
                {
                    DrawSetting.ResetInputBind();
                    StartBinding();
                    GUIUtility.keyboardControl = 0;
                }
                else
                {
                    StopBinding();
                }
                e.Use();
            }
            else if (IsBinding && isLeftClick && !bindRect.Contains(e.mousePosition) && !resetRect.Contains(e.mousePosition))
            {
                CancelBinding();
            }

            ProcessBindingInput(e);

            if (!IsDisabled && DrawResetButton(resetRect))
            {
                Reset();
            }

            y += ClientConfig.elementHeight + ClientConfig.spacing;
        }
        finally
        {
            GUI.enabled = prevGUIEnabled;
        }
    }

    #region Virtual Input (On-Screen Buttons)

    private static readonly List<BindSetting> _activeVirtualBinds = new();
    private bool _inVirtualList;
    private int _virtualPressCount;
    private bool _pendingVirtualDown;
    private bool _pendingVirtualUp;
    private bool _deferVirtualUp;

    /// <summary>
    /// True during the Update frame when a virtual on-screen button bound to this setting was pressed.
    /// </summary>
    internal bool VirtualDown { get; private set; }

    /// <summary>
    /// True while a virtual on-screen button bound to this setting is held down.
    /// </summary>
    internal bool VirtualHeld { get; private set; }

    /// <summary>
    /// True during the Update frame when a virtual on-screen button bound to this setting was released.
    /// </summary>
    internal bool VirtualUp { get; private set; }

    /// <summary>
    /// Latches a virtual press event (safe to call from OnGUI; promoted on the next Update frame).
    /// </summary>
    public void TriggerVirtualPress()
    {
        if (_virtualPressCount == 0)
        {
            _pendingVirtualDown = true;
        }
        _virtualPressCount++;
        RegisterActiveVirtualBind();
    }

    /// <summary>
    /// Latches a virtual release event (safe to call from OnGUI; promoted on the next Update frame).
    /// </summary>
    public void TriggerVirtualRelease()
    {
        if (_virtualPressCount <= 0) return;
        _virtualPressCount--;
        if (_virtualPressCount == 0)
        {
            _pendingVirtualUp = true;
            RegisterActiveVirtualBind();
        }
    }

    /// <summary>
    /// Immediately clears any held or pending virtual input state for this setting.
    /// </summary>
    public void ResetVirtualInput()
    {
        if (_virtualPressCount > 0 || VirtualHeld || _pendingVirtualDown)
        {
            _virtualPressCount = 0;
            _pendingVirtualDown = false;
            _pendingVirtualUp = true;
            RegisterActiveVirtualBind();
        }
    }

    private void RegisterActiveVirtualBind()
    {
        if (_inVirtualList) return;
        _inVirtualList = true;
        _activeVirtualBinds.Add(this);
    }

    private bool AdvanceVirtualFrame()
    {
        VirtualDown = false;
        VirtualUp = false;

        if (_deferVirtualUp)
        {
            _deferVirtualUp = false;
            VirtualUp = true;
            VirtualHeld = _virtualPressCount > 0;
            return VirtualDown || VirtualHeld || VirtualUp || _pendingVirtualDown || _pendingVirtualUp;
        }

        if (_pendingVirtualDown)
        {
            _pendingVirtualDown = false;
            VirtualDown = true;
            VirtualHeld = true;

            if (_pendingVirtualUp)
            {
                // Ensure a same-frame press+release still gets 1 full Down+Held frame before Up
                _pendingVirtualUp = false;
                _deferVirtualUp = true;
            }
        }
        else if (_pendingVirtualUp)
        {
            _pendingVirtualUp = false;
            VirtualUp = true;
            VirtualHeld = _virtualPressCount > 0;
        }
        else
        {
            VirtualHeld = _virtualPressCount > 0;
        }

        return VirtualDown || VirtualHeld || VirtualUp || _pendingVirtualDown || _pendingVirtualUp || _deferVirtualUp;
    }

    internal static void AdvanceAllVirtualFrames()
    {
        for (int i = _activeVirtualBinds.Count - 1; i >= 0; i--)
        {
            var bind = _activeVirtualBinds[i];
            if (bind == null || !bind.AdvanceVirtualFrame())
            {
                if (bind != null) bind._inVirtualList = false;
                _activeVirtualBinds.RemoveAt(i);
            }
        }
    }

    internal static bool IsListVirtuallyDown(List<KeyCode> keyCodes)
    {
        if (keyCodes == null) return false;
        for (int i = 0; i < _activeVirtualBinds.Count; i++)
        {
            var b = _activeVirtualBinds[i];
            if (b != null && b.VirtualDown && ReferenceEquals(b._bindKeys, keyCodes)) return true;
        }
        return false;
    }

    internal static bool IsListVirtuallyHeld(List<KeyCode> keyCodes)
    {
        if (keyCodes == null) return false;
        for (int i = 0; i < _activeVirtualBinds.Count; i++)
        {
            var b = _activeVirtualBinds[i];
            if (b != null && b.VirtualHeld && ReferenceEquals(b._bindKeys, keyCodes)) return true;
        }
        return false;
    }

    internal static bool IsListVirtuallyUp(List<KeyCode> keyCodes)
    {
        if (keyCodes == null) return false;
        for (int i = 0; i < _activeVirtualBinds.Count; i++)
        {
            var b = _activeVirtualBinds[i];
            if (b != null && b.VirtualUp && ReferenceEquals(b._bindKeys, keyCodes)) return true;
        }
        return false;
    }

    #endregion
}
