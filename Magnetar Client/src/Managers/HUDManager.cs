using static Magnetar_Client.Utils.Translator;
using Magnetar_Client.Api;
using Magnetar_Client.Core.HUDManager_;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Utils;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core;

/// <summary>
/// Manages the HUD Configuration window.
/// </summary>
public static class HUDManager
{
    /// <summary>
    /// Animation Group
    /// </summary>
    public static class Animation
    {
        public const string Group = "HUD";
        public const string ViewMain = "Controls";
        public const string ViewSelector = "Selector";
        public const string ViewButtons = "Buttons";
    }
    
    public static bool IsInitialized { get; private set; }
    public static bool Enabled = true;
    public static bool forceShow { get; set; }
    public static bool IsSelectingElements => AnimationHandler.GetViewAlpha(Animation.Group, Animation.ViewSelector) > 0.001f;
    public static bool IsManagingButtons => AnimationHandler.GetViewAlpha(Animation.Group, Animation.ViewButtons) > 0.001f;
    public static bool showBackground;
    public static bool useRgbFontColor;

    private const float BaseElementHeight = 25f;
    public static float elementHeight => GUIManager.S(BaseElementHeight);

    public static void Init()
    {
        if (IsInitialized) return;

        AnimationHandler.SetViewImmediate(Animation.Group, Animation.ViewMain, 1.0f);
        AnimationHandler.SetViewImmediate(Animation.Group, Animation.ViewSelector, 0.0f);
        AnimationHandler.SetViewImmediate(Animation.Group, Animation.ViewButtons, 0.0f);

        ServiceRegistry.Register(new HUDManagerService());

        HUDRenderer.Init();

        TabType.HUD.OnDeselected = () =>
        {
            MultiSelectTabStorage.SaveState(TabType.HUD);
        };

        TabType.HUD.OnSelected = () =>
        {
            MultiSelectTabStorage.RestoreState(TabType.HUD);
        };

        SaveLoad.RegisterHandler(new HUDSaveHandler());

        IsInitialized = true;
        Translator.InvalidateBlacklist();
        Translator.LinkHudTranslations();

        DebugLogger.Msg("Initialized HUD Manager");
    }

    public static void ExitLayoutMode()
    {
        forceShow = false;
        ClientConfig.showgui = true;
        AnimationHandler.SnapToVisible();
        AnimationHandler.SwitchView(Animation.Group, Animation.ViewMain);

        SaveLoad.Save();
        DrawSetting.ResetInputBind();
        Input.ResetInputAxes();
    }

    public static void OnClose()
    {
        AnimationHandler.SwitchView(Animation.Group, Animation.ViewMain);
        DrawSetting.activeMultiSelect = null;
    }

