using System;
using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Themes;
using UnityEngine;

namespace Magnetar_Client.Core.ConsoleManager_;

/// <summary>
/// Renders the scrollable autocomplete suggestion list directly above the console bar.
/// </summary>
public static class ConsoleAutocompleteDrawer
{
    public const int WindowId = 998;
    public const int MaxVisibleRows = 8;

    public static Rect PopupRect { get; private set; }
    public static bool IsVisible { get; private set; }
    public static int SelectedIndex { get; private set; } = -1;

    private static List<ConsoleSuggestion> _suggestions = new();
    private static string _lastQuery;
    private static CommandNode _lastExtraRoot;
    private static int _lastFilterVersion = -1;
    private static float _scrollY;
    private static Action<ConsoleSuggestion> _onAccept;
    private static bool _scrollbarDragging;
    private static float _dragStartMouseY;
    private static float _dragStartScrollY;
    private static GUIStyle _labelStyle;
    private static GUIStyle _descStyle;
    private static GUIStyle _cachedBaseTextStyle;
    private static GUIStyle _cachedBaseDescStyle;
    private static GUIStyle _scrollbarFlatStyle;

    private static GUI.WindowFunction _cachedWindowDelegate;
    private static GUI.WindowFunction WindowDelegate => _cachedWindowDelegate ??=
        Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawPopup);

    public static void Reset()
    {
        _suggestions.Clear();
        _lastQuery = null;
        SelectedIndex = -1;
        _scrollY = 0f;
        _scrollbarDragging = false;
        IsVisible = false;
        PopupRect = Rect.zero;
    }

    public static void UpdateSuggestions(string query, bool active, char extraPrefix = '\0', CommandNode extraRoot = null)
    {
        if (!active || !ConsoleCommandRegistry.StartsWithPrefix(query))
        {
            if (IsVisible || _suggestions.Count > 0)
            {
                Reset();
            }
            return;
        }

        int filterVersion = CommandFilterRegistry.FilterVersion;
        if (query != _lastQuery || !ReferenceEquals(extraRoot, _lastExtraRoot) || filterVersion != _lastFilterVersion)
        {
            _lastQuery = query;
            _lastExtraRoot = extraRoot;
            _lastFilterVersion = filterVersion;
            _suggestions = ConsoleCommandRegistry.GetSuggestions(query, extraPrefix, extraRoot);
            _scrollY = 0f;
            SelectedIndex = _suggestions.Count > 0 ? 0 : -1;
        }

        IsVisible = _suggestions.Count > 0;
    }

    public static bool HandleNavigationEvent(Event currentEvent, Action<ConsoleSuggestion> onAccept)
    {
        if (!IsVisible || _suggestions.Count == 0 || currentEvent == null) return false;
        if (currentEvent.type != EventType.KeyDown) return false;

        if (currentEvent.keyCode == KeyCode.UpArrow)
        {
            SelectedIndex = SelectedIndex <= 0 ? _suggestions.Count - 1 : SelectedIndex - 1;
            EnsureSelectedVisible();
            currentEvent.Use();
            return true;
        }

        if (currentEvent.keyCode == KeyCode.DownArrow)
        {
            SelectedIndex = (SelectedIndex + 1) % _suggestions.Count;
            EnsureSelectedVisible();
            currentEvent.Use();
            return true;
        }

        if (currentEvent.keyCode == KeyCode.Tab)
        {
            if (SelectedIndex >= 0 && SelectedIndex < _suggestions.Count)
            {
                onAccept?.Invoke(_suggestions[SelectedIndex]);
                currentEvent.Use();
                return true;
            }
        }

        return false;
    }

    public static void Render(Rect anchorRect, Event currentEvent, float alpha, Action<ConsoleSuggestion> onAccept)
    {
        if (!IsVisible || _suggestions.Count == 0 || alpha <= 0.01f)
        {
            PopupRect = Rect.zero;
            return;
        }

        _onAccept = onAccept;

        float rowHeight = GetRowHeight();
        float pad = GUIManager.S(4f);
        float gap = GUIManager.S(4f);
        int visibleRows = Mathf.Min(_suggestions.Count, MaxVisibleRows);
        float height = (visibleRows * rowHeight) + (pad * 2f);
        float width = anchorRect.width;
        float x = anchorRect.x;
        float y = Mathf.Max(GUIManager.S(4f), anchorRect.y - gap - height);

        PopupRect = new Rect(x, y, width, height);

        Color prevColor = GUI.color;
        GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * alpha);
        try
        {
            PopupRect = GUI.Window(WindowId, PopupRect, WindowDelegate, "", ThemeManager.CategoryWindowStyle);
            Magnetar_Client.UI.LockUI.TrackWindowRect(PopupRect);
        }
        finally
        {
            GUI.color = prevColor;
        }

        if (currentEvent != null && PopupRect.Contains(currentEvent.mousePosition))
        {
            if (currentEvent.type == EventType.MouseDown || currentEvent.rawType == EventType.MouseDown ||
                currentEvent.type == EventType.ScrollWheel ||
                Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                Input.ResetInputAxes();
            }
        }
    }

    private static void DrawPopup(int id)
    {
        Event e = Event.current;
        float rowHeight = GetRowHeight();
        float pad = GUIManager.S(4f);
        float innerWidth = PopupRect.width - (pad * 2f);
        float viewHeight = PopupRect.height - (pad * 2f);
        float contentHeight = _suggestions.Count * rowHeight;
        float maxScroll = Mathf.Max(0f, contentHeight - viewHeight);
        bool needsScrollbar = maxScroll > 0.5f;
        float scrollbarWidth = needsScrollbar ? GUIManager.S(6f) : 0f;
        float scrollbarGap = needsScrollbar ? GUIManager.S(4f) : 0f;
        float rowWidth = innerWidth - scrollbarWidth - scrollbarGap;

        _scrollY = Mathf.Clamp(_scrollY, 0f, maxScroll);

        Rect viewRect = new(pad, pad, innerWidth, viewHeight);
        if (needsScrollbar && e.type == EventType.ScrollWheel && viewRect.Contains(e.mousePosition))
        {
            _scrollY = Mathf.Clamp(_scrollY + (e.delta.y * rowHeight), 0f, maxScroll);
            e.Use();
        }

        // Scrollbar handling
        if (needsScrollbar)
        {
            Rect trackRect = new(pad + rowWidth + scrollbarGap, pad, scrollbarWidth, viewHeight);
            Rect hitRect = new(trackRect.x - GUIManager.S(3f), trackRect.y, trackRect.width + GUIManager.S(6f), trackRect.height);
            float thumbRatio = Mathf.Clamp01(viewHeight / contentHeight);
            float thumbHeight = Mathf.Max(GUIManager.S(16f), viewHeight * thumbRatio);
            float scrollPct = maxScroll > 0f ? _scrollY / maxScroll : 0f;
            float thumbY = pad + ((viewHeight - thumbHeight) * scrollPct);
            Rect thumbRect = new(trackRect.x, thumbY, scrollbarWidth, thumbHeight);

            if (e.type == EventType.MouseDown && e.button == 0 && hitRect.Contains(e.mousePosition))
            {
                _scrollbarDragging = true;
                _dragStartMouseY = e.mousePosition.y;
                if (!thumbRect.Contains(e.mousePosition))
                {
                    float clickedPct = Mathf.Clamp01((e.mousePosition.y - pad - (thumbHeight * 0.5f)) / Mathf.Max(1f, viewHeight - thumbHeight));
                    _scrollY = clickedPct * maxScroll;
                }
                _dragStartScrollY = _scrollY;
                e.Use();
            }
            else if (_scrollbarDragging && e.type == EventType.MouseDrag && e.button == 0)
            {
                float delta = e.mousePosition.y - _dragStartMouseY;
                float range = Mathf.Max(1f, viewHeight - thumbHeight);
                _scrollY = Mathf.Clamp(_dragStartScrollY + (delta / range * maxScroll), 0f, maxScroll);
                e.Use();
            }
            else if (_scrollbarDragging && (e.type == EventType.MouseUp || e.rawType == EventType.MouseUp))
            {
                _scrollbarDragging = false;
                e.Use();
            }

            _scrollbarFlatStyle ??= new GUIStyle();
            if (_scrollbarFlatStyle.normal.background != Texture2D.whiteTexture)
            {
                _scrollbarFlatStyle.normal.background = Texture2D.whiteTexture;
            }

            bool sbActive = _scrollbarDragging || hitRect.Contains(e.mousePosition);
            Color prevSbColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.08f);
            GUI.Box(trackRect, "", _scrollbarFlatStyle);
            GUI.color = new Color(prevSbColor.r, prevSbColor.g, prevSbColor.b, sbActive ? 1f : 0.78f);
            GUI.Box(thumbRect, "", ThemeManager.ConsoleBorderStyle);
            GUI.color = prevSbColor;
        }

        GUI.BeginGroup(new Rect(pad, pad, rowWidth, viewHeight));
        try
        {
            float textPadX = GUIManager.S(6f);

            for (int i = 0; i < _suggestions.Count; i++)
            {
                float rowY = (i * rowHeight) - _scrollY;
                if (rowY + rowHeight < 0f || rowY > viewHeight) continue;

                ConsoleSuggestion suggestion = _suggestions[i];
                Rect rowRect = new(0f, rowY, rowWidth, rowHeight);

                bool isHovered = e.mousePosition.y >= 0f && e.mousePosition.y <= viewHeight && rowRect.Contains(e.mousePosition);
                bool isSelected = i == SelectedIndex;

                if (e.type == EventType.MouseDown && e.button == 0 && isHovered)
                {
                    SelectedIndex = i;
                    _onAccept?.Invoke(suggestion);
                    e.Use();
                }

                GUI.Box(rowRect, "", (isSelected || isHovered) ? ThemeManager.SettingOn : ThemeManager.SettingOff);

                string label = string.IsNullOrEmpty(suggestion.DisplayText) ? suggestion.InsertText : suggestion.DisplayText;
                string desc = suggestion.Description ?? "";

                GUIStyle labelStyle = GetLabelStyle();
                float usableWidth = rowWidth - (textPadX * 2f);
                float labelWidth;

                if (string.IsNullOrEmpty(desc))
                {
                    labelWidth = usableWidth;
                }
                else
                {
                    float desiredLabelW = labelStyle.CalcSize(new GUIContent(label)).x + GUIManager.S(10f);
                    labelWidth = Mathf.Clamp(desiredLabelW, usableWidth * 0.2f, usableWidth * 0.55f);
                }

                GUI.Label(new Rect(textPadX, rowY, labelWidth, rowHeight), label, labelStyle);

                if (!string.IsNullOrEmpty(desc))
                {
                    Color prevContent = GUI.contentColor;
                    float descAlpha = (isSelected || isHovered) ? 0.9f : 0.65f;
                    GUI.contentColor = new Color(prevContent.r, prevContent.g, prevContent.b, prevContent.a * descAlpha);
                    try
                    {
                        float descX = textPadX + labelWidth + GUIManager.S(6f);
                        float descWidth = Mathf.Max(0f, rowWidth - descX - textPadX);
                        GUI.Label(new Rect(descX, rowY, descWidth, rowHeight), desc, GetDescStyle());
                    }
                    finally
                    {
                        GUI.contentColor = prevContent;
                    }
                }
            }
        }
        finally
        {
            GUI.EndGroup();
        }
    }

    private static void EnsureSelectedVisible()
    {
        if (SelectedIndex < 0 || _suggestions.Count == 0) return;

        float rowHeight = GetRowHeight();
        float viewHeight = Mathf.Min(_suggestions.Count, MaxVisibleRows) * rowHeight;
        float itemTop = SelectedIndex * rowHeight;
        float itemBottom = itemTop + rowHeight;

        if (itemTop < _scrollY)
        {
            _scrollY = itemTop;
        }
        else if (itemBottom > _scrollY + viewHeight)
        {
            _scrollY = itemBottom - viewHeight;
        }
    }

    private static float GetRowHeight()
    {
        return GUIManager.S(22f);
    }

    private static GUIStyle GetLabelStyle()
    {
        if (_labelStyle == null || !ReferenceEquals(_cachedBaseTextStyle, ThemeManager.TextStyle))
        {
            _cachedBaseTextStyle = ThemeManager.TextStyle;
            _labelStyle = new GUIStyle
            {
                alignment = TextAnchor.MiddleLeft,
                wordWrap = false,
                clipping = TextClipping.Clip
            };
        }

        _labelStyle.font = ThemeManager.TextStyle.font;
        _labelStyle.fontSize = ThemeManager.TextStyle.fontSize;
        _labelStyle.fontStyle = ThemeManager.TextStyle.fontStyle;
        _labelStyle.normal.textColor = ThemeManager.TextStyle.normal.textColor;
        return _labelStyle;
    }

    private static GUIStyle GetDescStyle()
    {
        if (_descStyle == null || !ReferenceEquals(_cachedBaseDescStyle, ThemeManager.SettingsDescriptionStyle))
        {
            _cachedBaseDescStyle = ThemeManager.SettingsDescriptionStyle;
            _descStyle = new GUIStyle
            {
                alignment = TextAnchor.MiddleRight,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0)
            };
        }

        _descStyle.font = ThemeManager.SettingsDescriptionStyle.font;
        _descStyle.fontSize = ThemeManager.SettingsDescriptionStyle.fontSize;
        _descStyle.fontStyle = ThemeManager.SettingsDescriptionStyle.fontStyle;
        _descStyle.normal.textColor = ThemeManager.SettingsDescriptionStyle.normal.textColor;
        return _descStyle;
    }
}
