using Magnetar_Client.Api;
using Magnetar_Client.UI.Themes;
using System;
using System.Collections.Generic;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Lawn object picking coordinator that plugs into <see cref="ScreenSpaceOverlayManager"/>
/// for <see cref="GameObjectSettingBase"/> instances.
/// </summary>
public static class GameObjectPickerManager
{
    private static bool _initialized;
    private static float _pickStartTime;
    private static readonly List<WeakReference<GameObjectSettingBase>> _registeredSettings = new();

    /// <summary>
    /// Gets the frame index when picking mode completed or cancelled, used to suppress click bleed-through.
    /// </summary>
    public static int PickEndFrame => ScreenSpaceOverlayManager.SessionEndFrame;

    /// <summary>
    /// Gets whether an interactive screen-space overlay session is currently in progress.
    /// </summary>
    public static bool IsPicking => ScreenSpaceOverlayManager.IsActive;

    /// <summary>
    /// Gets the setting currently being populated by the lawn picker, or null if another <see cref="ScreenSpaceSetting"/> is active.
    /// </summary>
    public static GameObjectSettingBase ActiveSetting => ScreenSpaceOverlayManager.ActiveSetting as GameObjectSettingBase;

    /// <summary>
    /// Gets the GameObject currently hovered under the mouse cursor that satisfies the target criteria.
    /// </summary>
    public static GameObject HoveredObject { get; private set; }

    public static void RegisterSetting(GameObjectSettingBase setting)
    {
        if (setting == null) return;
        lock (_registeredSettings)
        {
            for (int i = _registeredSettings.Count - 1; i >= 0; i--)
            {
                if (!_registeredSettings[i].TryGetTarget(out var target) || target == null)
                {
                    _registeredSettings.RemoveAt(i);
                }
                else if (ReferenceEquals(target, setting))
                {
                    return;
                }
            }
            _registeredSettings.Add(new WeakReference<GameObjectSettingBase>(setting));
        }
    }

