using Magnetar_Client.Modules;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.Core.ModuleManager_;

internal static class SettingsWindowDrawer
{
    private static readonly Dictionary<Modules.Module, Rect> _settingsPositions = new();
    private static readonly Dictionary<Modules.Module, ScrollableWindowState> _scrollStates = new();
    private static readonly Dictionary<Modules.Module, GUI.WindowFunction> _cachedSettingsDelegates = new();
    private static Modules.Module _lastActiveModule;
    private static readonly Dictionary<Modules.Module, float> _cachedTargetWidths = new();

    internal static void InvalidateTargetWidth(Modules.Module mod)
    {
        if (mod != null) _cachedTargetWidths.Remove(mod);
    }

    internal static void InvalidateTargetWidths()
    {
        _cachedTargetWidths.Clear();
    }

    private static ScrollableWindowState GetScrollState(Modules.Module mod)
    {
        if (!_scrollStates.TryGetValue(mod, out var state))
        {
            state = new ScrollableWindowState();
            _scrollStates[mod] = state;
        }
        return state;
    }

    internal static bool TryGetSettingsWindowRect(Modules.Module mod, out Rect rect)
    {
        if (mod != null && _settingsPositions.TryGetValue(mod, out rect))
        {
            return true;
        }
        rect = default;
        return false;
    }

    private static GUI.WindowFunction GetSettingsDelegate(Modules.Module mod)
    {
        if (!_cachedSettingsDelegates.TryGetValue(mod, out var del))
        {
            del = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(
                (Action<int>)(id => DrawSettingsWindow(id, mod))
            );
            _cachedSettingsDelegates[mod] = del;
        }
        return del;
    }

    public static void Render(Event currentEvent)
    {
        Modules.Module targetMod = ModuleManager.ActiveSettingsModule;
        float viewAlpha = AnimationHandler.GetViewAlpha(ModuleManager.Group, ModuleManager.WindowType.Settings.ToString());

        if (targetMod != null)
        {
            _lastActiveModule = targetMod;
        }
        else if (viewAlpha > 0.001f && _lastActiveModule != null)
        {
            targetMod = _lastActiveModule;
        }
        else
        {
            _lastActiveModule = null;
            if (DrawSetting.ActiveDropdownId != -1) DrawSetting.ResetDropdownState();
            return;
        }

        if (targetMod == null) return;

        float currentAlpha = AnimationHandler.CurrentEasedAlpha * viewAlpha;
        if (currentAlpha <= 0.001f) return;

        Color prevColor = GUI.color;
        GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * currentAlpha);

        int settingsId = Mathf.Abs(targetMod.GetHashCode()) + 1000;
        if (!_cachedTargetWidths.TryGetValue(targetMod, out float targetWidth))
        {
            targetWidth = CalculateTargetWidth(targetMod);
            _cachedTargetWidths[targetMod] = targetWidth;
        }

        if (!_settingsPositions.ContainsKey(targetMod) || ModuleManager.resetWindowPos)
        {
            ModuleManager.resetWindowPos = false;
            _cachedTargetWidths.Remove(targetMod);
            float popupHeight = GUIManager.S(25f);

            _settingsPositions[targetMod] = new Rect(
                (ClientConfig.NativeWidth / 2f) - (targetWidth / 2f),
                (ClientConfig.NativeHeight / 2f) - (popupHeight / 2f),
                targetWidth,
                popupHeight
            );

            var state = GetScrollState(targetMod);
            state.ContentHeight = 0f;
            state.TargetContentHeight = 0f;
        }
        else
        {
            Rect currentRect = _settingsPositions[targetMod];
            if (Mathf.Abs(currentRect.width - targetWidth) > 0.5f)
            {
                float newWidth = Mathf.Lerp(currentRect.width, targetWidth, Time.deltaTime * ModuleManager.PopupSpeed);
                float widthDiff = newWidth - currentRect.width;

                currentRect.width = newWidth;
                currentRect.x -= widthDiff / 2f;
                _settingsPositions[targetMod] = currentRect;
            }
        }

