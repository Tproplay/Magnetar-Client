using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.Utils;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// A horizontal segmented button group setting for switching between discrete modes or actions on a single row.
/// </summary>
public class ButtonGroupSetting : Setting
{
    private int _selectedIndex;

    /// <summary>
    /// The list of option labels/translation keys rendered as side-by-side buttons.
    /// </summary>
    public List<string> Options { get; }

    /// <summary>
    /// Gets or sets the currently selected button index.
    /// </summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            if (IsDisabled || Options.Count == 0) return;
            int clamped = Mathf.Clamp(value, 0, Options.Count - 1);
            if (_selectedIndex != clamped)
            {
                _selectedIndex = clamped;
                OnSelectionChanged?.Invoke(_selectedIndex);
            }
        }
    }

    /// <summary>
    /// The default index restored if <see cref="Reset"/> is called.
    /// </summary>
    public int DefaultIndex { get; set; }

    /// <summary>
    /// Invoked when the selected button index changes.
    /// </summary>
    public Action<int> OnSelectionChanged { get; set; }

    /// <summary>
    /// Indicates that segmented mode bars do not show a reset button.
    /// </summary>
    public override bool CanReset => false;

    /// <summary>
    /// Initializes a new instance of <see cref="ButtonGroupSetting"/>.
    /// </summary>
    public ButtonGroupSetting(string name, params string[] options)
    {
        Name = name;
        Options = options != null ? new List<string>(options) : new List<string>();
        _selectedIndex = 0;
        DefaultIndex = 0;
    }

    /// <summary>
    /// Restores <see cref="SelectedIndex"/> to <see cref="DefaultIndex"/>.
    /// </summary>
    public override void Reset()
    {
        SelectedIndex = DefaultIndex;
    }

    /// <summary>
    /// Renders the segmented buttons horizontally across a single row.
    /// </summary>
    public override void Draw(ref float y, float width)
    {
        if (Options == null || Options.Count == 0) return;

        bool prevGUIEnabled = GUI.enabled;
        if (IsDisabled) GUI.enabled = false;
        try
        {
            Event e = Event.current;
            float indent = ClientConfig.indent;
            float gap = GUIManager.S(6f);
            float totalW = width - indent * 2f;
            float btnW = (totalW - gap * (Options.Count - 1)) / Options.Count;
            float elemH = ClientConfig.elementHeight;

            for (int i = 0; i < Options.Count; i++)
            {
                float x = indent + i * (btnW + gap);
                Rect btnRect = new(x, y, btnW, elemH);
                bool isSelected = i == _selectedIndex;
                GUIStyle style = isSelected ? ThemeManager.CategoryModuleOnStyle : ThemeManager.CategoryModuleOffStyle;
                string rawOpt = Options[i];
                string label = (TranslationNode?.Options != null && TranslationNode.Options.TryGetValue(rawOpt, out var optTrans) && !string.IsNullOrEmpty(optTrans))
                    ? optTrans
                    : Translator.Translate(rawOpt);

                GUI.Box(btnRect, label, style);
                RegisterTooltipHover(btnRect);

                if (btnRect.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
                {
                    if (!IsDisabled)
                    {
                        SelectedIndex = i;
                    }
                    e.Use();
                }
            }

            y += elemH + ClientConfig.spacing;
        }
        finally
        {
            GUI.enabled = prevGUIEnabled;
        }
    }
}
