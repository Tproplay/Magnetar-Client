using Magnetar_Client.Core;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.UI.WindowDrawing;

/// <summary>
/// Shared per-window scroll, animation, and touch-drag state for scrollable IMGUI windows.
/// </summary>
internal sealed class ScrollableWindowState
{
    public float ScrollY;
    public float ContentHeight;
    public float TargetContentHeight;
    public bool IsDraggingScrollbar;

    public bool HasTouchStart;
    public float TouchStartY;
    public float TouchStartScroll;
    public bool IsTouchDragging;
}

/// <summary>
/// Shared chrome, input blocking, scrolling, and settings-list helpers for <c>GUI.Window</c> drawers.
/// </summary>
internal static class ScrollableWindowHelper
{
    public static float GetHeaderHeight()
    {
#if ANDROID
        return GUIManager.S(26f) * 1.30f;
#else
        return GUIManager.S(26f);
#endif
    }

    public static void BlockClickThrough(float windowWidth, float windowHeight, Event e)
    {
        if (e == null) return;

        Rect localWindowRect = new(0f, 0f, windowWidth, windowHeight);
        if (!localWindowRect.Contains(e.mousePosition)) return;

        if (e.type == EventType.MouseDown || e.rawType == EventType.MouseDown
            || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
        {
            Input.ResetInputAxes();
        }
    }

    public static bool DrawHeader(
        float windowWidth,
        float headerHeight,
        string title,
        float rightControlsWidth,
        bool showCloseButton,
        Action onClose,
        Event e)
    {
        GUI.DragWindow(new Rect(0f, 0f, Mathf.Max(0f, windowWidth - rightControlsWidth), headerHeight));
        GUI.Box(new Rect(0f, 0f, windowWidth, headerHeight), title, ThemeManager.SettingsWndowStyle);

        if (!showCloseButton || onClose == null) return false;

        float btnSize = GUIManager.S(20f);
        float btnY = (headerHeight - btnSize) / 2f;
        float btnX = windowWidth - btnSize - GUIManager.S(4f);
        Rect closeRect = new(btnX, btnY, btnSize, btnSize);

        if (e != null && e.type == EventType.MouseDown && e.button == 0 && closeRect.Contains(e.mousePosition))
        {
            Input.ResetInputAxes();
            e.Use();
            onClose();
            return true;
        }

        GUI.Box(closeRect, "✕", ThemeManager.CloseButtonStyle);
        return false;
    }

    public static float HandleScrollInput(
        ScrollableWindowState state,
        Rect outRect,
        float currentScroll,
        float maxScroll,
        bool needsScrollbar,
        float windowWidth,
        float headerHeight,
        float viewHeight,
        float maxViewHeight,
        Event e)
    {
        if (!needsScrollbar || state == null || e == null)
        {
            if (state != null)
            {
                state.IsDraggingScrollbar = false;
                state.IsTouchDragging = false;
                state.HasTouchStart = false;
            }
            return 0f;
        }

        // 1. Mouse ScrollWheel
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

        // 2. Direct Scrollbar Dragging
        float trackX = windowWidth - GUIManager.S(14f);
        float trackY = headerHeight + GUIManager.S(5f);
        float trackHeight = viewHeight - GUIManager.S(10f);
        float handleHeight = Mathf.Max(GUIManager.S(20f), (maxViewHeight / Mathf.Max(1f, state.TargetContentHeight)) * trackHeight);
        Rect scrollbarHitBox = new(trackX - GUIManager.S(10f), trackY, GUIManager.S(25f), trackHeight);

        if (e.type == EventType.MouseDown && e.button == 0 && scrollbarHitBox.Contains(e.mousePosition))
        {
            state.IsDraggingScrollbar = true;
            float clickPct = Mathf.Clamp01((e.mousePosition.y - trackY - (handleHeight / 2f)) / Mathf.Max(1f, trackHeight - handleHeight));
            currentScroll = clickPct * maxScroll;
            e.Use();
            return currentScroll;
        }

        if (state.IsDraggingScrollbar)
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

            state.IsDraggingScrollbar = false;
        }

        // 3. Touch Drag Scrolling
#if ANDROID
        bool canTouchScroll = !DrawSetting.IsFocused && !state.IsDraggingScrollbar;
#else
        bool canTouchScroll = !DrawSetting.IsFocused && !state.IsDraggingScrollbar && Input.touchSupported && Input.touchCount > 0;
#endif

        if (canTouchScroll)
        {
            if (e.type == EventType.MouseDown && outRect.Contains(e.mousePosition) && !scrollbarHitBox.Contains(e.mousePosition))
            {
                state.TouchStartY = e.mousePosition.y;
                state.TouchStartScroll = currentScroll;
                state.HasTouchStart = true;
                state.IsTouchDragging = false;
            }
            else if ((e.type == EventType.MouseDrag || Input.GetMouseButton(0)) && state.HasTouchStart)
            {
                float deltaY = state.TouchStartY - e.mousePosition.y;
                if (Mathf.Abs(deltaY) > GUIManager.S(6f) || state.IsTouchDragging)
                {
                    state.IsTouchDragging = true;
                    MobileInputHandler.Reset();
                    currentScroll = Mathf.Clamp(state.TouchStartScroll + deltaY, 0f, maxScroll);
                    if (e.type == EventType.MouseDrag) e.Use();
                }
            }
            else if (e.rawType == EventType.MouseUp || e.type == EventType.MouseUp || !Input.GetMouseButton(0))
            {
                state.IsTouchDragging = false;
                state.HasTouchStart = false;
            }
        }
        else if (e.rawType == EventType.MouseUp || e.type == EventType.MouseUp || !Input.GetMouseButton(0))
        {
            state.IsTouchDragging = false;
            state.HasTouchStart = false;
        }

        return currentScroll;
    }

