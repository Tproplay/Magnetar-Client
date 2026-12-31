using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using UnityEngine;
using Magnetar_Client.Core;

namespace Magnetar_Client.UI.WindowDrawing;

public static partial class DrawSetting
{
    /// <summary>
    /// Gets or sets the <see cref="BaseMultiSelectSetting"/> currently displayed in the multi-select modal dialog.
    /// </summary>
    public static BaseMultiSelectSetting activeMultiSelect;

    /// <summary>
    /// Gets or sets the search filter query entered into the multi-select modal dialog.
    /// </summary>
    public static string multiSelectSearchQuery = "";

    /// <summary>
    /// Updates the multi-select search filter query and resets scroll state when changed.
    /// </summary>
    public static void SetMultiSelectSearchQuery(string query)
    {
        string normalized = query ?? "";
        if (multiSelectSearchQuery == normalized) return;

        multiSelectSearchQuery = normalized;
        manualScrollY = 0f;
        targetScrollY = 0f;
        _scrollVelocity = 0f;
    }

    /// <summary>
    /// Gets or sets the current vertical scroll position of the multi-select options list.
    /// </summary>
    public static float manualScrollY;

    /// <summary>
    /// Gets or sets the smoothed target vertical scroll position of the multi-select options list.
    /// </summary>
    public static float targetScrollY;
    private static float _scrollbarDragStartMouseY;
    private static float _scrollbarDragStartScrollY;

    /// <summary>
    /// Gets or sets the total computed content height of the items list in the multi-select window.
    /// </summary>
    public static float totalContentHeight;

    /// <summary>
    /// Gets or sets the timestamp when the scroll slider position was last updated.
    /// </summary>
    public static float lastSliderUpdateTime;

    private static int lastHoveredIndex = -1;
    private static bool isShiftDragging;
    private static bool dragTargetState;
    private static readonly HashSet<object> draggedItemsSession = new();
    private static BaseMultiSelectSetting _lastActiveMultiSelect = null;
    private static readonly List<(object Key, string DisplayName)> _cachedFilteredItems = new();
    private static object _cachedMultiSelectRef = null;
    private static string _cachedMultiSelectQuery = null;
    private static int _cachedOptionsCount = -1;

    private static Vector2 _listTouchStart = Vector2.zero;
    private static float _scrollStartVal;
    private static bool _isListSwiping;
    private static int _clickedItemIdx = -1;

    // Momentum / Inertial Scrolling
    private static float _scrollVelocity = 0f;
    private static float _lastTouchSampleY = 0f;
    private static float _lastTouchSampleTime = 0f;
    private const float FrictionDecay = 4.5f;

#if ANDROID
    private static float _mobileHoldStartTime = 0f;
    private static Vector2 _mobileHoldStartPos = Vector2.zero;
    private static int _mobileHoldItemIdx = -1;
    private static bool _isMobileHolding = false;
    private static bool _mobileShiftDragActive = false;
    private const float MobileShiftHoldThreshold = 0.50f;
#endif

