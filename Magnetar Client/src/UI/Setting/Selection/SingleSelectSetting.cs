using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using static Magnetar_Client.Utils.Translator;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// A single-selection setting that displays the currently selected option's name directly on its button
/// and opens the searchable modal selection window when clicked.
/// </summary>
/// <typeparam name="T">The type of the option key.</typeparam>
public class SingleSelectSetting<T> : BaseMultiSelectSetting
{
    private T _value;
    private bool _hasSelection;

    /// <summary>
    /// The map of all available options, where the key is the option identifier and the value is its internal name.
    /// </summary>
    public Dictionary<T, string> Options { get; set; } = new();

    /// <summary>
    /// Optional dictionary providing localized or custom formatted display names overriding default names.
    /// </summary>
    public Dictionary<T, string> CustomNames { get; set; } = new();

    /// <summary>
    /// Option keys explicitly forbidden from being selected or rendered in selection views.
    /// </summary>
    public HashSet<T> Blacklist { get; set; } = new();

    /// <summary>
    /// The default option value restored when <see cref="Reset"/> is executed.
    /// </summary>
    public T DefaultValue { get; set; }

    /// <summary>
    /// Whether the default state has a selected option (<c>true</c>) or is cleared to None (<c>false</c>).
    /// </summary>
    public bool DefaultHasSelection { get; set; }

    /// <summary>
    /// Whether a "None" / clear option is available in the selection modal. Defaults to <c>true</c>.
    /// </summary>
    public override bool AllowNone { get; set; } = true;

    /// <summary>
    /// Translation key or text displayed when no option is selected. Defaults to <c>"None"</c>.
    /// </summary>
    public string NoneText { get; set; } = "None";

    /// <summary>
    /// Event invoked when the selected option value changes.
    /// </summary>
    public Action<T> OnSelectionChanged { get; set; }

    /// <summary>
    /// Event invoked when the selection is cleared to None.
    /// </summary>
    public Action OnSelectionCleared { get; set; }

    /// <summary>
    /// Gets whether an option is currently selected.
    /// </summary>
    public bool HasSelection => _hasSelection;

    /// <summary>
    /// Gets or sets the currently selected option key.
    /// Setting a value marks <see cref="HasSelection"/> as <c>true</c> (unless <typeparamref name="T"/> is a reference type and <c>null</c> is passed).
    /// </summary>
    public T Value
    {
        get => _value;
        set
        {
            if (IsDisabled) return;

            if (value == null)
            {
                ClearSelections();
                return;
            }

            if (Blacklist != null && Blacklist.Contains(value)) return;

            bool changed = !_hasSelection || !EqualityComparer<T>.Default.Equals(_value, value);
            _value = value;
            _hasSelection = true;

            if (changed)
            {
                OnSelectionChanged?.Invoke(_value);
            }
        }
    }

    public override int SelectedCount => _hasSelection ? 1 : 0;
    public override int OptionsCount => Options?.Count ?? 0;

    internal override IEnumerable<string> GetTranslatableOptionNames() =>
        (!typeof(T).IsEnum && Options != null) ? Options.Values : null;

    internal override string GetTranslatableNoneText() => NoneText;

    private string LocalizedNoneText => !string.IsNullOrEmpty(TranslationNode?.NoneText)
        ? TranslationNode.NoneText
        : Translate(NoneText);

    /// <summary>
    /// Gets the display name of the currently selected option, or the localized <see cref="NoneText"/> if none is selected.
    /// </summary>
    public string CurrentValueDisplayName => _hasSelection ? GetDisplayName(_value) : LocalizedNoneText;

    public SingleSelectSetting(string name)
    {
        Name = name;
        MaxSelection = 1;
        CloseOnSingleSelect = true;
    }

    public SingleSelectSetting(string name, T defaultValue) : this(name)
    {
        if (defaultValue != null)
        {
            _value = defaultValue;
            _hasSelection = true;
            DefaultValue = defaultValue;
            DefaultHasSelection = true;
        }
    }

    public SingleSelectSetting(string name, Dictionary<T, string> options) : this(name)
    {
        if (options != null)
        {
            foreach (var kvp in options)
            {
                Options[kvp.Key] = kvp.Value;
            }
        }
    }

    public SingleSelectSetting(string name, Dictionary<T, string> options, T defaultValue) : this(name, options)
    {
        if (defaultValue != null)
        {
            _value = defaultValue;
            _hasSelection = true;
            DefaultValue = defaultValue;
            DefaultHasSelection = true;
        }
    }

    public SingleSelectSetting(string name, IEnumerable<T> items, Func<T, string> nameSelector = null) : this(name)
    {
        if (items != null)
        {
            foreach (var item in items)
            {
                if (item != null)
                {
                    Options[item] = nameSelector != null ? nameSelector(item) : item.ToString();
                }
            }
        }
    }

    public SingleSelectSetting(string name, T[] items) : this(name, (IEnumerable<T>)items)
    {
    }

