using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using static Magnetar_Client.Utils.Translator;

#if MELONLOADER || RELEASE_MELON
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
        SessionEndFrame = Time.frameCount;
        ClientConfig.showgui = true;
        Input.ResetInputAxes();

        setting?.OnSessionConfirm();
    }

    public static void CancelSession()
    {
        var setting = ActiveSetting;
        ActiveSetting = null;
        SessionEndFrame = Time.frameCount;
        ClientConfig.showgui = _wasShowGui;
        Input.ResetInputAxes();
        LockUI.BlockCanvas = false;
        RescueEventSystem();

        setting?.OnSessionCancel();
    }

    private static void HandleBoardDestroyed()
    {
        if (IsActive)
        {
            CancelSession();
        }
        LockUI.BlockCanvas = false;
        RescueEventSystem();
    }

    private static void Update()
    {
        if (!IsActive)
        {
            if (Time.frameCount > SessionEndFrame)
            {
                if (LockUI.BlockCanvas)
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
        if (!IsActive || ActiveSetting == null) return;

        Matrix4x4 prevMatrix = GUI.matrix;
        Color prevColor = GUI.color;
        GUI.matrix = Matrix4x4.identity;

        try
        {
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

    private static void DrawTopBanner(ScreenSpaceSetting setting)
    {
        Color border = setting.GetOverlayBorderColor();
        if (border.a < 0.1f) border = new Color(0.2f, 0.8f, 0.2f, 1f);

        float bannerW = Mathf.Min(Screen.width - 24f, GUIManager.S(760f));
        float bannerH = GUIManager.S(38f);
        float bannerX = (Screen.width - bannerW) * 0.5f;
        float bannerY = GUIManager.S(20f);
        Rect bannerRect = new(bannerX, bannerY, bannerW, bannerH);
        CurrentBannerRect = bannerRect;

        ScreenSpaceDrawing.DrawRectFill(bannerRect, new Color(0.08f, 0.08f, 0.12f, 0.94f));
        ScreenSpaceDrawing.DrawRectBorder(bannerRect, border, 2f);

        if (setting.ShowBannerActions)
        {
            float btnW = GUIManager.S(76f);
            float btnH = bannerH - GUIManager.S(10f);
            float pad = GUIManager.S(8f);
            float btnY = bannerY + (bannerH - btnH) * 0.5f;

            Rect cancelRect = new(bannerRect.xMax - pad - btnW, btnY, btnW, btnH);
            Rect doneRect = new(cancelRect.x - pad - btnW, btnY, btnW, btnH);
            Rect textRect = new(bannerRect.x + pad, bannerY, Mathf.Max(80f, doneRect.x - bannerRect.x - pad * 2f), bannerH);

            GUI.Label(textRect, setting.GetBannerText(), ScreenSpaceDrawing.BannerLabelStyle);

            Event e = Event.current;
            Vector2 mp = e != null ? e.mousePosition : Vector2.zero;

            bool hoverDone = doneRect.Contains(mp);
            ScreenSpaceDrawing.DrawRectFill(doneRect, hoverDone ? ThemeData.ScreenSpaceBgHover : new Color(0.16f, 0.55f, 0.28f, 0.85f));
            ScreenSpaceDrawing.DrawRectBorder(doneRect, border, 1f);
            GUI.Label(doneRect, Translate("Done"), ScreenSpaceDrawing.FloatingLabelStyle);

            bool hoverCancel = cancelRect.Contains(mp);
            ScreenSpaceDrawing.DrawRectFill(cancelRect, hoverCancel ? new Color(0.75f, 0.22f, 0.22f, 0.9f) : new Color(0.35f, 0.15f, 0.15f, 0.85f));
            ScreenSpaceDrawing.DrawRectBorder(cancelRect, border, 1f);
            GUI.Label(cancelRect, Translate("Cancel"), ScreenSpaceDrawing.FloatingLabelStyle);

            if (e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                if (hoverDone)
                {
                    e.Use();
                    ConfirmSession();
                }
                else if (hoverCancel)
                {
                    e.Use();
                    CancelSession();
                }
            }
        }
        else
        {
            GUI.Label(bannerRect, setting.GetBannerText(), ScreenSpaceDrawing.BannerLabelStyle);
        }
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
