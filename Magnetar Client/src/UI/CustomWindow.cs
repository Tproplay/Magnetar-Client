using Magnetar_Client.Core;
using Magnetar_Client.Modules;
using Magnetar_Client.Utils;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.UI;

/// <summary>
/// Represents an additional custom floating window that can be opened alongside a module's settings
/// (or standalone) with support for both <see cref="Setting.Setting"/> controls and custom IMGUI drawing.
/// </summary>
public class CustomWindow
{
    private static int _nextWindowId = 5500;

    internal int WindowId { get; }
    internal bool HasPosition { get; set; }
    internal Rect WindowRect { get; set; }
    internal WindowDrawing.ScrollableWindowState ScrollState { get; } = new();

    /// <summary>
    /// The title / translation key displayed in the window's header bar.
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// Optional un-translated title override.
    /// </summary>
    public string CustomTitle { get; set; }

    /// <summary>
    /// Whether <see cref="Title"/> should be passed through <see cref="Translator.Translate"/>. Defaults to <c>true</c>.
    /// </summary>
    public bool TranslateTitle { get; set; } = true;

    internal CustomWindowTranslationNode TranslationNode { get; set; }

    /// <summary>
    /// Gets the resolved title displayed in the header.
    /// </summary>
    public string DisplayTitle => !string.IsNullOrEmpty(CustomTitle)
        ? CustomTitle
        : (TranslateTitle
            ? (!string.IsNullOrEmpty(TranslationNode?.Name) ? TranslationNode.Name : Translator.Translate(Title ?? string.Empty))
            : (Title ?? string.Empty));

    /// <summary>
    /// Optional owning module. Automatically assigned when registered via <see cref="Module.AddCustomWindow"/>.
    /// </summary>
    public Module Owner { get; internal set; }

    /// <summary>
    /// Gets whether this custom window is currently open.
    /// </summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// Whether this window automatically closes when its <see cref="Owner"/> module's settings window closes
    /// (unless <see cref="IsPinned"/> is <c>true</c>). Defaults to <c>true</c>.
    /// </summary>
    public bool CloseWithSettings { get; set; } = true;

    /// <summary>
    /// Whether the header shows a Pin button allowing the user to keep the window open when closing settings. Defaults to <c>true</c>.
    /// </summary>
    public bool CanPin { get; set; } = true;

    /// <summary>
    /// Whether this window is currently pinned (stays open when Settings closes or when returning to Modules view).
    /// </summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Whether this window remains visible even when the main client GUI (<see cref="ClientConfig.InGUI"/>) is closed
    /// (useful for pinned spawner bars or in-game toolbars). Defaults to <c>false</c>.
    /// </summary>
    public bool ShowOutsideGUI { get; set; }

    /// <summary>
    /// Whether <see cref="Setting.Setting"/> values inside this window are persisted in the owning module's profile JSON.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool SaveSettings { get; set; } = true;

    /// <summary>
    /// Base unscaled width of the custom window. Defaults to <c>440</c>.
    /// </summary>
    public float BaseWidth { get; set; } = 440f;

    /// <summary>
    /// Optional fixed base unscaled height. Leave at <c>0</c> to auto-size to content up to <see cref="MaxHeightPct"/>.
    /// </summary>
    public float BaseHeight { get; set; }

    /// <summary>
    /// Maximum window height as a fraction of <see cref="ClientConfig.NativeHeight"/>. Defaults to <c>0.75f</c>.
    /// </summary>
    public float MaxHeightPct { get; set; } = 0.75f;

    /// <summary>
    /// Optional height reservation for <see cref="OnDraw"/> when combined with <see cref="Settings"/> or scrolling.
    /// When <c>0</c> and <see cref="Settings"/> is empty, defaults to the available viewport height.
    /// </summary>
    public float CustomContentHeight { get; set; }

