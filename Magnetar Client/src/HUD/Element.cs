using Magnetar_Client.Core;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using UnityEngine;
using Magnetar_Client.Core.HUDManager_;
using Magnetar_Client.Utils;
using System;
using System.Collections.Generic;

namespace Magnetar_Client.HUDElements;

/// <summary>
/// Base Class for all HudElements.
/// </summary>
public abstract class HudElement
{
    private bool _isCurrentlyEnabled;
    /// <summary>
    /// The name to be displayed in the HUD Element selector's gui.
    /// </summary>
    public string Name { get; set; }
    /// <summary>
    /// The backround area on which this element gets rendered.
    /// </summary>
    public Rect Bounds;
    /// <summary>
    /// Window Id of the element, automatically set.
    /// </summary>
    public int WindowId { get; set; }
    /// <summary>
    /// The active element's Id.
    /// </summary>
    public static int ActiveDragId = -1;
    private Vector2 dragOffset;

    /// <summary>
    /// The interval at which OnUpdateActive is called.
    /// </summary>
    public float UpdateInterval;
    private float _updateInterval;

    private GUI.WindowFunction _cachedWindowDelegate;

    private GUI.WindowFunction GetWindowDelegate()
    {
        if (_cachedWindowDelegate == null)
        {
            _cachedWindowDelegate = Il2CppInterop.Runtime.DelegateSupport.ConvertDelegate<GUI.WindowFunction>(DrawWindowContext);
        }
        return _cachedWindowDelegate;
    }

    /// <summary>
    /// Initializes a new HUD Element.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="defaultBounds"></param>
    public HudElement(string name, Rect defaultBounds)
    {
        Name = name;
        Bounds = defaultBounds;
    }

    /// <summary>
    /// Called when the element is selected.
    /// </summary>
    public virtual void OnEnable() { }

    /// <summary>
    /// Called when the element is deselected.
    /// </summary>
    public virtual void OnDisable() { }

    /// <summary>
    /// Called on every Unity's Update Cycle.
    /// </summary>
    public virtual void OnUpdate()
    {
        if (_isCurrentlyEnabled)
        {
            if (UpdateInterval <= 0f)
            {
                OnUpdateActive();
            }
            else
            {
                _updateInterval += Time.unscaledDeltaTime;
                if (_updateInterval >= UpdateInterval)
                {
                    _updateInterval = 0f;
                    OnUpdateActive();
                }
            }
        }
    }
    /// <summary>
    /// Called while the element is active and is being displayed on the screen.
    /// </summary>
    /// <remarks>Make sure to call base.OnUpdate() otherwise this method won't be triggered.</remarks>
    public virtual void OnUpdateActive() { }

    internal void HandleLifecycle(bool isEnabled)
    {
        if (isEnabled && !_isCurrentlyEnabled)
        {
            _isCurrentlyEnabled = true;
            OnEnable();
        }
        else if (!isEnabled && _isCurrentlyEnabled)
        {
            _isCurrentlyEnabled = false;
            OnDisable();
        }

        OnUpdate();
    }

    internal void Render()
    {
        Event e = Event.current;

        if (HUDManager.forceShow)
        {
            // A. Start Dragging
            if (e.type == EventType.MouseDown && e.button == 0 && Bounds.Contains(e.mousePosition))
            {
                if (ActiveDragId == -1)
                {
                    ActiveDragId = WindowId;
                    dragOffset = e.mousePosition - new Vector2(Bounds.x, Bounds.y);
                    e.Use();
                }
            }

            // B. Process Drag
            if (ActiveDragId == WindowId)
            {
                Rect intendedBounds = new(e.mousePosition.x - dragOffset.x, e.mousePosition.y - dragOffset.y, Bounds.width, Bounds.height);
                Bounds = ApplySnapping(intendedBounds);
            }

            // C. Stop Dragging
            if ((e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) && e.button == 0)
            {
                if (ActiveDragId == WindowId)
                {
                    ActiveDragId = -1;
                    e.Use();
                }
            }
        }

        // --- 2. RENDER THE ELEMENT ---
        GUIStyle windowStyle = (HUDManager.forceShow || HUDManager.showBackground) ? BackgroundStyle : GUIStyle.none;

        if (HUDManager.forceShow)
        {
            GUI.Window(
                WindowId,
                Bounds,
                GetWindowDelegate(),
                "",
                windowStyle
            );
            LockUI.TrackWindowRect(Bounds);
        }
        else
        {
            if (windowStyle != GUIStyle.none && Event.current.type == EventType.Repaint)
            {
                windowStyle.Draw(Bounds, false, false, false, false);
            }

            if (Bounds.width > 0 && Bounds.height > 0)
            {
                GUI.BeginGroup(Bounds);
                DrawWindowContext(WindowId);
                GUI.EndGroup();
            }
        }
    }