    public static void RenderDimBackground()
    {
        float currentAlpha = forceShow ? 1.0f : AnimationHandler.CurrentEasedDimAlpha;
        if (currentAlpha <= 0.001f) return;

        Event e = Event.current;
        if (e == null) return;

        if (e.type == EventType.Repaint)
        {
            var dimMod = Modules.DimBackground.instance;
            int mode = dimMod?.ModeSetting?.Value ?? Modules.DimBackground.ModeDim;
            GUIStyle blurStyle = dimMod?.BlurStyle;
            bool drawBlur = mode != Modules.DimBackground.ModeDim && blurStyle != null;
            bool drawDim = (mode != Modules.DimBackground.ModeBlur || !drawBlur) && ThemeManager.DimBackgroundStyle != null;

            if (drawBlur || drawDim)
            {
                Matrix4x4 prevMatrix = GUI.matrix;
                Color prevColor = GUI.color;

                GUI.matrix = Matrix4x4.identity;

                if (drawBlur)
                {
                    GUI.color = new Color(1f, 1f, 1f, currentAlpha);
                    GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "", blurStyle);
                }

                if (drawDim)
                {
                    float dimAlpha = (mode == Modules.DimBackground.ModeBoth && drawBlur)
                        ? currentAlpha * (dimMod?.DimOpacitySetting?.Value ?? 0.45f)
                        : currentAlpha;
                    GUI.color = new Color(1f, 1f, 1f, dimAlpha);
                    GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "", ThemeManager.DimBackgroundStyle);
                }

                GUI.color = prevColor;
                GUI.matrix = prevMatrix;
            }
        }

        if (e.type == EventType.MouseDown && DrawSetting.ActiveSliderId == -1 && DrawSetting.ActiveDropdownId == -1)
        {
            DrawSetting.ResetInputBind();
            GUIUtility.keyboardControl = 0;
            GUI.FocusControl(null);
            Input.ResetInputAxes();
        }
    }

    public static void RenderControlsWindow()
    {
        GUIStyle windowBgStyle = ThemeManager.SettingsWndowBgStyle;

        HUDSelectorDrawer.Render(windowBgStyle);
        HUDButtonsDrawer.Render(windowBgStyle);
        HUDControlsDrawer.Render(windowBgStyle);
    }

    public static void Render()
    {
        try
        {
            Event e = Event.current;

            // ONLY handle Escape if in Edit Layout mode OR currently on the HUD tab
            if (forceShow && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                ExitLayoutMode();
                e.Use();
            }
            else if (ClientConfig.CurrentTab == TabType.HUD && (IsSelectingElements || IsManagingButtons) && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                OnClose();
                e.Use();
            }

            RenderModCredit();
            RenderDimBackground();

            if (forceShow)
            {
                DrawExitLayoutButton();
            }

            HUDRenderer.RenderOverlay();
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[HUDManager] Fatal error inside HUDManager.Render: {ex}");
        }
    }

    private static void DrawExitLayoutButton()
    {
        if (GUIManager.ShowMobileButtons)
        {
            Event e = Event.current;
            float btnWidth = GUIManager.S(180f);
            float btnHeight = GUIManager.S(36f);
            Rect exitRect = new((ClientConfig.NativeWidth - btnWidth) / 2f, GUIManager.S(16f), btnWidth, btnHeight);

            bool isHovered = exitRect.Contains(e.mousePosition);

            GUI.Box(exitRect, Translate("Exit Layout"), ThemeManager.CloseButtonStyle);

            if (e.type == EventType.MouseDown && e.button == 0 && isHovered)
            {
                ExitLayoutMode();
                e.Use();
            }
        }
    }

    public static void OnLanguageChange()
    {
        HudTranslationHandler.OnLanguageChanged();

        if (HUDRenderer.HudToggles?.Options == null) return;

        HUDRenderer.HudToggles.CustomNames ??= new Dictionary<string, string>();

        foreach (var element in HUDRenderer.Elements)
        {
            if (element == null) continue;

            if (element is OnScreenButtonElement btn)
            {
                string btnLabel = $"{Translate("Button")}: {btn.DisplayLabel}";
                HUDRenderer.HudToggles.Options[element.Name] = btnLabel;
                HUDRenderer.HudToggles.CustomNames[element.Name] = btnLabel;
                continue;
            }

            string translated = Translate(element.Name);

            HUDRenderer.HudToggles.Options[element.Name] = translated;
            HUDRenderer.HudToggles.CustomNames[element.Name] = translated;
        }
    }

    private static readonly string _creditText = "Magnetar Client <color=white>by</color> <color=red>Tproplay</color>";
    private static GUIContent _creditContent;
    private static GUIStyle _creditStyle;
    private static float _creditWidth = -1f;

    public static void RenderModCredit()
    {
        if (!GUIManager.ShowMainMenuCredits) return;
        if (ClientConfig.showgui || HUDManager.forceShow) return;
        if (!GameData.StatusCheck.OnMainMenu && !GameData.StatusCheck.OnPUMainMenu) return;

        _creditContent ??= new GUIContent(_creditText);
        if (_creditStyle == null)
        {
            _creditStyle = new GUIStyle
            {
                alignment = TextAnchor.UpperRight,
                richText = true,
                normal = { textColor = Color.white },
                fontStyle = FontStyle.Bold,
                fontSize = (int)ClientConfig.NativeHeight / 36
            };
            _creditWidth = _creditStyle.CalcSize(_creditContent).x;
        }

        Rect rect = new() { x = ClientConfig.NativeWidth * 0.995f - _creditWidth, width = _creditWidth };

        GUIHelper.DrawBoxWithOutlinedText(rect, _creditText, _creditStyle, GUIHelper.RainbowColor, Color.black);
    }

    public static void RegisterElement(Type element)
    {
        HUDRenderer.RegisterElement(element);
    }

    private class HUDManagerService : IUpdatable, ICloseHandler, ILanguageAware, IRenderable, IMenuRenderable
    {
        public string Name => "HUDManager";
        public int Priority => ServicePriority.HUD;
        public void OnUpdate() => HUDRenderer.UpdateElements();

        public bool CanClose()
        {
            if (ClientConfig.CurrentTab == TabType.HUD)
            {
                return !HUDManager.forceShow && !HUDManager.IsSelectingElements && !HUDManager.IsManagingButtons;
            }
            return true;
        }

        public bool OnEscapePressed()
        {
            // Escape guard: do not consume event if user is on another tab
            if (ClientConfig.CurrentTab != TabType.HUD) return false;

            if (HUDManager.forceShow)
            {
                ExitLayoutMode();
                return true;
            }

            if (HUDManager.IsSelectingElements || HUDManager.IsManagingButtons)
            {
                HUDManager.OnClose();
                DrawSetting.ResetInputBind();
                Input.ResetInputAxes();
                return true;
            }

            return false;
        }

        public void OnLanguageChanged() => HUDManager.OnLanguageChange();

        public void OnGUI() { HUDManager.Render(); }
        public void OnMenuGUI()
        {
            AnimationHandler.RenderWithTabAlpha(TabType.HUD, RenderControlsWindow);
        }
    }

    #region HUD Save Handler Implementation

    public class HUDSaveHandler : ISaveHandler
    {
        public string SectionKey => "HUD";

        public object ExportData()
        {
            var data = new HUDSaveData
            {
                Enabled = HUDManager.Enabled,
                ShowBackground = HUDManager.showBackground,
                UseRgbFontColor = HUDManager.useRgbFontColor,
                SelectedElements = HUDRenderer.HudToggles?.SelectedValues?.ToList() ?? new List<string>(),
                OnScreenButtons = OnScreenButtonManager.ExportAll()
            };

            if (HUDRenderer.Elements != null)
            {
                foreach (var el in HUDRenderer.Elements)
                {
                    if (el != null && !string.IsNullOrEmpty(el.Name))
                        data.Positions[el.Name] = el.Bounds;
                }
            }

            return data;
        }

        public void ImportData(JToken token)
        {
            if (token == null) return;

            // 1. Enabled & Background states (checking both new and legacy keys)
            if (token["Enabled"] != null) HUDManager.Enabled = token["Enabled"].Value<bool>();
            else if (token["HudEnabled"] != null) HUDManager.Enabled = token["HudEnabled"].Value<bool>();

            if (token["ShowBackground"] != null) HUDManager.showBackground = token["ShowBackground"].Value<bool>();

            if (token["UseRgbFontColor"] != null) HUDManager.useRgbFontColor = token["UseRgbFontColor"].Value<bool>();
            else if (token["RgbFontColor"] != null) HUDManager.useRgbFontColor = token["RgbFontColor"].Value<bool>();

            // 1.5 On-Screen Buttons (import before SelectedElements & Positions so they register in HUDRenderer)
            if (token["OnScreenButtons"] != null)
            {
                var buttons = token["OnScreenButtons"].ToObject<List<OnScreenButtonData>>();
                OnScreenButtonManager.ImportAll(buttons);
            }
            else
            {
                OnScreenButtonManager.ClearAll();
            }

            // 2. Selected Elements
            JToken selectedToken = token["SelectedElements"] ?? token["SelectedHudElements"];
            if (selectedToken != null && HUDRenderer.HudToggles != null)
            {
                var selectedSet = new HashSet<string>();
                if (selectedToken is JArray array)
                {
                    foreach (var item in array)
                    {
                        if (item.Type == JTokenType.String)
                        {
                            var strVal = item.Value<string>();
                            if (!string.IsNullOrEmpty(strVal))
                                selectedSet.Add(strVal);
                        }
                        else if (item.Type == JTokenType.Integer)
                        {
                            int winId = item.Value<int>();
                            var el = HUDRenderer.Elements?.FirstOrDefault(e => e.WindowId == winId);
                            if (el != null && !string.IsNullOrEmpty(el.Name))
                                selectedSet.Add(el.Name);
                        }
                    }
                }
                HUDRenderer.HudToggles.SelectedValues = selectedSet;
            }

            // 3. Positions
            JToken posToken = token["Positions"] ?? token["HudPositions"];
            if (posToken != null && HUDRenderer.Elements != null)
            {
                var posDict = posToken.ToObject<Dictionary<string, SaveLoadData.SimpleRect>>();
                if (posDict != null)
                {
                    foreach (var el in HUDRenderer.Elements)
                    {
                        if (el != null && !string.IsNullOrEmpty(el.Name) && posDict.TryGetValue(el.Name, out var rect))
                        {
                            el.Bounds = rect;
                        }
                    }
                }
            }
        }

        public void ResetToDefault()
        {
            HUDManager.Enabled = true;
            HUDManager.showBackground = false;
            HUDManager.useRgbFontColor = false;
            OnScreenButtonManager.ClearAll();
        }
    }

    public class HUDSaveData
    {
        public bool Enabled = true;
        public bool ShowBackground;
        public bool UseRgbFontColor;
        public List<string> SelectedElements = new();
        public Dictionary<string, SaveLoadData.SimpleRect> Positions = new();
        public List<OnScreenButtonData> OnScreenButtons = new();
    }

    #endregion
}