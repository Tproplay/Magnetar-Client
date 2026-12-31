using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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
    public const int MaxLogEntries = 1000;

    private const string LogFileName = "Magnetar_Console.txt";
    private const string WarningFilePrefix = "[WARN] ";
    private const string AnimGroup = "ConsoleWindow";
    private const string AnimViewKey = "Main";
    private static readonly object _logFileLock = new();
    private static int _fileLineCount;
    private static string LogFilePath => Path.Combine(PathsManager.ConfigDir, LogFileName);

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
    public static bool HideOnMenu { get; set; }
    public static bool IsVisible => IsOpen && !(HideOnMenu && ClientConfig.showgui);
    public static bool IsInputFocused => IsVisible && _lastInputFieldId != -1 && ActiveTextFieldId == _lastInputFieldId;
    public static Rect WindowRect { get; private set; }

    private sealed class LogEntry
    {
        public ConsoleOutputKind Kind;
        public string Text;
    }

    private static readonly List<LogEntry> _log = new();
    private static CommandNode _scopedRoot;
    private static bool _initialized;
    private static bool _lastTargetVisible;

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

    // Log scroll & selection state
    private static float _logScrollY;
    private static bool _stickToBottom = true;
    private static bool _scrollbarDragging;
    private static float _scrollDragStartMouseY;
    private static float _scrollDragStartY;
    private static int _selectionAnchor = -1;
    private static int _selectionEnd = -1;
    private static bool _isSelectingLog;
    private static int _logSelectControlId;
    private static float _copiedBannerUntil;
    private static GUIStyle _rowHighlightStyle;
    private static GUIStyle _scrollbarFlatStyle;
    private static float _lastLogClickTime = -1f;
    private static int _lastLogClickRow = -1;
    private const float DoubleClickWindow = 0.35f;

    private static bool HasLogSelection => _selectionAnchor >= 0 && _selectionEnd >= 0 && _log.Count > 0;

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
                .AllowInMode(FilterRuleState.ParallelUniverseRuleId)
                .Describe("floating console window")
                .Then(CommandNode.Literal("clear")
                    .Describe("clear console output")
                    .Executes(_ =>
                    {
                        ClearOutput();
                        return null;
                    }))
                .Then(CommandNode.Literal("disableexternallog")
                    .Describe(() => $"disable external log: {(ConsoleCommandRegistry.DisableExternalLog ? "true" : "false")}")
                    .Executes(_ => $"disableexternallog is {(ConsoleCommandRegistry.DisableExternalLog ? "true" : "false")}.")
                    .Then(CommandNode.Literal("true")
                        .Describe("stop sending feedback to MelonLoader/BepInEx console")
                        .Executes(_ => SetDisableExternalLog(true)))
                    .Then(CommandNode.Literal("false")
                        .Describe("send feedback to MelonLoader/BepInEx console")
                        .Executes(_ => SetDisableExternalLog(false)))));

        LoadLogFromFile();
        _lastTargetVisible = IsVisible;
        AnimationHandler.SetViewImmediate(AnimGroup, AnimViewKey, _lastTargetVisible ? 1f : 0f);
        ConsoleCommandRegistry.OnCommandFeedback += HandleCommandFeedback;
        SaveLoad.RegisterHandler(new ConsoleWindowSaveHandler());
    }

    public static void SetOpen(bool open)
    {
        if (IsOpen == open) return;
        IsOpen = open;
        SyncFadeTarget();
    }

    private static void SyncFadeTarget()
    {
        bool shouldShow = IsVisible;
        if (shouldShow == _lastTargetVisible) return;

        _lastTargetVisible = shouldShow;
        AnimationHandler.FadeView(AnimGroup, AnimViewKey, shouldShow ? 1f : 0f, AnimationHandler.FadeSpeed);

        if (!shouldShow)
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
        ClearLogSelection();
        _logScrollY = 0f;
        _stickToBottom = true;
        WriteLogToFile();
    }

    private static string SetDisableExternalLog(bool disabled)
    {
        ConsoleCommandRegistry.DisableExternalLog = disabled;
        return $"disableexternallog -> {(disabled ? "true" : "false")}";
    }

    private static void HandleCommandFeedback(ConsoleOutputKind kind, string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        string[] lines = message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var serializedLines = new List<string>(lines.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (lines.Length > 1 && line.Length == 0) continue;

            string displayText = kind == ConsoleOutputKind.Command ? $"> {line}" : line;
            var entry = new LogEntry { Kind = kind, Text = displayText };
            _log.Add(entry);
            serializedLines.Add(SerializeEntryForFile(entry));

            if (_log.Count > MaxLogEntries)
            {
                _log.RemoveAt(0);
                if (_selectionAnchor >= 0) _selectionAnchor--;
                if (_selectionEnd >= 0) _selectionEnd--;
                if (_selectionAnchor < 0 || _selectionEnd < 0)
                {
                    ClearLogSelection();
                }
            }
        }

        if (serializedLines.Count > 0)
        {
            AppendLinesToFile(serializedLines);
        }

        if (_stickToBottom)
        {
            _logScrollY = float.MaxValue;
        }
    }

    private static string SerializeEntryForFile(LogEntry entry)
    {
        return entry.Kind == ConsoleOutputKind.Warning
            ? WarningFilePrefix + entry.Text
            : entry.Text;
    }

    private static void LoadLogFromFile()
    {
        try
        {
            string path = LogFilePath;
            if (!File.Exists(path)) return;

            string[] lines;
            lock (_logFileLock)
            {
                lines = File.ReadAllLines(path, Encoding.UTF8);
            }

            int start = Math.Max(0, lines.Length - MaxLogEntries);
            _log.Clear();

            for (int i = start; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (raw.StartsWith("> ", StringComparison.Ordinal))
                {
                    _log.Add(new LogEntry { Kind = ConsoleOutputKind.Command, Text = raw });
                }
                else if (raw.StartsWith(WarningFilePrefix, StringComparison.Ordinal))
                {
                    _log.Add(new LogEntry { Kind = ConsoleOutputKind.Warning, Text = raw.Substring(WarningFilePrefix.Length) });
                }
                else
                {
                    _log.Add(new LogEntry { Kind = ConsoleOutputKind.Output, Text = raw });
                }
            }

            _fileLineCount = lines.Length;
            if (_fileLineCount > MaxLogEntries)
            {
                WriteLogToFile();
            }

            _stickToBottom = true;
            _logScrollY = float.MaxValue;
        }
        catch (Exception ex)
        {
            Magnetar_Logger.ConsoleLogger?.Warning($"Failed to load '{LogFileName}': {ex.Message}");
        }
    }

    private static void AppendLinesToFile(List<string> serializedLines)
    {
        try
        {
            lock (_logFileLock)
            {
                string path = LogFilePath;
                if (_fileLineCount + serializedLines.Count > MaxLogEntries)
                {
                    WriteLogToFileLocked(path);
                    return;
                }

                var sb = new StringBuilder();
                for (int i = 0; i < serializedLines.Count; i++)
                {
                    sb.Append(serializedLines[i]).Append(Environment.NewLine);
                }

                File.AppendAllText(path, sb.ToString(), Encoding.UTF8);
                _fileLineCount += serializedLines.Count;
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.ConsoleLogger?.Warning($"Failed to append to '{LogFileName}': {ex.Message}");
        }
    }

    private static void WriteLogToFile()
    {
        try
        {
            lock (_logFileLock)
            {
                WriteLogToFileLocked(LogFilePath);
            }
        }
        catch (Exception ex)
        {
            Magnetar_Logger.ConsoleLogger?.Warning($"Failed to save '{LogFileName}': {ex.Message}");
        }
    }

    private static void WriteLogToFileLocked(string path)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < _log.Count; i++)
        {
            sb.Append(SerializeEntryForFile(_log[i])).Append(Environment.NewLine);
        }

        File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        _fileLineCount = _log.Count;
    }

    public static void Render(Event currentEvent)
    {
        if (!_initialized) Initialize();
        if (currentEvent == null) return;

        SyncFadeTarget();

        bool isInteractive = IsVisible;
        float fadeAlpha = AnimationHandler.GetViewAlpha(AnimGroup, AnimViewKey);
        if (fadeAlpha <= 0.001f) return;

        Rect bounds = GetVisibleBounds();
        float width = Mathf.Clamp(GUIManager.S(_logicalWidth), GUIManager.S(MinWidth), bounds.width);
        float height = Mathf.Clamp(GUIManager.S(_logicalHeight), GUIManager.S(MinHeight), bounds.height);

        float x = GUIManager.S(_logicalX);
        float y = _logicalY < 0f
            ? bounds.yMax - height - GUIManager.S(DefaultBottomMargin)
            : GUIManager.S(_logicalY);

        x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - width));
        y = Mathf.Clamp(y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - height));

        WindowRect = new Rect(x, y, width, height);

        if (isInteractive)
        {
            // Handle resize / drag updates globally so fast mouse movement outside the window stays smooth.
            HandleGlobalDragAndResize(currentEvent, bounds);

            // Keep game keys blocked while actively typing in the console window, even when menu is closed.
            if (IsInputFocused)
            {
                LockUI.BlockKeys = true;
            }

            // Escape unfocuses the input or clears log selection without closing the window.
            if (currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
            {
                if (IsInputFocused)
                {
                    UnfocusInput();
                    ConsoleAutocompleteDrawer.Reset();
                    currentEvent.Use();
                }
                else if (HasLogSelection)
                {
                    ClearLogSelection();
                    currentEvent.Use();
                }
            }

            // Ctrl+C / Ctrl+A operate on selected log rows when the command input isn't focused.
            if (!IsInputFocused && HasLogSelection)
            {
                HandleLogShortcuts(currentEvent);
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
                ConsoleAutocompleteDrawer.Render(screenInputRect, currentEvent, fadeAlpha, ApplySuggestion);
            }
        }

        Color prevColor = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, fadeAlpha);
        try
        {
            WindowRect = GUI.Window(WindowId, WindowRect, WindowDelegate, "", ThemeManager.ConsoleWindowStyle);
            LockUI.TrackWindowRect(WindowRect);
        }
        finally
        {
            GUI.color = prevColor;
        }

        if (!isInteractive) return;

        // Persist and clamp position changes.
        if (IsOpen && !_isResizing && !_isDraggingWindow)
        {
            float scale = Mathf.Max(0.01f, GUIManager.S(1f));
            float clampedX = Mathf.Clamp(WindowRect.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - WindowRect.width));
            float clampedY = Mathf.Clamp(WindowRect.y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - WindowRect.height));
            WindowRect = new Rect(clampedX, clampedY, WindowRect.width, WindowRect.height);
            _logicalX = clampedX / scale;
            _logicalY = clampedY / scale;
        }

        // Click outside the window blurs input and clears log selection without closing the window.
        if (currentEvent.type == EventType.MouseDown &&
            !WindowRect.Contains(currentEvent.mousePosition) &&
            !(ConsoleAutocompleteDrawer.IsVisible && ConsoleAutocompleteDrawer.PopupRect.Contains(currentEvent.mousePosition)))
        {
            if (IsInputFocused)
            {
                UnfocusInput();
                ConsoleAutocompleteDrawer.Reset();
            }
            if (HasLogSelection)
            {
                ClearLogSelection();
            }
        }

        // Prevent clicks/scrolls on the console window from leaking into the game world.
        if (!_isDraggingWindow && !_isResizing && !_scrollbarDragging && !_isSelectingLog &&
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
        bool isInteractive = IsVisible;
        // Allocate stable control IDs before any conditional returns so hotControl stays valid across all events.
        int dragId = GUIUtility.GetControlID(FocusType.Passive);
        int resizeId = GUIUtility.GetControlID(FocusType.Passive);
        int logSelectId = GUIUtility.GetControlID(FocusType.Passive);

        if (isInteractive &&
            (_isDraggingWindow || _isResizing || _scrollbarDragging || _isSelectingLog) &&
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
        string titleText = Time.realtimeSinceStartup < _copiedBannerUntil ? "Console  (Copied)" : "Console";
        GUI.Box(titleRect, titleText, ThemeManager.ConsoleTitleBarStyle);

        // Close button ('X')
        float closeSize = titleH - GUIManager.S(4f);
        Rect closeRect = new(w - border - closeSize - GUIManager.S(2f), border + GUIManager.S(2f), closeSize, closeSize);
        if (isInteractive)
        {
            if (GUI.Button(closeRect, "X", ThemeManager.CloseButtonStyle))
            {
                SetOpen(false);
                return;
            }
        }
        else
        {
            GUI.Box(closeRect, "X", ThemeManager.CloseButtonStyle);
        }

        // Title bar drag (manual tracking with hotControl; avoids Input.GetMouseButton which ResetInputAxes clears).
        Rect dragRect = new(titleRect.x, titleRect.y, titleRect.width - closeSize - GUIManager.S(6f), titleRect.height);
        if (isInteractive && e.type == EventType.MouseDown && e.button == 0 && dragRect.Contains(e.mousePosition))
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
        DrawLogArea(logAreaRect, e, logSelectId, isInteractive);

        // Input box
        Rect inputBgRect = new(border + pad, inputTop, w - (border * 2f) - (pad * 2f) - GUIManager.S(ResizeGripSize * 0.5f), inputH);
        GUI.Box(inputBgRect, "", ThemeManager.ConsoleInputStyle);

        Rect tfRect = new(inputBgRect.x + GUIManager.S(2f), inputBgRect.y + GUIManager.S(2f), inputBgRect.width - GUIManager.S(4f), inputBgRect.height - GUIManager.S(4f));
        int controlId = tfRect.GetHashCode();
        _lastInputFieldId = controlId;

        if (isInteractive && _requestFocus)
        {
            ActiveTextFieldId = controlId;
            GUI.FocusWindow(WindowId);
            if (e.type == EventType.Repaint)
            {
                _requestFocus = false;
            }
        }

        // Handle navigation & submit directly inside DrawWindow with the exact controlId.
        if (isInteractive && e != null && ActiveTextFieldId == controlId && !ConsoleKeyCapture.IsSuppressingTextInput)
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

        if (isInteractive)
        {
            string updatedText = DrawManualTextField(tfRect, _inputText, "Type a command...");
            bool submittedFromMobile = ConsumeTextFieldSubmit(controlId);
            if (IsInputFocused && HasLogSelection)
            {
                ClearLogSelection();
            }
            if (updatedText != _inputText)
            {
                if (_isBrowsingHistory)
                {
                    ResetHistoryNavigation();
                }

                _inputText = updatedText;
                if (!submittedFromMobile)
                {
                    ConsoleAutocompleteDrawer.UpdateSuggestions(_inputText, ConsoleCommandRegistry.StartsWithPrefix(_inputText), '.', _scopedRoot);
                }
            }
            if (submittedFromMobile)
            {
                SubmitInput(keepFocus: false);
                return;
            }
        }
        else
        {
            string displayText = string.IsNullOrEmpty(_inputText) ? "Type a command..." : _inputText;
            Color prevInputColor = GUI.color;
            if (string.IsNullOrEmpty(_inputText))
            {
                GUI.color = new Color(prevInputColor.r, prevInputColor.g, prevInputColor.b, prevInputColor.a * 0.5f);
            }
            GUI.Label(new Rect(tfRect.x + 5f, tfRect.y, Mathf.Max(0f, tfRect.width - 5f), tfRect.height), displayText, ThemeManager.TextStyle);
            GUI.color = prevInputColor;
        }

        // Resize grip (bottom-right corner)
        float grip = GUIManager.S(ResizeGripSize);
        Rect gripRect = new(w - grip, h - grip, grip, grip);
        GUI.Box(new Rect(gripRect.x + grip * 0.55f, gripRect.y + grip * 0.55f, grip * 0.35f, grip * 0.35f), "", ThemeManager.ConsoleBorderStyle);

        if (isInteractive)
        {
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

    private static void DrawLogArea(Rect area, Event e, int logSelectId, bool isInteractive)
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
        if (isInteractive && needsScrollbar && e.type == EventType.ScrollWheel && area.Contains(e.mousePosition))
        {
            _logScrollY = Mathf.Clamp(_logScrollY + (e.delta.y * GUIManager.S(22f)), 0f, maxScroll);
            _stickToBottom = _logScrollY >= maxScroll - 2f;
            e.Use();
        }

        // Scrollbar
        if (needsScrollbar)
        {
            Rect trackRect = new(area.x + textWidth + sbGap, area.y, sbWidth, area.height);
            Rect hitRect = new(trackRect.x - GUIManager.S(3f), trackRect.y, trackRect.width + GUIManager.S(6f), trackRect.height);
            float thumbRatio = Mathf.Clamp01(area.height / contentHeight);
            float thumbHeight = Mathf.Max(GUIManager.S(16f), area.height * thumbRatio);
            float scrollPct = maxScroll > 0f ? _logScrollY / maxScroll : 0f;
            float thumbY = area.y + ((area.height - thumbHeight) * scrollPct);
            Rect thumbRect = new(trackRect.x, thumbY, sbWidth, thumbHeight);

            if (isInteractive)
            {
                if (e.type == EventType.MouseDown && e.button == 0 && hitRect.Contains(e.mousePosition))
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
            }

            _scrollbarFlatStyle ??= new GUIStyle();
            if (_scrollbarFlatStyle.normal.background != Texture2D.whiteTexture)
            {
                _scrollbarFlatStyle.normal.background = Texture2D.whiteTexture;
            }

            bool sbActive = isInteractive && (_scrollbarDragging || hitRect.Contains(e.mousePosition));
            Color prevSbColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, prevSbColor.a * 0.08f);
            GUI.Box(trackRect, "", _scrollbarFlatStyle);
            GUI.color = new Color(prevSbColor.r, prevSbColor.g, prevSbColor.b, prevSbColor.a * (sbActive ? 1f : 0.78f));
            GUI.Box(thumbRect, "", ThemeManager.ConsoleBorderStyle);
            GUI.color = prevSbColor;
        }

        // Row selection & copy interactions (click/drag to select, double-click LMB to copy).
        float contentWidth = needsScrollbar ? textWidth : area.width;
        Rect textAreaRect = new(area.x, area.y, contentWidth, area.height);
        if (isInteractive && _log.Count > 0)
        {
            if (e.type == EventType.MouseDown && textAreaRect.Contains(e.mousePosition))
            {
                float localY = e.mousePosition.y - area.y + _logScrollY;
                int hitIndex = FindRowIndexAtY(heights, lineSpacing, localY);

                if (e.button == 0 && hitIndex >= 0)
                {
                    UnfocusInput();
                    ConsoleAutocompleteDrawer.Reset();

                    float now = Time.unscaledTime;
                    bool isDoubleClick = hitIndex == _lastLogClickRow &&
                        (e.clickCount >= 2 || (now - _lastLogClickTime) < DoubleClickWindow);

                    if (e.shift && _selectionAnchor >= 0)
                    {
                        _selectionEnd = hitIndex;
                    }
                    else
                    {
                        _selectionAnchor = hitIndex;
                        _selectionEnd = hitIndex;
                    }

                    if (isDoubleClick)
                    {
                        _lastLogClickTime = -1f;
                        _lastLogClickRow = -1;
                        _isSelectingLog = false;
                        CopySelectedLogLines(stripCommandPrefix: true);
                    }
                    else
                    {
                        _lastLogClickTime = now;
                        _lastLogClickRow = hitIndex;
                        _isSelectingLog = true;
                        _logSelectControlId = logSelectId;
                        GUIUtility.hotControl = logSelectId;
                    }
                    e.Use();
                }
            }
            else if (_isSelectingLog && e.type == EventType.MouseDrag && GUIUtility.hotControl == _logSelectControlId)
            {
                if (needsScrollbar)
                {
                    if (e.mousePosition.y < area.y)
                    {
                        _logScrollY = Mathf.Clamp(_logScrollY - GUIManager.S(12f), 0f, maxScroll);
                        _stickToBottom = false;
                    }
                    else if (e.mousePosition.y > area.yMax)
                    {
                        _logScrollY = Mathf.Clamp(_logScrollY + GUIManager.S(12f), 0f, maxScroll);
                        _stickToBottom = _logScrollY >= maxScroll - 2f;
                    }
                }

                float localY = e.mousePosition.y - area.y + _logScrollY;
                int hitIndex = FindRowIndexAtY(heights, lineSpacing, localY);
                if (hitIndex >= 0)
                {
                    _selectionEnd = hitIndex;
                }
                e.Use();
            }
        }

        // Clipped log lines
        Color prevTextColor = logStyle.normal.textColor;
        Color prevGuiColor = GUI.color;
        Texture2D highlightTex = ThemeManager.TextHighlightedStyle?.normal?.background ?? Texture2D.whiteTexture;
        _rowHighlightStyle ??= new GUIStyle();
        if (_rowHighlightStyle.normal.background != highlightTex)
        {
            _rowHighlightStyle.normal.background = highlightTex;
        }
        Vector2 localMouseInGroup = e.mousePosition - new Vector2(area.x, area.y);
        bool pointerInsideTextArea = isInteractive && textAreaRect.Contains(e.mousePosition);

        GUI.BeginGroup(new Rect(area.x, area.y, contentWidth, area.height));
        try
        {
            float y = -_logScrollY;
            for (int i = 0; i < _log.Count; i++)
            {
                float rowH = heights[i];
                if (y + rowH >= 0f && y <= area.height)
                {
                    Rect rowRect = new(0f, y, contentWidth, rowH);
                    bool selected = IsRowSelected(i);
                    bool hovered = pointerInsideTextArea && rowRect.Contains(localMouseInGroup);

                    if (selected || hovered)
                    {
                        GUI.color = selected
                            ? new Color(prevGuiColor.r, prevGuiColor.g, prevGuiColor.b, prevGuiColor.a * 0.35f)
                            : new Color(prevGuiColor.r, prevGuiColor.g, prevGuiColor.b, prevGuiColor.a * 0.12f);
                        GUI.Box(rowRect, "", _rowHighlightStyle);
                        GUI.color = prevGuiColor;
                    }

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
            GUI.color = prevGuiColor;
            logStyle.normal.textColor = prevTextColor;
            GUI.EndGroup();
        }
    }

    private static int FindRowIndexAtY(float[] heights, float lineSpacing, float localY)
    {
        if (heights.Length == 0) return -1;
        if (localY < 0f) return 0;

        float y = 0f;
        for (int i = 0; i < heights.Length; i++)
        {
            float rowEnd = y + heights[i] + lineSpacing;
            if (localY < rowEnd) return i;
            y = rowEnd;
        }
        return heights.Length - 1;
    }

    private static bool IsRowSelected(int index)
    {
        if (!HasLogSelection) return false;
        int min = Math.Min(_selectionAnchor, _selectionEnd);
        int max = Math.Max(_selectionAnchor, _selectionEnd);
        return index >= min && index <= max;
    }

    private static void ClearLogSelection()
    {
        _selectionAnchor = -1;
        _selectionEnd = -1;
        _isSelectingLog = false;
    }

    private static void HandleLogShortcuts(Event e)
    {
        if (e == null || e.type != EventType.KeyDown) return;
        bool ctrl = e.control || e.command;
        if (!ctrl) return;

        if (e.keyCode == KeyCode.C)
        {
            CopySelectedLogLines();
            e.Use();
        }
        else if (e.keyCode == KeyCode.A && _log.Count > 0)
        {
            _selectionAnchor = 0;
            _selectionEnd = _log.Count - 1;
            e.Use();
        }
    }

    private static void CopySelectedLogLines(bool stripCommandPrefix = false)
    {
        if (!HasLogSelection) return;

        int min = Mathf.Clamp(Math.Min(_selectionAnchor, _selectionEnd), 0, _log.Count - 1);
        int max = Mathf.Clamp(Math.Max(_selectionAnchor, _selectionEnd), 0, _log.Count - 1);

        var sb = new StringBuilder();
        for (int i = min; i <= max; i++)
        {
            if (i > min) sb.Append(Environment.NewLine);
            LogEntry entry = _log[i];
            string text = stripCommandPrefix &&
                          entry.Kind == ConsoleOutputKind.Command &&
                          entry.Text.StartsWith("> ", StringComparison.Ordinal)
                ? entry.Text.Substring(2)
                : entry.Text;
            sb.Append(text);
        }

        GUIUtility.systemCopyBuffer = sb.ToString();
        _copiedBannerUntil = Time.realtimeSinceStartup + 1.5f;
    }

    private static void CancelPointerInteractions()
    {
        int activeHot = GUIUtility.hotControl;
        if ((_dragControlId != 0 && activeHot == _dragControlId) ||
            (_resizeControlId != 0 && activeHot == _resizeControlId) ||
            (_logSelectControlId != 0 && activeHot == _logSelectControlId))
        {
            GUIUtility.hotControl = 0;
        }
        _isDraggingWindow = false;
        _dragControlId = 0;
        _isResizing = false;
        _resizeControlId = 0;
        _isSelectingLog = false;
        _logSelectControlId = 0;
        _scrollbarDragging = false;
    }

    private static void HandleGlobalDragAndResize(Event e, Rect bounds)
    {
        bool anyActive = _isDraggingWindow || _isResizing || _scrollbarDragging || _isSelectingLog;
        if (!anyActive) return;

        bool releaseEvent = e.type == EventType.MouseUp || e.rawType == EventType.MouseUp || !Application.isFocused;
        // Rely on hotControl ownership instead of Input.GetMouseButton(0), since Input.ResetInputAxes()
        // elsewhere in OnGUI resets Input.GetMouseButton(0) to false.
        bool hotControlLost =
            e.type == EventType.Repaint &&
            ((_isDraggingWindow && GUIUtility.hotControl != _dragControlId) ||
             (_isResizing && GUIUtility.hotControl != _resizeControlId) ||
             (_isSelectingLog && GUIUtility.hotControl != _logSelectControlId));

        if (releaseEvent || hotControlLost)
        {
            CancelPointerInteractions();
            return;
        }

        float scale = Mathf.Max(0.01f, GUIManager.S(1f));

        if (_isDraggingWindow && (e.type == EventType.MouseDrag || e.type == EventType.Repaint))
        {
            float newX = Mathf.Clamp(e.mousePosition.x - _dragOffset.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - WindowRect.width));
            float newY = Mathf.Clamp(e.mousePosition.y - _dragOffset.y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - WindowRect.height));
            _logicalX = newX / scale;
            _logicalY = newY / scale;
            WindowRect = new Rect(newX, newY, WindowRect.width, WindowRect.height);
        }

        if (_isResizing && (e.type == EventType.MouseDrag || e.type == EventType.Repaint))
        {
            Vector2 delta = e.mousePosition - _resizeStartMouse;
            float newW = Mathf.Clamp(_resizeStartSize.x + (delta.x / scale), MinWidth, bounds.width / scale);
            float newH = Mathf.Clamp(_resizeStartSize.y + (delta.y / scale), MinHeight, bounds.height / scale);
            _logicalWidth = newW;
            _logicalHeight = newH;
            WindowRect = new Rect(WindowRect.x, WindowRect.y, newW * scale, newH * scale);
        }
    }

    /// <summary>
    /// Computes the full physical screen bounds mapped into the active letterboxed 16:9 <c>GUI.matrix</c> space
    /// (matches the TRS transform in <c>CoreGUI.OnGUI</c>), allowing wide/tall displays to use edge-to-edge space.
    /// </summary>
    private static Rect GetVisibleBounds()
    {
        float scaleX = Screen.width / ClientConfig.NativeWidth;
        float scaleY = Screen.height / ClientConfig.NativeHeight;
        float uniformScale = Mathf.Min(scaleX, scaleY);
        if (uniformScale <= 0.0001f)
        {
            return new Rect(0f, 0f, ClientConfig.NativeWidth, ClientConfig.NativeHeight);
        }

        float offsetX = (Screen.width - (ClientConfig.NativeWidth * uniformScale)) * 0.5f;
        float offsetY = (Screen.height - (ClientConfig.NativeHeight * uniformScale)) * 0.5f;
        return new Rect(
            -offsetX / uniformScale,
            -offsetY / uniformScale,
            Screen.width / uniformScale,
            Screen.height / uniformScale
        );
    }

    private static void SubmitInput(bool keepFocus = true)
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
                HandleCommandFeedback(ConsoleOutputKind.Command, trimmed);
                HandleCommandFeedback(ConsoleOutputKind.Warning, $"not a command: {trimmed}");
            }
        }

        // Keep input focused for rapid command entry on desktop; let Android keyboard stay dismissed.
        _requestFocus = keepFocus;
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
        public bool DisableExternalLog { get; set; }
        public bool HideOnMenu { get; set; }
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
                Height = _logicalHeight,
                DisableExternalLog = ConsoleCommandRegistry.DisableExternalLog,
                HideOnMenu = HideOnMenu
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
                ConsoleCommandRegistry.DisableExternalLog = data.DisableExternalLog;
                HideOnMenu = data.HideOnMenu;
                _lastTargetVisible = IsVisible;
                AnimationHandler.SetViewImmediate(AnimGroup, AnimViewKey, _lastTargetVisible ? 1f : 0f);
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
            ConsoleCommandRegistry.DisableExternalLog = false;
            HideOnMenu = false;
            _lastTargetVisible = false;
            AnimationHandler.SetViewImmediate(AnimGroup, AnimViewKey, 0f);
        }
    }
}
