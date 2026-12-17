using Magnetar_Client.UI.Setting;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Utils;

#pragma warning disable CS1591 // Missing XML comment for publicly visible type or member
public static class SaveLoadData
{
    #region Entry Data Interface & Registries

    public interface ISaveEntry
    {
        string Key { get; }
        object GetValue();
        void SetValue(object rawValue);
        void ResetToDefault();
    }

    public class SaveEntry<T> : ISaveEntry
    {
        public string Key { get; }
        public Func<T> Getter { get; }
        public Action<T> Setter { get; }
        public T DefaultValue { get; }

        public SaveEntry(string key, Func<T> getter, Action<T> setter, T defaultValue = default)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Getter = getter ?? throw new ArgumentNullException(nameof(getter));
            Setter = setter ?? throw new ArgumentNullException(nameof(setter));
            DefaultValue = defaultValue;
        }

        public object GetValue() => Getter();

        public void SetValue(object rawValue)
        {
            if (rawValue == null)
            {
                Setter(DefaultValue);
                return;
            }

            try
            {
                if (rawValue is T typedVal)
                {
                    Setter(typedVal);
                    return;
                }

                if (rawValue is JToken token)
                {
                    T converted = token.ToObject<T>();
                    Setter(converted);
                    return;
                }

                T val = (T)Convert.ChangeType(rawValue, typeof(T));
                Setter(val);
            }
            catch (Exception ex)
            {
                AutoSaveLogger.Error($"[SaveRegistry] Failed to deserialize entry '{Key}': {ex.Message}");
                Setter(DefaultValue);
            }
        }