    /// <summary>
    /// Adds or updates an available option with the specified key and internal name.
    /// </summary>
    public void AddOption(T id, string displayName) => Options[id] = displayName;

    /// <summary>
    /// Removes an option by key. If it was currently selected, clears the selection.
    /// </summary>
    public void RemoveOption(T id)
    {
        if (IsDisabled) return;
        if (Options.Remove(id) && _hasSelection && EqualityComparer<T>.Default.Equals(_value, id))
        {
            ClearSelections();
        }
    }

    /// <summary>
    /// Sets the value directly without invoking events or checking <see cref="Setting.IsDisabled"/>.
    /// </summary>
    public void SetDirect(T id)
    {
        if (id == null)
        {
            _value = default;
            _hasSelection = false;
            return;
        }

        _value = id;
        _hasSelection = true;
    }

    /// <summary>
    /// Clears the selection directly without invoking events or checking <see cref="Setting.IsDisabled"/>.
    /// </summary>
    public void ClearDirect()
    {
        _value = default;
        _hasSelection = false;
    }

    public string GetDisplayName(T id, string fallbackName = null)
    {
        if (CustomNames != null && CustomNames.TryGetValue(id, out string customName))
        {
            return customName;
        }

        if (Options != null && Options.TryGetValue(id, out string baseName))
        {
            return typeof(T).IsEnum ? baseName : ResolveOptionTranslation(baseName);
        }

        return fallbackName ?? id?.ToString() ?? LocalizedNoneText;
    }

    public override string GetPrimarySelectedDisplayName() => _hasSelection ? GetDisplayName(_value) : string.Empty;

    public override string ResolveDisplayName(object key, string fallback = null)
    {
        if (TryConvertKey(key, out T typedKey))
        {
            return GetDisplayName(typedKey, fallback);
        }
        return fallback ?? key?.ToString() ?? "";
    }

    public override bool IsBlacklisted(object key, string internalName)
    {
        if (NameBlacklist != null && !string.IsNullOrEmpty(internalName) && NameBlacklist.Contains(internalName))
            return true;

        if (Blacklist != null && TryConvertKey(key, out T typedKey) && Blacklist.Contains(typedKey))
            return true;

        return false;
    }

    public override IEnumerable<(object Key, string DisplayName, string InternalName)> GetRenderableOptions()
    {
        if (Options == null) yield break;

        foreach (var kvp in Options)
        {
            if (IsBlacklisted(kvp.Key, kvp.Value)) continue;

            string displayName = GetDisplayName(kvp.Key, kvp.Value);
            yield return (kvp.Key, displayName, kvp.Value);
        }
    }

    public override bool IsSelectedRaw(object key)
    {
        if (!_hasSelection) return false;
        if (TryConvertKey(key, out T typedKey))
        {
            return EqualityComparer<T>.Default.Equals(_value, typedKey);
        }
        return false;
    }

    public override void ToggleRaw(object key)
    {
        if (IsSelectedRaw(key))
        {
            if (AllowNone) ClearSelections();
        }
        else
        {
            SelectRaw(key);
        }
    }

    public override void SelectRaw(object key)
    {
        if (TryConvertKey(key, out T typedKey))
        {
            Value = typedKey;
        }
    }

    internal override void ReplaceSelectionRaw(object key)
    {
        SelectRaw(key);
    }

    public override void DeselectRaw(object key)
    {
        if (IsSelectedRaw(key) && AllowNone)
        {
            ClearSelections();
        }
    }

    public override void ClearSelections()
    {
        if (IsDisabled) return;
        if (!_hasSelection) return;

        _value = default;
        _hasSelection = false;
        OnSelectionChanged?.Invoke(default);
        OnSelectionCleared?.Invoke();
    }

    public override void SelectAll(bool setDefault = true)
    {
        if (Options == null || Options.Count == 0) return;

        foreach (var kvp in Options)
        {
            if (IsBlacklisted(kvp.Key, kvp.Value)) continue;
            _value = kvp.Key;
            _hasSelection = true;
            if (setDefault)
            {
                DefaultValue = _value;
                DefaultHasSelection = true;
            }
            break;
        }
    }

    public override void DeselectAll() => ClearSelections();

    public override void SetCurrentAsDefault()
    {
        DefaultValue = _value;
        DefaultHasSelection = _hasSelection;
    }

    public override void Reset()
    {
        if (IsDisabled) return;

        if (!DefaultHasSelection)
        {
            ClearSelections();
            return;
        }

        Value = DefaultValue;
    }

    public override object ExportSaveData() => _hasSelection ? (object)_value : null;

    public override void ImportSaveData(object rawValue)
    {
        if (rawValue == null)
        {
            ClearSelections();
            return;
        }

        if (TryConvertKey(rawValue, out T typedVal))
        {
            Value = typedVal;
        }
    }

