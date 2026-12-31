using UnityEngine;
using Magnetar_Client.Api;
using Magnetar_Client.Utils;
using Magnetar_Client.UI.Themes;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Core;
using Magnetar_Client.UI;
using static Magnetar_Client.NEF.Data.NEFRecipes;
using static Magnetar_Client.Utils.Magnetar_Logger;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.NEF;

public static partial class NEFGUI
{
    public static bool showUsagesView;
    private static bool firstLoad = true;
    private static RecipeEntity? _hoveredEntity;

    public static void DrawNEFWindow(int windowID)
    {
        Color prevColor = GUI.color;
        Color prevContentColor = GUI.contentColor;
        float currentAlpha = AnimationHandler.CurrentEasedAlpha;

        GUI.color = new Color(prevColor.r, prevColor.g, prevColor.b, prevColor.a * currentAlpha);
        GUI.contentColor = new Color(prevContentColor.r, prevContentColor.g, prevContentColor.b, prevContentColor.a * currentAlpha);

        try
        {
            if (firstLoad)
            {
                firstLoad = false;
                NEFData.PerformSearch();
            }

            if (NEFData.currentPyramidRoots.Count > 0 && Mathf.Abs(NEFData.lastCalculatedScale - GUIManager.ScaleSetting.Value) > 0.001f)
            {
                NEFData.RelayoutCurrentTrees();
            }

            Event e = Event.current;

            if (e.type == EventType.Repaint)
            {
                _hoveredEntity = null;
            }

#if ANDROID
            UpdateMobileLongPress(e);
#endif

            float rightPanelWidth = NEFManager.windowRect.width * 0.3f;
            float titleFontSize = ThemeManager.CategoryWindowStyle != null ? ThemeManager.CategoryWindowStyle.fontSize : GUIManager.S(18f);
            float topIndent = Mathf.Max(GUIManager.S(48f), titleFontSize + GUIManager.S(18f));

            float pad = GUIManager.S(10f);
            float leftPanelWidth = NEFManager.windowRect.width - rightPanelWidth - (pad * 3f);
            float contentHeight = NEFManager.windowRect.height - topIndent - pad;

            Rect pyramidBoxRect = new(pad, topIndent, leftPanelWidth, contentHeight);
            Rect rightPanelRect = new(pad + leftPanelWidth + pad, topIndent, rightPanelWidth, contentHeight);

            // 1. Draw Left Panel (Visualizer or Usages)
            GUI.Box(pyramidBoxRect, "", ThemeManager.CategoryWindowStyle);
            if (showUsagesView)
            {
                DrawUsagesView(pyramidBoxRect, e);
            }
            else
            {
                DrawVisualizerView(pyramidBoxRect, leftPanelWidth, pad, e);
            }

            // 2. Draw Right Panel (Search & Entity Grid)
            DrawSearchAndGridPanel(rightPanelRect, rightPanelWidth, e);

            // 3. Hotkey: press H while hovering a plant node to open its Almanac entry
            if (e.type == EventType.KeyDown &&
                e.keyCode == KeyCode.H &&
                !DrawSetting.IsTextFieldFocused() &&
                !DrawSetting.IsFocused &&
                _hoveredEntity.HasValue)
            {
                if (TryOpenPlantAlmanac(_hoveredEntity.Value))
                {
                    e.Use();
                }
            }
        }
        finally
        {
            GUI.color = prevColor;
            GUI.contentColor = prevContentColor;
        }
    }

    private static void TrackHoveredNode(Rect rect, RecipeEntity entity)
    {
        Event e = Event.current;
        if (e != null && e.type == EventType.Repaint && rect.Contains(e.mousePosition))
        {
            _hoveredEntity = entity;
        }
    }

    private static bool TryOpenPlantAlmanac(RecipeEntity entity)
    {
        if (entity.IsNothing || entity.IsZombie) return false;

        try
        {
            if (GameAPP.UIManager == null || GameAPP.canvasUp == null)
            {
                DebugLogger.Warning("[NEF] Cannot open Almanac: GameAPP UI manager or canvasUp is null.");
                return false;
            }

            // Close Magnetar GUI before pushing the Almanac UI
            ClientConfig.showgui = false;
            DrawSetting.ResetInputBind();
            SaveLoad.Save();
            Actions.Invoke_OnMenuClosed();
            Input.ResetInputAxes();

            BaseMenu menu = GameAPP.UIManager.Push(UIType.AlmanacPlantMenu, GameAPP.canvasUp, false);
            AlmanacPlantMenu plantMenu = menu != null ? menu.TryCast<AlmanacPlantMenu>() : null;
            if (plantMenu != null && plantMenu.window != null)
            {
                plantMenu.window.InitWindow((PlantType)entity.Id);
            }

            return true;
        }
        catch (System.Exception ex)
        {
            DebugLogger.Error($"[NEF] Failed to open Almanac for plant ID {entity.Id}: {ex.Message}");
            return false;
        }
    }
}