    private Rect ApplySnapping(Rect rect)
    {
#if ANDROID
        // Mobile: Snapping is automatic and magnetic without requiring keyboard modifiers
        return CalculateFlushDocking(rect);
#else
        // PC: Preserves key combinations
        bool isShiftHeld = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        bool isCtrlHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);

        if (isCtrlHeld)
        {
            float gridSize = 10f;
            float gridX = Mathf.Round(rect.x / gridSize) * gridSize;
            float gridY = Mathf.Round(rect.y / gridSize) * gridSize;
            return new Rect(gridX, gridY, rect.width, rect.height);
        }

        if (isShiftHeld)
        {
            return CalculateFlushDocking(rect);
        }

        // Free-form movement when no keys are held on PC
        return rect;
#endif
    }

    private Rect CalculateFlushDocking(Rect rect)
    {
        float snapThreshold = 14f * Mathf.Max(1f, GUIManager.ElementScaleSetting.Value);
        float canvasWidth = 1920f;
        float canvasHeight = 1080f;

        float bestX = rect.x;
        float bestDiffX = snapThreshold;

        float bestY = rect.y;
        float bestDiffY = snapThreshold;

        // 1. Canvas Boundary Snapping
        if (Mathf.Abs(rect.x) < bestDiffX)
        {
            bestX = 0f;
            bestDiffX = Mathf.Abs(rect.x);
        }
        if (Mathf.Abs(rect.x + rect.width - canvasWidth) < bestDiffX)
        {
            bestX = canvasWidth - rect.width;
            bestDiffX = Mathf.Abs(rect.x + rect.width - canvasWidth);
        }
        if (Mathf.Abs(rect.x + rect.width / 2f - canvasWidth / 2f) < bestDiffX)
        {
            bestX = (canvasWidth - rect.width) / 2f;
            bestDiffX = Mathf.Abs(rect.x + rect.width / 2f - canvasWidth / 2f);
        }

        if (Mathf.Abs(rect.y) < bestDiffY)
        {
            bestY = 0f;
            bestDiffY = Mathf.Abs(rect.y);
        }
        if (Mathf.Abs(rect.y + rect.height - canvasHeight) < bestDiffY)
        {
            bestY = canvasHeight - rect.height;
            bestDiffY = Mathf.Abs(rect.y + rect.height - canvasHeight);
        }
        if (Mathf.Abs(rect.y + rect.height / 2f - canvasHeight / 2f) < bestDiffY)
        {
            bestY = (canvasHeight - rect.height) / 2f;
            bestDiffY = Mathf.Abs(rect.y + rect.height / 2f - canvasHeight / 2f);
        }

        // 2. Element-to-Element Flush Docking (0px gap)
        if (HUDRenderer.Elements != null)
        {
            for (int i = 0; i < HUDRenderer.Elements.Count; i++)
            {
                var other = HUDRenderer.Elements[i];
                if (other == null || other.WindowId == this.WindowId) continue;
                if (HUDRenderer.HudToggles != null && !HUDRenderer.HudToggles.IsSelected(other.Name)) continue;

                Rect otherR = other.Bounds;

                // X-Axis Alignment & Docking
                float dLeft = Mathf.Abs(rect.x - otherR.x);
                if (dLeft < bestDiffX) { bestX = otherR.x; bestDiffX = dLeft; }

                float dRight = Mathf.Abs((rect.x + rect.width) - (otherR.x + otherR.width));
                if (dRight < bestDiffX) { bestX = otherR.x + otherR.width - rect.width; bestDiffX = dRight; }

                float dDockRight = Mathf.Abs(rect.x - (otherR.x + otherR.width));
                if (dDockRight < bestDiffX) { bestX = otherR.x + otherR.width; bestDiffX = dDockRight; }

                float dDockLeft = Mathf.Abs((rect.x + rect.width) - otherR.x);
                if (dDockLeft < bestDiffX) { bestX = otherR.x - rect.width; bestDiffX = dDockLeft; }

                // Y-Axis Alignment & Docking
                float dDockUnder = Mathf.Abs(rect.y - (otherR.y + otherR.height));
                if (dDockUnder < bestDiffY) { bestY = otherR.y + otherR.height; bestDiffY = dDockUnder; }

                float dDockAbove = Mathf.Abs((rect.y + rect.height) - otherR.y);
                if (dDockAbove < bestDiffY) { bestY = otherR.y - rect.height; bestDiffY = dDockAbove; }

                float dTop = Mathf.Abs(rect.y - otherR.y);
                if (dTop < bestDiffY) { bestY = otherR.y; bestDiffY = dTop; }

                float dBottom = Mathf.Abs((rect.y + rect.height) - (otherR.y + otherR.height));
                if (dBottom < bestDiffY) { bestY = otherR.y + otherR.height - rect.height; bestDiffY = dBottom; }
            }
        }

        return new Rect(bestX, bestY, rect.width, rect.height);
    }

    private void DrawWindowContext(int id)
    {
        float width = Bounds.width;
        float height = Bounds.height;
        Event e = Event.current;

        if (HUDManager.forceShow)
        {
            Rect localBounds = new(0, 0, width, height);

            if ((localBounds.Contains(e.mousePosition) || ActiveDragId == WindowId) && HUDManager.forceShow)
            {
                GUI.backgroundColor = new Color(1f, 0f, 0f, 0.3f);
                GUI.Box(localBounds, "", ThemeManager.CategoryModuleOnStyle);
                GUI.backgroundColor = Color.white;
            }
        }

        DrawContent(width, height);
    }
    /// <summary>
    /// Style used to render the element's background box. Defaults to ThemeManager.HUDElementBackgroundStyle.
    /// </summary>
    protected virtual GUIStyle BackgroundStyle => ThemeManager.HUDElementBackgroundStyle;

    /// <summary>
    /// Default text alignment for this HUD element. Defaults to MiddleCenter.
    /// </summary>
    protected virtual TextAnchor TextAlignment => TextAnchor.MiddleCenter;

    /// <summary>
    /// Add the label to be displayed here.
    /// </summary>
    protected abstract void DrawContent(float width, float height);

    /// <summary>
    /// Renders standard HUD element text within the element's container using default padding.
    /// </summary>
    /// <param name="text">The text to display.</param>
    /// <param name="width">Container width.</param>
    /// <param name="height">Container height.</param>
    protected void Draw(string text, float width, float height)
    {
        if (string.IsNullOrEmpty(text)) return;
        Rect rect = new(5, 4, width - 10, height - 8);
        Draw(rect, text);
    }

    Color _outline = new(0, 0, 0, 0.1f);

    /// <summary>
    /// Core text drawing method for HUD elements. Applies the current theme and RGB color logic.
    /// </summary>
    /// <param name="rect">Bounding rectangle inside the container.</param>
    /// <param name="text">The text to display.</param>
    protected void Draw(Rect rect, string text)
    {
        if (string.IsNullOrEmpty(text)) return;

        var style = ThemeManager.HUDElementStyle;
        if (style != null)
        {
            style.alignment = TextAlignment;
            style.normal.textColor = HUDManager.useRgbFontColor
                ? GUIHelper.RainbowColor
                : ThemeManager.HUDElementTextColor.normal.textColor;

            GUIHelper.DrawBoxWithOutlinedText(rect, text, style, style.normal.textColor, _outline);
        }
    }

    /// <summary>
    /// Auto-adjusts the Bounds to match this text using the default HUD element style.
    /// </summary>
    protected void AdjustWidthToText(string text, float padding = 10f)
    {
        AdjustWidthToText(text, ThemeManager.HUDElementStyle, padding);
    }

    /// <summary>
    /// Auto-adjusts the Bounds to match this text.
    /// </summary>
    protected void AdjustWidthToText(string text, GUIStyle style, float padding = 8f)
    {
        if (style == null || string.IsNullOrEmpty(text)) return;

        Vector2 textSize = style.CalcSize(new GUIContent(text));
        float targetWidth = textSize.x + (padding * GUIManager.ElementScaleSetting.Value);
        float targetHeight = textSize.y + (4f * GUIManager.ElementScaleSetting.Value);

        if (Mathf.Abs(Bounds.width - targetWidth) > 0.5f)
        {
            Bounds.width = targetWidth;
        }
        if (Mathf.Abs(Bounds.height - targetHeight) > 0.5f)
        {
            Bounds.height = targetHeight;
        }
    }

    private static Vector2 windowPos = new(10, 10);
    /// <summary>
    /// Creates a new Rect with position that doesn't over laps other elements.
    /// </summary>
    public static Rect NewRect(float width = 250, float height = 24)
    {
        float actualHeight = height * GUIManager.ElementScaleSetting.Value;
        Rect rect = new(windowPos.x, windowPos.y, width * GUIManager.ElementScaleSetting.Value, actualHeight);

        if (windowPos.y > 800)
        {
            windowPos.x += 300;
            windowPos.y = 10;
        }
        else
        {
            windowPos.y += actualHeight;
        }

        return rect;
    }

    #region Translations

    /// <summary>
    /// Stores element-specific exact translations (Phrase -> Translated Phrase).
    /// </summary>
    public Dictionary<string, string> SavedTranslationData { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Stores element-specific regex translations (Pattern -> Replacement).
    /// </summary>
    public Dictionary<string, string> SavedRegexTranslations { get; set; } = new();

    /// <summary>
    /// Saves the HUD element's custom phrases and regex translations to disk in hud_translations.json.
    /// </summary>
    /// <param name="language">Optional target language (defaults to current language).</param>
    public void SaveTranslations(string language = null) =>
        HudTranslationHandler.SaveHudElementTranslations(this, language);

    /// <summary>
    /// Registers a translation key-value pair for this element.
    /// </summary>
    public void RegisterTranslation(string key, string defaultValue)
    {
        if (!SavedTranslationData.ContainsKey(key))
        {
            SavedTranslationData[key] = defaultValue;
            if (TranslationData.HudLinked)
            {
                SaveTranslations();
            }
        }
    }

    /// <summary>
    /// Registers a dictionary of translations for this element.
    /// </summary>
    public void RegisterTranslations(Dictionary<string, string> translations)
    {
        if (translations == null) return;
        bool added = false;
        foreach (var kvp in translations)
        {
            if (!SavedTranslationData.ContainsKey(kvp.Key))
            {
                SavedTranslationData[kvp.Key] = kvp.Value;
                added = true;
            }
        }
        if (added && TranslationData.HudLinked)
        {
            SaveTranslations();
        }
    }

    /// <summary>
    /// Registers a regex translation rule for this element.
    /// </summary>
    public void RegisterRegexTranslation(string pattern, string replacement)
    {
        SavedRegexTranslations[pattern] = replacement;
        if (TranslationData.HudLinked)
        {
            SaveTranslations();
        }
    }

    /// <summary>
    /// Called when the client's language changes to reload and cache localized strings.
    /// </summary>
    public virtual void OnLanguageChanged() { }

    /// <summary>
    /// Resolves and caches a translated format template for use with string.Format ({0}, {1}, ...).
    /// Converts regex capture placeholders ({1}, {2}, etc.) to string.Format index placeholders ({0}, {1}, etc.).
    /// </summary>
    /// <param name="pattern">The regex pattern registered for this element.</param>
    /// <param name="defaultFormat">Fallback format string if no translation template is found.</param>
    /// <returns>A string formatted for standard string.Format.</returns>
    public string GetFormat(string pattern, string defaultFormat)
    {
        if (SavedRegexTranslations != null && SavedRegexTranslations.TryGetValue(pattern, out string replacement) && !string.IsNullOrEmpty(replacement))
        {
            return ConvertRegexPlaceholdersToFormat(replacement);
        }

        return defaultFormat;
    }

    private static string ConvertRegexPlaceholdersToFormat(string template)
    {
        if (string.IsNullOrEmpty(template)) return template;

        bool hasNamedColor = template.Contains("{colorName}") || template.Contains("{color}");
        if (hasNamedColor)
        {
            template = template.Replace("{colorName}", "{0}").Replace("{color}", "{0}");
            return template;
        }

        return System.Text.RegularExpressions.Regex.Replace(template, @"\{(\d+)\}", m =>
        {
            if (int.TryParse(m.Groups[1].Value, out int idx) && idx > 0)
            {
                return "{" + (idx - 1) + "}";
            }
            return m.Value;
        });
    }

    /// <summary>
    /// Translates an input string checking element-specific translations and regexes first,
    /// then falling back to the global Translator.
    /// </summary>
    public string Translate(string input)
    {
        if (string.IsNullOrEmpty(input)) return input;

        // 1. Exact match from SavedTranslationData
        if (SavedTranslationData != null && SavedTranslationData.TryGetValue(input, out string exact) && !string.IsNullOrEmpty(exact))
        {
            return exact;
        }

        // 2. Element-specific regex rules
        if (SavedRegexTranslations != null && SavedRegexTranslations.Count > 0)
        {
            foreach (var kvp in SavedRegexTranslations)
            {
                if (Translator.TryApplyRegexReplacement(input, kvp.Key, kvp.Value, SavedTranslationData, out string replaced))
                {
                    return replaced;
                }
            }
        }

        // 3. Fallback to global Translator
        return Translator.Translate(input);
    }

    #endregion
}