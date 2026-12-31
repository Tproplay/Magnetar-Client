using System;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Utils;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Abstract base class for settings that open a full-screen interactive world/lawn overlay
/// (e.g. <see cref="GameObjectSettingBase"/> and <see cref="WorldShapeSetting{T}"/>).
/// </summary>
public abstract class ScreenSpaceSetting : Setting
{
    /// <summary>
    /// Optional per-setting override for the normal fill/background color in the screen-space overlay.
    /// </summary>
    public Color? CustomBgNormal { get; set; }

    /// <summary>
    /// Optional per-setting override for the hovered fill/background color in the screen-space overlay.
    /// </summary>
    public Color? CustomBgHover { get; set; }

    /// <summary>
    /// Optional per-setting override for the border/line color in the screen-space overlay.
    /// </summary>
    public Color? CustomBorderColor { get; set; }

    /// <summary>
    /// Gets whether this setting currently owns the active screen-space overlay session.
    /// </summary>
    public override bool IsFocused => ScreenSpaceOverlayManager.ActiveSetting == this;

    /// <summary>
    /// Whether the top banner should display clickable Done / Cancel buttons.
    /// </summary>
    public virtual bool ShowBannerActions => true;

    /// <summary>
    /// Whether this setting supports keeping its visuals rendered after exiting edit mode.
    /// </summary>
    public virtual bool SupportsPreviewToggle => false;

    /// <summary>
    /// Whether this setting supports toggling a "Remove Vertex" mode in the top bar.
    /// </summary>
    public virtual bool SupportsRemoveVertex => false;

    /// <summary>
    /// Whether this setting supports picking a custom overlay color in the top bar.
    /// </summary>
    public virtual bool SupportsColorPicker => false;

    /// <summary>
    /// Gets or sets whether clicking a vertex removes it instead of dragging.
    /// </summary>
    public virtual bool RemoveVertexMode { get; set; }

    /// <summary>
    /// Gets or sets whether this setting's visuals remain visible after exiting edit mode.
    /// </summary>
    public virtual bool ShowPreview { get; set; }

    /// <summary>
    /// Optional owning <see cref="SectionInstance"/> when this setting lives inside a <see cref="SectionSetting"/>.
    /// </summary>
    internal SectionInstance OwnerSection { get; set; }

    /// <summary>
    /// Optional predicate that must return <see langword="true"/> for passive previews to render.
    /// </summary>
    internal Func<bool> PreviewCondition { get; set; }

    /// <summary>
    /// Renders non-interactive world visuals when <see cref="ShowPreview"/> is enabled outside edit mode.
    /// </summary>
    public virtual void DrawPreviewOverlay() { }

    /// <summary>
    /// Text shown on the action button in the settings row.
    /// </summary>
    protected virtual string ActionButtonText => IsFocused
        ? Translator.Translate("Cancel")
        : Translator.Translate("Customize");

    /// <summary>
    /// Resolves the overlay fill color for normal or hovered state using per-setting overrides or <see cref="ThemeManager"/>.
    /// </summary>
    public Color GetOverlayBgColor(bool hovered)
    {
        if (hovered)
        {
            return CustomBgHover ?? ThemeManager.ScreenSpaceBgHover;
        }
        return CustomBgNormal ?? ThemeManager.ScreenSpaceBgNormal;
    }

    /// <summary>
    /// Resolves the overlay border/line color using per-setting overrides or <see cref="ThemeManager"/>.
    /// </summary>
    public Color GetOverlayBorderColor() => CustomBorderColor ?? ThemeManager.ScreenSpaceBorderColor;

    /// <summary>
    /// Applies a single base color to border, normal fill, and hover fill, or clears overrides when <see langword="null"/>.
    /// </summary>
    public void SetCustomColor(Color? color)
    {
        if (!color.HasValue)
        {
            CustomBorderColor = null;
            CustomBgNormal = null;
            CustomBgHover = null;
            return;
        }

        Color c = color.Value;
        CustomBorderColor = new Color(c.r, c.g, c.b, Mathf.Max(c.a, 0.9f));
        CustomBgNormal = new Color(c.r, c.g, c.b, 0.24f);
        CustomBgHover = new Color(c.r, c.g, c.b, 0.40f);
    }

    /// <summary>
    /// Starts the interactive screen-space session for this setting.
    /// </summary>
    public virtual void StartSession() => ScreenSpaceOverlayManager.StartSession(this);

    /// <summary>
    /// Cancels the active screen-space session if owned by this setting.
    /// </summary>
    public virtual void CancelSession()
    {
        if (IsFocused)
        {
            ScreenSpaceOverlayManager.CancelSession();
        }
    }

    /// <summary>
    /// Returns the formatted summary string displayed inside the setting row.
    /// </summary>
    public abstract string GetDisplayText();

    /// <summary>
    /// Returns the instruction text shown in the top overlay banner.
    /// </summary>
    public virtual string GetBannerText() => DisplayName;

    public virtual void OnSessionStart() { }
    public virtual void OnSessionUpdate() { }
    public virtual void OnSessionDrawOverlay() { }
    public virtual void OnSessionConfirm() { }
    public virtual void OnSessionCancel() { }

    /// <summary>
    /// Renders the common setting row: Label + Summary box + Action button + Reset button.
    /// </summary>
    public override void Draw(ref float y, float width)
    {
        Event e = Event.current;
        bool isActive = IsFocused;

        bool prevGUIEnabled = GUI.enabled;
        if (IsDisabled)
        {
            if (isActive)
            {
                CancelSession();
                isActive = false;
            }
            GUI.enabled = false;
        }

        try
        {
            float elemH = ClientConfig.elementHeight;
            float indent = ClientConfig.indent;
            float gap = SettingValues.Gap;
            float resetBtnW = SettingValues.ResetButtonW;
            float actionBtnW = GUIManager.S(76f);

            float totalControlW = Mathf.Min(ClientConfig.SettingWidth * 1.65f, width * 0.62f);
            float rightEdge = width - indent;

            Rect resetRect = new(rightEdge - resetBtnW, y, resetBtnW, elemH);
            rightEdge -= resetBtnW + gap;

            Rect actionRect = new(rightEdge - actionBtnW, y, actionBtnW, elemH);
            rightEdge -= actionBtnW + gap;

            float summaryLeft = width - indent - totalControlW;
            float summaryW = Mathf.Max(GUIManager.S(80f), rightEdge - summaryLeft);
            Rect summaryRect = new(rightEdge - summaryW, y, summaryW, elemH);

            float labelW = Mathf.Max(width * 0.30f, summaryRect.x - indent - gap);
            Rect labelRect = new(indent, y, labelW, elemH);

            DrawLabel(labelRect, DisplayName);

            string displayText = GetDisplayText();
            GUI.Box(summaryRect, displayText, ThemeManager.SettingOff);

            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && summaryRect.Contains(e.mousePosition))
            {
                Input.ResetInputAxes();
                if (isActive) CancelSession();
                else StartSession();
                e.Use();
            }

            GUIStyle actionStyle = isActive ? ThemeManager.SettingOn : ThemeManager.SettingOff;
            GUI.Box(actionRect, ActionButtonText, actionStyle);
            if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && actionRect.Contains(e.mousePosition))
            {
                Input.ResetInputAxes();
                if (isActive) CancelSession();
                else StartSession();
                e.Use();
            }

            if (CanReset && DrawResetButton(resetRect))
            {
                Reset();
            }

            y += elemH + ClientConfig.spacing;
        }
        finally
        {
            GUI.enabled = prevGUIEnabled;
        }
    }
}
