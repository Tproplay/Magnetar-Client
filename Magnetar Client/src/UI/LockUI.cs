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
    static List<Rect> _activeScreenRects = new();
    static List<Rect> _pendingScreenRects = new();
    static bool _collectingRects;

    /// <summary>
    /// True when either the whole canvas is locked (e.g. Dim Background) or the pointer/touch is over a tracked GUI window.
    /// </summary>
    public static bool IsInputBlocked => BlockCanvas || IsPointerOverTrackedRect();

    /// <summary>
    /// Begins collecting interactive GUI window rects for the current Repaint pass.
    /// </summary>
    public static void BeginGUIRects()
    {
        if (Event.current?.type != EventType.Repaint) return;
        _pendingScreenRects.Clear();
        _collectingRects = true;
    }

    /// <summary>
    /// Registers an interactive window rect (in the caller's current <see cref="GUI.matrix"/> space)
    /// so pointer and touch input inside it is blocked from bleeding into the game even when Dim Background is off.
    /// </summary>
    public static void TrackWindowRect(Rect guiRect)
    {
        if (!_collectingRects || guiRect.width <= 0f || guiRect.height <= 0f) return;

        Matrix4x4 matrix = GUI.matrix;
        Vector3 min = matrix.MultiplyPoint3x4(new Vector3(guiRect.xMin, guiRect.yMin, 0f));
        Vector3 max = matrix.MultiplyPoint3x4(new Vector3(guiRect.xMax, guiRect.yMax, 0f));

        float xMin = Mathf.Min(min.x, max.x);
        float yMin = Mathf.Min(min.y, max.y);
        float xMax = Mathf.Max(min.x, max.x);
        float yMax = Mathf.Max(min.y, max.y);

        _pendingScreenRects.Add(Rect.MinMaxRect(xMin, yMin, xMax, yMax));
    }

    /// <summary>
    /// Publishes the rects collected during this Repaint pass for input blocking checks.
    /// </summary>
    public static void EndGUIRects()
    {
        if (!_collectingRects) return;
        _collectingRects = false;

        var temp = _activeScreenRects;
        _activeScreenRects = _pendingScreenRects;
        _pendingScreenRects = temp;
    }

    public static bool IsPointerOverTrackedRect()
    {
        int rectCount = _activeScreenRects.Count;
        if (rectCount == 0) return false;

        float screenH = Screen.height;
        Vector3 rawMouse = Input.mousePosition;
        Vector2 mouseGui = new(rawMouse.x, screenH - rawMouse.y);

        for (int i = 0; i < rectCount; i++)
        {
            if (_activeScreenRects[i].Contains(mouseGui))
                return true;
        }

        int touchCount = Input.touchCount;
        for (int t = 0; t < touchCount; t++)
        {
            Vector2 rawTouch = Input.GetTouch(t).position;
            Vector2 touchGui = new(rawTouch.x, screenH - rawTouch.y);

            for (int i = 0; i < rectCount; i++)
            {
                if (_activeScreenRects[i].Contains(touchGui))
                    return true;
            }
        }

        return false;
    }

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
            if (!IsInputBlocked) return true;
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
        static bool Prefix() => !IsInputBlocked;
    }

    [HarmonyPatch(typeof(PhysicsRaycaster), nameof(PhysicsRaycaster.Raycast),
        new[] { typeof(PointerEventData), typeof(Il2CppSystem.Collections.Generic.List<RaycastResult>) })]
    static class BlockPhysicsRaycasterPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !IsInputBlocked;
    }

    [HarmonyPatch(typeof(Physics2DRaycaster), nameof(Physics2DRaycaster.Raycast),
        new[] { typeof(PointerEventData), typeof(Il2CppSystem.Collections.Generic.List<RaycastResult>) })]
    static class BlockPhysics2DRaycasterPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !IsInputBlocked;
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
        static bool Prefix() => !IsInputBlocked;
    }

    /// <summary>
    /// Blocks Classic in-game board/seedbank/tool input polling while the canvas is locked.
    /// </summary>
    [HarmonyPatch(typeof(Mouse), nameof(Mouse.Update))]
    static class BlockMouseUpdatePatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !IsInputBlocked;
    }

    /// <summary>
    /// Blocks Parallel Universe (NewPVZ) in-game board/seedbank/tool input polling while the canvas is locked.
    /// </summary>
    [HarmonyPatch(typeof(PuBoardInput), nameof(PuBoardInput.OnUpdate))]
    static class BlockPuBoardInputPatch
    {
        [HarmonyPrefix]
        static bool Prefix() => !IsInputBlocked;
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