using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Magnetar_Client.Api;
using Magnetar_Client.Core.ConsoleManager_;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using UnityEngine;
using static Magnetar_Client.UI.WindowDrawing.DrawSetting;
using static Magnetar_Client.Utils.Magnetar_Logger;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.Core;

/// <summary>
/// Global bottom input bar that switches context automatically between
/// MultiSelect search, Module search, and the general Console command input.
/// Typing any registered command prefix ('/' or '.') temporarily overrides
/// the active context with Command Mode without modifying saved search queries.
/// </summary>
public static class ConsoleManager
{
    public const int WindowId = 999;
    public const int MaxHistoryCount = ConsoleHistoryStore.MaxHistoryCount;

    public const string ContextConsole = "Console";
    public const string ContextModuleSearch = "ModuleSearch";
    public const string ContextMultiSelectSearch = "MultiSelectSearch";

    /// <summary>
    /// Allows the console bar to open and render even when the main Magnetar menu is closed.
    /// Defaults to false; toggle on when adding in-game console support.
    /// </summary>
    public static bool AllowWhenMenuClosed;

    public static float AnimationSpeed = 15f;
    public static float WidthMultiplier = 2.25f;

    public static bool IsOpen { get; private set; }
    public static float AnimProgress { get; private set; }
    public static Rect WindowRect { get; private set; }

    public static string ModuleSearchQuery { get; set; } = "";
    public static string CommandText { get; set; } = "";
    public static string ActiveContextId { get; private set; } = ContextConsole;
    public static bool IsInCommandMode => _isCommandModeOverride || ConsoleCommandRegistry.StartsWithPrefix(CommandText);

    public static event Action<string> OnCommandSubmitted;

    public sealed class ConsoleContext
    {
        public string Id { get; init; }
        public Func<string> GetText { get; init; }
        public Action<string> SetText { get; init; }
        public Func<string> GetPlaceholder { get; init; }
        public Action<string> OnSubmit { get; init; }
        public bool AlwaysShowOnAndroid { get; init; }
        public bool CloseOnSubmit { get; init; }
    }

    private static bool _initialized;
    private static bool _wasFocused;
    private static bool _requestFocus;
    private static bool _isCommandModeOverride;
    private static int _historyIndex = -1;
    private static bool _isBrowsingHistory;
    private static string _historyDraft = "";
    private static bool _historyEnteredFromOverride;
    private static int _lastFieldId = -1;
    private static string _lastContextId;
    private static ConsoleContext _baseContext;
    private static ConsoleContext _currentContext;

    private static ConsoleContext _consoleContext;
    private static ConsoleContext _moduleSearchContext;
    private static ConsoleContext _multiSelectSearchContext;

