using System;
using System.Collections.Generic;
using Magnetar_Client.Modules;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Utils;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.Core.HUDManager_;

public static class HUDButtonsDrawer
{
    private const float BaseWidth = 540f;
    private const float BaseHeight = 720f;

    public static Rect WindowRect = new(
        (ClientConfig.NativeWidth - GUIManager.S(BaseWidth)) / 2f,
        (ClientConfig.NativeHeight - GUIManager.S(BaseHeight)) / 2f,
        GUIManager.S(BaseWidth),
        GUIManager.S(BaseHeight));

    public static Rect EditorRect = new(
        (ClientConfig.NativeWidth - GUIManager.S(BaseWidth)) / 2f + GUIManager.S(BaseWidth) + GUIManager.S(12f),
        (ClientConfig.NativeHeight - GUIManager.S(BaseHeight)) / 2f,
        GUIManager.S(BaseWidth),
        GUIManager.S(BaseHeight));

    private static GUI.WindowFunction _cachedDelegate;
    private static GUI.WindowFunction WindowDelegate => _cachedDelegate ??=
        Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawButtonsWindow);

    private static GUI.WindowFunction _cachedEditorDelegate;
    private static GUI.WindowFunction EditorDelegate => _cachedEditorDelegate ??=
        Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawEditorWindow);

    private static OnScreenButtonElement _editingElement;
    private static string _editLabel = "Button";
    private static string _editModuleName = "";
    private static string _editSettingPath = "";
    private static float _editWidth = 140f;
    private static float _editHeight = 50f;
    private static string _searchQuery = "";
    private static readonly ScrollListState _listScroll = new(2010);
    private static readonly ScrollListState _pickerScroll = new(2011);
    private static int _pickerStage; // 0 = pick module, 1 = pick action

    private sealed class ScrollListState
    {
        public readonly int SliderId;
        public float ScrollY;
        public float TargetScrollY;
        public float Velocity;
        public float LastSliderUpdateTime;
        public float DragStartMouseY;
        public float DragStartScrollY;
        public bool IsSwiping;
        public bool HasPendingTap;
        public Vector2 SwipeStartMouse;
        public float SwipeStartScrollY;
        public float LastTouchSampleY;
        public float LastTouchSampleTime;
        public int ClickedIndex = -1;

        public ScrollListState(int sliderId) => SliderId = sliderId;

        public void Reset()
        {
            ScrollY = 0f;
            TargetScrollY = 0f;
            Velocity = 0f;
            IsSwiping = false;
            HasPendingTap = false;
            ClickedIndex = -1;
        }
    }

    public static void Open()
    {
        _editingElement = null;
        _listScroll.Reset();
        _pickerScroll.Reset();

        float targetW = GUIManager.S(BaseWidth);
        float targetH = Mathf.Min(GUIManager.S(BaseHeight), ClientConfig.NativeHeight * 0.85f);
        WindowRect = new Rect((ClientConfig.NativeWidth - targetW) / 2f, (ClientConfig.NativeHeight - targetH) / 2f, targetW, targetH);

        AnimationHandler.SwitchView(HUDManager.Animation.Group, HUDManager.Animation.ViewButtons);
    }

    public static void Render(GUIStyle windowBgStyle)
    {
        float viewAlpha = AnimationHandler.GetViewAlpha(HUDManager.Animation.Group, HUDManager.Animation.ViewButtons);
        if (viewAlpha <= 0.001f) return;

        float targetW = GUIManager.S(BaseWidth);
        float targetH = Mathf.Min(GUIManager.S(BaseHeight), ClientConfig.NativeHeight * 0.85f);
        ClientConfig.RescaleAroundCenter(ref WindowRect, targetW, targetH);

        WindowRect.x = Mathf.Clamp(WindowRect.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - WindowRect.width));
        WindowRect.y = Mathf.Clamp(WindowRect.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - WindowRect.height));

        Color prevColor = GUI.color;
        Color prevContentColor = GUI.contentColor;

        GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * viewAlpha);
        GUI.contentColor = new Color(prevContentColor.r, prevContentColor.g, prevContentColor.b, prevContentColor.a * viewAlpha);

        try
        {
            WindowRect = GUI.Window(2002, WindowRect, WindowDelegate, "", windowBgStyle);
            LockUI.TrackWindowRect(WindowRect);

            if (_editingElement != null)
            {
                ClientConfig.RescaleAroundCenter(ref EditorRect, targetW, targetH);
                EditorRect.x = Mathf.Clamp(EditorRect.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - EditorRect.width));
                EditorRect.y = Mathf.Clamp(EditorRect.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - EditorRect.height));
                EditorRect = GUI.Window(2003, EditorRect, EditorDelegate, "", windowBgStyle);
                LockUI.TrackWindowRect(EditorRect);
            }
        }
        finally
        {
            GUI.color = prevColor;
            GUI.contentColor = prevContentColor;
        }
    }

    private static void DrawButtonsWindow(int windowID)
    {
        float width = WindowRect.width;
        float height = WindowRect.height;
        float indent = GUIManager.S(10f);
        float titleH = GUIManager.S(34f);
        Event e = Event.current;

        Rect headerRect = new(0f, 0f, width, titleH);
        GUI.Box(headerRect, Translate("On-Screen Buttons"), ThemeManager.SettingsWndowStyle);

        if (GUIManager.ShowMobileButtons)
        {
            float btnSize = GUIManager.S(22f);
            float btnY = (titleH - btnSize) / 2f;
            float btnX = width - GUIManager.S(26f);
            Rect closeButtonRect = new(btnX, btnY, btnSize, btnSize);

            if (e.type == EventType.MouseDown && e.button == 0 && closeButtonRect.Contains(e.mousePosition))
            {
                Input.ResetInputAxes();
                e.Use();
                _editingElement = null;
                HUDManager.OnClose();
                return;
            }

            GUI.Box(closeButtonRect, "✕", ThemeManager.CloseButtonStyle);
        }

        DrawListView(width, height, titleH, indent, e);

        float dragSafeMargin = GUIManager.ShowMobileButtons ? GUIManager.S(35f) : 0f;
        GUI.DragWindow(new Rect(0f, 0f, width - dragSafeMargin, titleH));

        Rect fullRect = new(0f, 0f, width, height);
        if (fullRect.Contains(e.mousePosition) && e.type == EventType.MouseDown)
        {
            Input.ResetInputAxes();
            e.Use();
        }
    }

    private static void DrawEditorWindow(int windowID)
    {
        if (_editingElement == null) return;

        float width = EditorRect.width;
        float height = EditorRect.height;
        float indent = GUIManager.S(10f);
        float titleH = GUIManager.S(34f);
        Event e = Event.current;

        Rect headerRect = new(0f, 0f, width, titleH);
        GUI.Box(headerRect, Translate("Edit Button"), ThemeManager.SettingsWndowStyle);

        float btnSize = GUIManager.S(22f);
        float btnY = (titleH - btnSize) / 2f;
        Rect backRect = new(GUIManager.S(6f), btnY, btnSize, btnSize);
        if (e.type == EventType.MouseDown && e.button == 0 && backRect.Contains(e.mousePosition))
        {
            Input.ResetInputAxes();
            e.Use();
            _editingElement = null;
            return;
        }
        GUI.Box(backRect, "←", ThemeManager.CloseButtonStyle);
        float dragLeft = backRect.xMax + GUIManager.S(4f);

        if (GUIManager.ShowMobileButtons)
        {
            float btnX = width - GUIManager.S(26f);
            Rect closeButtonRect = new(btnX, btnY, btnSize, btnSize);

            if (e.type == EventType.MouseDown && e.button == 0 && closeButtonRect.Contains(e.mousePosition))
            {
                Input.ResetInputAxes();
                e.Use();
                _editingElement = null;
                return;
            }

            GUI.Box(closeButtonRect, "✕", ThemeManager.CloseButtonStyle);
        }

        DrawEditorView(width, height, titleH, indent, e);

        float dragSafeMargin = GUIManager.ShowMobileButtons ? GUIManager.S(35f) : 0f;
        GUI.DragWindow(new Rect(dragLeft, 0f, width - dragLeft - dragSafeMargin, titleH));

        Rect fullRect = new(0f, 0f, width, height);
        if (fullRect.Contains(e.mousePosition) && e.type == EventType.MouseDown)
        {
            Input.ResetInputAxes();
            e.Use();
        }
    }

    private static void DrawListView(float width, float height, float titleH, float indent, Event e)
    {
        float elemH = HUDManager.elementHeight;
        float y = titleH + GUIManager.S(8f);

        Rect addRect = new(indent, y, width - indent * 2f, elemH);
        if (DrawHoverBox(addRect, "+ " + Translate("Add Button"), ThemeManager.SettingOn, e))
        {
            BeginEdit(null);
        }

        y += elemH + GUIManager.S(8f);

        Rect listArea = new(indent, y, width - indent * 2f, height - y - indent);
        float rowH = elemH * 1.35f;
        float gap = GUIManager.S(6f);
        int count = OnScreenButtonManager.Buttons.Count;
        float contentH = count * (rowH + gap);

        BeginScrollList(listArea, contentH, _listScroll, e, out Rect groupRect, out float scrollX, out float scrollbarW, out Rect handleRect, out float maxScroll);

        if (count == 0)
        {
            GUI.Label(new Rect(0f, GUIManager.S(20f), groupRect.width, elemH),
                Translate("No on-screen buttons created yet."), ThemeManager.SettingLabelStyle);
        }
        else
        {
            Event localE = Event.current;
            float actionW = GUIManager.S(72f);
            float rowStep = rowH + gap;

            HandleListSwipeAndTap(groupRect, _listScroll, maxScroll, count, rowStep, localE, out int tappedIdx,
                (idx, localMouse) =>
                {
                    // Do not treat Delete button press as row-edit tap
                    Rect delCheck = new(groupRect.width - actionW - GUIManager.S(4f), (idx * rowStep) - _listScroll.ScrollY + GUIManager.S(4f), actionW, rowH - GUIManager.S(8f));
                    return !delCheck.Contains(localMouse);
                });

            if (tappedIdx >= 0 && tappedIdx < count)
            {
                BeginEdit(OnScreenButtonManager.Buttons[tappedIdx]);
            }

            int firstIdx = Mathf.Max(0, Mathf.FloorToInt(_listScroll.ScrollY / rowStep));
            int lastIdx = Mathf.Min(count - 1, Mathf.CeilToInt((_listScroll.ScrollY + groupRect.height) / rowStep));

            for (int i = firstIdx; i <= lastIdx; i++)
            {
                var btn = OnScreenButtonManager.Buttons[i];
                if (btn == null) continue;

                float itemY = (i * rowStep) - _listScroll.ScrollY;
                Rect rowRect = new(0f, itemY, groupRect.width, rowH);
                bool rowHovered = rowRect.Contains(localE.mousePosition);
                Color prevBg = GUI.backgroundColor;
                if (rowHovered) GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);
                GUI.Box(rowRect, "", ReferenceEquals(btn, _editingElement) ? ThemeManager.SettingOn : ThemeManager.SettingOff);
                GUI.backgroundColor = prevBg;

                float textW = groupRect.width - actionW - GUIManager.S(16f);
                GUI.Label(new Rect(GUIManager.S(8f), itemY + GUIManager.S(2f), textW, rowH * 0.55f),
                    btn.DisplayLabel, ThemeManager.SettingLabelStyle);

                string summary = OnScreenButtonManager.GetTargetSummary(btn.Data.ModuleName, btn.Data.SettingPath);
                GUI.Label(new Rect(GUIManager.S(8f), itemY + rowH * 0.48f, textW, rowH * 0.45f),
                    $"<size=11><color=#AAAAAA>{summary}</color></size>", ThemeManager.SettingLabelStyle);

                Rect delRect = new(groupRect.width - actionW - GUIManager.S(4f), itemY + GUIManager.S(4f), actionW, rowH - GUIManager.S(8f));
                if (DrawHoverBox(delRect, Translate("Delete"), ThemeManager.SettingOff, localE))
                {
                    if (ReferenceEquals(btn, _editingElement))
                    {
                        _editingElement = null;
                    }
                    OnScreenButtonManager.DeleteButton(btn);
                    SaveLoad.Save();
                    break;
                }
            }
        }

        EndScrollList(listArea, _listScroll, scrollX, scrollbarW, handleRect, e);
    }

    private static void DrawEditorView(float width, float height, float titleH, float indent, Event e)
    {
        float elemH = HUDManager.elementHeight;
        float y = titleH + GUIManager.S(8f);
        float labelW = width * 0.30f;
        float fieldX = indent + labelW + GUIManager.S(6f);
        float fieldW = width - fieldX - indent;

        // 1. Label
        GUI.Label(new Rect(indent, y, labelW, elemH), Translate("Label"), ThemeManager.SettingLabelStyle);
        string newLabel = DrawSetting.DrawManualTextField(new Rect(fieldX, y, fieldW, elemH), _editLabel, Translate("Button"));
        if (!string.Equals(newLabel, _editLabel, StringComparison.Ordinal))
        {
            _editLabel = newLabel;
            ApplyLiveEdit();
        }
        y += elemH + GUIManager.S(6f);

        // 2. Size steppers (Width / Height in 1920x1080 space)
        GUI.Label(new Rect(indent, y, labelW, elemH), Translate("Size"), ThemeManager.SettingLabelStyle);
        float halfW = (fieldW - GUIManager.S(6f)) / 2f;
        bool sizeChanged = false;
        sizeChanged |= DrawStepper(new Rect(fieldX, y, halfW, elemH), "W", ref _editWidth, 50f, 500f, 10f, e);
        sizeChanged |= DrawStepper(new Rect(fieldX + halfW + GUIManager.S(6f), y, halfW, elemH), "H", ref _editHeight, 30f, 300f, 5f, e);
        if (sizeChanged)
        {
            ApplyLiveEdit();
        }
        y += elemH + GUIManager.S(6f);

        // 3. Current Target & Stage Tabs
        string targetSummary = OnScreenButtonManager.GetTargetSummary(_editModuleName, _editSettingPath);
        GUI.Label(new Rect(indent, y, width - indent * 2f, elemH),
            $"{Translate("Target")}: {targetSummary}", ThemeManager.SettingLabelStyle);
        y += elemH + GUIManager.S(4f);

        float tabW = (width - indent * 2f - GUIManager.S(6f)) / 2f;
        if (DrawHoverBox(new Rect(indent, y, tabW, elemH), Translate("1. Module"),
            _pickerStage == 0 ? ThemeManager.SettingOn : ThemeManager.SettingOff, e))
        {
            _pickerStage = 0;
            _pickerScroll.Reset();
        }
        if (DrawHoverBox(new Rect(indent + tabW + GUIManager.S(6f), y, tabW, elemH), Translate("2. Action"),
            _pickerStage == 1 ? ThemeManager.SettingOn : ThemeManager.SettingOff, e))
        {
            _pickerStage = 1;
            _pickerScroll.Reset();
        }
        y += elemH + GUIManager.S(6f);

        // Search box when picking module
        if (_pickerStage == 0)
        {
            _searchQuery = DrawSetting.DrawManualTextField(new Rect(indent, y, width - indent * 2f, elemH), _searchQuery, Translate("Search modules..."));
            y += elemH + GUIManager.S(6f);
        }

        Rect pickerArea = new(indent, y, width - indent * 2f, height - y - indent);

        if (_pickerStage == 0)
        {
            DrawModulePicker(pickerArea, elemH, e);
        }
        else
        {
            DrawActionPicker(pickerArea, elemH, e);
        }
    }

    private static void DrawModulePicker(Rect area, float elemH, Event e)
    {
        var modules = OnScreenButtonManager.GetAvailableModules();
        List<Module> filtered = new(modules.Count);
        string q = _searchQuery?.Trim() ?? "";
        for (int i = 0; i < modules.Count; i++)
        {
            var m = modules[i];
            string modDisplay = Translate(m.Name);
            if (string.IsNullOrEmpty(q) ||
                modDisplay.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 ||
                m.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                filtered.Add(m);
            }
        }

        float gap = GUIManager.S(4f);
        float rowStep = elemH + gap;
        float contentH = filtered.Count * rowStep;

        BeginScrollList(area, contentH, _pickerScroll, e, out Rect groupRect, out float scrollX, out float scrollbarW, out Rect handleRect, out float maxScroll);

        Event localE = Event.current;
        HandleListSwipeAndTap(groupRect, _pickerScroll, maxScroll, filtered.Count, rowStep, localE, out int tappedIdx);
        if (tappedIdx >= 0 && tappedIdx < filtered.Count)
        {
            var mod = filtered[tappedIdx];
            if (!string.Equals(_editModuleName, mod.Name, StringComparison.OrdinalIgnoreCase))
            {
                _editModuleName = mod.Name;
                _editSettingPath = "";
                string modDisplay = Translate(mod.Name);
                if (string.IsNullOrWhiteSpace(_editLabel) || _editLabel == "Button")
                {
                    _editLabel = modDisplay;
                }
                ApplyLiveEdit();
            }
            _pickerStage = 1;
            _pickerScroll.Reset();
        }

        int firstIdx = Mathf.Max(0, Mathf.FloorToInt(_pickerScroll.ScrollY / rowStep));
        int lastIdx = Mathf.Min(filtered.Count - 1, Mathf.CeilToInt((_pickerScroll.ScrollY + groupRect.height) / rowStep));
        for (int i = firstIdx; i <= lastIdx; i++)
        {
            var mod = filtered[i];
            float itemY = (i * rowStep) - _pickerScroll.ScrollY;
            bool selected = string.Equals(_editModuleName, mod.Name, StringComparison.OrdinalIgnoreCase);
            string modDisplay = Translate(mod.Name);
            Rect r = new(0f, itemY, groupRect.width, elemH);
            Color prevBg = GUI.backgroundColor;
            if (r.Contains(localE.mousePosition)) GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            GUI.Box(r, modDisplay, selected ? ThemeManager.SettingOn : ThemeManager.SettingOff);
            GUI.backgroundColor = prevBg;
        }

        EndScrollList(area, _pickerScroll, scrollX, scrollbarW, handleRect, e);
    }

    private static void DrawActionPicker(Rect area, float elemH, Event e)
    {
        Module mod = null;
        if (!string.IsNullOrEmpty(_editModuleName) && ModuleManager.Modules != null)
        {
            for (int i = 0; i < ModuleManager.Modules.Count; i++)
            {
                var candidate = ModuleManager.Modules[i];
                if (candidate != null && string.Equals(candidate.Name, _editModuleName, StringComparison.OrdinalIgnoreCase))
                {
                    mod = candidate;
                    break;
                }
            }
        }

        if (mod == null)
        {
            GUI.Label(area, Translate("Select a module first."), ThemeManager.SettingLabelStyle);
            return;
        }

        var options = OnScreenButtonManager.GetBindTargetsForModule(mod);
        float gap = GUIManager.S(4f);
        float rowStep = elemH + gap;
        float contentH = options.Count * rowStep;

        BeginScrollList(area, contentH, _pickerScroll, e, out Rect groupRect, out float scrollX, out float scrollbarW, out Rect handleRect, out float maxScroll);

        Event localE = Event.current;
        HandleListSwipeAndTap(groupRect, _pickerScroll, maxScroll, options.Count, rowStep, localE, out int tappedIdx);
        if (tappedIdx >= 0 && tappedIdx < options.Count)
        {
            var opt = options[tappedIdx];
            _editSettingPath = opt.SettingPath;
            string modDisplay = Translate(mod.Name);
            if (string.IsNullOrWhiteSpace(_editLabel) || _editLabel == "Button" || _editLabel == modDisplay)
            {
                _editLabel = string.IsNullOrEmpty(opt.SettingPath) ? modDisplay : opt.DisplayName;
            }
            ApplyLiveEdit();
        }

        int firstIdx = Mathf.Max(0, Mathf.FloorToInt(_pickerScroll.ScrollY / rowStep));
        int lastIdx = Mathf.Min(options.Count - 1, Mathf.CeilToInt((_pickerScroll.ScrollY + groupRect.height) / rowStep));
        for (int i = firstIdx; i <= lastIdx; i++)
        {
            var opt = options[i];
            float itemY = (i * rowStep) - _pickerScroll.ScrollY;
            bool selected = string.Equals(_editSettingPath ?? "", opt.SettingPath ?? "", StringComparison.Ordinal);
            Rect r = new(0f, itemY, groupRect.width, elemH);
            Color prevBg = GUI.backgroundColor;
            if (r.Contains(localE.mousePosition)) GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            GUI.Box(r, opt.DisplayName, selected ? ThemeManager.SettingOn : ThemeManager.SettingOff);
            GUI.backgroundColor = prevBg;
        }

        EndScrollList(area, _pickerScroll, scrollX, scrollbarW, handleRect, e);
    }

    private static void BeginEdit(OnScreenButtonElement existing)
    {
        if (existing == null)
        {
            existing = OnScreenButtonManager.CreateButton("Button", "", "", new Rect(890f, 500f, 140f, 50f));
            SaveLoad.Save();
        }

        bool wasClosed = _editingElement == null;
        _editingElement = existing;
        _searchQuery = "";
        _pickerScroll.Reset();

        if (wasClosed)
        {
            float targetW = GUIManager.S(BaseWidth);
            float targetH = Mathf.Min(GUIManager.S(BaseHeight), ClientConfig.NativeHeight * 0.85f);
            float gap = GUIManager.S(12f);
            float desiredX = WindowRect.xMax + gap;
            if (desiredX + targetW > ClientConfig.NativeWidth)
            {
                desiredX = Mathf.Max(0f, WindowRect.x - targetW - gap);
            }
            EditorRect = new Rect(desiredX, WindowRect.y, targetW, targetH);
        }

        _editLabel = existing.Data.Label;
        _editModuleName = existing.Data.ModuleName;
        _editSettingPath = existing.Data.SettingPath;
        _editWidth = existing.Bounds.width;
        _editHeight = existing.Bounds.height;
        _pickerStage = string.IsNullOrEmpty(_editModuleName) ? 0 : 1;
    }

    private static void ApplyLiveEdit()
    {
        if (_editingElement == null) return;
        OnScreenButtonManager.UpdateButton(
            _editingElement,
            _editLabel,
            _editModuleName,
            _editSettingPath,
            _editWidth,
            _editHeight);
        SaveLoad.Save();
    }

    private static bool DrawStepper(Rect rect, string prefix, ref float value, float min, float max, float step, Event e)
    {
        bool changed = false;
        float btnW = GUIManager.S(26f);
        Rect minusRect = new(rect.x, rect.y, btnW, rect.height);
        Rect labelRect = new(rect.x + btnW, rect.y, rect.width - btnW * 2f, rect.height);
        Rect plusRect = new(rect.xMax - btnW, rect.y, btnW, rect.height);

        if (DrawHoverBox(minusRect, "-", ThemeManager.SettingOff, e))
        {
            float next = Mathf.Max(min, value - step);
            if (!Mathf.Approximately(next, value))
            {
                value = next;
                changed = true;
            }
        }
        GUI.Box(labelRect, $"{prefix}: {(int)value}", ThemeManager.SettingLabelStyle);
        if (DrawHoverBox(plusRect, "+", ThemeManager.SettingOff, e))
        {
            float next = Mathf.Min(max, value + step);
            if (!Mathf.Approximately(next, value))
            {
                value = next;
                changed = true;
            }
        }
        return changed;
    }

    private static bool DrawHoverBox(Rect rect, string text, GUIStyle style, Event e)
    {
        bool hovered = rect.Contains(e.mousePosition);
        Color prevBg = GUI.backgroundColor;
        if (hovered) GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        GUI.Box(rect, text, style);
        GUI.backgroundColor = prevBg;

        if (hovered && e.type == EventType.MouseDown && e.button == 0)
        {
            e.Use();
            return true;
        }
        return false;
    }

    private static void BeginScrollList(
        Rect area,
        float totalContentHeight,
        ScrollListState state,
        Event e,
        out Rect listGroupRect,
        out float scrollX,
        out float scrollbarWidth,
        out Rect handleRect,
        out float maxScrollDist)
    {
        float viewHeight = area.height;
        maxScrollDist = Mathf.Max(0f, totalContentHeight - viewHeight);
        state.TargetScrollY = Mathf.Clamp(state.TargetScrollY, 0f, maxScrollDist);
        state.ScrollY = Mathf.Clamp(state.ScrollY, 0f, maxScrollDist);
        if (maxScrollDist <= 0f)
        {
            state.Velocity = 0f;
        }

        const float frictionDecay = 4.5f;
        if (!state.IsSwiping && DrawSetting.ActiveSliderId != state.SliderId && Mathf.Abs(state.Velocity) > 0.5f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            state.TargetScrollY = Mathf.Clamp(state.TargetScrollY + (state.Velocity * dt), 0f, maxScrollDist);
            state.Velocity = Mathf.Lerp(state.Velocity, 0f, 1f - Mathf.Exp(-frictionDecay * dt));
            if (state.TargetScrollY <= 0f || state.TargetScrollY >= maxScrollDist || Mathf.Abs(state.Velocity) < 1f)
            {
                state.Velocity = 0f;
            }
        }

        scrollbarWidth = GUIManager.S(12f);
        scrollX = area.xMax - scrollbarWidth;
        float trackStartY = area.y;
        float trackHeight = viewHeight;
        float handleSize = Mathf.Max(GUIManager.S(25f), (viewHeight / Mathf.Max(1f, totalContentHeight)) * trackHeight);
        float usableTrackRange = Mathf.Max(1f, trackHeight - handleSize);

        float scrollPctCurrent = (maxScrollDist > 0f) ? state.ScrollY / maxScrollDist : 0f;
        float handleY = trackStartY + (scrollPctCurrent * usableTrackRange);
        handleRect = new Rect(scrollX, handleY, scrollbarWidth, handleSize);
        Rect trackHitbox = new(scrollX - GUIManager.S(4f), trackStartY, scrollbarWidth + GUIManager.S(8f), trackHeight);

        if (DrawSetting.ActiveSliderId == state.SliderId)
        {
            if (e.type == EventType.MouseDrag)
            {
                float mouseDeltaY = e.mousePosition.y - state.DragStartMouseY;
                float scrollDelta = (mouseDeltaY / usableTrackRange) * maxScrollDist;
                state.TargetScrollY = Mathf.Clamp(state.DragStartScrollY + scrollDelta, 0f, maxScrollDist);
                state.ScrollY = state.TargetScrollY;
                state.Velocity = 0f;
                state.LastSliderUpdateTime = Time.unscaledTime;
                e.Use();
            }
            else if (e.type == EventType.MouseUp || (e.type == EventType.Ignore && e.rawType == EventType.MouseUp))
            {
                DrawSetting.ActiveSliderId = -1;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDown && e.button == 0 && trackHitbox.Contains(e.mousePosition))
        {
            DrawSetting.ActiveSliderId = state.SliderId;
            DrawSetting.FocusedControlId = -1;
            state.Velocity = 0f;
            state.DragStartMouseY = e.mousePosition.y;

            if (handleRect.Contains(e.mousePosition))
            {
                state.DragStartScrollY = state.TargetScrollY;
            }
            else
            {
                float localMouseY = e.mousePosition.y - trackStartY;
                float scrollPct = Mathf.Clamp01((localMouseY - (handleSize / 2f)) / usableTrackRange);
                state.TargetScrollY = scrollPct * maxScrollDist;
                state.ScrollY = state.TargetScrollY;
                state.DragStartScrollY = state.TargetScrollY;
            }

            state.LastSliderUpdateTime = Time.unscaledTime;
            e.Use();
        }

        if (e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
        {
            state.Velocity = 0f;
            state.TargetScrollY = Mathf.Clamp(state.TargetScrollY + (e.delta.y * GUIManager.S(40f)), 0f, maxScrollDist);
            state.LastSliderUpdateTime = Time.unscaledTime;
            e.Use();
        }

        if (DrawSetting.ActiveSliderId != state.SliderId && !state.IsSwiping)
        {
            state.ScrollY = Mathf.Lerp(state.ScrollY, state.TargetScrollY, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            if (Mathf.Abs(state.ScrollY - state.TargetScrollY) < 0.01f)
            {
                state.ScrollY = state.TargetScrollY;
            }
        }

        float listWidth = area.width - scrollbarWidth - GUIManager.S(6f);
        listGroupRect = new Rect(area.x, area.y, listWidth, viewHeight);
        GUI.BeginGroup(listGroupRect);
    }

    private static void HandleListSwipeAndTap(
        Rect groupRect,
        ScrollListState state,
        float maxScrollDist,
        int itemCount,
        float rowStep,
        Event e,
        out int tappedIndex,
        Func<int, Vector2, bool> canTapItem = null)
    {
        tappedIndex = -1;
        Vector2 mousePos = e.mousePosition;
        bool inside = mousePos.x >= 0f && mousePos.x <= groupRect.width && mousePos.y >= 0f && mousePos.y <= groupRect.height;

        if (e.type == EventType.MouseDown && e.button == 0 && inside && DrawSetting.ActiveSliderId == -1)
        {
            state.Velocity = 0f;
            state.SwipeStartMouse = mousePos;
            state.SwipeStartScrollY = state.ScrollY;
            state.LastTouchSampleY = mousePos.y;
            state.LastTouchSampleTime = Time.realtimeSinceStartup;
            state.IsSwiping = false;

            int idx = Mathf.FloorToInt((mousePos.y + state.ScrollY) / rowStep);
            if (idx >= 0 && idx < itemCount && (canTapItem == null || canTapItem(idx, mousePos)))
            {
                state.ClickedIndex = idx;
                state.HasPendingTap = true;
            }
            else
            {
                state.ClickedIndex = -1;
                state.HasPendingTap = false;
            }
        }
        else if (e.type == EventType.MouseDrag && state.HasPendingTap)
        {
            float deltaY = state.SwipeStartMouse.y - mousePos.y;
            if (!state.IsSwiping && Mathf.Abs(deltaY) > GUIManager.S(8f))
            {
                state.IsSwiping = true;
                state.ClickedIndex = -1;
            }

            if (state.IsSwiping && maxScrollDist > 0f)
            {
                float now = Time.realtimeSinceStartup;
                float dt = now - state.LastTouchSampleTime;
                if (dt > 0.001f)
                {
                    float instantVel = (state.LastTouchSampleY - mousePos.y) / dt;
                    state.Velocity = Mathf.Lerp(state.Velocity, instantVel, 0.5f);
                    state.LastTouchSampleY = mousePos.y;
                    state.LastTouchSampleTime = now;
                }
                state.TargetScrollY = Mathf.Clamp(state.SwipeStartScrollY + deltaY, 0f, maxScrollDist);
                state.ScrollY = state.TargetScrollY;
                state.LastSliderUpdateTime = Time.unscaledTime;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
        {
            if (!state.IsSwiping && state.HasPendingTap && state.ClickedIndex >= 0 && state.ClickedIndex < itemCount && inside)
            {
                tappedIndex = state.ClickedIndex;
                e.Use();
            }

            if (state.IsSwiping && (Time.realtimeSinceStartup - state.LastTouchSampleTime) > 0.08f)
            {
                state.Velocity = 0f;
            }

            state.HasPendingTap = false;
            state.ClickedIndex = -1;
            state.IsSwiping = false;
        }
    }

    private static void EndScrollList(Rect area, ScrollListState state, float scrollX, float scrollbarWidth, Rect handleRect, Event e)
    {
        GUI.EndGroup();

        if (e.type == EventType.MouseUp || (e.type == EventType.Ignore && e.rawType == EventType.MouseUp))
        {
            state.HasPendingTap = false;
            state.IsSwiping = false;
            state.ClickedIndex = -1;
        }

        GUI.Box(new Rect(scrollX + (scrollbarWidth / 2f) - 1f, area.y, 2f, area.height), "", ThemeManager.SeparatorStyle);
        bool shouldHighlight = (DrawSetting.ActiveSliderId == state.SliderId) || (Time.unscaledTime - state.LastSliderUpdateTime < 1.0f);
        GUI.Box(handleRect, "", shouldHighlight ? ThemeManager.SettingOn : ThemeManager.SettingOff);
    }
}
