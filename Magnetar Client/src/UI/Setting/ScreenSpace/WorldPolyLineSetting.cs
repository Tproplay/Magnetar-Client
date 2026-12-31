using System;
using System.Collections.Generic;
using Magnetar_Client.Core;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Shared Unity Collider2D-style vertex/edge/body editor base for <see cref="WorldPolyLineSetting"/> and <see cref="WorldPolygonSetting"/>.
/// </summary>
public abstract class WorldPointListSetting : WorldShapeSetting<List<Vector2>>
{
    private enum DragMode { None, Vertex, Body }

    private DragMode _dragMode;
    private int _dragIndex = -1;
    private int _hoverVertex = -1;
    private int _hoverEdge = -1;
    private Vector2 _hoverEdgeClosestScreen;
    private bool _hoverBody;
    private Vector2 _dragStartWorld;
    private List<Vector2> _dragStartPoints;

    protected abstract bool IsClosed { get; }
    protected abstract int MinPoints { get; }

    public override bool SupportsRemoveVertex => true;

    protected WorldPointListSetting(string name, List<Vector2> defaultPoints, Action<List<Vector2>> onValueChanged)
    {
        Name = name;
        DefaultValue = CloneValue(defaultPoints);
        SetValueSilent(CloneValue(defaultPoints));
        OnValueChanged = onValueChanged;
    }

    protected override List<Vector2> CloneValue(List<Vector2> source) =>
        source != null ? new List<Vector2>(source) : new List<Vector2>();

    protected override bool ValuesEqual(List<Vector2> a, List<Vector2> b)
    {
        int countA = a?.Count ?? 0;
        int countB = b?.Count ?? 0;
        if (countA != countB) return false;
        for (int i = 0; i < countA; i++)
        {
            if ((a[i] - b[i]).sqrMagnitude >= 1e-6f) return false;
        }
        return true;
    }

    protected override string GetControlsHint() =>
        $"{Translate("Drag Vertex/Center | Click Edge: +Vertex | Right-Click Vertex: -Vertex")}  |  {Translate("Enter / Done: Confirm")}";

    public override void OnSessionStart()
    {
        base.OnSessionStart();
        _dragMode = DragMode.None;
        _dragIndex = -1;
        _hoverVertex = -1;
        _hoverEdge = -1;
        _hoverBody = false;
    }

    protected virtual bool HitTestBody(Vector2 mouseWorld, List<Vector2> pts) => false;

    protected Vector2 GetCentroid(List<Vector2> pts)
    {
        if (pts == null || pts.Count == 0) return Vector2.zero;
        Vector2 sum = Vector2.zero;
        for (int i = 0; i < pts.Count; i++) sum += pts[i];
        return sum / pts.Count;
    }

    protected override void UpdateShapeInput(Camera cam, Vector2 mouseScreen, Vector2 mouseWorld)
    {
        List<Vector2> pts = Value;
        if (pts == null)
        {
            pts = new List<Vector2>();
            SetValueSilent(pts);
        }

        if (_dragMode == DragMode.None)
        {
            _hoverVertex = -1;
            _hoverEdge = -1;
            _hoverBody = false;

            // 1. Vertex hit-test
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 vs = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[i]);
                if (Vector2.Distance(mouseScreen, vs) <= HandleHitRadiusPx)
                {
                    _hoverVertex = i;
                    break;
                }
            }

            // 2. Center handle hit-test
            if (_hoverVertex == -1 && pts.Count > 0)
            {
                Vector2 cs = ScreenSpaceDrawing.WorldToScreenGUI(cam, GetCentroid(pts));
                if (Vector2.Distance(mouseScreen, cs) <= HandleHitRadiusPx)
                {
                    _hoverBody = true;
                }
            }

