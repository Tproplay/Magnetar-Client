using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Utils;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Abstract base class defining common state, rendering, and lifecycle behavior for all settings in Magnetar Client.
/// </summary>
public abstract class Setting
{
    /// <summary>
    /// The display name or localization key for this setting.
    /// </summary>
    public string Name;

    /// <summary>
    /// Optional custom display name override. If set, this name is displayed directly in the UI instead of translating <see cref="Name"/>.
    /// </summary>
    public string CustomName { get; set; }

    /// <summary>
    /// Optional structured translation node bound to this setting when module translations are linked.
    /// </summary>
    internal SettingTranslationNode TranslationNode { get; set; }

    /// <summary>
    /// Gets the resolved display text for rendering this setting's label.
    /// Returns <see cref="CustomName"/> if specified; otherwise uses the bound translation node or <see cref="Translator.Translate"/>.
    /// </summary>
    public virtual string DisplayName => !string.IsNullOrEmpty(CustomName)
        ? CustomName
        : (!string.IsNullOrEmpty(TranslationNode?.Name) ? TranslationNode.Name : Translator.Translate(Name));

    /// <summary>
    /// Optional hover tooltip text or localization key displayed when the cursor rests on this setting's label.
    /// </summary>
    public string Tooltip { get; set; }

    /// <summary>
    /// Optional un-translated tooltip override. If set, this text is displayed directly instead of translating <see cref="Tooltip"/>.
    /// </summary>
    public string CustomTooltip { get; set; }

    /// <summary>
    /// Gets the resolved tooltip text for rendering.
    /// Returns <see cref="CustomTooltip"/> if specified; otherwise uses the bound translation node or <see cref="Translator.Translate"/>.
    /// </summary>
    public virtual string DisplayTooltip => !string.IsNullOrEmpty(CustomTooltip)
        ? CustomTooltip
        : (string.IsNullOrEmpty(Tooltip) ? string.Empty : (!string.IsNullOrEmpty(TranslationNode?.Tooltip) ? TranslationNode.Tooltip : Translator.Translate(Tooltip)));

    /// <summary>
    /// Resolves a localized option label from <see cref="TranslationNode"/> if available.
    /// </summary>
    protected string ResolveOptionTranslation(string rawOption)
    {
        if (string.IsNullOrEmpty(rawOption)) return rawOption;
        if (TranslationNode?.Options != null && TranslationNode.Options.TryGetValue(rawOption, out var translated) && !string.IsNullOrEmpty(translated))
            return translated;
        return rawOption;
    }

    /// <summary>
    /// Optional override for the serialization/persistence key name.
    /// If null or empty, defaults to <see cref="Name"/> (or Name + "_Category" for <see cref="CategorySetting"/>).
    /// </summary>
    public string CustomSaveKey { get; set; }

    /// <summary>
    /// Optional collection of legacy or alternative keys to check when loading saved data.
    /// </summary>
    public System.Collections.Generic.List<string> FallbackSaveKeys { get; set; }

    /// <summary>
    /// Gets the unique persistence key used when saving and loading this setting.
    /// </summary>
    public virtual string SaveKey => !string.IsNullOrEmpty(CustomSaveKey)
        ? CustomSaveKey
        : Name;

    /// <summary>
    /// Gets or sets whether this setting is disabled, suppressing modifications and user interactions.
    /// </summary>
    public bool IsDisabled { get; set; }

    /// <summary>
    /// Gets or sets whether this setting is visible in the settings window.
    /// </summary>
    public bool IsVisible { get; set; } = true;

    /// <summary>
    /// Indicates whether this setting or any of its interactive child controls (e.g. text field, slider, dropdown, keybind listener) is currently focused or being actively manipulated.
    /// </summary>
    public virtual bool IsFocused =>
        DrawSetting.ActiveTextFieldId != -1 && ReferenceEquals(DrawSetting.ActiveTextSetting, this);

