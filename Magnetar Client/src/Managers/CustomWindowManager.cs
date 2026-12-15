using Magnetar_Client.Api;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.Modules;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.Core;

/// <summary>
/// Manages rendering, layout, input blocking, and lifecycle of <see cref="CustomWindow"/> windows.
/// </summary>
public static class CustomWindowManager
{
    private static bool _initialized;
    private static readonly List<CustomWindow> _allWindows = new();
    private static readonly List<CustomWindow> _openWindows = new();
    private static readonly Dictionary<int, GUI.WindowFunction> _cachedDelegates = new();

    /// <summary>
    /// Gets a snapshot of currently open custom windows.
    /// </summary>
    public static IReadOnlyList<CustomWindow> OpenWindows => _openWindows;

    /// <summary>
    /// Initializes the <see cref="CustomWindowManager"/> service and hooks module lifecycle events.
    /// </summary>
    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        ServiceRegistry.Register(new CustomWindowService());
        Actions.OnModuleSettingClosed += HandleModuleSettingClosed;
    }

    internal static void Register(CustomWindow window)
    {
        if (window == null) return;
        if (!_allWindows.Contains(window))
        {
            _allWindows.Add(window);
        }
    }

    internal static void NotifyOpened(CustomWindow window)
    {
        if (window == null) return;
        if (!_openWindows.Contains(window))
        {
            _openWindows.Add(window);
        }
    }

    internal static void NotifyClosed(CustomWindow window)
    {
        if (window == null) return;
        _openWindows.Remove(window);
        window.ScrollState.IsDraggingScrollbar = false;
        window.ScrollState.IsTouchDragging = false;
        window.ScrollState.HasTouchStart = false;
    }

    internal static void BringToFront(CustomWindow window)
    {
        if (window == null || !_openWindows.Contains(window)) return;
        _openWindows.Remove(window);
        _openWindows.Add(window);
        GUI.BringWindowToFront(window.WindowId);
    }

    internal static void HandleModuleSettingClosed(Module mod)
    {
        if (mod == null) return;

        for (int i = _openWindows.Count - 1; i >= 0; i--)
        {
            var window = _openWindows[i];
            if (window != null && window.Owner == mod && window.CloseWithSettings && !window.IsPinned)
            {
                window.Close();
            }
        }
    }

    private static GUI.WindowFunction GetWindowDelegate(CustomWindow window)
    {
        if (!_cachedDelegates.TryGetValue(window.WindowId, out var del))
        {
            del = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(
                (Action<int>)(id => DrawWindow(id, window))
            );
            _cachedDelegates[window.WindowId] = del;
        }
        return del;
    }

    private static bool ShouldRenderWindow(CustomWindow window, bool inGui)
    {
        if (window == null || !window.IsOpen) return false;

        if (!inGui)
        {
            return window.ShowOutsideGUI;
        }

        if (window.IsPinned || window.Owner == null || window.ShowOutsideGUI)
        {
            return true;
        }

        if (ClientConfig.CurrentTab != TabType.MODULES) return false;

        if (window.CloseWithSettings)
        {
            return ModuleManager.ActiveSettingsModule == window.Owner && ModuleManager.CurrentWindow == ModuleManager.WindowType.Settings;
        }

        return true;
    }

    private static void RenderWindows(bool outsideGuiPass)
    {
        if (_openWindows.Count == 0) return;

        Event currentEvent = Event.current;
        for (int i = 0; i < _openWindows.Count; i++)
        {
            var window = _openWindows[i];
            if (window == null) continue;
            if (window.ShowOutsideGUI != outsideGuiPass) continue;
            if (!ShouldRenderWindow(window, outsideGuiPass ? ClientConfig.InGUI : true)) continue;

            float targetW = GUIManager.S(Mathf.Max(220f, window.BaseWidth));
            if (!window.HasPosition)
            {
                float initialH = window.BaseHeight > 0f
                    ? GUIManager.S(window.BaseHeight)
                    : GUIManager.S(260f);

                window.WindowRect = ComputeInitialRect(window, targetW, initialH);
                window.HasPosition = true;
                window.ScrollState.ContentHeight = 0f;
                window.ScrollState.TargetContentHeight = 0f;
                window.ScrollState.ScrollY = 0f;
            }
            else
            {
                Rect r = window.WindowRect;
                r.width = targetW;
                window.WindowRect = r;
            }

            Rect winRect = GUI.Window(
                window.WindowId,
                window.WindowRect,
                GetWindowDelegate(window),
                "",
                ThemeManager.SettingsWndowBgStyle
            );

            winRect.x = Mathf.Clamp(winRect.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - winRect.width));
            winRect.y = Mathf.Clamp(winRect.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - winRect.height));
            window.WindowRect = winRect;

            if (winRect.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y))
                || (currentEvent != null && winRect.Contains(currentEvent.mousePosition)))
            {
                if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2)
                    || (currentEvent != null && (currentEvent.type == EventType.MouseDown || currentEvent.rawType == EventType.MouseDown)))
                {
                    Input.ResetInputAxes();
                }
            }
        }
    }

    private static Rect ComputeInitialRect(CustomWindow window, float width, float height)
    {
        float gap = GUIManager.S(12f);
        Module refMod = window.Owner ?? ModuleManager.ActiveSettingsModule;

        if (refMod != null && SettingsWindowDrawer.TryGetSettingsWindowRect(refMod, out Rect settingsRect))
        {
            float y = Mathf.Clamp(settingsRect.y, GUIManager.S(36f), Mathf.Max(GUIManager.S(36f), ClientConfig.NativeHeight - height));

            float rightX = settingsRect.xMax + gap;
            if (rightX + width <= ClientConfig.NativeWidth)
            {
                return new Rect(rightX, y, width, height);
            }

            float leftX = settingsRect.x - width - gap;
            if (leftX >= 0f)
            {
                return new Rect(leftX, y, width, height);
            }
        }

        int indexOffset = Mathf.Max(0, _openWindows.IndexOf(window));
        float step = GUIManager.S(24f) * indexOffset;
        float cx = Mathf.Clamp((ClientConfig.NativeWidth - width) / 2f + step, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - width));
        float cy = Mathf.Clamp((ClientConfig.NativeHeight - height) / 2f + step, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - height));
        return new Rect(cx, cy, width, height);
    }

    private static void DrawWindow(int id, CustomWindow window)
    {
        if (window == null || !window.IsOpen) return;

        Event e = Event.current;
        float windowWidth = window.WindowRect.width;
        ScrollableWindowState scrollState = window.ScrollState;

        ScrollableWindowHelper.BlockClickThrough(windowWidth, window.WindowRect.height, e);

        float headerHeight = ScrollableWindowHelper.GetHeaderHeight();
        float maxWindowHeight = ClientConfig.NativeHeight * Mathf.Clamp(window.MaxHeightPct, 0.25f, 0.95f);

        float btnSize = GUIManager.S(20f);
        float btnGap = GUIManager.S(4f);
        float rightControlsWidth = btnSize + GUIManager.S(8f) + (window.CanPin ? btnSize + btnGap : 0f);

        if (ScrollableWindowHelper.DrawHeader(windowWidth, headerHeight, window.DisplayTitle, rightControlsWidth, true, window.Close, e))
        {
            return;
        }

        if (window.CanPin)
        {
            float closeX = windowWidth - btnSize - GUIManager.S(4f);
            float btnY = (headerHeight - btnSize) / 2f;
            Rect pinRect = new(closeX - btnSize - btnGap, btnY, btnSize, btnSize);
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && pinRect.Contains(e.mousePosition))
            {
                Input.ResetInputAxes();
                e.Use();
                window.IsPinned = !window.IsPinned;
            }
            GUI.Box(pinRect, "P", window.IsPinned ? ThemeManager.SettingOn : ThemeManager.SettingOff);
        }

        if (window.BaseHeight > 0f)
        {
            scrollState.ContentHeight = Mathf.Max(0f, GUIManager.S(window.BaseHeight) - headerHeight);
        }
        else
        {
            scrollState.ContentHeight = Mathf.Lerp(scrollState.ContentHeight, scrollState.TargetContentHeight,
                Time.unscaledDeltaTime * ModuleManager.SettingsScrollLerpSpeed);
            if (Mathf.Abs(scrollState.ContentHeight - scrollState.TargetContentHeight) < 0.5f)
                scrollState.ContentHeight = scrollState.TargetContentHeight;
        }

        float windowHeight = window.BaseHeight > 0f
            ? Mathf.Min(GUIManager.S(window.BaseHeight), maxWindowHeight)
            : Mathf.Min(Mathf.Max(GUIManager.S(80f), scrollState.ContentHeight) + headerHeight, maxWindowHeight);
        float viewHeight = Mathf.Max(1f, windowHeight - headerHeight);

        if (e != null && e.type == EventType.Layout)
        {
            Rect r = window.WindowRect;
            r.height = windowHeight;
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - r.width));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - r.height));
            window.WindowRect = r;
        }

        bool needsScrollbar = scrollState.TargetContentHeight > viewHeight + 0.5f;
        float maxScroll = needsScrollbar ? Mathf.Max(0f, scrollState.TargetContentHeight - viewHeight) : 0f;
        float contentWidth = needsScrollbar ? windowWidth - GUIManager.S(16f) : windowWidth;
        float currentScroll = Mathf.Clamp(scrollState.ScrollY, 0f, maxScroll);

        Rect outRect = new(0, headerHeight, windowWidth, viewHeight);
        currentScroll = ScrollableWindowHelper.HandleScrollInput(scrollState, outRect, currentScroll, maxScroll, needsScrollbar, windowWidth, headerHeight, viewHeight, viewHeight, e);
        scrollState.ScrollY = Mathf.Clamp(currentScroll, 0f, maxScroll);

        DrawSetting.CurrentWindowGroupOffsetY = headerHeight;
        GUI.BeginGroup(outRect);

        float y = ClientConfig.spacing - scrollState.ScrollY;
        float startY = y;

        ScrollableWindowHelper.DrawSettingsList(window.Settings, ref y, contentWidth, BindMultiSelectRouting);
        window.DrawContent(ref y, contentWidth);

        float actualHeightDrawn = Mathf.Max(0f, y - startY);
        scrollState.TargetContentHeight = actualHeightDrawn;

        float dynamicMaxScroll = Mathf.Max(0f, actualHeightDrawn - viewHeight);
        if (scrollState.ScrollY > dynamicMaxScroll)
        {
            scrollState.ScrollY = dynamicMaxScroll;
        }

        if (DrawSetting.OnPostDraw != null)
        {
            DrawSetting.OnPostDraw.Invoke();
            DrawSetting.OnPostDraw = null;
        }

        GUI.EndGroup();

        if (needsScrollbar)
        {
            ScrollableWindowHelper.DrawScrollbar(scrollState, windowWidth, headerHeight, viewHeight, viewHeight, scrollState.ScrollY, dynamicMaxScroll);
        }
    }

    private static void BindMultiSelectRouting(BaseMultiSelectSetting multiSet)
    {
        multiSet.OnWindowOpen = () =>
        {
            MultiSelectWindowDrawer.ActiveMultiSelect = multiSet;
            ModuleManager.CurrentWindow = ModuleManager.WindowType.SelectionGUI;
            AnimationHandler.SwitchView(ModuleManager.Group, ModuleManager.WindowType.SelectionGUI.ToString());
        };
    }

    private class CustomWindowService : IUpdatable, IRenderable, IMenuRenderable, ICloseHandler
    {
        public string Name => "CustomWindowManager";
        public int Priority => ServicePriority.Modules - 1;

        public void OnUpdate()
        {
            for (int i = 0; i < _openWindows.Count; i++)
            {
                var window = _openWindows[i];
                if (window != null && window.IsOpen)
                {
                    window.OnUpdate();
                }
            }
        }

        public void OnGUI()
        {
            RenderWindows(outsideGuiPass: true);
        }

        public void OnMenuGUI()
        {
            RenderWindows(outsideGuiPass: false);
        }

        public bool OnEscapePressed()
        {
            if (DrawSetting.IsFocused || ModuleManager.CurrentWindow == ModuleManager.WindowType.SelectionGUI)
            {
                return false;
            }

            for (int i = _openWindows.Count - 1; i >= 0; i--)
            {
                var window = _openWindows[i];
                if (window != null && window.IsOpen && !window.IsPinned && ShouldRenderWindow(window, inGui: true))
                {
                    window.Close();
                    return true;
                }
            }

            return false;
        }

        public bool CanClose()
        {
            for (int i = 0; i < _openWindows.Count; i++)
            {
                var window = _openWindows[i];
                if (window != null && window.IsOpen && !window.IsPinned && ShouldRenderWindow(window, inGui: true))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
