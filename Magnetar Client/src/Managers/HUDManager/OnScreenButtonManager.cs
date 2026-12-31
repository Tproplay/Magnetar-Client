using System;
using System.Collections.Generic;
using System.Linq;
using Magnetar_Client.HUDElements;
using Magnetar_Client.Modules;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.Utils;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.Core.HUDManager_;

/// <summary>
/// Serializable definition for a user-created on-screen keybind button.
/// </summary>
public class OnScreenButtonData
{
    public string Id = "";
    public string Label = "Button";
    public string ModuleName = "";
    public string SettingPath = "";
    public SaveLoadData.SimpleRect Bounds = new Rect(890f, 500f, 140f, 50f);
}

/// <summary>
/// Represents a selectable bind target within a module.
/// </summary>
public readonly struct BindTargetOption
{
    public readonly string DisplayName;
    public readonly string SettingPath;
    public readonly BindSetting Bind;

    public BindTargetOption(string displayName, string settingPath, BindSetting bind)
    {
        DisplayName = displayName;
        SettingPath = settingPath;
        Bind = bind;
    }
}

/// <summary>
/// Dynamic HUD element that renders an interactive on-screen button bound to a module keybind or BindSetting.
/// </summary>
public class OnScreenButtonElement : HudElement
{
    public OnScreenButtonData Data { get; }
    private BindSetting _resolvedBind;
    private bool _isPressed;

    public OnScreenButtonElement(OnScreenButtonData data)
        : base(GetElementKey(data?.Id), data != null ? (Rect)data.Bounds : new Rect(890f, 500f, 140f, 50f))
    {
        Data = data ?? new OnScreenButtonData();
    }

    public static string GetElementKey(string id) => $"Button:{id}";

    public string DisplayLabel => string.IsNullOrWhiteSpace(Data.Label) ? "Button" : Data.Label;

    public BindSetting TargetBind
    {
        get
        {
            if (_resolvedBind == null && !string.IsNullOrEmpty(Data.ModuleName))
            {
                _resolvedBind = OnScreenButtonManager.ResolveBind(Data.ModuleName, Data.SettingPath);
            }
            return _resolvedBind;
        }
    }

    public void InvalidateTarget()
    {
        ReleaseIfPressed();
        _resolvedBind = null;
    }

    public void SyncBoundsToData()
    {
        Data.Bounds = Bounds;
    }

    public override void OnDisable()
    {
        ReleaseIfPressed();
    }

    public override void OnUpdateActive()
    {
        if (HUDManager.forceShow || ClientConfig.showgui)
        {
            ReleaseIfPressed();
        }
    }

    private void ReleaseIfPressed()
    {
        if (!_isPressed) return;
        _isPressed = false;
        _resolvedBind?.TriggerVirtualRelease();
    }

    protected override void DrawContent(float width, float height)
    {
        Rect localRect = new(0f, 0f, width, height);
        Event e = Event.current;

        if (!HUDManager.forceShow && !ClientConfig.showgui && e != null)
        {
            if (e.type == EventType.MouseDown && e.button == 0 && localRect.Contains(e.mousePosition))
            {
                var target = TargetBind;
                if (!_isPressed)
                {
                    _isPressed = true;
                    target?.TriggerVirtualPress();
                }
                e.Use();
            }
            else if ((e.type == EventType.MouseUp || e.rawType == EventType.MouseUp) && e.button == 0)
            {
                if (_isPressed)
                {
                    ReleaseIfPressed();
                    if (e.type == EventType.MouseUp && localRect.Contains(e.mousePosition))
                    {
                        e.Use();
                    }
                }
            }
        }
        else if (_isPressed)
        {
            ReleaseIfPressed();
        }

        if (!HUDManager.forceShow && !HUDManager.showBackground)
        {
            Color prevBg = GUI.backgroundColor;
            if (_isPressed)
                GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);

            GUIStyle style = _isPressed ? ThemeManager.SettingOn : ThemeManager.SettingOff;
            if (style != null && e != null && e.type == EventType.Repaint)
            {
                style.Draw(localRect, false, false, false, false);
            }
            GUI.backgroundColor = prevBg;
        }
        else if (_isPressed)
        {
            GUI.backgroundColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            if (ThemeManager.SettingOn != null && e != null && e.type == EventType.Repaint)
            {
                ThemeManager.SettingOn.Draw(localRect, false, false, false, false);
            }
            GUI.backgroundColor = Color.white;
        }