    public static void DrawScrollbar(
        ScrollableWindowState state,
        float windowWidth,
        float headerHeight,
        float viewHeight,
        float maxViewHeight,
        float currentScroll,
        float maxScroll)
    {
        float trackX = windowWidth - GUIManager.S(14f);
        float trackY = headerHeight + GUIManager.S(5f);
        float trackHeight = viewHeight - GUIManager.S(10f);

        float handleHeight = Mathf.Max(GUIManager.S(20f), (maxViewHeight / Mathf.Max(1f, state.TargetContentHeight)) * trackHeight);
        float scrollPct = maxScroll > 0f ? currentScroll / maxScroll : 0f;
        float handleY = trackY + scrollPct * (trackHeight - handleHeight);

        GUI.Box(new Rect(trackX + GUIManager.S(5f), trackY, GUIManager.S(2f), trackHeight), "", ThemeManager.SeparatorStyle);
        GUI.Box(
            new Rect(trackX, handleY, GUIManager.S(12f), handleHeight),
            "",
            state.IsDraggingScrollbar ? ThemeManager.CategoryModuleOnStyle : ThemeManager.CategoryModuleOffStyle
        );
    }

    public static void DrawSettingsList(
        IList<Setting.Setting> settings,
        ref float y,
        float width,
        Action<BaseMultiSelectSetting> bindMultiSelect)
    {
        if (settings == null || settings.Count == 0) return;

        bool skipSettings = false;
        bool skipCategory = false;

        for (int i = 0; i < settings.Count; i++)
        {
            var setting = settings[i];
            if (setting == null) continue;

            if (setting is CategorySetting catSet)
            {
                if (!catSet.IsVisible)
                {
                    skipCategory = true;
                    skipSettings = true;
                    continue;
                }

                skipCategory = false;
                catSet.IsExpanded = MiscDrawing.Seperator(
                    ref y,
                    width,
                    ClientConfig.indent,
                    ClientConfig.spacing,
                    Translate(catSet.Name),
                    true,
                    catSet.IsExpanded,
                    tooltipSetting: catSet
                );
                skipSettings = !catSet.IsExpanded;
                if (skipSettings) y -= ClientConfig.spacing / 2f;
                continue;
            }
            else if (setting is EndCategorySetting)
            {
                skipCategory = false;
                skipSettings = false;
                continue;
            }

            if (skipCategory || skipSettings || !setting.IsVisible) continue;

            if (bindMultiSelect != null)
            {
                BindNestedMultiSelectRouting(setting, bindMultiSelect);
            }

            setting.Draw(ref y, width);
        }
    }

    private static void BindNestedMultiSelectRouting(Setting.Setting setting, Action<BaseMultiSelectSetting> bindMultiSelect)
    {
        if (setting is BaseMultiSelectSetting multiSet)
        {
            bindMultiSelect(multiSet);
        }
        else if (setting is SectionSetting secSet)
        {
            foreach (var sectionInstance in secSet.Sections)
            {
                if (sectionInstance?.ChildSettings == null) continue;
                foreach (var child in sectionInstance.ChildSettings)
                {
                    if (child != null) BindNestedMultiSelectRouting(child, bindMultiSelect);
                }
            }
        }
        else if (setting is StyleSetting styleSet)
        {
            foreach (var child in styleSet.ChildSettings)
            {
                if (child != null) BindNestedMultiSelectRouting(child, bindMultiSelect);
            }
        }
    }
}
