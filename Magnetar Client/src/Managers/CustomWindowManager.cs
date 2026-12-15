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
    private static CustomWindow _draggingScrollbarWindow;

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
        if (_draggingScrollbarWindow == window)
        {
            _draggingScrollbarWindow = null;
        }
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
                window.ContentHeight = 0f;
                window.TargetContentHeight = 0f;
                window.ScrollY = 0f;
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

        if (e != null)
        {
            Rect localWindowRect = new(0, 0, windowWidth, window.WindowRect.height);
            if (localWindowRect.Contains(e.mousePosition))
            {
                if (e.type == EventType.MouseDown || e.rawType == EventType.MouseDown
                    || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
                {
                    Input.ResetInputAxes();
                }
            }
        }

#if ANDROID
        float headerHeight = GUIManager.S(26f) * 1.30f;
#else
        float headerHeight = GUIManager.S(26f);
#endif
        float maxWindowHeight = ClientConfig.NativeHeight * Mathf.Clamp(window.MaxHeightPct, 0.25f, 0.95f);
        float maxViewHeight = maxWindowHeight - headerHeight;

        float btnSize = GUIManager.S(20f);
        float btnGap = GUIManager.S(4f);
        float rightControlsWidth = btnSize + GUIManager.S(8f) + (window.CanPin ? btnSize + btnGap : 0f);

        GUI.DragWindow(new Rect(0, 0, Mathf.Max(0f, windowWidth - rightControlsWidth), headerHeight));
        GUI.Box(new Rect(0, 0, windowWidth, headerHeight), window.DisplayTitle, ThemeManager.SettingsWndowStyle);

        float closeX = windowWidth - btnSize - GUIManager.S(4f);
        float btnY = (headerHeight - btnSize) / 2f;
        Rect closeRect = new(closeX, btnY, btnSize, btnSize);
        if (e != null && e.type == EventType.MouseDown && e.button == 0 && closeRect.Contains(e.mousePosition))
        {
            Input.ResetInputAxes();
            e.Use();
            window.Close();
            return;
        }
        GUI.Box(closeRect, "✕", ThemeManager.CloseButtonStyle);

        if (window.CanPin)
        {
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
            window.ContentHeight = Mathf.Max(0f, GUIManager.S(window.BaseHeight) - headerHeight);
        }
        else
        {
            window.ContentHeight = Mathf.Lerp(window.ContentHeight, window.TargetContentHeight,
                Time.unscaledDeltaTime * ModuleManager.SettingsScrollLerpSpeed);
            if (Mathf.Abs(window.ContentHeight - window.TargetContentHeight) < 0.5f)
                window.ContentHeight = window.TargetContentHeight;
        }

        float windowHeight = window.BaseHeight > 0f
            ? Mathf.Min(GUIManager.S(window.BaseHeight), maxWindowHeight)
            : Mathf.Min(Mathf.Max(GUIManager.S(80f), window.ContentHeight) + headerHeight, maxWindowHeight);
        float viewHeight = Mathf.Max(1f, windowHeight - headerHeight);

        if (e != null && e.type == EventType.Layout)
        {
            Rect r = window.WindowRect;
            r.height = windowHeight;
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - r.width));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - r.height));
            window.WindowRect = r;
        }

        bool needsScrollbar = window.TargetContentHeight > viewHeight + 0.5f;
        float maxScroll = needsScrollbar ? Mathf.Max(0f, window.TargetContentHeight - viewHeight) : 0f;
        float contentWidth = needsScrollbar ? windowWidth - GUIManager.S(16f) : windowWidth;
        float currentScroll = Mathf.Clamp(window.ScrollY, 0f, maxScroll);

        Rect outRect = new(0, headerHeight, windowWidth, viewHeight);
        currentScroll = HandleScrollInput(window, outRect, currentScroll, maxScroll, needsScrollbar, windowWidth, headerHeight, viewHeight, e);
        window.ScrollY = Mathf.Clamp(currentScroll, 0f, maxScroll);

        DrawSetting.CurrentWindowGroupOffsetY = headerHeight;
        GUI.BeginGroup(outRect);

        float y = ClientConfig.spacing - window.ScrollY;
        float startY = y;

        DrawWindowSettings(window, ref y, contentWidth);
        window.DrawContent(ref y, contentWidth);

        float actualHeightDrawn = Mathf.Max(0f, y - startY);
        window.TargetContentHeight = actualHeightDrawn;

        float dynamicMaxScroll = Mathf.Max(0f, actualHeightDrawn - viewHeight);
        if (window.ScrollY > dynamicMaxScroll)
        {
            window.ScrollY = dynamicMaxScroll;
        }

        if (DrawSetting.OnPostDraw != null)
        {
            DrawSetting.OnPostDraw.Invoke();
            DrawSetting.OnPostDraw = null;
        }

        GUI.EndGroup();

        if (needsScrollbar)
        {
            DrawScrollbar(windowWidth, headerHeight, viewHeight, window.TargetContentHeight, window.ScrollY, dynamicMaxScroll);
        }
    }

    private static void DrawWindowSettings(CustomWindow window, ref float y, float width)
    {
        if (window.Settings == null || window.Settings.Count == 0) return;

        bool skipSettings = false;
        for (int i = 0; i < window.Settings.Count; i++)
        {
            var setting = window.Settings[i];
            if (setting == null) continue;

            if (setting is CategorySetting catSet)
            {
                if (!catSet.IsVisible) continue;
                catSet.IsExpanded = MiscDrawing.Seperator(ref y, width, ClientConfig.indent, ClientConfig.spacing, Translate(catSet.Name), true, catSet.IsExpanded, tooltipSetting: catSet);
                skipSettings = !catSet.IsExpanded;
                if (skipSettings) y -= ClientConfig.spacing / 2f;
                continue;
            }
            else if (setting is EndCategorySetting)
            {
                skipSettings = false;
                continue;
            }

            if (skipSettings || !setting.IsVisible) continue;

            BindNestedMultiSelectRouting(setting);
            setting.Draw(ref y, width);
        }
    }

    private static void BindNestedMultiSelectRouting(Setting setting)
    {
        if (setting is BaseMultiSelectSetting multiSet)
        {
            multiSet.OnWindowOpen = () =>
            {
                MultiSelectWindowDrawer.ActiveMultiSelect = multiSet;
                ModuleManager.CurrentWindow = ModuleManager.WindowType.SelectionGUI;
                AnimationHandler.SwitchView(ModuleManager.Group, ModuleManager.WindowType.SelectionGUI.ToString());
            };
        }
        else if (setting is SectionSetting secSet)
        {
            foreach (var sectionInstance in secSet.Sections)
            {
                if (sectionInstance?.ChildSettings == null) continue;
                foreach (var child in sectionInstance.ChildSettings)
                {
                    BindNestedMultiSelectRouting(child);
                }
            }
        }
        else if (setting is StyleSetting styleSet)
        {
            foreach (var child in styleSet.ChildSettings)
            {
                BindNestedMultiSelectRouting(child);
            }
        }
    }

    private static float HandleScrollInput(
        CustomWindow window,
        Rect outRect,
        float currentScroll,
        float maxScroll,
        bool needsScrollbar,
        float windowWidth,
        float headerHeight,
        float viewHeight,
        Event e)
    {
        if (!needsScrollbar || e == null) return 0f;

        if (outRect.Contains(e.mousePosition) && e.type == EventType.ScrollWheel)
        {
            if (DrawSetting.ActiveDropdownId != -1 && DrawSetting.ActiveDropdownWindowRect.Contains(e.mousePosition))
            {
                return currentScroll;
            }

            if (DrawSetting.ActiveDropdownId != -1)
            {
                DrawSetting.ResetDropdownState();
            }

            currentScroll = Mathf.Clamp(currentScroll + e.delta.y * ModuleManager.ScrollSensitivity, 0f, maxScroll);
            e.Use();
            return currentScroll;
        }

        float trackX = windowWidth - GUIManager.S(14f);
        float trackY = headerHeight + GUIManager.S(5f);
        float trackHeight = viewHeight - GUIManager.S(10f);
        float handleHeight = Mathf.Max(GUIManager.S(20f), (viewHeight / Mathf.Max(1f, window.TargetContentHeight)) * trackHeight);
        Rect scrollbarHitBox = new(trackX - GUIManager.S(10f), trackY, GUIManager.S(25f), trackHeight);

        if (e.type == EventType.MouseDown && e.button == 0 && scrollbarHitBox.Contains(e.mousePosition))
        {
            _draggingScrollbarWindow = window;
            float clickPct = Mathf.Clamp01((e.mousePosition.y - trackY - (handleHeight / 2f)) / Mathf.Max(1f, trackHeight - handleHeight));
            currentScroll = clickPct * maxScroll;
            e.Use();
            return currentScroll;
        }

        if (_draggingScrollbarWindow == window)
        {
            if (Input.GetMouseButton(0))
            {
                float dragPct = Mathf.Clamp01((e.mousePosition.y - trackY - (handleHeight / 2f)) / Mathf.Max(1f, trackHeight - handleHeight));
                currentScroll = dragPct * maxScroll;
                if (e.isMouse && e.type != EventType.Repaint && e.type != EventType.Layout)
                {
                    e.Use();
                }
                return currentScroll;
            }

            _draggingScrollbarWindow = null;
        }

        return currentScroll;
    }

    private static void DrawScrollbar(float windowWidth, float headerHeight, float viewHeight, float targetContentHeight, float currentScroll, float maxScroll)
    {
        float trackX = windowWidth - GUIManager.S(14f);
        float trackY = headerHeight + GUIManager.S(5f);
        float trackHeight = viewHeight - GUIManager.S(10f);
        float handleWidth = GUIManager.S(8f);
        float handleHeight = Mathf.Max(GUIManager.S(20f), (viewHeight / Mathf.Max(1f, targetContentHeight)) * trackHeight);
        float scrollPct = maxScroll > 0f ? currentScroll / maxScroll : 0f;
        float handleY = trackY + scrollPct * (trackHeight - handleHeight);

        GUI.Box(new Rect(trackX + (handleWidth / 2f) - 1f, trackY, 2f, trackHeight), "", ThemeManager.SeparatorStyle);
        GUI.Box(new Rect(trackX, handleY, handleWidth, handleHeight), "", ThemeManager.SettingOn);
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
