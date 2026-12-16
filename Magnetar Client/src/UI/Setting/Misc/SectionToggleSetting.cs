using System;
using System.Collections.Generic;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// A <see cref="SectionSetting"/> variant with an On/Off toggle button on each section header.
/// </summary>
public class SectionToggleSetting : SectionSetting
{
    /// <summary>
    /// Default toggle state assigned to newly created sections and checked on <see cref="SectionSetting.Reset"/>.
    /// </summary>
    public bool DefaultEnabled { get; set; }

    /// <summary>
    /// Invoked whenever a section's <see cref="SectionInstance.IsEnabled"/> state changes.
    /// </summary>
    public Action<SectionInstance, bool> OnSectionToggled { get; set; }

    public SectionToggleSetting(
        string name,
        bool defaultEnabled = true,
        Action<SectionInstance, bool> onSectionToggled = null,
        Func<int, List<Setting>> templateFactory = null,
        int initialCount = 0)
        : base(name, templateFactory, initialCount)
    {
        DefaultEnabled = defaultEnabled;
        OnSectionToggled = onSectionToggled;

        for (int i = 0; i < Sections.Count; i++)
        {
            Sections[i].IsEnabled = DefaultEnabled;
        }
    }

    public SectionToggleSetting(
        string name,
        Func<int, List<Setting>> templateFactory,
        int initialCount = 0,
        bool defaultEnabled = true,
        Action<SectionInstance, bool> onSectionToggled = null)
        : this(name, defaultEnabled, onSectionToggled, templateFactory, initialCount)
    {
    }

    public override bool CanReset
    {
        get
        {
            if (base.CanReset) return true;
            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].IsEnabled != DefaultEnabled) return true;
            }
            return false;
        }
    }

    protected override void ConfigureNewSection(SectionInstance section)
    {
        if (section != null)
        {
            section.IsEnabled = DefaultEnabled;
        }
    }

    protected override void DrawSectionHeader(int index, SectionInstance section, float y, float width, float headerH, bool canRemoveAny, ref int removeIdx)
    {
        Event e = Event.current;
        float indent = ClientConfig.indent;
        float gap = SettingValues.Gap;
        float actionBtnW = SettingValues.ResetButtonW;
        float toggleW = GUIManager.S(48f);
        float sectionTotalW = width - (indent * 2f);

        float reservedRight = toggleW + gap + (canRemoveAny ? actionBtnW + gap : 0f);
        float secHeaderW = Mathf.Max(GUIManager.S(80f), sectionTotalW - reservedRight);

        Rect secHeaderRect = new(indent, y, secHeaderW, headerH);
        Rect toggleRect = new(secHeaderRect.xMax + gap, y, toggleW, headerH);
        Rect delRect = canRemoveAny ? new Rect(toggleRect.xMax + gap, y, actionBtnW, headerH) : default;

        string foldArrow = section.IsExpanded ? "▼ " : "▶ ";
        string titleText = TranslateTitles ? Translate(section.Title) : section.Title;
        string secLabel = foldArrow + titleText;

        GUI.Box(secHeaderRect, secLabel, ThemeManager.SectionHeaderStyle);

        if (e.type == EventType.MouseDown && e.button == 0 && secHeaderRect.Contains(e.mousePosition))
        {
            Input.ResetInputAxes();
            e.Use();
            section.IsExpanded = !section.IsExpanded;
        }

        GUIStyle toggleStyle = section.IsEnabled ? ThemeManager.SettingOn : ThemeManager.SettingOff;
        string toggleText = section.IsEnabled ? Translate("On") : Translate("Off");
        GUI.Box(toggleRect, toggleText, toggleStyle);

        if (GUI.enabled && e.type == EventType.MouseDown && e.button == 0 && toggleRect.Contains(e.mousePosition))
        {
            Input.ResetInputAxes();
            section.IsEnabled = !section.IsEnabled;
            OnSectionToggled?.Invoke(section, section.IsEnabled);
            e.Use();
        }

        if (canRemoveAny)
        {
            GUI.Box(delRect, "—", ThemeManager.SectionRemoveButtonStyle);
            if (delRect.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
            {
                Input.ResetInputAxes();
                removeIdx = index;
                e.Use();
            }
        }
    }
}
