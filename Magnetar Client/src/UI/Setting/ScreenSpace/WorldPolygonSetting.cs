using System;
using System.Collections.Generic;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Setting representing a closed 2D world-space polygon (<see cref="List{Vector2}"/>), similar to <see cref="PolygonCollider2D"/>.
/// </summary>
public class WorldPolygonSetting : WorldPointListSetting
{
    protected override bool IsClosed => true;
    protected override int MinPoints => 3;

    public WorldPolygonSetting(string name, List<Vector2> defaultPoints = null, Action<List<Vector2>> onValueChanged = null)
        : base(name, EnsureDefault(defaultPoints), onValueChanged)
    {
    }

    private static List<Vector2> EnsureDefault(List<Vector2> pts) =>
        pts != null && pts.Count >= 3
            ? pts
            : new List<Vector2>
            {
                new(-1f, -1f),
                new(0f, 1f),
                new(1f, -1f)
            };

    public Vector2 Centroid => GetCentroid(Value);

    public Rect Bounds
    {
        get
        {
            var pts = Value;
            if (pts == null || pts.Count == 0) return default;
            float minX = pts[0].x, maxX = pts[0].x, minY = pts[0].y, maxY = pts[0].y;
            for (int i = 1; i < pts.Count; i++)
            {
                if (pts[i].x < minX) minX = pts[i].x;
                if (pts[i].x > maxX) maxX = pts[i].x;
                if (pts[i].y < minY) minY = pts[i].y;
                if (pts[i].y > maxY) maxY = pts[i].y;
            }
            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }
    }

    /// <summary>
    /// Tests whether <paramref name="point"/> lies inside the closed polygon using ray-casting.
    /// </summary>
    public bool Contains(Vector2 point) => ContainsPoint(point, Value);

    protected override bool HitTestBody(Vector2 mouseWorld, List<Vector2> pts) => ContainsPoint(mouseWorld, pts);

    protected override void DrawShape(Camera cam, bool isEditing)
    {
        List<Vector2> pts = Value;
        if (pts != null && pts.Count >= 3)
        {
            List<Vector2> screenPts = new(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                screenPts.Add(ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[i]));
            }
            ScreenSpaceDrawing.DrawPolygonFill(screenPts, GetOverlayBgColor(IsBodyActive(isEditing)));
        }

        base.DrawShape(cam, isEditing);
    }

    private static bool ContainsPoint(Vector2 point, List<Vector2> pts)
    {
        if (pts == null || pts.Count < 3) return false;
        bool inside = false;
        for (int i = 0, j = pts.Count - 1; i < pts.Count; j = i++)
        {
            if ((pts[i].y > point.y) != (pts[j].y > point.y) &&
                point.x < (pts[j].x - pts[i].x) * (point.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
            {
                inside = !inside;
            }
        }
        return inside;
    }

    public override string GetDisplayText()
    {
        int count = Value?.Count ?? 0;
        Vector2 c = Centroid;
        return $"{count} {Translate("pts")} ({c.x:0.#}, {c.y:0.#})";
    }
}