        public void ResetToDefault() => Setter(DefaultValue);
    }

    public static class SaveRegistry
    {
        private static readonly Dictionary<string, ISaveEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

        public static IReadOnlyCollection<ISaveEntry> Entries => _entries.Values;

        /// <summary>
        /// Registers a new save entry. Can be called anywhere (e.g. extensions, plugins, managers).
        /// </summary>
        public static SaveEntry<T> Register<T>(string key, Func<T> getter, Action<T> setter, T defaultValue = default)
        {
            var entry = new SaveEntry<T>(key, getter, setter, defaultValue);
            _entries[key] = entry;
            return entry;
        }

        public static bool Unregister(string key) => _entries.Remove(key);

        public static bool TryGetEntry(string key, out ISaveEntry entry) => _entries.TryGetValue(key, out entry);
    }

    #endregion

    #region Data Transfer Objects

    public class MagnetarSaveData
    {
        // Core structural dictionaries
        public List<int> SelectedHudElements = new();
        public Dictionary<string, SimpleRect> HudPositions = new();
        public Dictionary<string, SimpleRect> CategoryPositions = new();
        public Dictionary<string, ModuleSaveData> Modules = new();

        // Extensible storage for registered EntryData
        public Dictionary<string, object> Entries = new(StringComparer.OrdinalIgnoreCase);
    }

    public class ModuleSaveData
    {
        public bool Active;
        public bool HoldMode;
        public List<KeyCode> KeyBinds = new();
        public Dictionary<string, object> Settings = new();
    }

    public class SimpleRect
    {
        public float x, y, w, h;
        public static implicit operator Rect(SimpleRect s) => new(s.x, s.y, s.w, s.h);
        public static implicit operator SimpleRect(Rect r) => new() { x = r.x, y = r.y, w = r.width, h = r.height };
    }

    public class MultiSelectSaveData
    {
        public string Mode { get; set; } = "Selected";
        public List<object> Values { get; set; } = new();
    }

    #endregion

    #region Setting Serialization & Restoration

    public static object SerializeSettingValue(Setting setting)
    {
        if (setting == null) return null;

        if (setting is CategorySetting cat) return cat.IsExpanded;
        if (setting is BaseMultiSelectSetting ms) return ms.ExportSaveData();
        if (setting is BindSetting bind) return bind.BindKeys;
        if (setting is BaseSelectSetting bsel) return bsel.ExportSaveData();
        if (setting is StringSetting str) return str.Value;
        if (setting is ColorSetting col) return col.HexValue;
        if (setting is ListStringSetting list) return new List<string>(list.Values);
        if (setting is BoolSetting b) return b.Value;
        if (setting is FloatSetting f) return f.Value;
        if (setting is IntSetting i) return i.Value;
        if (setting is Vector2Setting v2) return new float[] { v2.Value.x, v2.Value.y };
        if (setting is Vector3Setting v3) return new float[] { v3.Value.x, v3.Value.y, v3.Value.z };
        if (setting is WorldPointSetting wp) return SerializeWorldShape(wp, new float[] { wp.Value.x, wp.Value.y });
        if (setting is WorldLineSetting wl) return SerializeWorldShape(wl, new float[] { wl.Value.Start.x, wl.Value.Start.y, wl.Value.End.x, wl.Value.End.y });
        if (setting is WorldBoxSetting wb) return SerializeWorldShape(wb, new float[] { wb.Value.Center.x, wb.Value.Center.y, wb.Value.Size.x, wb.Value.Size.y });
        if (setting is WorldPointListSetting wpl)
        {
            var pts = new List<float[]>(wpl.Value?.Count ?? 0);
            if (wpl.Value != null)
            {
                foreach (var p in wpl.Value) pts.Add(new float[] { p.x, p.y });
            }
            return SerializeWorldShape(wpl, pts);
        }
        if (setting is StyleSetting style)
        {
            var dict = new Dictionary<string, object>();
            dict["IsExpanded"] = style.IsExpanded;
            foreach (var child in style.ChildSettings)
            {
                if (child == null || string.IsNullOrEmpty(child.Name)) continue;
                object childVal = SerializeSettingValue(child);
                if (childVal != null)
                {
                    dict[child.SaveKey] = childVal;
                }
            }
            return dict;
        }
        if (setting is SectionSetting sec)
        {
            return SerializeSectionList(sec);
        }

        return null;
    }

    private static Dictionary<string, object> SerializeWorldShape(ScreenSpaceSetting setting, object valuePayload)
    {
        var dict = new Dictionary<string, object>
        {
            ["ShowPreview"] = setting.ShowPreview,
            ["Value"] = valuePayload
        };
        if (setting.CustomBorderColor.HasValue)
        {
            dict["Color"] = ColorSetting.ColorToHex(setting.CustomBorderColor.Value, true);
        }
        return dict;
    }

    private static string UnwrapWorldShape(ScreenSpaceSetting setting, object rawValue)
    {
        string jsonStr = JsonConvert.SerializeObject(rawValue);
        try
        {
            var dict = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonStr);
            if (dict != null)
            {
                if (dict.TryGetValue("ShowPreview", out object showVal))
                {
                    setting.ShowPreview = Convert.ToBoolean(showVal);
                }
                if (dict.TryGetValue("Color", out object colorVal) && colorVal != null &&
                    ColorSetting.TryParseColor(colorVal.ToString(), out Color parsedColor))
                {
                    setting.SetCustomColor(parsedColor);
                }
                if (dict.TryGetValue("Value", out object valObj))
                {
                    return JsonConvert.SerializeObject(valObj);
                }
            }
        }
        catch
        {
        }
        return jsonStr;
    }

    private static List<Dictionary<string, object>> SerializeSectionList(SectionSetting sec)
    {
        var secList = new List<Dictionary<string, object>>();
        foreach (var section in sec.Sections)
        {
            var sDict = new Dictionary<string, object>();
            var seenSectionKeys = new HashSet<string>();
            if (sec is SectionToggleSetting)
            {
                sDict["Enabled"] = section.IsEnabled;
                seenSectionKeys.Add("Enabled");
            }
            foreach (var child in section.ChildSettings)
            {
                if (child == null || string.IsNullOrEmpty(child.Name)) continue;
                string childKey = child.SaveKey;
                if (seenSectionKeys.Contains(childKey))
                {
                    int counter = 2;
                    string uniqueKey = $"{childKey} {counter}";
                    while (seenSectionKeys.Contains(uniqueKey))
                    {
                        counter++;
                        uniqueKey = $"{childKey} {counter}";
                    }
                    childKey = uniqueKey;
                }
                seenSectionKeys.Add(childKey);

                object childVal = SerializeSettingValue(child);
                if (childVal != null)
                {
                    sDict[childKey] = childVal;
                }
            }
            secList.Add(sDict);
        }
        return secList;
    }

    public static void RestoreSettingValue(Setting setting, object rawValue)
    {
        try
        {
            if (setting is CategorySetting cat) cat.IsExpanded = Convert.ToBoolean(rawValue);
            else if (setting is BaseMultiSelectSetting ms) ms.ImportSaveData(rawValue);
            else if (setting is BindSetting bind)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                bind.BindKeys = JsonConvert.DeserializeObject<List<KeyCode>>(jsonStr) ?? new List<KeyCode>();
            }
            else if (setting is BaseSelectSetting bsel) bsel.ImportSaveData(rawValue);
            else if (setting is StringSetting str) str.Value = rawValue?.ToString() ?? "";
            else if (setting is ColorSetting col) col.HexValue = rawValue?.ToString() ?? "";
            else if (setting is ListStringSetting list)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                list.Values = JsonConvert.DeserializeObject<List<string>>(jsonStr) ?? new List<string>();
            }
            else if (setting is BoolSetting b) b.Value = Convert.ToBoolean(rawValue);
            else if (setting is FloatSetting f) f.Value = Convert.ToSingle(rawValue);
            else if (setting is IntSetting i) i.Value = Convert.ToInt32(rawValue);
            else if (setting is Vector2Setting v2)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                float[] arr = JsonConvert.DeserializeObject<float[]>(jsonStr);
                if (arr != null && arr.Length >= 2) v2.Value = new Vector2(arr[0], arr[1]);
            }
            else if (setting is Vector3Setting v3)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                float[] arr = JsonConvert.DeserializeObject<float[]>(jsonStr);
                if (arr != null && arr.Length >= 3) v3.Value = new Vector3(arr[0], arr[1], arr[2]);
            }
            else if (setting is WorldPointSetting wp)
            {
                string valJson = UnwrapWorldShape(wp, rawValue);
                float[] arr = JsonConvert.DeserializeObject<float[]>(valJson);
                if (arr != null && arr.Length >= 2) wp.Value = new Vector2(arr[0], arr[1]);
            }
            else if (setting is WorldLineSetting wl)
            {
                string valJson = UnwrapWorldShape(wl, rawValue);
                float[] arr = JsonConvert.DeserializeObject<float[]>(valJson);
                if (arr != null && arr.Length >= 4) wl.Value = new WorldLine(new Vector2(arr[0], arr[1]), new Vector2(arr[2], arr[3]));
            }
            else if (setting is WorldBoxSetting wb)
            {
                string valJson = UnwrapWorldShape(wb, rawValue);
                float[] arr = JsonConvert.DeserializeObject<float[]>(valJson);
                if (arr != null && arr.Length >= 4) wb.Value = new WorldBox(new Vector2(arr[0], arr[1]), new Vector2(arr[2], arr[3]));
            }
            else if (setting is WorldPointListSetting wpl)
            {
                string valJson = UnwrapWorldShape(wpl, rawValue);
                var rawPts = JsonConvert.DeserializeObject<List<float[]>>(valJson);
                if (rawPts != null)
                {
                    var pts = new List<Vector2>(rawPts.Count);
                    foreach (var arr in rawPts)
                    {
                        if (arr != null && arr.Length >= 2) pts.Add(new Vector2(arr[0], arr[1]));
                    }
                    if (pts.Count > 0) wpl.Value = pts;
                }
            }
            else if (setting is StyleSetting style)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                var dict = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonStr);
                if (dict != null)
                {
                    if (dict.TryGetValue("IsExpanded", out object expVal))
                    {
                        style.IsExpanded = Convert.ToBoolean(expVal);
                    }
                    foreach (var child in style.ChildSettings)
                    {
                        if (child == null || string.IsNullOrEmpty(child.Name)) continue;
                        if (dict.TryGetValue(child.SaveKey, out object cVal) ||
                            dict.TryGetValue(child.Name, out cVal))
                        {
                            RestoreSettingValue(child, cVal);
                        }
                    }
                    style.MarkDirty();
                }
            }
            else if (setting is SectionToggleSetting secToggle)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                try
                {
                    var wrapper = JsonConvert.DeserializeObject<Dictionary<string, object>>(jsonStr);
                    if (wrapper != null && wrapper.TryGetValue("Sections", out object secsVal))
                    {
                        var secData = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(JsonConvert.SerializeObject(secsVal));
                        RestoreSectionList(secToggle, secData);
                        return;
                    }
                }
                catch
                {
                }

                var listData = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(jsonStr);
                RestoreSectionList(secToggle, listData);
            }
            else if (setting is SectionSetting sec)
            {
                string jsonStr = JsonConvert.SerializeObject(rawValue);
                var secData = JsonConvert.DeserializeObject<List<Dictionary<string, object>>>(jsonStr);
                RestoreSectionList(sec, secData);
            }
        }
        catch (Exception ex)
        {
            AutoSaveLogger.Error($"Error restoring setting '{setting.Name}': {ex.Message}");
        }
    }

    private static void RestoreSectionList(SectionSetting sec, List<Dictionary<string, object>> secData)
    {
        if (secData == null || sec.TemplateFactory == null) return;

        sec.Sections.Clear();
        for (int s = 0; s < secData.Count; s++)
        {
            var childList = sec.TemplateFactory(s);
            if (sec.HasDefaultSnapshots)
            {
                sec.ApplyDefaultValues(s, childList);
            }
            foreach (var child in childList)
            {
                if (child == null || string.IsNullOrEmpty(child.Name)) continue;
                string loadKey = child.SaveKey;
                object childVal = null;
                bool found = false;

                if (secData[s].TryGetValue(loadKey, out childVal))
                {
                    found = true;
                }
                else if (!string.IsNullOrEmpty(child.CustomSaveKey) && secData[s].TryGetValue(child.CustomSaveKey, out childVal))
                {
                    found = true;
                }
                else if (child.FallbackSaveKeys != null && child.FallbackSaveKeys.Count > 0)
                {
                    foreach (var fallback in child.FallbackSaveKeys)
                    {
                        if (!string.IsNullOrEmpty(fallback) && secData[s].TryGetValue(fallback, out childVal))
                        {
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    if (child is CategorySetting && secData[s].TryGetValue(child.Name + "_Category", out childVal))
                    {
                        found = true;
                    }
                    else if (secData[s].TryGetValue(child.Name, out childVal))
                    {
                        found = true;
                    }
                }

                if (found)
                {
                    RestoreSettingValue(child, childVal);
                }
            }
            string title = sec.GetDefaultTitle(s)
                ?? (sec.TitleFormatter != null ? sec.TitleFormatter(s) : $"Section #{s + 1}");
            var instance = new SectionInstance(title, childList);
            if (sec is SectionToggleSetting secToggle)
            {
                instance.IsEnabled = secData[s].TryGetValue("Enabled", out object enabledVal)
                    ? Convert.ToBoolean(enabledVal)
                    : secToggle.DefaultEnabled;
            }
            sec.Sections.Add(instance);
        }
        sec.RefreshTitles();
        sec.OnSectionsChanged?.Invoke();
    }

    #endregion

#pragma warning restore CS1591 // Missing XML comment for publicly visible type or member
}
