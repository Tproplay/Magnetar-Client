using System;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Generic base class for 2D world-space geometry settings (<see cref="WorldPointSetting"/>,
/// <see cref="WorldLineSetting"/>, <see cref="WorldPolyLineSetting"/>, <see cref="WorldBoxSetting"/>,
/// <see cref="WorldPolygonSetting"/>) with snapshot/restore editing and <see cref="ScreenSpaceOverlayManager"/> integration.
/// </summary>
public abstract class WorldShapeSetting<T> : ScreenSpaceSetting
{
    protected const float HandleHitRadiusPx = 12f;
    protected const float HandleDrawSizePx = 15f;
    protected const float EdgeHitDistancePx = 8f;

    private T _value;
    private T _snapshot;
    private bool _hasSnapshot;
    private bool _suppressUntilMouseUp;
    private Color? _snapshotBgNormal;
    private Color? _snapshotBgHover;
    private Color? _snapshotBorderColor;

    protected WorldShapeSetting()
    {
        ShowPreview = true;
        ScreenSpaceOverlayManager.RegisterPreviewSetting(this);
    }

    public override bool SupportsPreviewToggle => true;

    public override bool SupportsColorPicker => true;

    public override void DrawPreviewOverlay() => DrawWorldPreview();

    /// <summary>
    /// Gets or sets the current geometry value.
    /// </summary>
    public T Value
    {
        get => _value;
        set
        {
            T cloned = CloneValue(value);
            if (ValuesEqual(_value, cloned)) return;
            _value = cloned;
            OnValueChanged?.Invoke(CloneValue(_value));
        }
    }

    /// <summary>
    /// Gets or sets the default geometry value used by <see cref="Reset"/>.
    /// </summary>
    public T DefaultValue { get; set; }

    /// <summary>
    /// Invoked whenever <see cref="Value"/> changes.
    /// </summary>
    public Action<T> OnValueChanged { get; set; }

    /// <summary>
    /// Direct internal value mutation used during interactive dragging without firing <see cref="OnValueChanged"/> every frame.
    /// </summary>
    protected void SetValueSilent(T val) => _value = val;

    protected void NotifyChanged() => OnValueChanged?.Invoke(CloneValue(_value));

    public override bool CanReset => !ValuesEqual(_value, DefaultValue);

    public override void Reset()
    {
        Value = CloneValue(DefaultValue);
    }

    protected abstract T CloneValue(T source);
    protected abstract bool ValuesEqual(T a, T b);

    protected virtual string GetControlsHint() =>
        $"{Translate("Drag handles to adjust")}  |  {Translate("Enter / Done: Confirm")}  |  {Translate("Right-Click / ESC: Cancel")}";

    public override string GetBannerText() => $"{DisplayName}  |  {GetControlsHint()}";

    public override void OnSessionStart()
    {
        _snapshot = CloneValue(_value);
        _snapshotBgNormal = CustomBgNormal;
        _snapshotBgHover = CustomBgHover;
        _snapshotBorderColor = CustomBorderColor;
        _hasSnapshot = true;
        _suppressUntilMouseUp = false;
        RemoveVertexMode = false;
    }

    public override void OnSessionConfirm()
    {
        if (_hasSnapshot && !ValuesEqual(_snapshot, _value))
        {
            NotifyChanged();
        }
        _hasSnapshot = false;
        RemoveVertexMode = false;
    }

    public override void OnSessionCancel()
    {
        if (_hasSnapshot)
        {
            _value = _snapshot;
            CustomBgNormal = _snapshotBgNormal;
            CustomBgHover = _snapshotBgHover;
            CustomBorderColor = _snapshotBorderColor;
            _hasSnapshot = false;
        }
        RemoveVertexMode = false;
    }

    public override void OnSessionUpdate()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            ScreenSpaceOverlayManager.ConfirmSession();
            return;
        }

        Camera cam = Camera.main;
        if (cam == null) return;

        Vector2 mouseScreen = ScreenSpaceDrawing.GetMouseScreenGUI();
        bool overBanner = ScreenSpaceOverlayManager.IsPointerOverOverlayUI(mouseScreen);

        if (_suppressUntilMouseUp)
        {
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1))
            {
                _suppressUntilMouseUp = false;
            }
            return;
        }

        if (overBanner)
        {
            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                _suppressUntilMouseUp = true;
                return;
            }
            if (!Input.GetMouseButton(0))
            {
                return;
            }
        }

        Vector2 mouseWorld = ScreenSpaceDrawing.ScreenGUIToWorld(cam, mouseScreen);
        UpdateShapeInput(cam, mouseScreen, mouseWorld);
    }

    public override void OnSessionDrawOverlay()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        DrawShape(cam, isEditing: true);
    }

    /// <summary>
    /// Draws a non-interactive preview of this shape in screen space over the active world camera.
    /// Modules may call this from <c>OnLateGUI</c> or <c>OnGUI</c> to visualize configured regions.
    /// </summary>
    public void DrawWorldPreview()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        DrawShape(cam, isEditing: false);
    }

    protected abstract void UpdateShapeInput(Camera cam, Vector2 mouseScreen, Vector2 mouseWorld);
    protected abstract void DrawShape(Camera cam, bool isEditing);
}