            // 3. Edge hit-test
            if (_hoverVertex == -1 && !_hoverBody && pts.Count >= 2)
            {
                int edgeCount = IsClosed ? pts.Count : pts.Count - 1;
                float bestDist = EdgeHitDistancePx;
                for (int i = 0; i < edgeCount; i++)
                {
                    Vector2 a = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[i]);
                    Vector2 b = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[(i + 1) % pts.Count]);
                    float d = ScreenSpaceDrawing.DistanceToSegment(mouseScreen, a, b, out Vector2 closest);
                    if (d <= bestDist)
                    {
                        bestDist = d;
                        _hoverEdge = i;
                        _hoverEdgeClosestScreen = closest;
                    }
                }
            }

            // 4. Interior hit-test (for closed polygons)
            if (_hoverVertex == -1 && _hoverEdge == -1 && !_hoverBody)
            {
                _hoverBody = HitTestBody(mouseWorld, pts);
            }

            // Right-Click: delete vertex if hovering one (> MinPoints), otherwise cancel session
            if (Input.GetMouseButtonDown(1))
            {
                if (_hoverVertex >= 0 && pts.Count > MinPoints)
                {
                    pts.RemoveAt(_hoverVertex);
                    _hoverVertex = -1;
                }
                else if (_hoverVertex == -1)
                {
                    ScreenSpaceOverlayManager.CancelSession();
                }
                return;
            }

            // Left-Click: remove vertex if RemoveVertexMode, otherwise drag vertex, insert on edge + drag, or drag whole shape
            if (Input.GetMouseButtonDown(0))
            {
                if (RemoveVertexMode && _hoverVertex >= 0)
                {
                    if (pts.Count > MinPoints)
                    {
                        pts.RemoveAt(_hoverVertex);
                        _hoverVertex = -1;
                    }
                }
                else if (_hoverVertex >= 0)
                {
                    _dragMode = DragMode.Vertex;
                    _dragIndex = _hoverVertex;
                }
                else if (_hoverEdge >= 0)
                {
                    int insertIdx = _hoverEdge + 1;
                    pts.Insert(insertIdx, mouseWorld);
                    _dragMode = DragMode.Vertex;
                    _dragIndex = insertIdx;
                    _hoverEdge = -1;
                }
                else if (_hoverBody)
                {
                    _dragMode = DragMode.Body;
                    _dragStartWorld = mouseWorld;
                    _dragStartPoints = new List<Vector2>(pts);
                }
            }
        }
        else if (Input.GetMouseButton(0))
        {
            if (_dragMode == DragMode.Vertex && _dragIndex >= 0 && _dragIndex < pts.Count)
            {
                pts[_dragIndex] = mouseWorld;
            }
            else if (_dragMode == DragMode.Body && _dragStartPoints != null)
            {
                Vector2 delta = mouseWorld - _dragStartWorld;
                for (int i = 0; i < pts.Count && i < _dragStartPoints.Count; i++)
                {
                    pts[i] = _dragStartPoints[i] + delta;
                }
            }
        }
        else
        {
            _dragMode = DragMode.None;
            _dragIndex = -1;
            _dragStartPoints = null;
        }
    }

    protected bool IsBodyActive(bool isEditing) => isEditing && (_hoverBody || _dragMode == DragMode.Body);

    protected override void DrawShape(Camera cam, bool isEditing)
    {
        List<Vector2> pts = Value;
        if (pts == null || pts.Count == 0) return;

        Color border = GetOverlayBorderColor();
        bool bodyActive = IsBodyActive(isEditing);

        // Draw edges
        if (pts.Count >= 2)
        {
            int edgeCount = IsClosed ? pts.Count : pts.Count - 1;
            for (int i = 0; i < edgeCount; i++)
            {
                Vector2 a = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[i]);
                Vector2 b = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[(i + 1) % pts.Count]);
                bool edgeHovered = isEditing && _hoverEdge == i;
                Color edgeColor = (edgeHovered || bodyActive) ? Color.Lerp(border, Color.white, 0.3f) : border;
                ScreenSpaceDrawing.DrawLine(a, b, edgeColor, edgeHovered ? 3f : 2f);
            }
        }

        if (!isEditing) return;

        // Edge-insert '+' hint
        if (_hoverEdge >= 0 && _dragMode == DragMode.None)
        {
            ScreenSpaceDrawing.DrawPlusHandle(_hoverEdgeClosestScreen, GUIManager.S(12f), GetOverlayBgColor(true), border);
        }

        // Centroid move handle
        Vector2 centroidScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, GetCentroid(pts));
        ScreenSpaceDrawing.DrawHandle(centroidScreen, GUIManager.S(9f), GetOverlayBgColor(bodyActive), border, 1.5f);

        // Vertex handles
        float handleSize = GUIManager.S(HandleDrawSizePx);
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 vs = ScreenSpaceDrawing.WorldToScreenGUI(cam, pts[i]);
            bool hovered = _hoverVertex == i || (_dragMode == DragMode.Vertex && _dragIndex == i);
            ScreenSpaceDrawing.DrawHandle(vs, handleSize, GetOverlayBgColor(hovered), border);
        }

        if (_dragMode == DragMode.Vertex && _dragIndex >= 0 && _dragIndex < pts.Count)
        {
            Vector2 p = pts[_dragIndex];
            ScreenSpaceDrawing.DrawPillLabel(
                ScreenSpaceDrawing.WorldToScreenGUI(cam, p),
                $"#{_dragIndex + 1} ({p.x:0.##}, {p.y:0.##})",
                border);
        }
        else
        {
            ScreenSpaceDrawing.DrawPillLabel(centroidScreen, GetDisplayText(), border);
        }
    }
}

/// <summary>
/// Setting representing an open 2D world-space polyline (<see cref="List{Vector2}"/>), similar to <see cref="EdgeCollider2D"/>.
/// </summary>
public class WorldPolyLineSetting : WorldPointListSetting
{
    protected override bool IsClosed => false;
    protected override int MinPoints => 2;

    public WorldPolyLineSetting(string name, List<Vector2> defaultPoints = null, Action<List<Vector2>> onValueChanged = null)
        : base(name, EnsureDefault(defaultPoints), onValueChanged)
    {
    }

    private static List<Vector2> EnsureDefault(List<Vector2> pts) =>
        pts != null && pts.Count >= 2
            ? pts
            : new List<Vector2> { new(-1f, 0f), new(1f, 0f) };

    public float TotalLength
    {
        get
        {
            var pts = Value;
            if (pts == null || pts.Count < 2) return 0f;
            float sum = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
                sum += Vector2.Distance(pts[i], pts[i + 1]);
            return sum;
        }
    }

    public Vector2 ClosestPoint(Vector2 point)
    {
        var pts = Value;
        if (pts == null || pts.Count == 0) return point;
        if (pts.Count == 1) return pts[0];

        Vector2 best = pts[0];
        float bestDist = float.MaxValue;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float d = ScreenSpaceDrawing.DistanceToSegment(point, pts[i], pts[i + 1], out Vector2 closest);
            if (d < bestDist)
            {
                bestDist = d;
                best = closest;
            }
        }
        return best;
    }

    public float DistanceTo(Vector2 point) => Vector2.Distance(point, ClosestPoint(point));

    public override string GetDisplayText()
    {
        int count = Value?.Count ?? 0;
        return $"{count} {Translate("pts")} ({TotalLength:0.#}u)";
    }
}
