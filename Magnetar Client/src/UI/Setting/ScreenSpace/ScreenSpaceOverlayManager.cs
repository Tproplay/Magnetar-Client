using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using static Magnetar_Client.Utils.Translator;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.UI.Setting;

/// <summary>
/// Global manager coordinating full-screen interactive overlay sessions for all <see cref="ScreenSpaceSetting"/> instances
/// (game-object picking and world geometry customization).
/// </summary>
public static class ScreenSpaceOverlayManager
{
    private static bool _initialized;
    private static bool _wasShowGui;
    private static int _sessionStartFrame;
    private static float _sessionStartTime;
    private static EventSystem _suppressedEventSystem;
    private static readonly List<WeakReference<ScreenSpaceSetting>> _previewSettings = new();

    private static bool _colorPickerOpen;
    private static readonly ColorPickerWidget _colorPicker = new();

    /// <summary>
    /// Gets the screen-space bounds of the floating color picker popup when open.
    /// </summary>
    public static Rect CurrentPickerRect { get; private set; }

    /// <summary>
    /// Returns whether <paramref name="mouseScreen"/> is over the top banner or open color picker popup.
    /// </summary>
    public static bool IsPointerOverOverlayUI(Vector2 mouseScreen) =>
        CurrentBannerRect.Contains(mouseScreen) || (_colorPickerOpen && CurrentPickerRect.Contains(mouseScreen));

    public static void RegisterPreviewSetting(ScreenSpaceSetting setting)
    {
        if (setting == null) return;
        lock (_previewSettings)
        {
            for (int i = _previewSettings.Count - 1; i >= 0; i--)
            {
                if (!_previewSettings[i].TryGetTarget(out var target) || target == null)
                {
                    _previewSettings.RemoveAt(i);
                }
                else if (ReferenceEquals(target, setting))
                {
                    return;
                }
            }
            _previewSettings.Add(new WeakReference<ScreenSpaceSetting>(setting));
        }
    }

    /// <summary>
    /// Gets the frame index when the last overlay session completed or cancelled, used to suppress click bleed-through.
    /// </summary>
    public static int SessionEndFrame { get; private set; } = -1;

    /// <summary>
    /// Gets whether an interactive screen-space overlay session is currently active.
    /// </summary>
    public static bool IsActive => ActiveSetting != null;

    /// <summary>
    /// Gets the setting currently owning the overlay session.
    /// </summary>
    public static ScreenSpaceSetting ActiveSetting { get; private set; }

    /// <summary>
    /// Gets the screen-space bounds of the top control banner for input hit-testing.
    /// </summary>
    public static Rect CurrentBannerRect { get; private set; }

    /// <summary>
    /// Gets whether the current frame is still within the initial click-guard window after opening the overlay.
    /// </summary>
    public static bool IsInStartGuard => Time.frameCount <= _sessionStartFrame + 1 || (Time.unscaledTime - _sessionStartTime) < 0.08f;

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        RescueEventSystem();