        // 1. Draw Window
        Rect winRect = GUI.Window(
            settingsId,
            _settingsPositions[targetMod],
            GetSettingsDelegate(targetMod),
            "",
            ThemeManager.SettingsWndowBgStyle
        );

        // 2. Clamp window strictly within screen bounds
        float maxX = Mathf.Max(0f, ClientConfig.NativeWidth - winRect.width);
        float maxY = Mathf.Max(0f, ClientConfig.NativeHeight - winRect.height);

        winRect.x = Mathf.Clamp(winRect.x, 0f, maxX);
        winRect.y = Mathf.Clamp(winRect.y, 0f, maxY);

        _settingsPositions[targetMod] = winRect;
        LockUI.TrackWindowRect(winRect);

        GUI.color = prevColor;
    }

    private static void DrawSettingsWindow(int id, Modules.Module mod)
    {
        Color prevColor = GUI.color;
        Color prevContentColor = GUI.contentColor;
        float viewAlpha = AnimationHandler.GetViewAlpha(ModuleManager.Group, ModuleManager.WindowType.Settings.ToString());
        float currentAlpha = AnimationHandler.CurrentEasedAlpha * viewAlpha;

        GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * currentAlpha);
        GUI.contentColor = new Color(prevContentColor.r, prevContentColor.g, prevContentColor.b, prevContentColor.a * currentAlpha);

        ModuleManager.ActiveSettingsModule = mod;
        float windowWidth = _settingsPositions[mod].width;

        float headerHeight = ScrollableWindowHelper.GetHeaderHeight();
        float maxWindowHeight = ClientConfig.NativeHeight * ModuleManager.MaxSettingsWindowHeightPct;
        float maxViewHeight = maxWindowHeight - headerHeight;

        ScrollableWindowState scrollState = GetScrollState(mod);
        Event e = Event.current;

        float closeBtnSize = GUIManager.S(20f);
        if (ScrollableWindowHelper.DrawHeader(
            windowWidth,
            headerHeight,
            Translate(mod.Name),
            closeBtnSize + GUIManager.S(10f),
            GUIManager.ShowMobileButtons,
            ModuleManager.CloseModuleSettings,
            e))
        {
            return;
        }

        scrollState.ContentHeight = Mathf.Lerp(scrollState.ContentHeight, scrollState.TargetContentHeight,
            Time.unscaledDeltaTime * ModuleManager.SettingsScrollLerpSpeed);

        if (Mathf.Abs(scrollState.ContentHeight - scrollState.TargetContentHeight) < 0.5f)
            scrollState.ContentHeight = scrollState.TargetContentHeight;

        float contentHeight = scrollState.ContentHeight;
        float windowHeight = Mathf.Min(contentHeight + headerHeight, maxWindowHeight);
        float viewHeight = windowHeight - headerHeight;

        if (e.type == EventType.Layout)
        {
            Rect r = _settingsPositions[mod];
            float prevHeight = r.height;
            r.height = windowHeight;
            if (prevHeight > 0 && Mathf.Abs(windowHeight - prevHeight) > 0.1f)
            {
                r.y -= (windowHeight - prevHeight) / 2f;
            }

            // Clamp on dynamic resize
            r.x = Mathf.Clamp(r.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - r.width));
            r.y = Mathf.Clamp(r.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - r.height));

            _settingsPositions[mod] = r;
        }

        bool needsScrollbar = scrollState.TargetContentHeight > maxViewHeight;
        float maxScroll = needsScrollbar ? (scrollState.TargetContentHeight - maxViewHeight) : 0f;
        float contentWidth = needsScrollbar ? windowWidth - GUIManager.S(16f) : windowWidth;
        float currentScroll = Mathf.Clamp(scrollState.ScrollY, 0f, maxScroll);
        scrollState.ScrollY = currentScroll;

        Rect outRect = new(0, headerHeight, windowWidth, viewHeight);

        // Unified Scroll Handling (Mouse Wheel + Mobile Touch Drag + Scrollbar Drag)
        currentScroll = ScrollableWindowHelper.HandleScrollInput(
            scrollState, outRect, currentScroll, maxScroll, needsScrollbar, windowWidth, headerHeight, viewHeight, maxViewHeight, e);

        // Ensure clamped after input
        currentScroll = Mathf.Clamp(currentScroll, 0f, maxScroll);
        scrollState.ScrollY = currentScroll;

        DrawSetting.CurrentWindowGroupOffsetY = headerHeight;
        GUI.BeginGroup(outRect);
        float actualHeightDrawn = DrawSettingsBody(mod, -currentScroll, contentWidth);

        // Update target content height and immediately clamp if content shrunk this frame
        scrollState.TargetContentHeight = actualHeightDrawn;
        float dynamicMaxScroll = Mathf.Max(0f, actualHeightDrawn - maxViewHeight);
        if (currentScroll > dynamicMaxScroll)
        {
            currentScroll = dynamicMaxScroll;
            scrollState.ScrollY = currentScroll;
        }

        if (DrawSetting.OnPostDraw != null)
        {
            DrawSetting.OnPostDraw.Invoke();
            DrawSetting.OnPostDraw = null;
        }
        GUI.EndGroup();

        if (needsScrollbar)
        {
            ScrollableWindowHelper.DrawScrollbar(scrollState, windowWidth, headerHeight, viewHeight, maxViewHeight, currentScroll, dynamicMaxScroll);
        }

        GUI.color = prevColor;
        GUI.contentColor = prevContentColor;
    }

    private static float CalculateTargetWidth(Modules.Module mod)
    {
        float maxNameWidth = 0f;
        if (mod.Settings != null)
        {
            bool skipCategory = false;
            foreach (var setting in mod.Settings)
            {
                if (setting == null) continue;
                if (setting is CategorySetting catSet)
                {
                    skipCategory = !catSet.IsVisible;
                    if (skipCategory) continue;
                }
                else if (setting is EndCategorySetting)
                {
                    skipCategory = false;
                    continue;
                }

                if (skipCategory || !setting.IsVisible || string.IsNullOrEmpty(setting.Name)) continue;
                float w = ThemeManager.SettingLabelStyle.CalcSize(new GUIContent(Translate(setting.Name))).x;
                if (w > maxNameWidth) maxNameWidth = w;
                if (setting is StyleSetting styleSet)
                {
                    foreach (var child in styleSet.ChildSettings)
                    {
                        if (child == null || !child.IsVisible || string.IsNullOrEmpty(child.Name)) continue;
                        float cw = ThemeManager.SettingLabelStyle.CalcSize(new GUIContent(Translate(child.Name))).x;
                        if (cw > maxNameWidth) maxNameWidth = cw;
                    }
                }
            }
        }

        string[] builtIns = { "Hold Mode", "Enabled", "KeyBind" };
        foreach (var b in builtIns)
        {
            float w = ThemeManager.SettingLabelStyle.CalcSize(new GUIContent(Translate(b))).x;
            if (w > maxNameWidth) maxNameWidth = w;
        }

        float calculatedWidth = ClientConfig.indent + maxNameWidth + GUIManager.S(35f) + ClientConfig.SettingWidth + ClientConfig.indent;
        return Mathf.Max(ModuleManager.SettingsWidth, Mathf.Max(mod.SettingsWidth, calculatedWidth));
    }

    private static float DrawSettingsBody(Modules.Module mod, float y, float width)
    {
        float startY = y;
        y += 3 * ClientConfig.spacing;

        float descriptionWidth = width - (ClientConfig.indent * 2);
        string translatedDescription = Translate(mod.Description);

        float calculatedHeight = ThemeManager.SettingsDescriptionStyle.CalcHeight(new GUIContent(translatedDescription), descriptionWidth);
        GUI.Label(new Rect(ClientConfig.indent, y, descriptionWidth, calculatedHeight), translatedDescription, ThemeManager.SettingsDescriptionStyle);
        y += calculatedHeight + ClientConfig.spacing;

        if (!string.IsNullOrEmpty(mod.Author))
        {
            float authorLineHeight = GUIManager.S(18f);
            GUI.Label(new Rect(ClientConfig.indent, y, width - (ClientConfig.indent * 2), authorLineHeight), "by " + mod.Author, ThemeManager.SettingAuthorStyle);
            y += authorLineHeight + ClientConfig.spacing;
        }

        ScrollableWindowHelper.DrawSettingsList(mod.Settings, ref y, width, BindMultiSelectRouting);

        MiscDrawing.Seperator(ref y, width, ClientConfig.indent, ClientConfig.spacing, Translate("KeyBind"));

        Event e = Event.current;

#if ANDROID
        bool wasDragging = GetScrollState(mod).IsTouchDragging;
        bool isLeftClick = (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) && e.button == 0 && !wasDragging;
#else
        bool isLeftClick = e.type == EventType.MouseDown && e.button == 0;
#endif

        mod.KeyBind.Draw(ref y, width);

        float resetBtnW = GUIManager.S(22f);
        float gap = GUIManager.S(6f);
        float elemH = ClientConfig.elementHeight;
        float labelWidth = Mathf.Max(width * 0.40f, width - ClientConfig.indent * 2 - ClientConfig.SettingWidth - resetBtnW - gap);

        // --- Hold Mode Toggle Row ---
        GUI.Label(new Rect(ClientConfig.indent, y, labelWidth, elemH), Translate("Hold Mode"), ThemeManager.SettingLabelStyle);

        Rect holdRect = new(width - ClientConfig.indent - resetBtnW - gap - ClientConfig.SettingWidth, y, ClientConfig.SettingWidth, elemH);
        Rect holdResetRect = new(width - ClientConfig.indent - resetBtnW, y, resetBtnW, elemH);

        GUI.Box(holdRect, mod.HoldMode ? Translate("ON") : Translate("OFF"), mod.HoldMode ? ThemeManager.SettingOn : ThemeManager.SettingOff);
        if (holdRect.Contains(e.mousePosition) && isLeftClick)
        {
            mod.HoldMode = !mod.HoldMode;
            e.Use();
        }

        if (GUI.Button(holdResetRect, Setting.ResetSymbol, ThemeManager.ResetButtonStyle))
        {
            mod.HoldMode = mod.DefaultHoldMode;
            e.Use();
        }

        y += elemH + ClientConfig.spacing;

        // --- Enabled Toggle Row ---
        GUI.Label(new Rect(ClientConfig.indent, y, labelWidth, elemH), Translate("Enabled"), ThemeManager.SettingLabelStyle);

        Rect enabledRect = new(width - ClientConfig.indent - resetBtnW - gap - ClientConfig.SettingWidth, y, ClientConfig.SettingWidth, elemH);
        Rect enabledResetRect = new(width - ClientConfig.indent - resetBtnW, y, resetBtnW, elemH);

        GUI.Box(enabledRect, mod.Active ? Translate("ON") : Translate("OFF"), mod.Active ? ThemeManager.SettingOn : ThemeManager.SettingOff);
        if (enabledRect.Contains(e.mousePosition) && isLeftClick)
        {
            if (Api.ModuleFilterRegistry.IsAllowed(mod)) mod.Toggle();
            e.Use();
        }

        if (GUI.Button(enabledResetRect, Setting.ResetSymbol, ThemeManager.ResetButtonStyle))
        {
            if (mod.Active != mod.DefaultActive)
            {
                if (Api.ModuleFilterRegistry.IsAllowed(mod)) mod.Toggle();
            }
            e.Use();
        }

        y += elemH + ClientConfig.spacing;

        return y - startY;
    }

    private static void BindMultiSelectRouting(BaseMultiSelectSetting multiSet)
    {
        multiSet.OnWindowOpen = () =>
        {
            DrawSetting.ResetInputBind();
            MultiSelectWindowDrawer.ActiveMultiSelect = multiSet;
            DrawSetting.manualScrollY = 0f;
            DrawSetting.targetScrollY = 0f;
            DrawSetting.multiSelectSearchQuery = "";
            ModuleManager.resetWindowPos = true;
            ModuleManager.CurrentWindow = ModuleManager.WindowType.SelectionGUI;
            AnimationHandler.SwitchView(ModuleManager.Group, ModuleManager.CurrentWindow.ToString());
        };
    }
}