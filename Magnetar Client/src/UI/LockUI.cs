using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Magnetar_Client.Api;
using UnityEngine;
using UnityEngine.EventSystems;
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

            SetAllRaycastersLocked(value);
        }
    }
    static bool _blockCanvas = false;
    static readonly List<BaseRaycaster> _disabledRaycasters = new();

    static void SetAllRaycastersLocked(bool locked)
    {
        if (locked)
        {
            var raycasters = UnityEngine.Object.FindObjectsOfType<BaseRaycaster>();
            if (raycasters == null) return;

            for (int i = 0; i < raycasters.Length; i++)
            {
                BaseRaycaster raycaster = raycasters[i];
                if (raycaster != null && raycaster.enabled)
                {
                    raycaster.enabled = false;
                    _disabledRaycasters.Add(raycaster);
                }
            }
        }
        else
        {
            for (int i = 0; i < _disabledRaycasters.Count; i++)
            {
                BaseRaycaster raycaster = _disabledRaycasters[i];
                if (raycaster != null)
                {
                    raycaster.enabled = true;
                }
            }
            _disabledRaycasters.Clear();
        }
    }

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

    /// <summary>
    /// Blocks EventSystem raycast queries at the single funnel across all canvases (including NewPVZ)
    /// while keeping EventSystem.current non-null so game scripts don't hit NullReferenceException.
    /// </summary>
    [HarmonyPatch(typeof(EventSystem), nameof(EventSystem.RaycastAll))]
    static class BlockEventSystemRaycastAllPatch
    {
        [HarmonyPrefix]
        static bool Prefix(Il2CppSystem.Collections.Generic.List<RaycastResult> raycastResults)
        {
            if (!BlockCanvas) return true;
            raycastResults?.Clear();
            return false;
        }
    }

    /// <summary>
    /// Blocks EventSystem UI raycasts across all canvases (including NewPVZ and nested canvases)
    /// while keeping EventSystem.current non-null so game scripts don't hit NullReferenceException.
    /// </summary>
    [HarmonyPatch(typeof(GraphicRaycaster), nameof(GraphicRaycaster.Raycast),
        new[] { typeof(PointerEventData), typeof(Il2CppSystem.Collections.Generic.List<RaycastResult>) })]
    static class BlockGraphicRaycasterPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
    }

    [HarmonyPatch(typeof(PhysicsRaycaster), nameof(PhysicsRaycaster.Raycast),
        new[] { typeof(PointerEventData), typeof(Il2CppSystem.Collections.Generic.List<RaycastResult>) })]
    static class BlockPhysicsRaycasterPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
    }

    [HarmonyPatch(typeof(Physics2DRaycaster), nameof(Physics2DRaycaster.Raycast),
        new[] { typeof(PointerEventData), typeof(Il2CppSystem.Collections.Generic.List<RaycastResult>) })]
    static class BlockPhysics2DRaycasterPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
    }

    /// <summary>
    /// Blocks legacy Collider/Collider2D OnMouse* events (UIButton, UIButton_mainMenu, CardUI, InGameTool, etc.).
    /// </summary>
    [HarmonyPatch]
    static class BlockSendMouseEventsPatch
    {
        static MethodBase _target;

        static bool Prepare()
        {
            Type type = typeof(Input).Assembly.GetType("UnityEngine.SendMouseEvents");
            _target = type != null ? AccessTools.Method(type, "DoSendMouseEvents") : null;
            return _target != null;
        }

        static MethodBase TargetMethod() => _target;

        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
    }

    /// <summary>
    /// Blocks Classic in-game board/seedbank/tool input polling while the canvas is locked.
    /// </summary>
    [HarmonyPatch(typeof(Mouse), nameof(Mouse.Update))]
    static class BlockMouseUpdatePatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
    }

    /// <summary>
    /// Blocks Parallel Universe (NewPVZ) in-game board/seedbank/tool input polling while the canvas is locked.
    /// </summary>
    [HarmonyPatch(typeof(PuBoardInput), nameof(PuBoardInput.OnUpdate))]
    static class BlockPuBoardInputPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !BlockCanvas;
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