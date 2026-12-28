using System;
using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.Utils;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static Magnetar_Client.UI.WindowDrawing.DrawSetting;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Dedicated floating, draggable, resizable console window with Minecraft-style feedback history,
/// independent command input, shared command history navigation, autocomplete, and scoped ".console clear".
/// Displays everywhere regardless of whether the main Magnetar menu is open.
/// </summary>
public static class ConsoleWindow
{
    public const int WindowId = 997;
    public const int MaxLogEntries = 200;

    private const float DefaultWidth = 520f;
    private const float DefaultHeight = 280f;
    private const float DefaultX = 20f;
    private const float DefaultBottomMargin = 20f;
    private const float MinWidth = 300f;
    private const float MinHeight = 160f;
    private const float TitleBarHeight = 24f;
    private const float InputBarHeight = 24f;
    private const float BorderThickness = 1f;
    private const float ResizeGripSize = 14f;

    public static bool IsOpen { get; private set; }
    public static bool IsInputFocused => IsOpen && _lastInputFieldId != -1 && ActiveTextFieldId == _lastInputFieldId;
    public static Rect WindowRect { get; private set; }

    private sealed class LogEntry
    {
        public ConsoleOutputKind Kind;
        public string Text;
    }

    private static readonly List<LogEntry> _log = new();
    private static CommandNode _scopedRoot;
    private static bool _initialized;

    // Logical (unscaled) bounds persisted via SaveLoad
    private static float _logicalX = DefaultX;
    private static float _logicalY = -1f; // -1 computes bottom-left default from NativeHeight
    private static float _logicalWidth = DefaultWidth;
    private static float _logicalHeight = DefaultHeight;

    // Interaction state
    private static string _inputText = "";
    private static int _lastInputFieldId = -1;
    private static bool _requestFocus;
    private static bool _isDraggingWindow;
    private static int _dragControlId;
    private static Vector2 _dragOffset;
    private static bool _isResizing;
    private static int _resizeControlId;
    private static bool _resizeCursorActive;
    private static Vector2 _resizeStartMouse;
    private static Vector2 _resizeStartSize;

    // Log scroll state
    private static float _logScrollY;
    private static bool _stickToBottom = true;
    private static bool _scrollbarDragging;
    private static float _scrollDragStartMouseY;
    private static float _scrollDragStartY;

    // Command history state
    private static int _historyIndex = -1;
    private static bool _isBrowsingHistory;
    private static string _historyDraft = "";

