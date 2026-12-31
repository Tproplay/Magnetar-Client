using System;
using Magnetar_Client.Core;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Represents an axis-aligned 2D world-space box (<see cref="Center"/> + <see cref="Size"/>), similar to <see cref="BoxCollider2D"/>.
/// </summary>
[Serializable]
public struct WorldBox
{
    public Vector2 Center;
    public Vector2 Size;

    public WorldBox(Vector2 center, Vector2 size)
    {
        Center = center;
        Size = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
    }

    public readonly Vector2 HalfSize => Size * 0.5f;
    public readonly Vector2 Min => Center - HalfSize;
    public readonly Vector2 Max => Center + HalfSize;

    public readonly Rect ToRect()
    {
        Vector2 min = Min;
        return new Rect(min.x, min.y, Size.x, Size.y);
    }

    public readonly bool Contains(Vector2 point)
    {
        Vector2 min = Min;
        Vector2 max = Max;
        return point.x >= min.x && point.x <= max.x && point.y >= min.y && point.y <= max.y;
    }

    public readonly Vector2 ClosestPoint(Vector2 point)
    {
        Vector2 min = Min;
        Vector2 max = Max;
        return new Vector2(Mathf.Clamp(point.x, min.x, max.x), Mathf.Clamp(point.y, min.y, max.y));
    }
}

/// <summary>
/// Setting representing an axis-aligned 2D world-space box with 8 resize handles and interior move-drag.
/// </summary>
public class WorldBoxSetting : WorldShapeSetting<WorldBox>
{
    private const float MinBoxSize = 0.1f;

    private enum DragHandle
    {
        None,
        Body,
        TopLeft, Top, TopRight,
        Left, Right,
        BottomLeft, Bottom, BottomRight
    }

    private DragHandle _dragHandle;
    private DragHandle _hoverHandle;
    private Vector2 _dragStartWorld;
    private WorldBox _dragStartBox;

    public WorldBoxSetting(string name, WorldBox defaultValue = default, Action<WorldBox> onValueChanged = null)
    {
        Name = name;
        if (defaultValue.Size.x <= 0f || defaultValue.Size.y <= 0f)
        {
            defaultValue = new WorldBox(defaultValue.Center, new Vector2(2f, 2f));
        }
        DefaultValue = defaultValue;
        SetValueSilent(defaultValue);
        OnValueChanged = onValueChanged;
    }

    public WorldBoxSetting(string name, Vector2 defaultCenter, Vector2 defaultSize, Action<WorldBox> onValueChanged = null)
        : this(name, new WorldBox(defaultCenter, defaultSize), onValueChanged)
    {
    }

    protected override WorldBox CloneValue(WorldBox source) => source;

    protected override bool ValuesEqual(WorldBox a, WorldBox b) =>
        (a.Center - b.Center).sqrMagnitude < 1e-6f && (a.Size - b.Size).sqrMagnitude < 1e-6f;

    public override string GetDisplayText() =>
        $"({Value.Center.x:0.#},{Value.Center.y:0.#}) [{Value.Size.x:0.#}x{Value.Size.y:0.#}]";

    protected override string GetControlsHint() =>
        $"{Translate("Drag corners/edges to resize | Drag inside to move")}  |  {Translate("Enter / Done: Confirm")}  |  {Translate("Right-Click / ESC: Cancel")}";

    public override void OnSessionStart()
    {
        base.OnSessionStart();
        _dragHandle = DragHandle.None;
        _hoverHandle = DragHandle.None;
    }

    private static Rect WorldBoxToScreenRect(Camera cam, WorldBox box)
    {
        Vector2 sMin = ScreenSpaceDrawing.WorldToScreenGUI(cam, box.Min);
        Vector2 sMax = ScreenSpaceDrawing.WorldToScreenGUI(cam, box.Max);
        float x1 = Mathf.Min(sMin.x, sMax.x);
        float x2 = Mathf.Max(sMin.x, sMax.x);
        float y1 = Mathf.Min(sMin.y, sMax.y);
        float y2 = Mathf.Max(sMin.y, sMax.y);
        return new Rect(x1, y1, Mathf.Max(4f, x2 - x1), Mathf.Max(4f, y2 - y1));
    }

    private static Vector2 GetHandleScreenPos(Rect r, DragHandle handle) => handle switch
    {
        DragHandle.TopLeft => new Vector2(r.xMin, r.yMin),
        DragHandle.Top => new Vector2(r.center.x, r.yMin),
        DragHandle.TopRight => new Vector2(r.xMax, r.yMin),
        DragHandle.Left => new Vector2(r.xMin, r.center.y),
        DragHandle.Right => new Vector2(r.xMax, r.center.y),
        DragHandle.BottomLeft => new Vector2(r.xMin, r.yMax),
        DragHandle.Bottom => new Vector2(r.center.x, r.yMax),
        DragHandle.BottomRight => new Vector2(r.xMax, r.yMax),
        _ => r.center
    };

