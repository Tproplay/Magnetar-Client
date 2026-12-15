using UnityEngine;

namespace Magnetar_Client.UI.WindowDrawing;

public static partial class DrawSetting
{
    /// <summary>
    /// Gets or sets the vertical scroll position of the currently open dropdown list.
    /// </summary>
    public static float dropdownScrollY;

    /// <summary>
    /// Gets or sets the bounding rectangle of the currently open dropdown list in parent window coordinates.
    /// </summary>
    public static Rect ActiveDropdownWindowRect { get; set; } = Rect.zero;

    /// <summary>
    /// Vertical offset of the current scrollable group inside the active window.
    /// </summary>
    public static float CurrentWindowGroupOffsetY { get; set; } = 0f;

    /// <summary>
    /// Inertial scrolling velocity for dropdown menus.
    /// </summary>
    public static float dropdownScrollVelocity;

    /// <summary>
    /// Whether the user is currently touch-swiping the dropdown list.
    /// </summary>
    public static bool dropdownIsSwiping;

    /// <summary>
    /// The index of the dropdown item candidate clicked on touch down.
    /// </summary>
    public static int dropdownCandidateIndex = -1;

    /// <summary>
    /// The starting touch position when interaction begins on a dropdown.
    /// </summary>
    public static Vector2 dropdownTouchStart;

    /// <summary>
    /// The initial scroll offset when touch interaction begins.
    /// </summary>
    public static float dropdownTouchStartScroll;

    /// <summary>
    /// The previous touch Y coordinate for calculating swipe velocity.
    /// </summary>
    public static float dropdownLastTouchY;

    /// <summary>
    /// The unscaled time when the previous touch sample was recorded.
    /// </summary>
    public static float dropdownLastTouchTime;

    /// <summary>
    /// Resets all dropdown interaction and scroll tracking states.
    /// </summary>
    public static void ResetDropdownState()
    {
        ActiveDropdownId = -1;
        ActiveDropdownWindowRect = Rect.zero;
        dropdownScrollVelocity = 0f;
        dropdownIsSwiping = false;
        dropdownCandidateIndex = -1;
    }
}