        Draw(localRect, DisplayLabel);
    }
}

/// <summary>
/// Manages creation, resolution, and lifecycle of dynamic on-screen keybind buttons.
/// </summary>
public static class OnScreenButtonManager
{
    public static readonly List<OnScreenButtonElement> Buttons = new();

    public static OnScreenButtonElement CreateButton(string label, string moduleName, string settingPath, Rect? bounds = null)
    {
        var data = new OnScreenButtonData
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8),
            Label = string.IsNullOrWhiteSpace(label) ? "Button" : label.Trim(),
            ModuleName = moduleName ?? "",
            SettingPath = settingPath ?? "",
            Bounds = bounds ?? new Rect(890f, 500f, 140f, 50f)
        };

        return AddButtonInternal(data, enableInHud: true);
    }

    public static OnScreenButtonElement AddButtonInternal(OnScreenButtonData data, bool enableInHud)
    {
        if (data == null) return null;
        if (string.IsNullOrEmpty(data.Id))
        {
            data.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
        }

        var existing = Buttons.FirstOrDefault(b => b.Data.Id == data.Id);
        if (existing != null)
        {
            existing.Data.Label = data.Label;
            existing.Data.ModuleName = data.ModuleName;
            existing.Data.SettingPath = data.SettingPath;
            existing.Bounds = data.Bounds;
            existing.InvalidateTarget();
            UpdateHudToggleDisplayName(existing);
            return existing;
        }

        var element = new OnScreenButtonElement(data);
        Buttons.Add(element);
        HUDRenderer.RegisterDynamicElement(element, GetHudToggleLabel(element), enableInHud);
        return element;
    }

    public static void UpdateButton(OnScreenButtonElement element, string label, string moduleName, string settingPath, float width, float height)
    {
        if (element == null) return;

        element.InvalidateTarget();
        element.Data.Label = string.IsNullOrWhiteSpace(label) ? "Button" : label.Trim();
        element.Data.ModuleName = moduleName ?? "";
        element.Data.SettingPath = settingPath ?? "";
        element.Bounds = new Rect(element.Bounds.x, element.Bounds.y, Mathf.Max(40f, width), Mathf.Max(30f, height));
        element.SyncBoundsToData();
        UpdateHudToggleDisplayName(element);
    }

    public static void DeleteButton(OnScreenButtonElement element)
    {
        if (element == null) return;
        element.InvalidateTarget();
        Buttons.Remove(element);
        HUDRenderer.UnregisterDynamicElement(element);
    }

    public static void ClearAll()
    {
        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            var btn = Buttons[i];
            if (btn == null) continue;
            btn.InvalidateTarget();
            HUDRenderer.UnregisterDynamicElement(btn);
        }
        Buttons.Clear();
    }

    public static List<OnScreenButtonData> ExportAll()
    {
        var list = new List<OnScreenButtonData>(Buttons.Count);
        for (int i = 0; i < Buttons.Count; i++)
        {
            var btn = Buttons[i];
            if (btn == null) continue;
            btn.SyncBoundsToData();
            list.Add(btn.Data);
        }
        return list;
    }

    public static void ImportAll(IEnumerable<OnScreenButtonData> items)
    {
        ClearAll();
        if (items == null) return;

        foreach (var data in items)
        {
            if (data == null) continue;
            AddButtonInternal(data, enableInHud: false);
        }
    }

    private static string GetHudToggleLabel(OnScreenButtonElement element)
    {
        return $"{Translate("Button")}: {element.DisplayLabel}";
    }

    private static void UpdateHudToggleDisplayName(OnScreenButtonElement element)
    {
        if (element == null || HUDRenderer.HudToggles == null) return;
        string display = GetHudToggleLabel(element);
        HUDRenderer.HudToggles.Options[element.Name] = display;
        HUDRenderer.HudToggles.CustomNames[element.Name] = display;
    }

    public static List<Module> GetAvailableModules()
    {
        if (ModuleManager.Modules == null) return new List<Module>();

        return ModuleManager.Modules
            .Where(m => m != null && (m.KeyBind != null || HasAnyBindSetting(m)))
            .OrderBy(m => Translate(m.Name), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool HasAnyBindSetting(Module mod)
    {
        if (mod?.Settings == null) return false;
        for (int i = 0; i < mod.Settings.Count; i++)
        {
            var s = mod.Settings[i];
            if (s is BindSetting) return true;
            if (s is SectionSetting sec && sec.Sections != null)
            {
                for (int j = 0; j < sec.Sections.Count; j++)
                {
                    var inst = sec.Sections[j];
                    if (inst?.ChildSettings != null && inst.ChildSettings.Any(c => c is BindSetting))
                        return true;
                }
            }
        }
        return false;
    }

    public static List<BindTargetOption> GetBindTargetsForModule(Module mod)
    {
        var results = new List<BindTargetOption>();
        if (mod == null) return results;

        if (mod.KeyBind != null)
        {
            results.Add(new BindTargetOption(Translate("Toggle Module"), "", mod.KeyBind));
        }

        if (mod.Settings == null) return results;

        for (int i = 0; i < mod.Settings.Count; i++)
        {
            var s = mod.Settings[i];
            if (s is BindSetting bind)
            {
                results.Add(new BindTargetOption(bind.DisplayName, bind.Name, bind));
            }
            else if (s is SectionSetting sec && sec.Sections != null)
            {
                for (int j = 0; j < sec.Sections.Count; j++)
                {
                    var inst = sec.Sections[j];
                    if (inst?.ChildSettings == null) continue;
                    for (int k = 0; k < inst.ChildSettings.Count; k++)
                    {
                        if (inst.ChildSettings[k] is BindSetting childBind)
                        {
                            string display = $"{sec.DisplayName} #{j + 1}: {childBind.DisplayName}";
                            string path = $"{sec.Name}/{j}/{childBind.Name}";
                            results.Add(new BindTargetOption(display, path, childBind));
                        }
                    }
                }
            }
        }

        return results;
    }

    public static BindSetting ResolveBind(string moduleName, string settingPath)
    {
        if (string.IsNullOrEmpty(moduleName) || ModuleManager.Modules == null) return null;

        Module mod = null;
        for (int i = 0; i < ModuleManager.Modules.Count; i++)
        {
            var candidate = ModuleManager.Modules[i];
            if (candidate != null && string.Equals(candidate.Name, moduleName, StringComparison.OrdinalIgnoreCase))
            {
                mod = candidate;
                break;
            }
        }
        if (mod == null) return null;

        if (string.IsNullOrEmpty(settingPath))
        {
            return mod.KeyBind;
        }

        if (mod.Settings == null) return null;

        int slashIdx = settingPath.IndexOf('/');
        if (slashIdx > 0)
        {
            string[] parts = settingPath.Split('/');
            if (parts.Length == 3 && int.TryParse(parts[1], out int secIdx))
            {
                for (int i = 0; i < mod.Settings.Count; i++)
                {
                    if (mod.Settings[i] is SectionSetting sec &&
                        string.Equals(sec.Name, parts[0], StringComparison.Ordinal) &&
                        sec.Sections != null && secIdx >= 0 && secIdx < sec.Sections.Count)
                    {
                        return sec.Sections[secIdx]?.Find<BindSetting>(parts[2]);
                    }
                }
            }
            return null;
        }

        for (int i = 0; i < mod.Settings.Count; i++)
        {
            if (mod.Settings[i] is BindSetting bind &&
                string.Equals(bind.Name, settingPath, StringComparison.Ordinal))
            {
                return bind;
            }
        }

        return null;
    }

    public static string GetTargetSummary(string moduleName, string settingPath)
    {
        if (string.IsNullOrEmpty(moduleName)) return Translate("Unbound");
        string modDisplay = Translate(moduleName);
        if (string.IsNullOrEmpty(settingPath))
        {
            return $"{modDisplay} ({Translate("Toggle")})";
        }

        int slashIdx = settingPath.IndexOf('/');
        if (slashIdx > 0)
        {
            string[] parts = settingPath.Split('/');
            if (parts.Length == 3 && int.TryParse(parts[1], out int secIdx))
            {
                return $"{modDisplay}: {Translate(parts[0])} #{secIdx + 1}";
            }
        }

        return $"{modDisplay}: {Translate(settingPath)}";
    }
}