    private static GUI.WindowFunction _cachedWindowDelegate;
    private static GUI.WindowFunction WindowDelegate => _cachedWindowDelegate ??=
        Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawWindow);

    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        ConsoleCommandRegistry.InitializeDefaults();
        ConsoleWindow.Initialize();

        _consoleContext = new ConsoleContext
        {
            Id = ContextConsole,
            GetText = () => CommandText,
            SetText = value =>
            {
                CommandText = value ?? "";
                if (_isCommandModeOverride && string.IsNullOrEmpty(CommandText))
                {
                    _isCommandModeOverride = false;
                }
            },
            GetPlaceholder = () => Translate("Console..."),
            OnSubmit = SubmitConsoleCommand,
            AlwaysShowOnAndroid = false,
            CloseOnSubmit = true
        };

        _moduleSearchContext = new ConsoleContext
        {
            Id = ContextModuleSearch,
            GetText = () => ModuleSearchQuery,
            SetText = value => ModuleSearchQuery = value ?? "",
            GetPlaceholder = () => Translate("Search..."),
            AlwaysShowOnAndroid = true,
            CloseOnSubmit = false
        };

        _multiSelectSearchContext = new ConsoleContext
        {
            Id = ContextMultiSelectSearch,
            GetText = () => multiSelectSearchQuery ?? "",
            SetText = SetMultiSelectSearchQuery,
            GetPlaceholder = () => Translate("Search..."),
            AlwaysShowOnAndroid = false,
            CloseOnSubmit = false
        };

        SafeToCloseManager.RegisterInterceptor(HandleEscape);
        _baseContext = _consoleContext;
        _currentContext = _consoleContext;

        RegisterBuiltInCommands();
    }

    private static void RegisterBuiltInCommands()
    {
        Type[] exportedTypes;
        try
        {
            exportedTypes = Assembly.GetExecutingAssembly().GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            exportedTypes = ex.Types.Where(t => t != null).ToArray();
        }

        var commandTypes = exportedTypes
            .Where(t => t.IsClass
                        && !t.IsAbstract
                        && typeof(IConsoleCommand).IsAssignableFrom(t)
                        && t.Namespace != null
                        && t.Namespace.StartsWith("Magnetar_Client.ConsoleCommands", StringComparison.Ordinal))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var type in commandTypes)
        {
            try
            {
                var instance = (IConsoleCommand)Activator.CreateInstance(type);
                ConsoleCommandRegistry.RegisterCommand(instance);
            }
            catch (Exception ex)
            {
                ConsoleLogger?.Error($"Failed to register command '{type.FullName}': {ex}");
            }
        }
    }

    public static void RegisterPrefix(char prefix, string name, ConsolePrefixHandler handler = null)
    {
        ConsoleCommandRegistry.InitializeDefaults();
        ConsoleWindow.Initialize();
        ConsoleCommandRegistry.RegisterPrefix(prefix, name, handler);
    }

    public static void RegisterCommand(IConsoleCommand command)
    {
        ConsoleCommandRegistry.InitializeDefaults();
        ConsoleWindow.Initialize();
        ConsoleCommandRegistry.RegisterCommand(command);
    }

    public static void RegisterCommand(char prefix, CommandNode node)
    {
        ConsoleCommandRegistry.InitializeDefaults();
        ConsoleWindow.Initialize();
        ConsoleCommandRegistry.RegisterNode(prefix, node);
    }

    public static bool UnregisterCommand(char prefix, string name)
    {
        return ConsoleCommandRegistry.UnregisterCommand(prefix, name);
    }

    public static bool ExecuteCommand(string rawCommand)
    {
        ConsoleCommandRegistry.InitializeDefaults();
        ConsoleWindow.Initialize();
        return ConsoleCommandRegistry.Execute(rawCommand);
    }

    public static void Open(bool focus = true)
    {
        IsOpen = true;
        if (focus)
        {
            _requestFocus = true;
            _wasFocused = false;
            ActiveTextFieldId = GetTextFieldId();
            GUI.FocusWindow(WindowId);
        }
    }

    public static void Close()
    {
        IsOpen = false;
        _requestFocus = false;
        _wasFocused = false;
        _isCommandModeOverride = false;
        ResetHistoryNavigation();
        ConsoleAutocompleteDrawer.Reset();

        if (ActiveTextFieldId == GetEffectiveFieldId())
        {
            ActiveTextFieldId = -1;
        }
    }

    public static void Render(Event currentEvent)
    {
        if (!_initialized) Initialize();
        if (currentEvent == null) return;

        // Intercept keys while "?key" capture is active before console/window handlers run.
        ConsoleKeyCapture.ProcessEvent(currentEvent);

        // Floating console window renders everywhere (menu open or closed).
        ConsoleWindow.Render(currentEvent);

        bool isMenuOpen = AnimationHandler.ShouldRenderGUI;
        if (!isMenuOpen && !AllowWhenMenuClosed)
        {
            if (IsOpen || AnimProgress > 0f)
            {
                Close();
                AnimProgress = 0f;
            }
            return;
        }

        ConsoleContext baseContext = ResolveBaseContext(isMenuOpen);
        _baseContext = baseContext;

        // While the floating console window is visible, the bottom bar stays strictly for
        // Module/MultiSelect search so there aren't two competing command inputs.
        if (ConsoleWindow.IsVisible && ReferenceEquals(baseContext, _consoleContext))
        {
            if (IsOpen || AnimProgress > 0f)
            {
                Close();
                AnimProgress = 0f;
            }
            return;
        }

        if (_isCommandModeOverride && string.IsNullOrEmpty(CommandText))
        {
            _isCommandModeOverride = false;
        }

        ConsoleContext activeContext = _isCommandModeOverride ? _consoleContext : baseContext;
        _currentContext = activeContext;
        ActiveContextId = activeContext.Id;

        if (_lastContextId != activeContext.Id)
        {
            _lastContextId = activeContext.Id;
            _wasFocused = false;

            if (!IsAlwaysOpenHere(baseContext))
            {
                _requestFocus = false;
            }
        }

        int fieldId = GetEffectiveFieldId();
        bool keepOpenOnAndroid = IsAlwaysOpenHere(baseContext);

        // Update autocomplete suggestions based on the current active text.
        // Suppress autocomplete while actively scrolling through history or while the floating
        // console window owns keyboard focus.
        if (!ConsoleWindow.IsInputFocused)
        {
            string currentTextForAutocomplete = activeContext.GetText() ?? "";
            bool showAutocomplete = IsOpen && !_isBrowsingHistory && ConsoleCommandRegistry.StartsWithPrefix(currentTextForAutocomplete);
            ConsoleAutocompleteDrawer.UpdateSuggestions(currentTextForAutocomplete, showAutocomplete);
        }

        if (ConsoleKeyCapture.IsSuppressingTextInput)
        {
            // Skip nav/submit handling while key capture or held-key drain is active.
        }
        else if (IsOpen && ActiveTextFieldId == fieldId &&
            (ConsoleAutocompleteDrawer.HandleNavigationEvent(currentEvent, ApplySuggestion) ||
             HandleHistoryNavigation(currentEvent, activeContext)))
        {
            // Navigation event (autocomplete or command history) consumed.
        }
        else if (keepOpenOnAndroid)
        {
            IsOpen = true;
            AnimProgress = 1f;

            if (currentEvent.type == EventType.KeyDown &&
                (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter) &&
                ActiveTextFieldId == fieldId)
            {
                SubmitActiveContext(activeContext);
                currentEvent.Use();
            }
        }
        else
        {
            if (currentEvent.type == EventType.KeyDown &&
                (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter))
            {
                if (IsOpen && ActiveTextFieldId == fieldId)
                {
                    SubmitActiveContext(activeContext);
                    currentEvent.Use();
                }
                else if (ActiveTextFieldId == -1)
                {
                    Open(focus: true);
                    currentEvent.Use();
                }
            }
            else if (!ClientConfig.showgui && AllowWhenMenuClosed && IsOpen &&
                     currentEvent.type == EventType.KeyDown && currentEvent.keyCode == KeyCode.Escape)
            {
                if (HandleEscape())
                {
                    currentEvent.Use();
                }
            }

            if (IsOpen)
            {
                if (ActiveTextFieldId == fieldId)
                {
                    _wasFocused = true;
                }

                string currentText = activeContext.GetText() ?? "";
                if (_wasFocused && ActiveTextFieldId == -1 && string.IsNullOrEmpty(currentText))
                {
                    Close();
                }
            }

            if (currentEvent.type == EventType.Repaint)
            {
                float targetProgress = IsOpen ? 1f : 0f;
                AnimProgress = Mathf.Lerp(AnimProgress, targetProgress, Time.unscaledDeltaTime * AnimationSpeed);
            }
        }

        if (AnimProgress <= 0.01f)
        {
            if (!ConsoleWindow.IsInputFocused)
            {
                ConsoleAutocompleteDrawer.Reset();
            }
            return;
        }

        float searchWidth = GetWindowWidth();
        float searchHeight = GUIManager.S(30f);

        float targetY = ClientConfig.NativeHeight - searchHeight - GUIManager.S(20f);
        float hiddenY = ClientConfig.NativeHeight + GUIManager.S(10f);
        float currentY = Mathf.Lerp(hiddenY, targetY, AnimProgress);
        float currentX = (ClientConfig.NativeWidth / 2f) - (searchWidth / 2f);

        WindowRect = new Rect(currentX, currentY, searchWidth, searchHeight);

        float fadeAlpha = isMenuOpen ? AnimationHandler.FadeProgress : 1f;

        // Render autocomplete popup before the console bar so clicking a row consumes MouseDown
        // before the bar's text field sees a click outside its bounds.
        if (!ConsoleWindow.IsInputFocused && ConsoleAutocompleteDrawer.IsVisible)
        {
            ConsoleAutocompleteDrawer.Render(WindowRect, currentEvent, fadeAlpha * AnimProgress, ApplySuggestion);
        }

        Color prevColor = GUI.color;
        if (isMenuOpen)
        {
            GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * AnimationHandler.FadeProgress);
        }

        try
        {
            WindowRect = GUI.Window(WindowId, WindowRect, WindowDelegate, "", ThemeManager.CategoryWindowStyle);
            LockUI.TrackWindowRect(WindowRect);
        }
        finally
        {
            GUI.color = prevColor;
        }

        if (WindowRect.Contains(currentEvent.mousePosition))
        {
            if (currentEvent.type == EventType.MouseDown || currentEvent.rawType == EventType.MouseDown
                || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                Input.ResetInputAxes();
            }
        }
    }

    private static void DrawWindow(int id)
    {
        ConsoleContext context = _currentContext ?? _consoleContext;
        Rect tfRect = GetTextFieldRect(WindowRect.width);
        int controlId = tfRect.GetHashCode();
        _lastFieldId = controlId;

        if (_requestFocus)
        {
            ActiveTextFieldId = controlId;
            GUI.FocusWindow(WindowId);

            if (Event.current.type == EventType.Repaint)
            {
                _requestFocus = false;
            }
        }

        // Handle navigation & submit directly inside DrawWindow using the exact controlId
        // and Event.current that DrawManualTextField sees, so Return/Tab/Arrows can never be missed.
        Event winEvent = Event.current;
        if (winEvent != null && IsOpen && ActiveTextFieldId == controlId && !ConsoleKeyCapture.IsSuppressingTextInput)
        {
            if (ConsoleAutocompleteDrawer.HandleNavigationEvent(winEvent, ApplySuggestion) ||
                HandleHistoryNavigation(winEvent, context))
            {
                return;
            }

            if (winEvent.type == EventType.KeyDown &&
                (winEvent.keyCode == KeyCode.Return || winEvent.keyCode == KeyCode.KeypadEnter))
            {
                SubmitActiveContext(context);
                winEvent.Use();
                return;
            }
        }

        string currentText = context.GetText() ?? "";
        string placeholder = context.GetPlaceholder?.Invoke() ?? "";
        string updatedText = DrawManualTextField(tfRect, currentText, placeholder);
        bool submittedFromMobile = ConsumeTextFieldSubmit(controlId);

        if (updatedText != currentText)
        {
            if (_isBrowsingHistory)
            {
                ResetHistoryNavigation();
            }

            // Typing a registered command prefix overrides search contexts without modifying saved queries.
            if (!_isCommandModeOverride &&
                !ReferenceEquals(context, _consoleContext) &&
                ConsoleCommandRegistry.StartsWithPrefix(updatedText))
            {
                CommandText = updatedText;
                _isCommandModeOverride = true;
                _currentContext = _consoleContext;
                ActiveContextId = ContextConsole;
                SetTextFieldCursor(CommandText.Length);
                if (!submittedFromMobile)
                {
                    ConsoleAutocompleteDrawer.UpdateSuggestions(CommandText, IsOpen);
                    return;
                }
                context = _consoleContext;
            }
            else
            {
                context.SetText?.Invoke(updatedText);

                if (!submittedFromMobile && ReferenceEquals(context, _consoleContext))
                {
                    ConsoleAutocompleteDrawer.UpdateSuggestions(CommandText, IsOpen && ConsoleCommandRegistry.StartsWithPrefix(CommandText));
                }
            }
        }

        if (submittedFromMobile)
        {
            SubmitActiveContext(context);
        }
    }

    private static void ApplySuggestion(ConsoleSuggestion suggestion)
    {
        if (suggestion == null || !suggestion.IsInsertable || string.IsNullOrEmpty(suggestion.InsertText)) return;

        CommandText = suggestion.InsertText;
        ResetHistoryNavigation();
        if (!ReferenceEquals(_baseContext, _consoleContext))
        {
            _isCommandModeOverride = true;
        }

        _currentContext = _consoleContext;
        ActiveContextId = ContextConsole;

        int fieldId = GetEffectiveFieldId();
        ActiveTextFieldId = fieldId;
        _requestFocus = true;
        _wasFocused = true;
        GUI.FocusWindow(WindowId);
        SetTextFieldCursor(CommandText.Length);
        ConsoleAutocompleteDrawer.UpdateSuggestions(CommandText, IsOpen);
    }

    private static ConsoleContext ResolveBaseContext(bool isMenuOpen)
    {
        if (isMenuOpen && ClientConfig.showgui)
        {
            if (IsAnyMultiSelectOpen())
            {
                return _multiSelectSearchContext;
            }

            if (ClientConfig.CurrentTab == TabType.MODULES &&
                ModuleManager.CurrentWindow == ModuleManager.WindowType.Modules)
            {
                return _moduleSearchContext;
            }
        }

        return _consoleContext;
    }

    private static bool IsAnyMultiSelectOpen()
    {
        if (ClientConfig.CurrentTab == TabType.MODULES &&
            ModuleManager.CurrentWindow == ModuleManager.WindowType.SelectionGUI &&
            MultiSelectWindowDrawer.ActiveMultiSelect != null)
        {
            return true;
        }

        if (ClientConfig.CurrentTab == TabType.HUD && HUDManager.IsSelectingElements)
        {
            return true;
        }

        if (ClientConfig.CurrentTab == TabType.GUI && GUIManager.isSelectingSubWindow)
        {
            return true;
        }

        return false;
    }

    private static bool IsAlwaysOpenHere(ConsoleContext context)
    {
#if ANDROID
        return context.AlwaysShowOnAndroid;
#else
        return false;
#endif
    }

    private static void SubmitActiveContext(ConsoleContext context)
    {
        string text = context.GetText() ?? "";
        ActiveTextFieldId = -1;
        _wasFocused = false;

        bool wasCommandOverride = _isCommandModeOverride;
        context.OnSubmit?.Invoke(text);
        ConsoleAutocompleteDrawer.Reset();

        // Keep Android's Modules search bar open after submitting a command override.
        if (context.CloseOnSubmit && !(wasCommandOverride && IsAlwaysOpenHere(_baseContext)))
        {
            Close();
        }
        else if (wasCommandOverride)
        {
            _isCommandModeOverride = false;
        }
    }

    private static void SubmitConsoleCommand(string rawCommand)
    {
        string trimmed = rawCommand?.Trim() ?? "";
        CommandText = "";
        _isCommandModeOverride = false;
        ResetHistoryNavigation();
        ConsoleAutocompleteDrawer.Reset();

        if (string.IsNullOrEmpty(trimmed)) return;

        RecordHistory(trimmed);

        if (ConsoleCommandRegistry.StartsWithPrefix(trimmed))
        {
            ConsoleCommandRegistry.Execute(trimmed);
        }

        OnCommandSubmitted?.Invoke(trimmed);
    }

    private static void RecordHistory(string command)
    {
        ConsoleHistoryStore.Record(command);
    }

    private static void ResetHistoryNavigation()
    {
        _historyIndex = -1;
        _isBrowsingHistory = false;
        _historyDraft = "";
        _historyEnteredFromOverride = false;
    }

    private static bool HandleHistoryNavigation(Event currentEvent, ConsoleContext activeContext)
    {
        if (currentEvent == null || currentEvent.type != EventType.KeyDown) return false;
        if (currentEvent.keyCode != KeyCode.UpArrow && currentEvent.keyCode != KeyCode.DownArrow) return false;
        if (ConsoleAutocompleteDrawer.IsVisible || ConsoleHistoryStore.Count == 0) return false;

        bool isConsole = ReferenceEquals(activeContext, _consoleContext);
        bool canEnterFromEmptySearch = !isConsole && string.IsNullOrEmpty(activeContext.GetText());
        if (!isConsole && !canEnterFromEmptySearch) return false;

        if (currentEvent.keyCode == KeyCode.UpArrow)
        {
            if (!_isBrowsingHistory)
            {
                _historyDraft = isConsole ? (CommandText ?? "") : "";
                _historyEnteredFromOverride = canEnterFromEmptySearch;
                _historyIndex = ConsoleHistoryStore.Count - 1;
                _isBrowsingHistory = true;
            }
            else if (_historyIndex > 0)
            {
                _historyIndex--;
            }

            ApplyHistoryText(ConsoleHistoryStore.GetAt(_historyIndex), overrideBase: canEnterFromEmptySearch || _historyEnteredFromOverride);
            currentEvent.Use();
            return true;
        }

        // DownArrow only applies while already browsing history.
        if (!_isBrowsingHistory) return false;

        if (_historyIndex < ConsoleHistoryStore.Count - 1)
        {
            _historyIndex++;
            ApplyHistoryText(ConsoleHistoryStore.GetAt(_historyIndex), overrideBase: _historyEnteredFromOverride);
        }
        else
        {
            string draft = _historyDraft;
            bool exitOverride = _historyEnteredFromOverride && string.IsNullOrEmpty(draft);
            ResetHistoryNavigation();
            CommandText = draft;
            if (exitOverride)
            {
                _isCommandModeOverride = false;
                _currentContext = _baseContext ?? _consoleContext;
                ActiveContextId = _currentContext.Id;
            }
            ConsoleAutocompleteDrawer.Reset();
            SetTextFieldCursor((_currentContext?.GetText() ?? "").Length);
        }

        currentEvent.Use();
        return true;
    }

    private static void ApplyHistoryText(string text, bool overrideBase)
    {
        CommandText = text ?? "";
        if (overrideBase && !ReferenceEquals(_baseContext, _consoleContext))
        {
            _isCommandModeOverride = true;
        }

        _currentContext = _consoleContext;
        ActiveContextId = ContextConsole;
        ConsoleAutocompleteDrawer.Reset();
        SetTextFieldCursor(CommandText.Length);
    }

    private static bool HandleEscape()
    {
        if (!IsOpen && AnimProgress <= 0.01f) return false;

        ConsoleContext baseContext = _baseContext ?? _consoleContext;
        if (IsAlwaysOpenHere(baseContext))
        {
            if (_isCommandModeOverride)
            {
                CommandText = "";
                _isCommandModeOverride = false;
                ConsoleAutocompleteDrawer.Reset();
                return true;
            }

            string text = baseContext.GetText() ?? "";
            if (!string.IsNullOrEmpty(text))
            {
                baseContext.SetText?.Invoke("");
                return true;
            }
            return false;
        }

        Close();
        return true;
    }

    private static float GetWindowWidth()
    {
        return ClientConfig.ModuleWindowWidth * WidthMultiplier;
    }

    private static Rect GetTextFieldRect(float windowWidth)
    {
        return new Rect(
            GUIManager.S(5f),
            GUIManager.S(5f),
            windowWidth - GUIManager.S(10f),
            GUIManager.S(20f)
        );
    }

    private static int GetTextFieldId()
    {
        return GetTextFieldRect(GetWindowWidth()).GetHashCode();
    }

    private static int GetEffectiveFieldId()
    {
        return _lastFieldId != -1 ? _lastFieldId : GetTextFieldId();
    }
}
