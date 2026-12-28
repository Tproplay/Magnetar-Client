using HarmonyLib;
using Magnetar_Client.Api;
using UnityEngine;
using UnityEngine.UI;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.UI;

/// <summary>
/// Helper to disable game's input while client's gui is open
/// </summary>
public static class LockUI
{
    /// <summary>
    /// Block Input.GetKeyDown
    /// </summary>
    public static bool BlockKeys { get; set; }

    [HarmonyPatch(typeof(Input))]
    static class BlockKeysPatch
    {
        [HarmonyPatch("GetKeyDown", new[] { typeof(KeyCode) })]
        [HarmonyPrefix]
        static bool Prefix(KeyCode key, ref bool __result)
        {
            if (BlockKeys)
            {
                __result = false;
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Disables Canvas Click detection
    /// </summary>
    public static bool BlockCanvas 
    {
        get => _blockCanvas;
        set
        {
            _blockCanvas = value;
            if (GameAPP.canvas != null)
                LockCanvas(GameAPP.canvas.GetComponent<Canvas>(), value);

            if (GameAPP.canvasUp != null)
                LockCanvas(GameAPP.canvasUp.GetComponent<Canvas>(), value);
        }
    }
    static bool _blockCanvas = false;

    static void LockCanvas(Canvas canvas, bool locked)
    {
        if (canvas == null) return;

        CanvasGroup group = canvas.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = canvas.gameObject.AddComponent<CanvasGroup>();
        }

        group.blocksRaycasts = !locked;
        group.interactable = !locked;

        GraphicRaycaster raycaster = canvas.GetComponent<GraphicRaycaster>();
        if (raycaster != null)
        {
            raycaster.enabled = !locked;
        }
    }

    static bool _lockCursor;
    static bool _bypassCursorLock;

    public static bool LockCursorTextureToDefault
    {
        get => _lockCursor;
        set
        {
            _lockCursor = value;
            if (_lockCursor)
            {
                CursorChange.SetDefaultCursor();
            }
        }
    }

    /// <summary>
    /// Applies the game's click cursor even when <see cref="LockCursorTextureToDefault"/> is active.
    /// </summary>
    internal static void ForceSetClickCursor()
    {
        _bypassCursorLock = true;
        try
        {
            CursorChange.SetClickCursor();
        }
        finally
        {
            _bypassCursorLock = false;
        }
    }

    /// <summary>
    /// Restores the game's default cursor.
    /// </summary>
    internal static void ResetCursorToDefault()
    {
        CursorChange.SetDefaultCursor();
    }

    [HarmonyPatch(typeof(CursorChange))]
    static class CursorChangePatch
    {
        [HarmonyPatch(nameof(CursorChange.SetClickCursor))]
        [HarmonyPrefix]
        static bool SetClickCursorPrefix()
        {
            return _bypassCursorLock || !LockCursorTextureToDefault;
        }
    }

    static LockUI()
    {
        Actions.OnMenuOpen += () => LockCursorTextureToDefault = true;
        Actions.OnMenuClosed += () => LockCursorTextureToDefault = false;
    }
}