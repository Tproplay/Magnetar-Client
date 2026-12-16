using System;
using Magnetar_Client.Core;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Represents a 2D world-space line segment between <see cref="Start"/> and <see cref="End"/>.
/// </summary>
[Serializable]
public struct WorldLine
{
    public Vector2 Start;
    public Vector2 End;

    public WorldLine(Vector2 start, Vector2 end)
    {
        Start = start;
        End = end;
    }

    public readonly Vector2 Midpoint => (Start + End) * 0.5f;
    public readonly float Length => Vector2.Distance(Start, End);

    public readonly Vector2 ClosestPoint(Vector2 point)
    {
        ScreenSpaceDrawing.DistanceToSegment(point, Start, End, out Vector2 closest);
        return closest;
    }

    public readonly float DistanceTo(Vector2 point) => Vector2.Distance(point, ClosestPoint(point));
}

/// <summary>
/// Setting representing a 2-point 2D world-space line segment with endpoint and body-drag handles.
/// </summary>
public class WorldLineSetting : WorldShapeSetting<WorldLine>
{
    private enum DragTarget { None, Start, End, Body }

    private DragTarget _dragTarget;
    private DragTarget _hoverTarget;
    private Vector2 _dragStartWorld;
    private WorldLine _dragStartLine;

    public WorldLineSetting(string name, WorldLine defaultValue = default, Action<WorldLine> onValueChanged = null)
    {
        Name = name;
        DefaultValue = defaultValue;
        SetValueSilent(defaultValue);
        OnValueChanged = onValueChanged;
    }

    public WorldLineSetting(string name, Vector2 defaultStart, Vector2 defaultEnd, Action<WorldLine> onValueChanged = null)
        : this(name, new WorldLine(defaultStart, defaultEnd), onValueChanged)
    {
    }

    protected override WorldLine CloneValue(WorldLine source) => source;

    protected override bool ValuesEqual(WorldLine a, WorldLine b) =>
        (a.Start - b.Start).sqrMagnitude < 1e-6f && (a.End - b.End).sqrMagnitude < 1e-6f;

    public override string GetDisplayText() =>
        $"({Value.Start.x:0.#},{Value.Start.y:0.#}) -> ({Value.End.x:0.#},{Value.End.y:0.#})";

    protected override string GetControlsHint() =>
        $"{Translate("Drag endpoints or line")}  |  {Translate("Enter / Done: Confirm")}  |  {Translate("Right-Click / ESC: Cancel")}";

    public override void OnSessionStart()
    {
        base.OnSessionStart();
        _dragTarget = DragTarget.None;
        _hoverTarget = DragTarget.None;
    }

    protected override void UpdateShapeInput(Camera cam, Vector2 mouseScreen, Vector2 mouseWorld)
    {
        if (Input.GetMouseButtonDown(1) && _dragTarget == DragTarget.None)
        {
            ScreenSpaceOverlayManager.CancelSession();
            return;
        }

        WorldLine line = Value;
        Vector2 sScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, line.Start);
        Vector2 eScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, line.End);

        if (_dragTarget == DragTarget.None)
        {
            if (Vector2.Distance(mouseScreen, sScreen) <= HandleHitRadiusPx)
                _hoverTarget = DragTarget.Start;
            else if (Vector2.Distance(mouseScreen, eScreen) <= HandleHitRadiusPx)
                _hoverTarget = DragTarget.End;
            else if (ScreenSpaceDrawing.DistanceToSegment(mouseScreen, sScreen, eScreen, out _) <= EdgeHitDistancePx)
                _hoverTarget = DragTarget.Body;
            else
                _hoverTarget = DragTarget.None;

            if (Input.GetMouseButtonDown(0) && _hoverTarget != DragTarget.None)
            {
                _dragTarget = _hoverTarget;
                _dragStartWorld = mouseWorld;
                _dragStartLine = line;
            }
        }
        else if (Input.GetMouseButton(0))
        {
            Vector2 delta = mouseWorld - _dragStartWorld;
            switch (_dragTarget)
            {
                case DragTarget.Start:
                    line.Start = mouseWorld;
                    break;
                case DragTarget.End:
                    line.End = mouseWorld;
                    break;
                case DragTarget.Body:
                    line.Start = _dragStartLine.Start + delta;
                    line.End = _dragStartLine.End + delta;
                    break;
            }
            SetValueSilent(line);
        }
        else
        {
            _dragTarget = DragTarget.None;
        }
    }

    protected override void DrawShape(Camera cam, bool isEditing)
    {
        WorldLine line = Value;
        Vector2 sScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, line.Start);
        Vector2 eScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, line.End);

        bool bodyHovered = isEditing && (_hoverTarget == DragTarget.Body || _dragTarget == DragTarget.Body);
        bool startHovered = isEditing && (_hoverTarget == DragTarget.Start || _dragTarget == DragTarget.Start);
        bool endHovered = isEditing && (_hoverTarget == DragTarget.End || _dragTarget == DragTarget.End);

        Color border = GetOverlayBorderColor();
        Color lineColor = bodyHovered ? Color.Lerp(border, Color.white, 0.3f) : border;
        ScreenSpaceDrawing.DrawLine(sScreen, eScreen, lineColor, bodyHovered ? 3f : 2f);

        float handleSize = GUIManager.S(HandleDrawSizePx);
        ScreenSpaceDrawing.DrawHandle(sScreen, handleSize, GetOverlayBgColor(startHovered), border);
        ScreenSpaceDrawing.DrawHandle(eScreen, handleSize, GetOverlayBgColor(endHovered), border);

        if (isEditing)
        {
            Vector2 midScreen = (sScreen + eScreen) * 0.5f;
            if (bodyHovered)
            {
                ScreenSpaceDrawing.DrawHandle(midScreen, handleSize * 0.85f, GetOverlayBgColor(true), border);
            }
            ScreenSpaceDrawing.DrawPillLabel(midScreen, $"{GetDisplayText()}  ({line.Length:0.##}u)", border);
        }
    }
}