    /// <summary>
    /// Renders the single-select setting row with the selected option's name directly on the button,
    /// opening the modal selection window when clicked.
    /// </summary>
    public override void Draw(ref float y, float width)
    {
        Event e = Event.current;
        float elemH = ClientConfig.elementHeight;
        float indent = ClientConfig.indent;
        float gap = SettingValues.Gap;
        float resetBtnW = SettingValues.ResetButtonW;
        float btnW = ClientConfig.SettingWidth;

        bool prevEnabled = GUI.enabled;
        Color origColor = GUI.contentColor;
        if (IsDisabled)
        {
            if (ReferenceEquals(DrawSetting.activeMultiSelect, this))
            {
                DrawSetting.activeMultiSelect = null;
            }
            GUI.enabled = false;
            GUI.contentColor = ThemeManager.TextDim;
        }

        try
        {
            SettingRowLayout row = GetRowLayout(y, width);
            DrawLabel(row.LabelRect, DisplayName);

            Rect resetRect = row.ResetRect;
            Rect btnRect = row.ControlRect;

            if (!IsDisabled && btnRect.Contains(e.mousePosition) && e.type == EventType.MouseDown && e.button == 0)
            {
                Input.ResetInputAxes();
                OnWindowOpen?.Invoke();
                DrawSetting.activeMultiSelect = this;
                DrawSetting.multiSelectSearchQuery = "";
                DrawSetting.manualScrollY = 0f;
                DrawSetting.targetScrollY = 0f;
                e.Use();
            }

            GUI.Box(btnRect, CurrentValueDisplayName, ThemeManager.SettingOff);

            if (!IsDisabled && DrawResetButton(resetRect))
            {
                Reset();
            }
        }
        finally
        {
            GUI.contentColor = origColor;
            GUI.enabled = prevEnabled;
        }

        y += elemH + ClientConfig.spacing;
    }

    protected bool TryConvertKey(object key, out T result)
    {
        if (key is T typed)
        {
            result = typed;
            return true;
        }

        if (key == null)
        {
            result = default;
            return false;
        }

        try
        {
            if (typeof(T).IsEnum)
            {
                if (key is string strEnum)
                {
                    result = (T)Enum.Parse(typeof(T), strEnum, true);
                    return true;
                }
                result = (T)Enum.ToObject(typeof(T), key);
                return true;
            }

            if (typeof(T) == typeof(string))
            {
                result = (T)(object)key.ToString();
                return true;
            }

            result = (T)Convert.ChangeType(key, typeof(T));
            return true;
        }
        catch
        {
            result = default;
            return false;
        }
    }
}

/// <summary>
/// A specialized <see cref="SingleSelectSetting{T}"/> keyed by <see cref="string"/>.
/// </summary>
public class StringSingleSelectSetting : SingleSelectSetting<string>
{
    public StringSingleSelectSetting(string name) : base(name)
    {
    }

    public StringSingleSelectSetting(string name, string defaultValue) : base(name, defaultValue)
    {
    }

    public StringSingleSelectSetting(string name, Dictionary<string, string> options) : base(name, options)
    {
    }

    public StringSingleSelectSetting(string name, Dictionary<string, string> options, string defaultValue)
        : base(name, options, defaultValue)
    {
    }

    public StringSingleSelectSetting(string name, IEnumerable<string> options) : base(name, options)
    {
    }

    public StringSingleSelectSetting(string name, string[] options) : base(name, options)
    {
    }

    public void AddOption(string option) => AddOption(option, option);
}

/// <summary>
/// An integer-keyed single-select modal setting primarily used for Enums and index-based collections.
/// </summary>
public class SingleSelectSetting : SingleSelectSetting<int>
{
    /// <summary>
    /// The underlying Enum type if this setting was constructed from an Enum.
    /// </summary>
    public Type EnumType { get; private set; }

    public SingleSelectSetting(string name) : base(name)
    {
    }

    public SingleSelectSetting(string name, Type enumType) : base(name)
    {
        EnumType = enumType;
        if (enumType != null && enumType.IsEnum)
        {
            foreach (var val in Enum.GetValues(enumType))
                Options[Convert.ToInt32(val)] = val.ToString();
        }
    }

    public SingleSelectSetting(string name, Type enumType, int defaultValue) : this(name, enumType)
    {
        SetDirect(defaultValue);
        DefaultValue = defaultValue;
        DefaultHasSelection = true;
    }

    public SingleSelectSetting(string name, Dictionary<int, string> options) : base(name, options)
    {
    }

    public SingleSelectSetting(string name, Dictionary<int, string> options, int defaultValue)
        : base(name, options, defaultValue)
    {
    }

    public SingleSelectSetting(string name, List<string> options) : base(name)
    {
        if (options != null)
        {
            for (int i = 0; i < options.Count; i++)
            {
                Options[i] = options[i];
            }
        }
    }

    public SingleSelectSetting(string name, string[] options) : base(name)
    {
        if (options != null)
        {
            for (int i = 0; i < options.Length; i++)
            {
                Options[i] = options[i];
            }
        }
    }
}