    /// <summary>
    /// Indicates whether this setting should be exported and saved to translation files.
    /// </summary>
    public virtual bool SaveTranslation { get; set; } = true;

    /// <summary>
    /// Indicates whether this setting can be reverted back to its default value.
    /// </summary>
    public virtual bool CanReset => true;

    /// <summary>
    /// The symbol or character displayed on standard reset buttons.
    /// </summary>
    public const string ResetSymbol = "R";

    /// <summary>
    /// Reverts the setting to its default configured state.
    /// </summary>
    public virtual void Reset() { }

    /// <summary>
    /// Renders the setting control into the IMGUI layout, advancing the vertical offset.
    /// </summary>
    /// <param name="y">Reference to the current vertical layout offset.</param>
    /// <param name="width">The total width available for rendering this row.</param>
    public abstract void Draw(ref float y, float width);

    /// <summary>
    /// Registers a hover rectangle for displaying this setting's tooltip after the hover delay.
    /// </summary>
    protected internal void RegisterTooltipHover(Rect hoverRect)
    {
        Event e = Event.current;
        if (e == null || e.type != EventType.Repaint) return;
        string tooltip = DisplayTooltip;
        if (!string.IsNullOrEmpty(tooltip) && hoverRect.Contains(e.mousePosition))
        {
            TooltipManager.RegisterHover(this, tooltip);
        }
    }

    /// <summary>
    /// Draws a setting label and registers it for hover tooltip display.
    /// </summary>
    protected internal void DrawLabel(Rect labelRect, string text, GUIStyle style = null)
    {
        GUI.Label(labelRect, text, style ?? ThemeManager.SettingLabelStyle);
        RegisterTooltipHover(labelRect);
    }

    /// <summary>
    /// Standard horizontal column rectangles for a single-row setting.
    /// </summary>
    protected readonly struct SettingRowLayout
    {
        public readonly Rect LabelRect;
        public readonly Rect ControlRect;
        public readonly Rect ResetRect;

        public SettingRowLayout(Rect labelRect, Rect controlRect, Rect resetRect)
        {
            LabelRect = labelRect;
            ControlRect = controlRect;
            ResetRect = resetRect;
        }
    }

    /// <summary>
    /// Computes aligned label, control, and optional reset button rectangles for a single setting row.
    /// </summary>
    protected static SettingRowLayout GetRowLayout(float y, float width, bool hasResetSlot = true, float controlWidth = -1f)
    {
        float indent = ClientConfig.indent;
        float gap = SettingValues.Gap;
        float resetBtnW = hasResetSlot ? SettingValues.ResetButtonW : 0f;
        float ctrlW = controlWidth > 0f ? controlWidth : ClientConfig.SettingWidth;
        float elemH = ClientConfig.elementHeight;

        float resetStartX = width - indent - resetBtnW;
        float ctrlStartX = hasResetSlot ? (resetStartX - gap - ctrlW) : (width - indent - ctrlW);
        float labelW = Mathf.Max(0f, ctrlStartX - indent - gap);

        return new SettingRowLayout(
            new Rect(indent, y, labelW, elemH),
            new Rect(ctrlStartX, y, ctrlW, elemH),
            hasResetSlot ? new Rect(resetStartX, y, resetBtnW, elemH) : Rect.zero
        );
    }

    /// <summary>
    /// Helper method that renders a standardized reset button and detects left-click events.
    /// </summary>
    /// <param name="rect">The screen rectangle where the reset button will be drawn.</param>
    /// <returns><see langword="true"/> if the button was clicked; otherwise, <see langword="false"/>.</returns>
    public static bool DrawResetButton(Rect rect)
    {
        Event e = Event.current;
        bool isHovered = rect.Contains(e.mousePosition);

        GUI.Box(rect, ResetSymbol, ThemeManager.ResetButtonStyle);

        if (GUI.enabled && isHovered && e.type == EventType.MouseDown && e.button == 0)
        {
            Input.ResetInputAxes();
            e.Use();
            return true;
        }

        return false;
    }
}