        Actions.OnUpdate += Update;
        Actions.OnLateGUI += DrawOverlay;
        GameData.Actions.OnBoardDestroyed += HandleBoardDestroyed;
        GameData.Actions.OnBoardDied += HandleBoardDestroyed;
    }

    public static void RescueEventSystem()
    {
        try
        {
            if (_suppressedEventSystem != null)
            {
                if (!_suppressedEventSystem.enabled)
                {
                    _suppressedEventSystem.enabled = true;
                }
                _suppressedEventSystem = null;
            }

            var all = Resources.FindObjectsOfTypeAll<EventSystem>();
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    var es = all[i];
                    if (es != null && !es.enabled && es.gameObject != null && es.gameObject.scene.IsValid())
                    {
                        es.enabled = true;
                    }
                }
            }
        }
        catch
        {
        }
    }

    public static void StartSession(ScreenSpaceSetting setting)
    {
        if (setting == null) return;
        Init();

        if (ActiveSetting != null && !ReferenceEquals(ActiveSetting, setting))
        {
            ActiveSetting.OnSessionCancel();
        }

        ActiveSetting = setting;
        _wasShowGui = ClientConfig.showgui;
        _sessionStartFrame = Time.frameCount;
        _sessionStartTime = Time.unscaledTime;
        _colorPickerOpen = false;
        CurrentPickerRect = Rect.zero;
        SyncPickerHsvFromSetting(setting);

        DrawSetting.ResetInputBind();
        ClientConfig.showgui = false;
        LockUI.BlockCanvas = true;

        try
        {
            _suppressedEventSystem = EventSystem.current;
            if (_suppressedEventSystem == null)
            {
                _suppressedEventSystem = UnityEngine.Object.FindObjectOfType<EventSystem>();
            }
            if (_suppressedEventSystem != null)
            {
                _suppressedEventSystem.enabled = false;
            }
        }
        catch
        {
        }

        setting.OnSessionStart();
    }

    public static void ConfirmSession()
    {
        var setting = ActiveSetting;
        ActiveSetting = null;
        _colorPickerOpen = false;
        CurrentPickerRect = Rect.zero;
        SessionEndFrame = Time.frameCount;
        ClientConfig.showgui = true;
        Input.ResetInputAxes();

        setting?.OnSessionConfirm();
    }

    private static bool ShouldKeepCanvasLocked()
    {
        return (ClientConfig.InGUI && Modules.DimBackground.instance != null && Modules.DimBackground.instance.Active)
               || GameObjectPickerManager.IsPicking
               || Time.frameCount <= GameObjectPickerManager.PickEndFrame;
    }

    public static void CancelSession()
    {
        var setting = ActiveSetting;
        ActiveSetting = null;
        _colorPickerOpen = false;
        CurrentPickerRect = Rect.zero;
        SessionEndFrame = Time.frameCount;
        ClientConfig.showgui = _wasShowGui;
        Input.ResetInputAxes();
        if (!ShouldKeepCanvasLocked())
        {
            LockUI.BlockCanvas = false;
        }
        RescueEventSystem();

        setting?.OnSessionCancel();
    }

    private static void HandleBoardDestroyed()
    {
        if (IsActive)
        {
            CancelSession();
        }
        if (!ShouldKeepCanvasLocked())
        {
            LockUI.BlockCanvas = false;
        }
        RescueEventSystem();
    }

    private static void Update()
    {
        if (!IsActive)
        {
            if (Time.frameCount > SessionEndFrame)
            {
                if (LockUI.BlockCanvas && !ShouldKeepCanvasLocked())
                {
                    LockUI.BlockCanvas = false;
                }

                if (EventSystem.current == null || (_suppressedEventSystem != null && !_suppressedEventSystem.enabled))
                {
                    RescueEventSystem();
                }
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CancelSession();
            return;
        }

        if (!IsInStartGuard)
        {
            ActiveSetting.OnSessionUpdate();
        }
    }

    private static void DrawOverlay()
    {
        Matrix4x4 prevMatrix = GUI.matrix;
        Color prevColor = GUI.color;
        GUI.matrix = Matrix4x4.identity;

        try
        {
            DrawActivePreviews();

            if (!IsActive || ActiveSetting == null) return;

            ActiveSetting.OnSessionDrawOverlay();
            DrawTopBanner(ActiveSetting);
        }
        catch
        {
            // Suppress render exceptions during scene transitions
        }
        finally
        {
            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }
    }

    private static void DrawActivePreviews()
    {
        if (Event.current == null || Event.current.type != EventType.Repaint) return;

        List<ScreenSpaceSetting> toDraw = null;
        lock (_previewSettings)
        {
            for (int i = _previewSettings.Count - 1; i >= 0; i--)
            {
                if (!_previewSettings[i].TryGetTarget(out var s) || s == null)
                {
                    _previewSettings.RemoveAt(i);
                    continue;
                }

                if (s.SupportsPreviewToggle && s.ShowPreview && s.IsVisible
                    && (s.OwnerSection == null || s.OwnerSection.IsEnabled)
                    && (s.PreviewCondition == null || s.PreviewCondition())
                    && !ReferenceEquals(s, ActiveSetting))
                {
                    toDraw ??= new List<ScreenSpaceSetting>();
                    toDraw.Add(s);
                }
            }
        }

        if (toDraw == null) return;
        for (int i = 0; i < toDraw.Count; i++)
        {
            toDraw[i].DrawPreviewOverlay();
        }
    }

    private static void DrawTopBanner(ScreenSpaceSetting setting)
    {
        Color border = setting.GetOverlayBorderColor();
        if (border.a < 0.1f) border = new Color(0.2f, 0.8f, 0.2f, 1f);

        float pad = GUIManager.S(8f);
        float btnH = GUIManager.S(28f);
        float bannerH = GUIManager.S(38f);

        if (setting.ShowBannerActions)
        {
            float colorW = setting.SupportsColorPicker ? GUIManager.S(32f) : 0f;
            float removeW = setting.SupportsRemoveVertex ? GUIManager.S(118f) : 0f;
            float displayW = setting.SupportsPreviewToggle ? GUIManager.S(112f) : 0f;
            float doneW = GUIManager.S(76f);

            float bannerW = pad * 2f + doneW
                + (setting.SupportsColorPicker ? colorW + pad : 0f)
                + (setting.SupportsPreviewToggle ? displayW + pad : 0f)
                + (setting.SupportsRemoveVertex ? removeW + pad : 0f);
            float bannerX = (Screen.width - bannerW) * 0.5f;
            float bannerY = GUIManager.S(20f);
            Rect bannerRect = new(bannerX, bannerY, bannerW, bannerH);
            CurrentBannerRect = bannerRect;

            ScreenSpaceDrawing.DrawRectFill(bannerRect, new Color(0.08f, 0.08f, 0.12f, 0.94f));
            ScreenSpaceDrawing.DrawRectBorder(bannerRect, border, 2f);

            float btnY = bannerY + (bannerH - btnH) * 0.5f;
            float cursorX = bannerX + pad;

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            Rect colorRect = Rect.zero;
            if (setting.SupportsColorPicker)
            {
                colorRect = new Rect(cursorX, btnY, colorW, btnH);
                cursorX += colorW + pad;

                ScreenSpaceDrawing.DrawRectFill(colorRect, setting.GetOverlayBorderColor());
                ScreenSpaceDrawing.DrawRectBorder(colorRect, _colorPickerOpen ? Color.white : new Color(0.15f, 0.15f, 0.2f, 1f), 1.5f);

                if (e != null && e.type == EventType.MouseDown && e.button == 0 && colorRect.Contains(mp))
                {
                    e.Use();
                    _colorPickerOpen = !_colorPickerOpen;
                    if (_colorPickerOpen) SyncPickerHsvFromSetting(setting);
                }
            }

            if (setting.SupportsRemoveVertex)
            {
                Rect removeRect = new(cursorX, btnY, removeW, btnH);
                cursorX += removeW + pad;

                GUI.Box(removeRect, Translate("Remove Vertex"),
                    setting.RemoveVertexMode ? ThemeManager.SettingOn : ThemeManager.SettingOff);

                if (e != null && e.type == EventType.MouseDown && e.button == 0 && removeRect.Contains(mp))
                {
                    e.Use();
                    setting.RemoveVertexMode = !setting.RemoveVertexMode;
                }
            }

            if (setting.SupportsPreviewToggle)
            {
                Rect displayRect = new(cursorX, btnY, displayW, btnH);
                cursorX += displayW + pad;

                GUI.Box(displayRect, Translate("Display Area"),
                    setting.ShowPreview ? ThemeManager.SettingOn : ThemeManager.SettingOff);

                if (e != null && e.type == EventType.MouseDown && e.button == 0 && displayRect.Contains(mp))
                {
                    e.Use();
                    setting.ShowPreview = !setting.ShowPreview;
                }
            }

            Rect doneRect = new(cursorX, btnY, doneW, btnH);
            GUI.Box(doneRect, Translate("Done"), ThemeManager.SettingOff);

            if (e != null && e.type == EventType.MouseDown && e.button == 0 && doneRect.Contains(mp))
            {
                e.Use();
                ConfirmSession();
            }

            if (setting.SupportsColorPicker && _colorPickerOpen)
            {
                DrawColorPickerPopup(setting, bannerRect, colorRect);
            }
            else
            {
                CurrentPickerRect = Rect.zero;
            }
        }
        else
        {
            CurrentPickerRect = Rect.zero;
            float bannerW = Mathf.Min(Screen.width - 24f, GUIManager.S(760f));
            float bannerX = (Screen.width - bannerW) * 0.5f;
            float bannerY = GUIManager.S(20f);
            Rect bannerRect = new(bannerX, bannerY, bannerW, bannerH);
            CurrentBannerRect = bannerRect;

            ScreenSpaceDrawing.DrawRectFill(bannerRect, new Color(0.08f, 0.08f, 0.12f, 0.94f));
            ScreenSpaceDrawing.DrawRectBorder(bannerRect, border, 2f);
            GUI.Label(bannerRect, setting.GetBannerText(), ScreenSpaceDrawing.BannerLabelStyle);
        }
    }

    private static void SyncPickerHsvFromSetting(ScreenSpaceSetting setting)
    {
        if (setting != null)
        {
            _colorPicker.SyncFromColor(setting.GetOverlayBorderColor());
        }
    }

    private static void DrawColorPickerPopup(ScreenSpaceSetting setting, Rect bannerRect, Rect anchorRect)
    {
        Vector2 size = ColorPickerWidget.CalculateSize(showAlpha: false, showReset: true);
        float popupX = Mathf.Clamp(anchorRect.x, 8f, Mathf.Max(8f, Screen.width - size.x - 8f));
        float popupY = bannerRect.yMax + GUIManager.S(6f);
        Rect popupRect = new(popupX, popupY, size.x, size.y);
        CurrentPickerRect = popupRect;

        _colorPicker.Draw(
            popupRect,
            setting.GetOverlayBorderColor(),
            setting.GetOverlayBorderColor(),
            c => setting.SetCustomColor(c),
            () =>
            {
                setting.SetCustomColor(null);
                SyncPickerHsvFromSetting(setting);
            },
            showAlpha: false,
            showReset: true,
            resetLabel: "Reset",
            localCoords: false);
    }

    #region Harmony Patches

    /// <summary>
    /// Suppresses all in-game mouse processing, tools, and clicks during screen-space sessions and the commit frame.
    /// </summary>
    [HarmonyPatch(typeof(Mouse), nameof(Mouse.Update))]
    public static class Mouse_Update_OverlayPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (IsActive || Time.frameCount <= SessionEndFrame)
            {
                return false;
            }
            return true;
        }
    }

    #endregion
}
