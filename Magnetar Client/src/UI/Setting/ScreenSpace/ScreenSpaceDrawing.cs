using System.Collections.Generic;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using UnityEngine;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Shared IL2CPP-safe IMGUI drawing and 2D screen/world geometry helpers for <see cref="ScreenSpaceSetting"/> overlays.
/// </summary>
public static class ScreenSpaceDrawing
{
    private static GUIStyle _swatchStyle;
    public static GUIStyle SwatchStyle
    {
        get
        {
            if (_swatchStyle == null || _swatchStyle.normal.background == null)
            {
                _swatchStyle = new GUIStyle();
                _swatchStyle.normal.background = ThemeData.GetTex(Color.white);
            }
            return _swatchStyle;
        }
    }

    private static GUIStyle _circleStyle;
    public static GUIStyle CircleStyle
    {
        get
        {
            if (_circleStyle == null || _circleStyle.normal.background == null)
            {
                _circleStyle = new GUIStyle();
                _circleStyle.normal.background = ThemeData.GetCircleTex(Color.white);
            }
            return _circleStyle;
        }
    }

    private static GUIStyle _floatingLabelStyle;
    public static GUIStyle FloatingLabelStyle
    {
        get
        {
            if (_floatingLabelStyle == null)
            {
                _floatingLabelStyle = new GUIStyle
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                    richText = false
                };
            }
            if (ThemeManager.TextStyle != null)
            {
                _floatingLabelStyle.font = ThemeManager.TextStyle.font;
                _floatingLabelStyle.fontSize = Mathf.Max(12, ThemeManager.TextStyle.fontSize);
            }
            _floatingLabelStyle.normal.textColor = Color.white;
            return _floatingLabelStyle;
        }
    }

    private static GUIStyle _bannerLabelStyle;
    public static GUIStyle BannerLabelStyle
    {
        get
        {
            if (_bannerLabelStyle == null)
            {
                _bannerLabelStyle = new GUIStyle
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = false,
                    clipping = TextClipping.Clip,
                    richText = false
                };
            }
            if (ThemeManager.TextStyle != null)
            {
                _bannerLabelStyle.font = ThemeManager.TextStyle.font;
                _bannerLabelStyle.fontSize = Mathf.Max(13, ThemeManager.TextStyle.fontSize + 1);
            }
            _bannerLabelStyle.normal.textColor = Color.white;
            return _bannerLabelStyle;
        }
    }

    public static void DrawRectFill(Rect r, Color c)
    {
        if (r.width <= 0f || r.height <= 0f) return;
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = c;
        SwatchStyle.Draw(r, false, false, false, false);
        GUI.color = prev;
    }

    public static void DrawRectBorder(Rect r, Color c, float thickness = 2f)
    {
        if (r.width <= 0f || r.height <= 0f || thickness <= 0f) return;
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;
        GUI.color = c;
        SwatchStyle.Draw(new Rect(r.x, r.y, r.width, thickness), false, false, false, false);
        SwatchStyle.Draw(new Rect(r.x, r.y + r.height - thickness, r.width, thickness), false, false, false, false);
        SwatchStyle.Draw(new Rect(r.x, r.y + thickness, thickness, Mathf.Max(0f, r.height - thickness * 2f)), false, false, false, false);
        SwatchStyle.Draw(new Rect(r.x + r.width - thickness, r.y + thickness, thickness, Mathf.Max(0f, r.height - thickness * 2f)), false, false, false, false);
        GUI.color = prev;
    }

    public static void DrawLine(Vector2 a, Vector2 b, Color color, float thickness = 2f)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        Vector2 delta = b - a;
        float length = delta.magnitude;
        if (length < 0.001f) return;

        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        Matrix4x4 prevMatrix = GUI.matrix;
        Color prevColor = GUI.color;

        GUIUtility.RotateAroundPivot(angle, a);
        GUI.color = color;
        SwatchStyle.Draw(new Rect(a.x, a.y - thickness * 0.5f, length, thickness), false, false, false, false);

        GUI.color = prevColor;
        GUI.matrix = prevMatrix;
    }

    public static void DrawHandle(Vector2 screenPos, float size, Color fill, Color border, float borderThickness = 2f)
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;
        Color prev = GUI.color;

        float outerHalf = size * 0.5f;
        GUI.color = border;
        CircleStyle.Draw(new Rect(screenPos.x - outerHalf, screenPos.y - outerHalf, size, size), false, false, false, false);

        float innerSize = Mathf.Max(2f, size - borderThickness * 2f);
        float innerHalf = innerSize * 0.5f;
        Color opaqueFill = new(fill.r, fill.g, fill.b, Mathf.Max(fill.a, 0.85f));
        GUI.color = opaqueFill;
        CircleStyle.Draw(new Rect(screenPos.x - innerHalf, screenPos.y - innerHalf, innerSize, innerSize), false, false, false, false);

        GUI.color = prev;
    }

    /// <summary>
    /// Renders a filled polygon (including concave and self-intersecting polygons) in IMGUI screen space
    /// using even-odd scanline spans and IL2CPP-safe <c>GUI.Box</c>.
    /// </summary>
    public static void DrawPolygonFill(List<Vector2> screenPoints, Color fillColor)
    {
        if (screenPoints == null || screenPoints.Count < 3 || fillColor.a <= 0.001f) return;
        if (Event.current == null || Event.current.type != EventType.Repaint) return;

        float minY = screenPoints[0].y;
        float maxY = screenPoints[0].y;
        for (int i = 1; i < screenPoints.Count; i++)
        {
            if (screenPoints[i].y < minY) minY = screenPoints[i].y;
            if (screenPoints[i].y > maxY) maxY = screenPoints[i].y;
        }

        const float step = 2f;
        float startY = Mathf.Max(0f, Mathf.Floor(minY));
        float endY = Mathf.Min(Screen.height, Mathf.Ceil(maxY));
        if (endY <= startY) return;

        List<float> intersections = new(screenPoints.Count);
        Color prev = GUI.color;
        GUI.color = fillColor;
        try
        {
            for (float y = startY; y < endY; y += step)
            {
                float sampleY = y + step * 0.5f;
                intersections.Clear();

                for (int i = 0, j = screenPoints.Count - 1; i < screenPoints.Count; j = i++)
                {
                    Vector2 a = screenPoints[j];
                    Vector2 b = screenPoints[i];
                    if ((a.y > sampleY) != (b.y > sampleY))
                    {
                        float x = a.x + (sampleY - a.y) * (b.x - a.x) / (b.y - a.y);
                        intersections.Add(x);
                    }
                }

                if (intersections.Count < 2) continue;
                intersections.Sort();

                float rowH = Mathf.Min(step, endY - y);
                for (int k = 0; k + 1 < intersections.Count; k += 2)
                {
                    float x0 = intersections[k];
                    float x1 = intersections[k + 1];
                    float spanW = x1 - x0;
                    if (spanW > 0.25f)
                    {
                        SwatchStyle.Draw(new Rect(x0, y, spanW, rowH), false, false, false, false);
                    }
                }
            }
        }
        finally
        {
            GUI.color = prev;
        }
    }

    public static void DrawPlusHandle(Vector2 screenPos, float size, Color fill, Color border)
    {
        float half = size * 0.5f;
        Rect r = new(screenPos.x - half, screenPos.y - half, size, size);
        DrawRectFill(r, fill);
        DrawRectBorder(r, border, 1f);

        float arm = size * 0.3f;
        DrawLine(new Vector2(screenPos.x - arm, screenPos.y), new Vector2(screenPos.x + arm, screenPos.y), border, 1.5f);
        DrawLine(new Vector2(screenPos.x, screenPos.y - arm), new Vector2(screenPos.x, screenPos.y + arm), border, 1.5f);
    }

    public static void DrawPillLabel(Vector2 anchorScreenPos, string text, Color borderColor, float topOffset = 14f)
    {
        if (string.IsNullOrEmpty(text)) return;

        float pillW = FloatingLabelStyle.CalcSize(new GUIContent(text)).x + 20f;
        float pillH = GUIManager.S(24f);
        float pillX = Mathf.Clamp(anchorScreenPos.x - pillW * 0.5f, 8f, Mathf.Max(8f, Screen.width - pillW - 8f));
        float pillY = anchorScreenPos.y - pillH - topOffset;
        if (pillY < GUIManager.S(68f))
        {
            pillY = anchorScreenPos.y + topOffset;
        }

        Rect pillRect = new(pillX, pillY, pillW, pillH);
        DrawRectFill(pillRect, new Color(0.1f, 0.1f, 0.14f, 0.92f));
        DrawRectBorder(pillRect, borderColor, 1.5f);
        GUI.Label(pillRect, text, FloatingLabelStyle);
    }

    /// <summary>
    /// Converts a 2D world position to IMGUI screen coordinates (top-left origin).
    /// </summary>
    public static Vector2 WorldToScreenGUI(Camera cam, Vector2 worldPos)
    {
        if (cam == null) return Vector2.zero;
        Vector3 sp = cam.WorldToScreenPoint(new Vector3(worldPos.x, worldPos.y, 0f));
        return new Vector2(sp.x, Screen.height - sp.y);
    }

    /// <summary>
    /// Converts IMGUI screen coordinates (top-left origin) to 2D world coordinates on the Z=0 plane.
    /// </summary>
    public static Vector2 ScreenGUIToWorld(Camera cam, Vector2 guiPos)
    {
        if (cam == null) return Vector2.zero;
        float depth = Mathf.Abs(cam.transform.position.z);
        Vector3 sp = new(guiPos.x, Screen.height - guiPos.y, depth);
        Vector3 wp = cam.ScreenToWorldPoint(sp);
        return new Vector2(wp.x, wp.y);
    }

    /// <summary>
    /// Gets the current mouse position in IMGUI screen coordinates (top-left origin).
    /// </summary>
    public static Vector2 GetMouseScreenGUI()
    {
        Vector3 mp = Input.mousePosition;
        return new Vector2(mp.x, Screen.height - mp.y);
    }

    /// <summary>
    /// Computes the shortest distance from point <paramref name="p"/> to segment [<paramref name="a"/>, <paramref name="b"/>].
    /// </summary>
    public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b, out Vector2 closest)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-6f)
        {
            closest = a;
            return Vector2.Distance(p, a);
        }

        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        closest = a + ab * t;
        return Vector2.Distance(p, closest);
    }
}