    private static GUI.WindowFunction _cachedWindowDelegate;
    private static GUI.WindowFunction WindowDelegate => _cachedWindowDelegate ??=
        Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawWindow);

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        _scopedRoot = CommandNode.Literal("root")
            .Then(CommandNode.Literal("console")
                .Describe("floating console window")
                .Then(CommandNode.Literal("clear")
                    .Describe("clear console output")
                    .Executes(_ =>
                    {
                        ClearOutput();
                        return null;
                    })));

        ConsoleCommandRegistry.OnCommandFeedback += HandleCommandFeedback;
        SaveLoad.RegisterHandler(new ConsoleWindowSaveHandler());
    }

    public static void SetOpen(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;

        if (!open)
        {
            UnfocusInput();
            CancelPointerInteractions();
            SetResizeCursor(false);
            ConsoleAutocompleteDrawer.Reset();
        }
    }

    public static void ClearOutput()
    {
        _log.Clear();
        _logScrollY = 0f;
        _stickToBottom = true;
    }

    private static void HandleCommandFeedback(ConsoleOutputKind kind, string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        string formatted = kind == ConsoleOutputKind.Command ? $"> {message}" : message;
        _log.Add(new LogEntry { Kind = kind, Text = formatted });

        if (_log.Count > MaxLogEntries)
        {
            _log.RemoveAt(0);
        }

        if (_stickToBottom)
        {
            _logScrollY = float.MaxValue;
        }
    }

    public static void Render(Event currentEvent)
    {
        if (!_initialized) Initialize();
        if (!IsOpen || currentEvent == null) return;

        float width = Mathf.Clamp(GUIManager.S(_logicalWidth), GUIManager.S(MinWidth), ClientConfig.NativeWidth);
        float height = Mathf.Clamp(GUIManager.S(_logicalHeight), GUIManager.S(MinHeight), ClientConfig.NativeHeight);

        float x = GUIManager.S(_logicalX);
        float y = _logicalY < 0f
            ? ClientConfig.NativeHeight - height - GUIManager.S(DefaultBottomMargin)
            : GUIManager.S(_logicalY);

        x = Mathf.Clamp(x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - width));
        y = Mathf.Clamp(y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - height));

        WindowRect = new Rect(x, y, width, height);

        // Handle resize / drag updates globally so fast mouse movement outside the window stays smooth.
        HandleGlobalDragAndResize(currentEvent);

        // Keep game keys blocked while actively typing in the console window, even when menu is closed.
        if (IsInputFocused)
        {
            LockUI.BlockKeys = true;
        }

        // Escape unfocuses the input without closing the window.
        if (IsInputFocused && currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
        {
            UnfocusInput();
            ConsoleAutocompleteDrawer.Reset();
            currentEvent.Use();
        }

        // Update autocomplete popup anchored to the window's input box while focused.
        if (IsInputFocused)
        {
            bool showAutocomplete = !_isBrowsingHistory && ConsoleCommandRegistry.StartsWithPrefix(_inputText);
            ConsoleAutocompleteDrawer.UpdateSuggestions(_inputText, showAutocomplete, '.', _scopedRoot);

            if (ConsoleAutocompleteDrawer.HandleNavigationEvent(currentEvent, ApplySuggestion) ||
                HandleHistoryNavigation(currentEvent))
            {
                // Event consumed.
            }
        }

        // Draw autocomplete popup before the window so row clicks consume MouseDown cleanly.
        if (IsInputFocused && ConsoleAutocompleteDrawer.IsVisible)
        {
            Rect screenInputRect = GetScreenInputRect();
            ConsoleAutocompleteDrawer.Render(screenInputRect, currentEvent, 1f, ApplySuggestion);
        }

        Color prevColor = GUI.color;
        GUI.color = Color.white;
        try
        {
            WindowRect = GUI.Window(WindowId, WindowRect, WindowDelegate, "", ThemeManager.ConsoleWindowStyle);
        }
        finally
        {
            GUI.color = prevColor;
        }

        // Persist and clamp position changes.
        if (IsOpen && !_isResizing && !_isDraggingWindow)
        {
            float scale = Mathf.Max(0.01f, GUIManager.S(1f));
            float clampedX = Mathf.Clamp(WindowRect.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - WindowRect.width));
            float clampedY = Mathf.Clamp(WindowRect.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - WindowRect.height));
            WindowRect = new Rect(clampedX, clampedY, WindowRect.width, WindowRect.height);
            _logicalX = clampedX / scale;
            _logicalY = clampedY / scale;
        }

        // Click outside the window blurs input without closing the window.
        if (IsInputFocused && currentEvent.type == EventType.MouseDown &&
            !WindowRect.Contains(currentEvent.mousePosition) &&
            !(ConsoleAutocompleteDrawer.IsVisible && ConsoleAutocompleteDrawer.PopupRect.Contains(currentEvent.mousePosition)))
        {
            UnfocusInput();
            ConsoleAutocompleteDrawer.Reset();
        }

        // Prevent clicks/scrolls on the console window from leaking into the game world.
        if (!_isDraggingWindow && !_isResizing && !_scrollbarDragging &&
            WindowRect.Contains(currentEvent.mousePosition))
        {
            if (currentEvent.type == EventType.MouseDown || currentEvent.rawType == EventType.MouseDown ||
                currentEvent.type == EventType.ScrollWheel ||
                Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                Input.ResetInputAxes();
            }
        }
    }

    private static void DrawWindow(int id)
    {
        Event e = Event.current;
        // Allocate stable control IDs before any conditional returns so hotControl stays valid across all events.
        int dragId = GUIUtility.GetControlID(FocusType.Passive);
        int resizeId = GUIUtility.GetControlID(FocusType.Passive);

        if ((_isDraggingWindow || _isResizing || _scrollbarDragging) &&
            (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
        {
            CancelPointerInteractions();
        }

        float w = WindowRect.width;
        float h = WindowRect.height;
        float border = Mathf.Max(1f, GUIManager.S(BorderThickness));
        float titleH = GUIManager.S(TitleBarHeight);
        float inputH = GUIManager.S(InputBarHeight);
        float pad = GUIManager.S(6f);

        // Border frame
        GUI.Box(new Rect(0f, 0f, w, border), "", ThemeManager.ConsoleBorderStyle);
        GUI.Box(new Rect(0f, h - border, w, border), "", ThemeManager.ConsoleBorderStyle);
        GUI.Box(new Rect(0f, 0f, border, h), "", ThemeManager.ConsoleBorderStyle);
        GUI.Box(new Rect(w - border, 0f, border, h), "", ThemeManager.ConsoleBorderStyle);

        // Title bar
        Rect titleRect = new(border, border, w - (border * 2f), titleH);
        GUI.Box(titleRect, "Console", ThemeManager.ConsoleTitleBarStyle);

        // Close button ('X')
        float closeSize = titleH - GUIManager.S(4f);
        Rect closeRect = new(w - border - closeSize - GUIManager.S(2f), border + GUIManager.S(2f), closeSize, closeSize);
        if (GUI.Button(closeRect, "X", ThemeManager.CloseButtonStyle))
        {
            SetOpen(false);
            return;
        }

        // Title bar drag (manual tracking with hotControl; avoids Input.GetMouseButton which ResetInputAxes clears).
        Rect dragRect = new(titleRect.x, titleRect.y, titleRect.width - closeSize - GUIManager.S(6f), titleRect.height);
        if (e.type == EventType.MouseDown && e.button == 0 && dragRect.Contains(e.mousePosition))
        {
            _isDraggingWindow = true;
            _dragControlId = dragId;
            _dragOffset = e.mousePosition;
            GUIUtility.hotControl = dragId;
            e.Use();
        }

        // Log region
        float logTop = titleRect.yMax + pad;
        float inputTop = h - border - pad - inputH;
        float logHeight = Mathf.Max(GUIManager.S(20f), inputTop - pad - logTop);
        Rect logAreaRect = new(border + pad, logTop, w - (border * 2f) - (pad * 2f), logHeight);
        DrawLogArea(logAreaRect, e);

        // Input box
        Rect inputBgRect = new(border + pad, inputTop, w - (border * 2f) - (pad * 2f) - GUIManager.S(ResizeGripSize * 0.5f), inputH);
        GUI.Box(inputBgRect, "", ThemeManager.ConsoleInputStyle);

        Rect tfRect = new(inputBgRect.x + GUIManager.S(2f), inputBgRect.y + GUIManager.S(2f), inputBgRect.width - GUIManager.S(4f), inputBgRect.height - GUIManager.S(4f));
        int controlId = tfRect.GetHashCode();
        _lastInputFieldId = controlId;

        if (_requestFocus)
        {
            ActiveTextFieldId = controlId;
            GUI.FocusWindow(WindowId);
            if (e.type == EventType.Repaint)
            {
                _requestFocus = false;
            }
        }

        // Handle navigation & submit directly inside DrawWindow with the exact controlId.
        if (e != null && ActiveTextFieldId == controlId)
        {
            if (ConsoleAutocompleteDrawer.HandleNavigationEvent(e, ApplySuggestion) ||
                HandleHistoryNavigation(e))
            {
                return;
            }

            if (e.type == EventType.KeyDown &&
                (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
            {
                SubmitInput();
                e.Use();
                return;
            }
        }

        string updatedText = DrawManualTextField(tfRect, _inputText, "Type a command...");
        if (updatedText != _inputText)
        {
            if (_isBrowsingHistory)
            {
                ResetHistoryNavigation();
            }

            _inputText = updatedText;
            ConsoleAutocompleteDrawer.UpdateSuggestions(_inputText, ConsoleCommandRegistry.StartsWithPrefix(_inputText), '.', _scopedRoot);
        }

        // Resize grip (bottom-right corner)
        float grip = GUIManager.S(ResizeGripSize);
        Rect gripRect = new(w - grip, h - grip, grip, grip);
        GUI.Box(new Rect(gripRect.x + grip * 0.55f, gripRect.y + grip * 0.55f, grip * 0.35f, grip * 0.35f), "", ThemeManager.ConsoleBorderStyle);

        if (e.type == EventType.Repaint)
        {
            SetResizeCursor(_isResizing || gripRect.Contains(e.mousePosition));
        }

        if (e.type == EventType.MouseDown && e.button == 0 && gripRect.Contains(e.mousePosition))
        {
            _isResizing = true;
            _resizeControlId = resizeId;
            _resizeStartMouse = WindowRect.position + e.mousePosition;
            _resizeStartSize = new Vector2(_logicalWidth, _logicalHeight);
            GUIUtility.hotControl = resizeId;
            SetResizeCursor(true);
            e.Use();
        }
    }

    private static void SetResizeCursor(bool active)
    {
        if (_resizeCursorActive == active) return;
        _resizeCursorActive = active;

        if (active)
        {
            LockUI.ForceSetClickCursor();
        }
        else
        {
            LockUI.ResetCursorToDefault();
        }
    }

    private static void DrawLogArea(Rect area, Event e)
    {
        float lineSpacing = GUIManager.S(3f);
        float sbWidth = GUIManager.S(6f);
        float sbGap = GUIManager.S(4f);
        float textWidth = Mathf.Max(10f, area.width - sbWidth - sbGap);

        GUIStyle logStyle = ThemeManager.ConsoleLogStyle;
        float contentHeight = 0f;
        float[] heights = new float[_log.Count];

        for (int i = 0; i < _log.Count; i++)
        {
            float rowH = Mathf.Max(GUIManager.S(16f), logStyle.CalcHeight(new GUIContent(_log[i].Text), textWidth));
            heights[i] = rowH;
            contentHeight += rowH + lineSpacing;
        }

        float maxScroll = Mathf.Max(0f, contentHeight - area.height);
        bool needsScrollbar = maxScroll > 0.5f;

        if (_stickToBottom)
        {
            _logScrollY = maxScroll;
        }
        else
        {
            _logScrollY = Mathf.Clamp(_logScrollY, 0f, maxScroll);
        }

        // Mouse wheel scrolling
        if (needsScrollbar && e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
        {
            _logScrollY = Mathf.Clamp(_logScrollY + (e.delta.y * GUIManager.S(22f)), 0f, maxScroll);
            _stickToBottom = _logScrollY >= maxScroll - 2f;
            e.Use();
        }

        // Scrollbar
        if (needsScrollbar)
        {
            Rect trackRect = new(area.x + textWidth + sbGap, area.y, sbWidth, area.height);
            float thumbRatio = Mathf.Clamp01(area.height / contentHeight);
            float thumbHeight = Mathf.Max(GUIManager.S(16f), area.height * thumbRatio);
            float scrollPct = maxScroll > 0f ? _logScrollY / maxScroll : 0f;
            float thumbY = area.y + ((area.height - thumbHeight) * scrollPct);
            Rect thumbRect = new(trackRect.x, thumbY, sbWidth, thumbHeight);

            if (e.type == EventType.MouseDown && e.button == 0 && trackRect.Contains(e.mousePosition))
            {
                _scrollbarDragging = true;
                _scrollDragStartMouseY = e.mousePosition.y;
                if (!thumbRect.Contains(e.mousePosition))
                {
                    float clickedPct = Mathf.Clamp01((e.mousePosition.y - area.y - (thumbHeight * 0.5f)) / Mathf.Max(1f, area.height - thumbHeight));
                    _logScrollY = clickedPct * maxScroll;
                }
                _scrollDragStartY = _logScrollY;
                _stickToBottom = _logScrollY >= maxScroll - 2f;
                e.Use();
            }
            else if (_scrollbarDragging && e.type == EventType.MouseDrag && e.button == 0)
            {
                float delta = e.mousePosition.y - _scrollDragStartMouseY;
                float range = Mathf.Max(1f, area.height - thumbHeight);
                _logScrollY = Mathf.Clamp(_scrollDragStartY + (delta / range * maxScroll), 0f, maxScroll);
                _stickToBottom = _logScrollY >= maxScroll - 2f;
                e.Use();
            }
            else if (_scrollbarDragging && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                _scrollbarDragging = false;
                e.Use();
            }

            GUI.Box(trackRect, "", ThemeManager.SliderTrackOffStyle);
            GUI.Box(thumbRect, "", ThemeManager.SliderThumbStyle);
        }

        // Clipped log lines
        Color prevColor = logStyle.normal.textColor;
        GUI.BeginGroup(new Rect(area.x, area.y, needsScrollbar ? textWidth : area.width, area.height));
        try
        {
            float y = -_logScrollY;
            for (int i = 0; i < _log.Count; i++)
            {
                float rowH = heights[i];
                if (y + rowH >= 0f && y <= area.height)
                {
                    LogEntry entry = _log[i];
                    logStyle.normal.textColor = entry.Kind switch
                    {
                        ConsoleOutputKind.Command => ThemeManager.ConsoleCommandText,
                        ConsoleOutputKind.Warning => ThemeManager.ConsoleWarningText,
                        _ => ThemeManager.ConsoleOutputText
                    };
                    GUI.Label(new Rect(0f, y, textWidth, rowH), entry.Text, logStyle);
                }
                y += rowH + lineSpacing;
            }
        }
        finally
        {
            logStyle.normal.textColor = prevColor;
            GUI.EndGroup();
        }
    }

    private static void CancelPointerInteractions()
    {
        int activeHot = GUIUtility.hotControl;
        if ((_dragControlId != 0 && activeHot == _dragControlId) ||
            (_resizeControlId != 0 && activeHot == _resizeControlId))
        {
            GUIUtility.hotControl = 0;
        }
        _isDraggingWindow = false;
        _dragControlId = 0;
        _isResizing = false;
        _resizeControlId = 0;
        _scrollbarDragging = false;
    }

    private static void HandleGlobalDragAndResize(Event e)
    {
        bool anyActive = _isDraggingWindow || _isResizing || _scrollbarDragging;
        if (!anyActive) return;

        bool releaseEvent = e.type == EventType.MouseUp || e.rawType == EventType.MouseUp || !Application.isFocused;
        // Rely on hotControl ownership instead of Input.GetMouseButton(0), since Input.ResetInputAxes()
        // elsewhere in OnGUI resets Input.GetMouseButton(0) to false.
        bool hotControlLost =
            e.type == EventType.Repaint &&
            ((_isDraggingWindow && GUIUtility.hotControl != _dragControlId) ||
             (_isResizing && GUIUtility.hotControl != _resizeControlId));

        if (releaseEvent || hotControlLost)
        {
            CancelPointerInteractions();
            return;
        }

        float scale = Mathf.Max(0.01f, GUIManager.S(1f));

        if (_isDraggingWindow && (e.type == EventType.MouseDrag || e.type == EventType.Repaint))
        {
            float newX = Mathf.Clamp(e.mousePosition.x - _dragOffset.x, 0f, Mathf.Max(0f, ClientConfig.NativeWidth - WindowRect.width));
            float newY = Mathf.Clamp(e.mousePosition.y - _dragOffset.y, 0f, Mathf.Max(0f, ClientConfig.NativeHeight - WindowRect.height));
            _logicalX = newX / scale;
            _logicalY = newY / scale;
            WindowRect = new Rect(newX, newY, WindowRect.width, WindowRect.height);
        }

        if (_isResizing && (e.type == EventType.MouseDrag || e.type == EventType.Repaint))
        {
            Vector2 delta = e.mousePosition - _resizeStartMouse;
            float newW = Mathf.Clamp(_resizeStartSize.x + (delta.x / scale), MinWidth, ClientConfig.NativeWidth / scale);
            float newH = Mathf.Clamp(_resizeStartSize.y + (delta.y / scale), MinHeight, ClientConfig.NativeHeight / scale);
            _logicalWidth = newW;
            _logicalHeight = newH;
            WindowRect = new Rect(WindowRect.x, WindowRect.y, newW * scale, newH * scale);
        }
    }

    private static void SubmitInput()
    {
        string trimmed = _inputText?.Trim() ?? "";
        _inputText = "";
        ResetHistoryNavigation();
        ConsoleAutocompleteDrawer.Reset();

        if (!string.IsNullOrEmpty(trimmed))
        {
            ConsoleHistoryStore.Record(trimmed);
            _stickToBottom = true;

            if (ConsoleCommandRegistry.StartsWithPrefix(trimmed))
            {
                ConsoleCommandRegistry.Execute(trimmed, '.', _scopedRoot);
            }
            else
            {
                HandleCommandFeedback(ConsoleOutputKind.Warning, $"not a command: {trimmed}");
            }
        }

        // Keep input focused for rapid command entry.
        _requestFocus = true;
        SetTextFieldCursor(0);
    }

    private static void ApplySuggestion(ConsoleSuggestion suggestion)
    {
        if (suggestion == null || !suggestion.IsInsertable || string.IsNullOrEmpty(suggestion.InsertText)) return;

        _inputText = suggestion.InsertText;
        ResetHistoryNavigation();
        _requestFocus = true;
        ActiveTextFieldId = _lastInputFieldId;
        GUI.FocusWindow(WindowId);
        SetTextFieldCursor(_inputText.Length);
        ConsoleAutocompleteDrawer.UpdateSuggestions(_inputText, true, '.', _scopedRoot);
    }

    private static bool HandleHistoryNavigation(Event currentEvent)
    {
        if (currentEvent == null || currentEvent.type != EventType.KeyDown) return false;
        if (currentEvent.keyCode != KeyCode.UpArrow && currentEvent.keyCode != KeyCode.DownArrow) return false;
        if (ConsoleAutocompleteDrawer.IsVisible || ConsoleHistoryStore.Count == 0) return false;

        if (currentEvent.keyCode == KeyCode.UpArrow)
        {
            if (!_isBrowsingHistory)
            {
                _historyDraft = _inputText ?? "";
                _historyIndex = ConsoleHistoryStore.Count - 1;
                _isBrowsingHistory = true;
            }
            else if (_historyIndex > 0)
            {
                _historyIndex--;
            }

            _inputText = ConsoleHistoryStore.GetAt(_historyIndex);
            ConsoleAutocompleteDrawer.Reset();
            SetTextFieldCursor(_inputText.Length);
            currentEvent.Use();
            return true;
        }

        if (!_isBrowsingHistory) return false;

        if (_historyIndex < ConsoleHistoryStore.Count - 1)
        {
            _historyIndex++;
            _inputText = ConsoleHistoryStore.GetAt(_historyIndex);
        }
        else
        {
            _inputText = _historyDraft;
            ResetHistoryNavigation();
        }

        ConsoleAutocompleteDrawer.Reset();
        SetTextFieldCursor(_inputText.Length);
        currentEvent.Use();
        return true;
    }

    private static void ResetHistoryNavigation()
    {
        _historyIndex = -1;
        _isBrowsingHistory = false;
        _historyDraft = "";
    }

    private static void UnfocusInput()
    {
        if (_lastInputFieldId != -1 && ActiveTextFieldId == _lastInputFieldId)
        {
            ActiveTextFieldId = -1;
        }
        _requestFocus = false;
    }

    private static Rect GetScreenInputRect()
    {
        float border = Mathf.Max(1f, GUIManager.S(BorderThickness));
        float inputH = GUIManager.S(InputBarHeight);
        float pad = GUIManager.S(6f);
        float inputTop = WindowRect.height - border - pad - inputH;
        float inputW = WindowRect.width - (border * 2f) - (pad * 2f) - GUIManager.S(ResizeGripSize * 0.5f);
        return new Rect(WindowRect.x + border + pad, WindowRect.y + inputTop, inputW, inputH);
    }

    private sealed class ConsoleWindowSaveData
    {
        public bool IsOpen { get; set; }
        public float X { get; set; } = DefaultX;
        public float Y { get; set; } = -1f;
        public float Width { get; set; } = DefaultWidth;
        public float Height { get; set; } = DefaultHeight;
    }

    private sealed class ConsoleWindowSaveHandler : ISaveHandler
    {
        public string SectionKey => "ConsoleWindow";

        public object ExportData()
        {
            return new ConsoleWindowSaveData
            {
                IsOpen = IsOpen,
                X = _logicalX,
                Y = _logicalY,
                Width = _logicalWidth,
                Height = _logicalHeight
            };
        }

        public void ImportData(JToken token)
        {
            if (token == null) return;
            try
            {
                JToken target = (token is JObject obj && obj.TryGetValue(SectionKey, out var prop)) ? prop : token;
                var data = target.ToObject<ConsoleWindowSaveData>();
                if (data == null) return;

                IsOpen = data.IsOpen;
                _logicalX = data.X;
                _logicalY = data.Y;
                _logicalWidth = Mathf.Max(MinWidth, data.Width);
                _logicalHeight = Mathf.Max(MinHeight, data.Height);
            }
            catch
            {
                ResetToDefault();
            }
        }

        public void ResetToDefault()
        {
            SetOpen(false);
            _logicalX = DefaultX;
            _logicalY = -1f;
            _logicalWidth = DefaultWidth;
            _logicalHeight = DefaultHeight;
        }
    }
}