    /// <summary>
    /// Renders the multi-select modal window dialog, including searching, scrolling, and toggle interaction.
    /// </summary>
    /// <param name="multiSelectWindowRect">The bounding rectangle of the multi-select window.</param>
    /// <param name="activeMultiSelect">The multi-select setting being edited.</param>
    /// <param name="onClose">Optional callback invoked when the window is closed.</param>
    public static void DrawMultiSelectWindow(Rect multiSelectWindowRect, BaseMultiSelectSetting activeMultiSelect, Action onClose = null)
    {
        if (activeMultiSelect == null) return;

        if (_lastActiveMultiSelect != activeMultiSelect)
        {
            _lastActiveMultiSelect = activeMultiSelect;
            manualScrollY = 0f;
            targetScrollY = 0f;
            _scrollVelocity = 0f;
            multiSelectSearchQuery = "";
        }

        if (activeMultiSelect is EntitySelectSetting entitySelect)
        {
            DrawEntitySelectWindow(multiSelectWindowRect, entitySelect, onClose);
            return;
        }

        float maxAllowedHeight = ClientConfig.NativeHeight * 0.8f;
        if (multiSelectWindowRect.height > maxAllowedHeight)
        {
            multiSelectWindowRect.height = maxAllowedHeight;
        }

        Event e = Event.current;
        int sliderId = 1002;
        float ROW_HEIGHT = SettingValues.MultiSelectRowHeight;
        float rowStep = ROW_HEIGHT + GUIManager.S(2f);

#if ANDROID
        float titleHeight = GUIManager.S(25f) * 1.30f;
#else
        float titleHeight = GUIManager.S(25f);
#endif
        Rect headerBgRect = new(0, 0, multiSelectWindowRect.width, titleHeight);
        GUI.Box(headerBgRect, Translate("Select ") + activeMultiSelect.DisplayName, ThemeManager.SettingsWndowStyle);

        if (GUIManager.ShowMobileButtons)
        {
            float closeBtnSize = GUIManager.S(20f);
            float btnX = multiSelectWindowRect.width - GUIManager.S(26f);
            float btnY = (titleHeight - closeBtnSize) / 2f;
            Rect closeButtonRect = new(btnX, btnY, closeBtnSize, closeBtnSize);

            bool isHovered = closeButtonRect.Contains(e.mousePosition);

            if (e.type == EventType.MouseDown && e.button == 0 && isHovered)
            {
                e.Use();
                CloseSelectionWindow(onClose);
                return;
            }

            GUI.Box(closeButtonRect, "✕", ThemeManager.CloseButtonStyle);
        }

        float spacing = GUIManager.S(6f);
        float searchY = titleHeight + spacing;
        float searchHeight = GUIManager.S(24f);

        float padX = GUIManager.S(10f);
        float availWidth = multiSelectWindowRect.width - (padX * 2f);
        bool showHeaderActionBtn = activeMultiSelect.MaxSelection != 1 || activeMultiSelect.AllowNone;
        float toggleWidth = showHeaderActionBtn ? Mathf.Min(GUIManager.S(115f), availWidth * 0.32f) : 0f;
        float searchWidth = showHeaderActionBtn ? (availWidth - toggleWidth - spacing) : availWidth;

        Rect searchRect = new(padX, searchY, searchWidth, searchHeight);
        Rect toggleRect = new(padX + searchWidth + spacing, searchY, toggleWidth, searchHeight);

        string oldQuery = multiSelectSearchQuery;
        multiSelectSearchQuery = DrawManualTextField(
            searchRect,
            multiSelectSearchQuery ?? "",
            Translate("Search...")
        );

        if (oldQuery != multiSelectSearchQuery)
        {
            manualScrollY = 0f;
            targetScrollY = 0f;
            _scrollVelocity = 0f;
        }

        string cleanQuery = multiSelectSearchQuery?.Replace(" ", "") ?? "";
        bool needsRebuild = _cachedMultiSelectRef != activeMultiSelect
            || _cachedMultiSelectQuery != cleanQuery
            || _cachedOptionsCount != activeMultiSelect.OptionsCount;

        if (needsRebuild)
        {
            _cachedMultiSelectRef = activeMultiSelect;
            _cachedMultiSelectQuery = cleanQuery;
            _cachedOptionsCount = activeMultiSelect.OptionsCount;

            _cachedFilteredItems.Clear();
            bool hasQuery = !string.IsNullOrEmpty(cleanQuery);

            foreach (var opt in activeMultiSelect.GetRenderableOptions())
            {
                object itemKey = opt.Key;
                string displayName = opt.DisplayName;
                string internalName = opt.InternalName;

                if (hasQuery)
                {
                    bool matchesDisplay = displayName.Replace(" ", "").IndexOf(cleanQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchesInternal = !string.IsNullOrEmpty(internalName) &&
                                           internalName.Replace(" ", "").IndexOf(cleanQuery, StringComparison.OrdinalIgnoreCase) >= 0;

                    if (!matchesDisplay && !matchesInternal)
                        continue;
                }

                _cachedFilteredItems.Add((itemKey, displayName));
            }

            if (activeMultiSelect.DisplayAlphabetically)
            {
                _cachedFilteredItems.Sort((a, b) => string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        var filteredItems = _cachedFilteredItems;

        totalContentHeight = filteredItems.Count * rowStep;
        int selectedCount = activeMultiSelect.SelectedCount;

        if (showHeaderActionBtn)
        {
            if (activeMultiSelect.MaxSelection == 1)
            {
                bool hasSelection = selectedCount > 0;
                GUIStyle noneStyle = hasSelection ? ThemeManager.SettingOff : ThemeManager.SettingOn;
                GUI.Box(toggleRect, Translate("None"), noneStyle);

                if (e.type == EventType.MouseDown && e.button == 0 && toggleRect.Contains(e.mousePosition))
                {
                    Input.ResetInputAxes();
                    activeMultiSelect.ClearSelections();
                    e.Use();
                    if (activeMultiSelect.CloseOnSingleSelect)
                    {
                        CloseSelectionWindow(onClose);
                        return;
                    }
                }
            }
            else
            {
                bool allSelected = filteredItems.Count > 0 && selectedCount >= filteredItems.Count;

                if (activeMultiSelect.MaxSelection >= 0 && selectedCount >= activeMultiSelect.MaxSelection)
                {
                    allSelected = true;
                }

                string toggleLabel = allSelected
                    ? Translate("Deselect All")
                    : Translate("Select All");

                GUIStyle toggleStyle = !allSelected
                    ? ThemeManager.SettingOn
                    : ThemeManager.SettingOff;

                GUI.Box(toggleRect, toggleLabel, toggleStyle);

                if (e.type == EventType.MouseDown && e.button == 0 && toggleRect.Contains(e.mousePosition))
                {
                    foreach (var item in filteredItems)
                    {
                        if (allSelected)
                        {
                            activeMultiSelect.DeselectRaw(item.Key);
                        }
                        else
                        {
                            if (activeMultiSelect.MaxSelection >= 0 && activeMultiSelect.SelectedCount >= activeMultiSelect.MaxSelection)
                                break;

                            activeMultiSelect.SelectRaw(item.Key);
                        }
                    }
                    e.Use();
                }
            }
        }

        float contentStartY = searchY + searchHeight + spacing;
        float viewHeight = multiSelectWindowRect.height - contentStartY - GUIManager.S(8f);
        float maxScrollDist = Mathf.Max(0f, totalContentHeight - viewHeight);
        targetScrollY = Mathf.Clamp(targetScrollY, 0f, maxScrollDist);
        manualScrollY = Mathf.Clamp(manualScrollY, 0f, maxScrollDist);
        if (maxScrollDist <= 0f)
        {
            _scrollVelocity = 0f;
        }

        // Apply Inertia & Momentum Cooldown
        if (!_isListSwiping && ActiveSliderId != sliderId && Mathf.Abs(_scrollVelocity) > 0.5f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            targetScrollY = Mathf.Clamp(targetScrollY + (_scrollVelocity * dt), 0f, maxScrollDist);

            _scrollVelocity = Mathf.Lerp(_scrollVelocity, 0f, 1f - Mathf.Exp(-FrictionDecay * dt));

            if (targetScrollY <= 0f || targetScrollY >= maxScrollDist || Mathf.Abs(_scrollVelocity) < 1f)
            {
                _scrollVelocity = 0f;
            }
        }

        float scrollbarWidth = GUIManager.S(12f);
        float scrollX = multiSelectWindowRect.width - padX - scrollbarWidth;
        float trackStartY = contentStartY;
        float trackHeight = viewHeight;
        float handleSize = Mathf.Max(GUIManager.S(25f), (viewHeight / Mathf.Max(1f, totalContentHeight)) * trackHeight);
        float usableTrackRange = Mathf.Max(1f, trackHeight - handleSize);

        float scrollPctCurrent = (maxScrollDist > 0) ? manualScrollY / maxScrollDist : 0f;
        float handleY = trackStartY + (scrollPctCurrent * usableTrackRange);
        Rect handleRect = new(scrollX, handleY, scrollbarWidth, handleSize);
        Rect trackHitbox = new(scrollX - GUIManager.S(4f), trackStartY, scrollbarWidth + GUIManager.S(8f), trackHeight);

        if (ActiveSliderId == sliderId)
        {
            if (e.type == EventType.MouseDrag)
            {
                float mouseDeltaY = e.mousePosition.y - _scrollbarDragStartMouseY;
                float scrollDelta = (mouseDeltaY / usableTrackRange) * maxScrollDist;
                targetScrollY = Mathf.Clamp(_scrollbarDragStartScrollY + scrollDelta, 0f, maxScrollDist);
                manualScrollY = targetScrollY;
                _scrollVelocity = 0f;
                lastSliderUpdateTime = Time.unscaledTime;
                e.Use();
            }
            else if (e.type == EventType.MouseUp || (e.type == EventType.Ignore && e.rawType == EventType.MouseUp))
            {
                ActiveSliderId = -1;
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDown && trackHitbox.Contains(e.mousePosition))
        {
            ActiveSliderId = sliderId;
            FocusedControlId = -1;
            _scrollVelocity = 0f;
            _scrollbarDragStartMouseY = e.mousePosition.y;

            if (handleRect.Contains(e.mousePosition))
            {
                _scrollbarDragStartScrollY = targetScrollY;
            }
            else
            {
                float localMouseY = e.mousePosition.y - trackStartY;
                float scrollPct = Mathf.Clamp01((localMouseY - (handleSize / 2f)) / usableTrackRange);
                targetScrollY = scrollPct * maxScrollDist;
                manualScrollY = targetScrollY;
                _scrollbarDragStartScrollY = targetScrollY;
            }

            lastSliderUpdateTime = Time.unscaledTime;
            e.Use();
        }

        if (e.type == EventType.ScrollWheel && new Rect(0, 0, multiSelectWindowRect.width, multiSelectWindowRect.height).Contains(e.mousePosition))
        {
            _scrollVelocity = 0f;
            targetScrollY = Mathf.Clamp(targetScrollY + (e.delta.y * GUIManager.S(40f)), 0f, maxScrollDist);
            lastSliderUpdateTime = Time.unscaledTime;
            e.Use();
        }

        if (ActiveSliderId != sliderId && !_isListSwiping)
        {
            manualScrollY = Mathf.Lerp(manualScrollY, targetScrollY, 1f - Mathf.Exp(-20f * Time.unscaledDeltaTime));
            if (Mathf.Abs(manualScrollY - targetScrollY) < 0.01f)
            {
                manualScrollY = targetScrollY;
            }
        }



        float listWidth = availWidth - scrollbarWidth - GUIManager.S(6f);
        Rect listGroupRect = new(padX, contentStartY, listWidth, viewHeight);
        bool shouldCloseWindow = false;
        GUI.BeginGroup(listGroupRect);
        {
            Vector2 mousePos = e.mousePosition;
            bool isMouseInsideList = mousePos.x >= 0 && mousePos.x <= listGroupRect.width && mousePos.y >= 0 && mousePos.y <= listGroupRect.height;
            bool isShiftHeld = e.shift || ((e.modifiers & EventModifiers.Shift) != 0) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

#if ANDROID
            if (_isMobileHolding && !_mobileShiftDragActive)
            {
                if (Vector2.Distance(mousePos, _mobileHoldStartPos) > GUIManager.S(12f))
                {
                    _isMobileHolding = false;
                }
                else if (activeMultiSelect.MaxSelection != 1 && Time.realtimeSinceStartup - _mobileHoldStartTime >= MobileShiftHoldThreshold)
                {
                    _mobileShiftDragActive = true;
                    _isMobileHolding = false;
                    _scrollVelocity = 0f;

                    if (_mobileHoldItemIdx >= 0 && _mobileHoldItemIdx < filteredItems.Count)
                    {
                        object itemKey = filteredItems[_mobileHoldItemIdx].Key;
                        bool isCurrentlySelected = activeMultiSelect.IsSelectedRaw(itemKey);

                        isShiftDragging = true;
                        dragTargetState = !isCurrentlySelected;
                        draggedItemsSession.Clear();
                        lastHoveredIndex = _mobileHoldItemIdx;

                        if (dragTargetState) ToggleWithLimit(activeMultiSelect, itemKey);
                        else activeMultiSelect.DeselectRaw(itemKey);

                        draggedItemsSession.Add(itemKey);
                        _mobileHoldItemIdx = -1;
                    }
                }
            }

            if (e.type == EventType.MouseDown && e.button == 0 && isMouseInsideList)
            {
                _listTouchStart = mousePos;
                _scrollStartVal = manualScrollY;
                targetScrollY = manualScrollY;
                _isListSwiping = false;
                _scrollVelocity = 0f;

                float contentY = mousePos.y + manualScrollY;
                int clickedIdx = Mathf.FloorToInt(contentY / rowStep);

                _mobileHoldItemIdx = clickedIdx;
                _mobileHoldStartTime = Time.realtimeSinceStartup;
                _mobileHoldStartPos = mousePos;
                _isMobileHolding = (clickedIdx >= 0 && clickedIdx < filteredItems.Count);
                _mobileShiftDragActive = false;

                _lastTouchSampleY = mousePos.y;
                _lastTouchSampleTime = Time.realtimeSinceStartup;
            }

            if (_mobileShiftDragActive)
            {
                if (e.type == EventType.MouseDrag || e.type == EventType.MouseMove || e.type == EventType.Repaint)
                {
                    if (isMouseInsideList && filteredItems.Count > 0)
                    {
                        float contentY = mousePos.y + manualScrollY;
                        int currentIdx = Mathf.Clamp(Mathf.FloorToInt(contentY / rowStep), 0, filteredItems.Count - 1);

                        if (lastHoveredIndex != -1)
                        {
                            int start = Mathf.Min(lastHoveredIndex, currentIdx);
                            int end = Mathf.Max(lastHoveredIndex, currentIdx);

                            for (int i = start; i <= end; i++)
                            {
                                object key = filteredItems[i].Key;
                                if (draggedItemsSession.Add(key))
                                {
                                    if (dragTargetState) ToggleWithLimit(activeMultiSelect, key);
                                    else activeMultiSelect.DeselectRaw(key);
                                }
                            }
                        }

                        lastHoveredIndex = currentIdx;
                    }

                    if (e.type == EventType.MouseDrag || e.type == EventType.MouseMove)
                    {
                        e.Use();
                    }
                }
            }
            else
            {
                if (e.type == EventType.MouseDrag && isMouseInsideList && !_isListSwiping)
                {
                    if (Vector2.Distance(mousePos, _listTouchStart) > GUIManager.S(10f))
                    {
                        _isListSwiping = true;
                        _isMobileHolding = false;
                    }
                }

                if (_isListSwiping && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
                {
                    float deltaY = _listTouchStart.y - mousePos.y;
                    targetScrollY = Mathf.Clamp(_scrollStartVal + deltaY, 0f, maxScrollDist);
                    manualScrollY = targetScrollY;

                    float dt = Time.realtimeSinceStartup - _lastTouchSampleTime;
                    if (dt > 0.001f)
                    {
                        float rawVel = (_lastTouchSampleY - mousePos.y) / dt;
                        _scrollVelocity = Mathf.Lerp(_scrollVelocity, rawVel, 0.4f);
                        _lastTouchSampleY = mousePos.y;
                        _lastTouchSampleTime = Time.realtimeSinceStartup;
                    }

                    e.Use();
                }
            }

            if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                if (_mobileShiftDragActive)
                {
                    _mobileShiftDragActive = false;
                    isShiftDragging = false;
                    draggedItemsSession.Clear();
                    lastHoveredIndex = -1;
                    _scrollVelocity = 0f;
                    e.Use();
                }
                else if (_isMobileHolding && !_isListSwiping)
                {
                    if (_mobileHoldItemIdx >= 0 && _mobileHoldItemIdx < filteredItems.Count)
                    {
                        object itemKey = filteredItems[_mobileHoldItemIdx].Key;
                        shouldCloseWindow = HandleSelectionItemClick(activeMultiSelect, itemKey);

                        e.Use();
                    }
                }

                if (_isListSwiping)
                {
                    float timeSinceSample = Time.realtimeSinceStartup - _lastTouchSampleTime;
                    if (timeSinceSample > 0.08f)
                    {
                        _scrollVelocity = 0f;
                    }
                }

                _isMobileHolding = false;
                _isListSwiping = false;
            }
#else
            if (e.type == EventType.MouseDown && e.button == 0 && isMouseInsideList)
            {
                _listTouchStart = mousePos;
                _scrollStartVal = manualScrollY;
                targetScrollY = manualScrollY;
                _isListSwiping = false;
                _scrollVelocity = 0f;

                _lastTouchSampleY = mousePos.y;
                _lastTouchSampleTime = Time.realtimeSinceStartup;

                float contentY = mousePos.y + manualScrollY;
                _clickedItemIdx = Mathf.FloorToInt(contentY / rowStep);

                if (isShiftHeld && activeMultiSelect.MaxSelection != 1 && _clickedItemIdx >= 0 && _clickedItemIdx < filteredItems.Count)
                {
                    object itemKey = filteredItems[_clickedItemIdx].Key;
                    bool isCurrentlySelected = activeMultiSelect.IsSelectedRaw(itemKey);

                    isShiftDragging = true;
                    dragTargetState = !isCurrentlySelected;
                    draggedItemsSession.Clear();
                    lastHoveredIndex = _clickedItemIdx;

                    if (dragTargetState) ToggleWithLimit(activeMultiSelect, itemKey);
                    else activeMultiSelect.DeselectRaw(itemKey);

                    draggedItemsSession.Add(itemKey);
                    _clickedItemIdx = -1;
                    e.Use();
                }
            }

            if (e.type == EventType.MouseDrag && isMouseInsideList && !_isListSwiping && !isShiftDragging)
            {
                if (Vector2.Distance(mousePos, _listTouchStart) > 10f)
                {
                    _isListSwiping = true;
                    _clickedItemIdx = -1;
                }
            }

            if (_isListSwiping && (e.type == EventType.MouseDrag || e.type == EventType.MouseMove))
            {
                float deltaY = _listTouchStart.y - mousePos.y;
                targetScrollY = Mathf.Clamp(_scrollStartVal + deltaY, 0f, maxScrollDist);
                manualScrollY = targetScrollY;

                float dt = Time.realtimeSinceStartup - _lastTouchSampleTime;
                if (dt > 0.001f)
                {
                    float rawVel = (_lastTouchSampleY - mousePos.y) / dt;
                    _scrollVelocity = Mathf.Lerp(_scrollVelocity, rawVel, 0.4f);
                    _lastTouchSampleY = mousePos.y;
                    _lastTouchSampleTime = Time.realtimeSinceStartup;
                }

                e.Use();
            }

            if (isShiftDragging && isShiftHeld)
            {
                if (e.type == EventType.MouseDrag || e.type == EventType.MouseMove || e.type == EventType.Repaint)
                {
                    if (isMouseInsideList && filteredItems.Count > 0)
                    {
                        float contentY = mousePos.y + manualScrollY;
                        int currentIdx = Mathf.Clamp(Mathf.FloorToInt(contentY / rowStep), 0, filteredItems.Count - 1);

                        if (lastHoveredIndex != -1)
                        {
                            int start = Mathf.Min(lastHoveredIndex, currentIdx);
                            int end = Mathf.Max(lastHoveredIndex, currentIdx);

                            for (int i = start; i <= end; i++)
                            {
                                object key = filteredItems[i].Key;
                                if (draggedItemsSession.Add(key))
                                {
                                    if (dragTargetState) ToggleWithLimit(activeMultiSelect, key);
                                    else activeMultiSelect.DeselectRaw(key);
                                }
                            }
                        }

                        lastHoveredIndex = currentIdx;
                    }
                }
            }
            else if (isShiftDragging && !isShiftHeld)
            {
                isShiftDragging = false;
                draggedItemsSession.Clear();
                lastHoveredIndex = -1;
            }

            if (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp)
            {
                if (isShiftDragging)
                {
                    isShiftDragging = false;
                    draggedItemsSession.Clear();
                    lastHoveredIndex = -1;
                    _clickedItemIdx = -1;
                    e.Use();
                }
                else if (!_isListSwiping && _clickedItemIdx >= 0 && _clickedItemIdx < filteredItems.Count)
                {
                    object itemKey = filteredItems[_clickedItemIdx].Key;
                    shouldCloseWindow = HandleSelectionItemClick(activeMultiSelect, itemKey);

                    e.Use();
                }

                if (_isListSwiping)
                {
                    float timeSinceSample = Time.realtimeSinceStartup - _lastTouchSampleTime;
                    if (timeSinceSample > 0.08f)
                    {
                        _scrollVelocity = 0f;
                    }
                }

                _clickedItemIdx = -1;
                _isListSwiping = false;
            }
#endif

            int firstVisibleIdx = Mathf.Max(0, Mathf.FloorToInt(manualScrollY / rowStep));
            int lastVisibleIdx = Mathf.Min(filteredItems.Count - 1, Mathf.CeilToInt((manualScrollY + viewHeight) / rowStep));

            for (int i = firstVisibleIdx; i <= lastVisibleIdx; i++)
            {
                var item = filteredItems[i];
                float drawY = (i * rowStep) - manualScrollY;
                Rect rowRect = new(0, drawY, listWidth, ROW_HEIGHT);

                bool isSelected = activeMultiSelect.IsSelectedRaw(item.Key);
                GUI.Box(rowRect, item.DisplayName, isSelected ? ThemeManager.SettingOn : ThemeManager.SettingOff);
            }
        }
        GUI.EndGroup();

        if (e.type == EventType.MouseUp || (e.type == EventType.Ignore && e.rawType == EventType.MouseUp))
        {
            _isListSwiping = false;
            _clickedItemIdx = -1;
            if (isShiftDragging)
            {
                isShiftDragging = false;
                draggedItemsSession.Clear();
                lastHoveredIndex = -1;
            }
#if ANDROID
            _mobileShiftDragActive = false;
            _isMobileHolding = false;
#endif
        }

        GUI.Box(new Rect(scrollX + (scrollbarWidth / 2f) - 1f, trackStartY, 2, trackHeight), "", ThemeManager.SeparatorStyle);
        bool shouldHighlight = (ActiveSliderId == sliderId) || (Time.unscaledTime - lastSliderUpdateTime < 1.0f);
        GUI.Box(handleRect, "", shouldHighlight ? ThemeManager.SettingOn : ThemeManager.SettingOff);

        if (shouldCloseWindow)
        {
            CloseSelectionWindow(onClose);
        }
    }

    private static bool HandleSelectionItemClick(BaseMultiSelectSetting setting, object itemKey)
    {
        if (setting.MaxSelection == 1)
        {
            setting.ReplaceSelectionRaw(itemKey);
            return setting.CloseOnSingleSelect;
        }

        if (setting.IsSelectedRaw(itemKey))
        {
            setting.DeselectRaw(itemKey);
        }
        else
        {
            ToggleWithLimit(setting, itemKey);
        }

        return false;
    }

    private static void CloseSelectionWindow(Action onClose)
    {
        ResetInputBind();
        activeMultiSelect = null;
        onClose?.Invoke();
    }

    private static void ToggleWithLimit(BaseMultiSelectSetting activeMultiSelect, object val)
    {
        if (activeMultiSelect.MaxSelection == 1)
        {
            activeMultiSelect.ClearSelections();
            activeMultiSelect.SelectRaw(val);
            return;
        }

        if (activeMultiSelect.MaxSelection == -1 || activeMultiSelect.SelectedCount < activeMultiSelect.MaxSelection)
        {
            activeMultiSelect.SelectRaw(val);
        }
    }
}