    private static readonly DragHandle[] ResizeHandles =
    {
        DragHandle.TopLeft, DragHandle.Top, DragHandle.TopRight,
        DragHandle.Left, DragHandle.Right,
        DragHandle.BottomLeft, DragHandle.Bottom, DragHandle.BottomRight
    };

    protected override void UpdateShapeInput(Camera cam, Vector2 mouseScreen, Vector2 mouseWorld)
    {
        if (Input.GetMouseButtonDown(1) && _dragHandle == DragHandle.None)
        {
            ScreenSpaceOverlayManager.CancelSession();
            return;
        }

        WorldBox box = Value;
        Rect screenRect = WorldBoxToScreenRect(cam, box);

        if (_dragHandle == DragHandle.None)
        {
            _hoverHandle = DragHandle.None;
            for (int i = 0; i < ResizeHandles.Length; i++)
            {
                DragHandle h = ResizeHandles[i];
                if (Vector2.Distance(mouseScreen, GetHandleScreenPos(screenRect, h)) <= HandleHitRadiusPx)
                {
                    _hoverHandle = h;
                    break;
                }
            }

            if (_hoverHandle == DragHandle.None && screenRect.Contains(mouseScreen))
            {
                _hoverHandle = DragHandle.Body;
            }

            if (Input.GetMouseButtonDown(0) && _hoverHandle != DragHandle.None)
            {
                _dragHandle = _hoverHandle;
                _dragStartWorld = mouseWorld;
                _dragStartBox = box;
            }
        }
        else if (Input.GetMouseButton(0))
        {
            if (_dragHandle == DragHandle.Body)
            {
                Vector2 delta = mouseWorld - _dragStartWorld;
                SetValueSilent(new WorldBox(_dragStartBox.Center + delta, _dragStartBox.Size));
                return;
            }

            Vector2 min = _dragStartBox.Min;
            Vector2 max = _dragStartBox.Max;

            switch (_dragHandle)
            {
                case DragHandle.TopLeft:
                    min.x = Mathf.Min(mouseWorld.x, max.x - MinBoxSize);
                    max.y = Mathf.Max(mouseWorld.y, min.y + MinBoxSize);
                    break;
                case DragHandle.Top:
                    max.y = Mathf.Max(mouseWorld.y, min.y + MinBoxSize);
                    break;
                case DragHandle.TopRight:
                    max.x = Mathf.Max(mouseWorld.x, min.x + MinBoxSize);
                    max.y = Mathf.Max(mouseWorld.y, min.y + MinBoxSize);
                    break;
                case DragHandle.Left:
                    min.x = Mathf.Min(mouseWorld.x, max.x - MinBoxSize);
                    break;
                case DragHandle.Right:
                    max.x = Mathf.Max(mouseWorld.x, min.x + MinBoxSize);
                    break;
                case DragHandle.BottomLeft:
                    min.x = Mathf.Min(mouseWorld.x, max.x - MinBoxSize);
                    min.y = Mathf.Min(mouseWorld.y, max.y - MinBoxSize);
                    break;
                case DragHandle.Bottom:
                    min.y = Mathf.Min(mouseWorld.y, max.y - MinBoxSize);
                    break;
                case DragHandle.BottomRight:
                    max.x = Mathf.Max(mouseWorld.x, min.x + MinBoxSize);
                    min.y = Mathf.Min(mouseWorld.y, max.y - MinBoxSize);
                    break;
            }

            Vector2 newSize = max - min;
            Vector2 newCenter = (min + max) * 0.5f;
            SetValueSilent(new WorldBox(newCenter, newSize));
        }
        else
        {
            _dragHandle = DragHandle.None;
        }
    }

    protected override void DrawShape(Camera cam, bool isEditing)
    {
        Rect screenRect = WorldBoxToScreenRect(cam, Value);
        bool bodyHovered = isEditing && (_hoverHandle == DragHandle.Body || _dragHandle == DragHandle.Body);

        Color border = GetOverlayBorderColor();
        ScreenSpaceDrawing.DrawRectFill(screenRect, GetOverlayBgColor(bodyHovered));
        ScreenSpaceDrawing.DrawRectBorder(screenRect, border, 2f);

        if (!isEditing) return;

        float handleSize = GUIManager.S(HandleDrawSizePx);
        for (int i = 0; i < ResizeHandles.Length; i++)
        {
            DragHandle h = ResizeHandles[i];
            bool hovered = _hoverHandle == h || _dragHandle == h;
            ScreenSpaceDrawing.DrawHandle(GetHandleScreenPos(screenRect, h), handleSize, GetOverlayBgColor(hovered), border);
        }

        ScreenSpaceDrawing.DrawPillLabel(new Vector2(screenRect.center.x, screenRect.yMin), GetDisplayText(), border, 6f);
    }
}