    /// <summary>
    /// Optional list of <see cref="Setting.Setting"/> controls rendered inside this custom window.
    /// </summary>
    public List<Setting.Setting> Settings { get; } = new();

    /// <summary>
    /// Optional custom IMGUI draw callback receiving the content <see cref="Rect"/> inside the scrollable body.
    /// </summary>
    public Action<Rect> OnDraw { get; set; }

    /// <summary>
    /// Event invoked when the window is opened.
    /// </summary>
    public Action OnOpened { get; set; }

    /// <summary>
    /// Event invoked when the window is closed.
    /// </summary>
    public Action OnClosed { get; set; }

    /// <summary>
    /// Optional per-frame update callback invoked while the window is open.
    /// </summary>
    public Action OnUpdateCallback { get; set; }

    public CustomWindow(string title, Action<Rect> onDraw = null, float baseWidth = 440f, float baseHeight = 0f)
    {
        WindowId = System.Threading.Interlocked.Increment(ref _nextWindowId);
        Title = title;
        OnDraw = onDraw;
        BaseWidth = baseWidth;
        BaseHeight = baseHeight;
        CustomWindowManager.Register(this);
    }

    /// <summary>
    /// Adds one or more <see cref="Setting.Setting"/> controls to this custom window.
    /// </summary>
    public CustomWindow AddSettings(params Setting.Setting[] settings)
    {
        if (settings != null)
        {
            for (int i = 0; i < settings.Length; i++)
            {
                if (settings[i] != null) Settings.Add(settings[i]);
            }
        }
        return this;
    }

    /// <summary>
    /// Opens this custom window (if not already open) and brings it to front.
    /// </summary>
    public void Open()
    {
        if (IsOpen)
        {
            CustomWindowManager.BringToFront(this);
            return;
        }

        IsOpen = true;
        CustomWindowManager.NotifyOpened(this);
        OnOpen();
        OnOpened?.Invoke();
    }

    /// <summary>
    /// Closes this custom window if it is currently open.
    /// </summary>
    public void Close()
    {
        if (!IsOpen) return;

        IsOpen = false;
        CustomWindowManager.NotifyClosed(this);
        OnClose();
        OnClosed?.Invoke();
    }

    /// <summary>
    /// Toggles the open/closed state of this custom window.
    /// </summary>
    public void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    /// <summary>
    /// Resets the window position so it auto-places beside the Settings window on next render.
    /// </summary>
    public void ResetPosition()
    {
        HasPosition = false;
    }

    /// <summary>
    /// Resets all <see cref="Settings"/> in this window to their default values.
    /// </summary>
    public void ResetSettings()
    {
        for (int i = 0; i < Settings.Count; i++)
        {
            try { Settings[i]?.Reset(); } catch { }
        }
    }

    /// <summary>
    /// Override in subclasses to run logic when the window opens.
    /// </summary>
    protected virtual void OnOpen() { }

    /// <summary>
    /// Override in subclasses to run logic when the window closes.
    /// </summary>
    protected virtual void OnClose() { }

    /// <summary>
    /// Override in subclasses to run per-frame logic while the window is open.
    /// </summary>
    public virtual void OnUpdate()
    {
        OnUpdateCallback?.Invoke();
    }

    /// <summary>
    /// Override in subclasses to draw custom content inside the scrollable body, advancing <paramref name="y"/>.
    /// </summary>
    public virtual void DrawContent(ref float y, float width)
    {
        if (OnDraw == null) return;

        float pad = ClientConfig.indent;
        float contentW = Mathf.Max(0f, width - (pad * 2f));
        float drawH = CustomContentHeight > 0f
            ? GUIManager.S(CustomContentHeight)
            : Mathf.Max(GUIManager.S(120f), GUIManager.S(BaseHeight > 0f ? BaseHeight - 36f : 220f));

        Rect drawRect = new(pad, y, contentW, drawH);
        OnDraw.Invoke(drawRect);
        y += drawH + ClientConfig.spacing;
    }
}
