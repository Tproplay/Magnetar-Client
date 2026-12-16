using System;
using Magnetar_Client.Core;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Setting representing a single 2D world-space point (<see cref="Vector2"/>) with an interactive screen-space adjustor.
/// </summary>
public class WorldPointSetting : WorldShapeSetting<Vector2>
{
    private bool _dragging;
    private bool _hoveringHandle;

    public WorldPointSetting(string name, Vector2 defaultValue = default, Action<Vector2> onValueChanged = null)
    {
        Name = name;
        DefaultValue = defaultValue;
        SetValueSilent(defaultValue);
        OnValueChanged = onValueChanged;
    }

    public float DistanceTo(Vector2 point) => Vector2.Distance(Value, point);

    protected override Vector2 CloneValue(Vector2 source) => source;

    protected override bool ValuesEqual(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-6f;

    public override string GetDisplayText() => $"({Value.x:0.##}, {Value.y:0.##})";

    protected override string GetControlsHint() =>
        $"{Translate("Click or Drag: Move Point")}  |  {Translate("Enter / Done: Confirm")}  |  {Translate("Right-Click / ESC: Cancel")}";

    public override void OnSessionStart()
    {
        base.OnSessionStart();
        _dragging = false;
        _hoveringHandle = false;
    }

    protected override void UpdateShapeInput(Camera cam, Vector2 mouseScreen, Vector2 mouseWorld)
    {
        if (Input.GetMouseButtonDown(1) && !_dragging)
        {
            ScreenSpaceOverlayManager.CancelSession();
            return;
        }

        Vector2 pointScreen = ScreenSpaceDrawing.WorldToScreenGUI(cam, Value);
        _hoveringHandle = Vector2.Distance(mouseScreen, pointScreen) <= HandleHitRadiusPx * 1.4f;

        if (Input.GetMouseButtonDown(0))
        {
            _dragging = true;
            SetValueSilent(mouseWorld);
        }

        if (_dragging)
        {
            if (Input.GetMouseButton(0))
            {
                SetValueSilent(mouseWorld);
            }
            else
            {
                _dragging = false;
            }
        }
    }

    protected override void DrawShape(Camera cam, bool isEditing)
    {
        Vector2 sp = ScreenSpaceDrawing.WorldToScreenGUI(cam, Value);
        bool hovered = isEditing && (_hoveringHandle || _dragging);
        Color bg = GetOverlayBgColor(hovered);
        Color border = GetOverlayBorderColor();

        float crossArm = GUIManager.S(12f);
        ScreenSpaceDrawing.DrawLine(new Vector2(sp.x - crossArm, sp.y), new Vector2(sp.x + crossArm, sp.y), border, 1.5f);
        ScreenSpaceDrawing.DrawLine(new Vector2(sp.x, sp.y - crossArm), new Vector2(sp.x, sp.y + crossArm), border, 1.5f);

        if (isEditing)
        {
            ScreenSpaceDrawing.DrawHandle(sp, GUIManager.S(HandleDrawSizePx + 2f), bg, border, 2f);
            ScreenSpaceDrawing.DrawPillLabel(sp, GetDisplayText(), border);
        }
    }
}