    public static void RescueEventSystem() => ScreenSpaceOverlayManager.RescueEventSystem();

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        ScreenSpaceOverlayManager.Init();
        GameData.Actions.OnBoardDestroyed += ClearAllRegisteredSelections;
        GameData.Actions.OnBoardDied += ClearAllRegisteredSelections;
    }

    public static void StartPicking(GameObjectSettingBase setting)
    {
        if (setting == null) return;
        Init();
        ScreenSpaceOverlayManager.StartSession(setting);
    }

    public static void FinishPicking() => ScreenSpaceOverlayManager.ConfirmSession();

    public static void CancelPicking() => ScreenSpaceOverlayManager.CancelSession();

    internal static void OnPickerSessionStart()
    {
        HoveredObject = null;
        _pickStartTime = Time.unscaledTime;
    }

    internal static void OnPickerSessionEnd()
    {
        HoveredObject = null;
    }

    private static void ClearAllRegisteredSelections()
    {
        lock (_registeredSettings)
        {
            for (int i = _registeredSettings.Count - 1; i >= 0; i--)
            {
                if (_registeredSettings[i].TryGetTarget(out var setting) && setting != null)
                {
                    setting.ClearSelection();
                }
                else
                {
                    _registeredSettings.RemoveAt(i);
                }
            }
        }
    }

    internal static void OnPickerSessionUpdate(GameObjectSettingBase setting)
    {
        if (setting == null) return;

        if (Input.GetMouseButtonDown(1))
        {
            CancelPicking();
            return;
        }

        if (Time.unscaledTime - _pickStartTime < 0.15f)
        {
            return;
        }

        Vector2 worldPos = Camera.main != null
            ? (Vector2)Camera.main.ScreenToWorldPoint(Input.mousePosition)
            : (Mouse.Instance != null ? Mouse.Instance.MousePosition : Vector2.zero);

        GameObject match = null;

        // 1. Direct query of plants under mouse via PvZ Fusion's Mouse.GetPlantsOnMouse
        if (Mouse.Instance != null && setting.TargetType != null &&
            (typeof(Plant).IsAssignableFrom(setting.TargetType) || setting.TargetType.Name.Contains("Plant") || setting.TargetType.Name.Contains("Pumpiner")))
        {
            try
            {
                var plants = Mouse.Instance.GetPlantsOnMouse();
                if (plants != null && plants.Count > 0)
                {
                    for (int pIdx = 0; pIdx < plants.Count; pIdx++)
                    {
                        var p = plants[pIdx];
                        if (p != null && p.gameObject != null && setting.IsMatch(p.gameObject))
                        {
                            match = p.gameObject;
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        // 2. Physics2D OverlapPoint
        if (match == null)
        {
            var cols = Physics2D.OverlapPointAll(worldPos);
            if (cols != null && cols.Length > 0)
            {
                for (int i = 0; i < cols.Length; i++)
                {
                    var c = cols[i];
                    if (c == null) continue;
                    var go = c.gameObject;
                    if (go != null && setting.IsMatch(go))
                    {
                        match = go;
                        break;
                    }
                }
            }
        }

        // 3. Physics2D RaycastAll
        if (match == null)
        {
            var hits = Physics2D.RaycastAll(worldPos, Vector2.zero);
            if (hits != null && hits.Length > 0)
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    var col = hits[i].collider;
                    if (col == null) continue;
                    var go = col.gameObject;
                    if (go != null && setting.IsMatch(go))
                    {
                        match = go;
                        break;
                    }
                }
            }
        }

        // 4. Physics2D OverlapCircle (forgiving 0.4f radius for sprite edges/stems)
        if (match == null)
        {
            var circleHits = Physics2D.OverlapCircleAll(worldPos, 0.4f);
            if (circleHits != null && circleHits.Length > 0)
            {
                for (int i = 0; i < circleHits.Length; i++)
                {
                    var c = circleHits[i];
                    if (c == null) continue;
                    var go = c.gameObject;
                    if (go != null && setting.IsMatch(go))
                    {
                        match = go;
                        break;
                    }
                }
            }
        }

        // 5. Grid tile lookup via Lawnf.Get1x1Plants when targeting plants
        if (match == null && Mouse.Instance != null && setting.TargetType != null &&
            (typeof(Plant).IsAssignableFrom(setting.TargetType) || setting.TargetType.Name.Contains("Plant") || setting.TargetType.Name.Contains("Pumpiner")))
        {
            try
            {
                int col = Mouse.Instance.theMouseColumn;
                int row = Mouse.Instance.theMouseRow;
                var gridPlants = Lawnf.Get1x1Plants(col, row);
                if (gridPlants != null)
                {
                    foreach (var p in gridPlants)
                    {
                        if (p != null && p.gameObject != null && setting.IsMatch(p.gameObject))
                        {
                            match = p.gameObject;
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        HoveredObject = match;

        if (Input.GetMouseButtonDown(0) && HoveredObject != null)
        {
            setting.SetSelectedRaw(HoveredObject);
            FinishPicking();
        }
    }

    internal static void OnPickerDrawOverlay(GameObjectSettingBase setting)
    {
        if (setting == null || HoveredObject == null) return;
        DrawObjectHighlight(HoveredObject, setting.GetOverlayBgColor(true), setting.GetOverlayBorderColor());
    }

    private static void DrawObjectHighlight(GameObject go, Color fillColor, Color borderColor)
    {
        Camera cam = Camera.main;
        if (cam == null || go == null) return;

        Bounds worldBounds = default;
        bool hasBounds = false;

        var col = go.GetComponent<Collider2D>() ?? go.GetComponentInChildren<Collider2D>();
        if (col != null)
        {
            worldBounds = col.bounds;
            hasBounds = true;
        }
        else
        {
            var sr = go.GetComponent<SpriteRenderer>() ?? go.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                worldBounds = sr.bounds;
                hasBounds = true;
            }
            else
            {
                var rend = go.GetComponent<Renderer>() ?? go.GetComponentInChildren<Renderer>();
                if (rend != null)
                {
                    worldBounds = rend.bounds;
                    hasBounds = true;
                }
            }
        }

        Rect screenRect;
        if (hasBounds)
        {
            Vector3 cMin = cam.WorldToScreenPoint(worldBounds.min);
            Vector3 cMax = cam.WorldToScreenPoint(worldBounds.max);

            float x1 = Mathf.Min(cMin.x, cMax.x);
            float x2 = Mathf.Max(cMin.x, cMax.x);
            float y1 = Screen.height - Mathf.Max(cMin.y, cMax.y);
            float y2 = Screen.height - Mathf.Min(cMin.y, cMax.y);

            float pad = 4f;
            screenRect = new Rect(x1 - pad, y1 - pad, Mathf.Max(20f, x2 - x1 + pad * 2f), Mathf.Max(20f, y2 - y1 + pad * 2f));
        }
        else
        {
            Vector3 screenPoint = cam.WorldToScreenPoint(go.transform.position);
            float cx = screenPoint.x;
            float cy = Screen.height - screenPoint.y;
            screenRect = new Rect(cx - 30f, cy - 30f, 60f, 60f);
        }

        ScreenSpaceDrawing.DrawRectFill(screenRect, fillColor);
        ScreenSpaceDrawing.DrawRectBorder(screenRect, borderColor, 2f);

        string label = GameObjectSettingBase.FormatObjectName(go);
        ScreenSpaceDrawing.DrawPillLabel(new Vector2(screenRect.center.x, screenRect.y), label, borderColor, 6f);
    }
}
