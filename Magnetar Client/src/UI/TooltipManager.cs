using Il2CppInterop.Runtime;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using System;
using UnityEngine;

namespace Magnetar_Client.UI;

/// <summary>
/// Manages deferred top-layer rendering and hover delay tracking for setting tooltips.
/// </summary>
public static class TooltipManager
{
    /// <summary>
    /// Delay in seconds the cursor must remain over a setting label before its tooltip appears.
    /// </summary>
    public const float HoverDelaySeconds = 0.75f;

    private const int TooltipWindowId = 9999;

    private static readonly GUI.WindowFunction _cachedWindowDelegate =
        DelegateSupport.ConvertDelegate<GUI.WindowFunction>(new Action<int>(DrawTooltipWindow));

    private static bool _frameHasHit;
    private static object _pendingTarget;
    private static string _pendingText;
    private static Vector2 _pendingScreenPos;

    private static object _activeTarget;
    private static string _activeText;
    private static Vector2 _activeScreenPos;
    private static float _hoverStartTime = -1f;

    private static float _currentBorderThickness = 1f;
    private static Vector2 _currentBoxSize;

    /// <summary>
    /// Records a hovered tooltip target during the current Repaint pass.
    /// </summary>
    public static void RegisterHover(object target, string tooltipText)
    {
        Event e = Event.current;
        if (e == null || e.type != EventType.Repaint) return;
        if (target == null || string.IsNullOrEmpty(tooltipText)) return;

        _frameHasHit = true;
        _pendingTarget = target;
        _pendingText = tooltipText;
        _pendingScreenPos = GUIUtility.GUIToScreenPoint(e.mousePosition);
    }

    /// <summary>
    /// Evaluates hover state from the previous Repaint pass and queues the top-most tooltip <c>GUI.Window</c>
    /// when the hover delay has elapsed. Must be called inside the root GUI matrix in <c>OnGUI</c>.
    /// </summary>
    public static void Render()
    {
        Event e = Event.current;
        if (e == null) return;

        if (e.type == EventType.Repaint)
        {
            if (!_frameHasHit || _pendingTarget == null || string.IsNullOrEmpty(_pendingText))
            {
                _activeTarget = null;
                _activeText = null;
                _hoverStartTime = -1f;
            }
            else
            {
                if (!ReferenceEquals(_activeTarget, _pendingTarget))
                {
                    _activeTarget = _pendingTarget;
                    _hoverStartTime = Time.realtimeSinceStartup;
                }

                _activeText = _pendingText;
                _activeScreenPos = _pendingScreenPos;
            }

            // Reset for the upcoming GUI.Window Repaint pass in this frame.
            _frameHasHit = false;
            _pendingTarget = null;
            _pendingText = null;
        }

        if (_activeTarget == null || string.IsNullOrEmpty(_activeText) || _hoverStartTime < 0f)
            return;

        if (Time.realtimeSinceStartup - _hoverStartTime < HoverDelaySeconds)
            return;

        if (ThemeManager.TooltipStyle == null || ThemeManager.TooltipBorderStyle == null)
            return;

        Vector2 guiPos = GUIUtility.ScreenToGUIPoint(_activeScreenPos);

        float maxWidth = GUIManager.S(280f);
        float margin = GUIManager.S(6f);
        float borderThickness = Mathf.Max(1f, Mathf.Round(GUIManager.S(1f)));

        GUIContent content = new(_activeText);
        Vector2 calcSize = ThemeManager.TooltipStyle.CalcSize(content);
        float boxW = Mathf.Min(calcSize.x, maxWidth);
        float boxH = ThemeManager.TooltipStyle.CalcHeight(content, boxW);

        float x = guiPos.x + GUIManager.S(14f);
        float y = guiPos.y + GUIManager.S(16f);

        if (x + boxW + margin > ClientConfig.NativeWidth)
        {
            x = guiPos.x - boxW - GUIManager.S(8f);
        }
        x = Mathf.Clamp(x, margin, Mathf.Max(margin, ClientConfig.NativeWidth - boxW - margin));

        if (y + boxH + margin > ClientConfig.NativeHeight)
        {
            y = guiPos.y - boxH - GUIManager.S(8f);
        }
        y = Mathf.Clamp(y, margin, Mathf.Max(margin, ClientConfig.NativeHeight - boxH - margin));

        _currentBorderThickness = borderThickness;
        _currentBoxSize = new Vector2(boxW, boxH);

        Rect windowRect = new(
            x - borderThickness,
            y - borderThickness,
            boxW + borderThickness * 2f,
            boxH + borderThickness * 2f
        );

        GUI.Window(TooltipWindowId, windowRect, _cachedWindowDelegate, GUIContent.none, GUIStyle.none);
        GUI.BringWindowToFront(TooltipWindowId);
    }

    private static void DrawTooltipWindow(int id)
    {
        Event e = Event.current;
        if (e == null || e.type != EventType.Repaint) return;
        if (!_frameHasHit || string.IsNullOrEmpty(_activeText)) return;
        if (ThemeManager.TooltipStyle == null || ThemeManager.TooltipBorderStyle == null) return;

        float b = _currentBorderThickness;
        float w = _currentBoxSize.x;
        float h = _currentBoxSize.y;

        Color prevColor = GUI.color;
        Color prevContentColor = GUI.contentColor;
        GUI.color = Color.white;
        GUI.contentColor = Color.white;

        GUI.Box(new Rect(0f, 0f, w + b * 2f, h + b * 2f), GUIContent.none, ThemeManager.TooltipBorderStyle);
        GUI.Box(new Rect(b, b, w, h), _activeText, ThemeManager.TooltipStyle);

        GUI.contentColor = prevContentColor;
        GUI.color = prevColor;
    }
}
