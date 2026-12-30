using Il2CppInterop.Runtime;
using Magnetar_Client.Core;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using System;
using UnityEngine;
using static Magnetar_Client.Utils.Translator;

namespace Magnetar_Client.UI;

/// <summary>
/// Reusable IL2CPP-safe IMGUI HSV + Alpha + Preset + Hex color picker widget.
/// </summary>
public sealed class ColorPickerWidget
{
    private float _hue;
    private float _sat = 1f;
    private float _val = 1f;
    private float _alpha = 1f;

    private float _cachedSvHue = -1f;
    private Texture2D _svTex;
    private GUIStyle _svStyle;

    private static Texture2D _hueTex;
    private static GUIStyle _hueStyle;
    private static Texture2D _alphaTex;
    private static GUIStyle _alphaStyle;

    private static readonly Color[] PresetColors =
    {
        new(1f, 0.24f, 0.24f, 1f),
        new(1f, 0.58f, 0.15f, 1f),
        new(1f, 0.88f, 0.20f, 1f),
        new(0.22f, 0.85f, 0.35f, 1f),
        new(0.18f, 0.82f, 0.90f, 1f),
        new(0.28f, 0.52f, 1f, 1f),
        new(0.68f, 0.28f, 1f, 1f),
        Color.white
    };

    public void SyncFromColor(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        if (s > 0.001f) _hue = h;
        _sat = s;
        _val = v;
        _alpha = c.a;
    }

    public static Vector2 CalculateSize(bool showAlpha, bool showReset = true)
    {
        float pad = GUIManager.S(8f);
        float svSize = GUIManager.S(144f);
        float barH = GUIManager.S(14f);
        float swatchSize = GUIManager.S(15f);
        float footerH = GUIManager.S(24f);

        float w = svSize + pad * 2f;
        float h = pad + svSize + pad + barH + pad
            + (showAlpha ? barH + pad : 0f)
            + swatchSize + pad + footerH + pad;
        return new Vector2(w, h);
    }

    public void Draw(
        Rect popupRect,
        Color currentColor,
        Color borderColor,
        Action<Color> onColorChanged,
        Action onReset = null,
        bool showAlpha = true,
        bool showReset = true,
        string resetLabel = "Reset",
        bool localCoords = false)
    {
        float pad = GUIManager.S(8f);
        float svSize = GUIManager.S(144f);
        float barH = GUIManager.S(14f);
        float swatchSize = GUIManager.S(15f);
        float footerH = GUIManager.S(24f);

        Rect drawRect = localCoords ? new Rect(0f, 0f, popupRect.width, popupRect.height) : popupRect;

        ScreenSpaceDrawing.DrawRectFill(drawRect, new Color(0.08f, 0.08f, 0.12f, 0.96f));
        ScreenSpaceDrawing.DrawRectBorder(drawRect, borderColor, 1.5f);

        Event e = Event.current;
        Vector2 mp = e != null ? e.mousePosition : Vector2.zero;
        bool mouseDownOrDrag = e != null && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0;

        float y = drawRect.y + pad;

        // 1. SV 2D Gradient Box
        Rect svRect = new(drawRect.x + pad, y, svSize, svSize);
        GUI.Box(svRect, "", GetSvStyle(_hue));
        ScreenSpaceDrawing.DrawRectBorder(svRect, new Color(0.2f, 0.2f, 0.25f, 1f), 1f);

        if (mouseDownOrDrag && svRect.Contains(mp))
        {
            _sat = Mathf.Clamp01((mp.x - svRect.x) / svRect.width);
            _val = Mathf.Clamp01(1f - (mp.y - svRect.y) / svRect.height);
            EmitColor(onColorChanged, showAlpha);
            e.Use();
        }

        Color previewRgb = Color.HSVToRGB(_hue, _sat, _val);
        Vector2 svCursor = new(svRect.x + _sat * svRect.width, svRect.y + (1f - _val) * svRect.height);
        ScreenSpaceDrawing.DrawHandle(svCursor, GUIManager.S(9f), previewRgb, Color.white, 1.5f);
        y += svSize + pad;

        // 2. Hue Rainbow Bar
        Rect hueRect = new(drawRect.x + pad, y, svSize, barH);
        GUI.Box(hueRect, "", GetHueStyle());
        ScreenSpaceDrawing.DrawRectBorder(hueRect, new Color(0.2f, 0.2f, 0.25f, 1f), 1f);

        if (mouseDownOrDrag && hueRect.Contains(mp))
        {
            _hue = Mathf.Clamp01((mp.x - hueRect.x) / hueRect.width);
            EmitColor(onColorChanged, showAlpha);
            e.Use();
        }

        float hueCursorX = hueRect.x + _hue * hueRect.width;
        ScreenSpaceDrawing.DrawRectFill(new Rect(hueCursorX - 2f, hueRect.y - 1f, 4f, hueRect.height + 2f), Color.white);
        y += barH + pad;

        // 3. Alpha Bar (optional)
        if (showAlpha)
        {
            Rect alphaRect = new(drawRect.x + pad, y, svSize, barH);
            ScreenSpaceDrawing.DrawRectFill(alphaRect, new Color(0.14f, 0.14f, 0.18f, 1f));
            Color prev = GUI.color;
            GUI.color = new Color(previewRgb.r, previewRgb.g, previewRgb.b, 1f);
            GUI.Box(alphaRect, "", GetAlphaStyle());
            GUI.color = prev;
            ScreenSpaceDrawing.DrawRectBorder(alphaRect, new Color(0.2f, 0.2f, 0.25f, 1f), 1f);

            if (mouseDownOrDrag && alphaRect.Contains(mp))
            {
                _alpha = Mathf.Clamp01((mp.x - alphaRect.x) / alphaRect.width);
                EmitColor(onColorChanged, true);
                e.Use();
            }

            float alphaCursorX = alphaRect.x + _alpha * alphaRect.width;
            ScreenSpaceDrawing.DrawRectFill(new Rect(alphaCursorX - 2f, alphaRect.y - 1f, 4f, alphaRect.height + 2f), Color.white);
            y += barH + pad;
        }

        // 4. Preset Swatches
        float swatchGap = (svSize - PresetColors.Length * swatchSize) / Mathf.Max(1, PresetColors.Length - 1);
        for (int i = 0; i < PresetColors.Length; i++)
        {
            Rect sRect = new(drawRect.x + pad + i * (swatchSize + swatchGap), y, swatchSize, swatchSize);
            ScreenSpaceDrawing.DrawRectFill(sRect, PresetColors[i]);
            ScreenSpaceDrawing.DrawRectBorder(sRect, new Color(0.2f, 0.2f, 0.25f, 1f), 1f);
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && sRect.Contains(mp))
            {
                Color chosen = PresetColors[i];
                if (showAlpha) chosen.a = _alpha;
                SyncFromColor(chosen);
                onColorChanged?.Invoke(chosen);
                e.Use();
            }
        }
        y += swatchSize + pad;

        // 5. Footer: Hex readout + optional Reset button
        float resetW = showReset ? GUIManager.S(58f) : 0f;
        float hexW = showReset ? svSize - resetW - GUIManager.S(6f) : svSize;
        Rect hexRect = new(drawRect.x + pad, y, hexW, footerH);

        string hex = ThemeData.ColorToHex(currentColor, showAlpha);
        GUI.Box(hexRect, hex, ThemeManager.SettingOff);

        if (showReset)
        {
            Rect resetRect = new(hexRect.xMax + GUIManager.S(6f), y, resetW, footerH);
            GUI.Box(resetRect, Translate(resetLabel), ThemeManager.SettingOff);
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && resetRect.Contains(mp))
            {
                onReset?.Invoke();
                e.Use();
            }
        }
    }

    private void EmitColor(Action<Color> onColorChanged, bool showAlpha)
    {
        Color c = Color.HSVToRGB(_hue, _sat, _val);
        c.a = showAlpha ? _alpha : 1f;
        onColorChanged?.Invoke(c);
    }

    private GUIStyle GetSvStyle(float hue)
    {
        const int size = 64;
        if (_svTex == null)
        {
            _svTex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
        }

        if (_svStyle == null || _svStyle.normal.background == null)
        {
            _svStyle = new GUIStyle();
            _svStyle.normal.background = _svTex;
        }

        if (Mathf.Abs(_cachedSvHue - hue) > 0.002f)
        {
            _cachedSvHue = hue;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float s = x / (float)(size - 1);
                    pixels[y * size + x] = Color.HSVToRGB(hue, s, v);
                }
            }
            _svTex.SetPixels(pixels);
            _svTex.Apply();
        }
        return _svStyle;
    }

    private static GUIStyle GetHueStyle()
    {
        const int width = 128;
        if (_hueTex == null)
        {
            _hueTex = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            Color[] pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                pixels[x] = Color.HSVToRGB(x / (float)(width - 1), 1f, 1f);
            }
            _hueTex.SetPixels(pixels);
            _hueTex.Apply();
        }

        if (_hueStyle == null || _hueStyle.normal.background == null)
        {
            _hueStyle = new GUIStyle();
            _hueStyle.normal.background = _hueTex;
        }
        return _hueStyle;
    }

    private static GUIStyle GetAlphaStyle()
    {
        const int width = 64;
        if (_alphaTex == null)
        {
            _alphaTex = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            Color[] pixels = new Color[width];
            for (int x = 0; x < width; x++)
            {
                pixels[x] = new Color(1f, 1f, 1f, x / (float)(width - 1));
            }
            _alphaTex.SetPixels(pixels);
            _alphaTex.Apply();
        }

        if (_alphaStyle == null || _alphaStyle.normal.background == null)
        {
            _alphaStyle = new GUIStyle();
            _alphaStyle.normal.background = _alphaTex;
        }
        return _alphaStyle;
    }
}

/// <summary>
/// Manages top-most floating <see cref="ColorPickerWidget"/> popups for <see cref="ColorSetting"/>
/// inside <c>GUI.Window</c>s without clipping.
/// </summary>
public static class ColorPickerPopupManager
{
    private const int PickerWindowId = 9998;

    private static readonly GUI.WindowFunction _cachedWindowDelegate =
        DelegateSupport.ConvertDelegate<GUI.WindowFunction>(new Action<int>(DrawPickerWindow));

    private static readonly ColorPickerWidget _widget = new();
    private static object _owner;
    private static Rect _anchorScreenRect;
    private static Func<Color> _getColor;
    private static Action<Color> _onColorChanged;
    private static Action _onReset;
    private static bool _showAlpha;
    private static Rect _currentWindowRect;

    public static bool IsOpen => _owner != null;

    public static bool IsOwner(object owner) => _owner != null && ReferenceEquals(_owner, owner);

    public static void Toggle(
        object owner,
        Rect anchorScreenRect,
        Func<Color> getColor,
        Action<Color> onColorChanged,
        Action onReset,
        bool showAlpha)
    {
        if (IsOwner(owner))
        {
            Close();
            return;
        }

        _owner = owner;
        _anchorScreenRect = anchorScreenRect;
        _getColor = getColor;
        _onColorChanged = onColorChanged;
        _onReset = onReset;
        _showAlpha = showAlpha;
        _widget.SyncFromColor(getColor != null ? getColor() : Color.white);
    }

    public static void Close()
    {
        _owner = null;
        _getColor = null;
        _onColorChanged = null;
        _onReset = null;
        _currentWindowRect = Rect.zero;
    }

    public static void Render()
    {
        if (!IsOpen) return;

        if (!AnimationHandler.ShouldRenderGUI || ScreenSpaceOverlayManager.IsActive)
        {
            Close();
            return;
        }

        Event e = Event.current;
        if (e != null && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            Close();
            e.Use();
            return;
        }

        Matrix4x4 prevMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;
        try
        {
            Vector2 size = ColorPickerWidget.CalculateSize(_showAlpha, showReset: true);
            float pad = 6f;
            float x = Mathf.Clamp(_anchorScreenRect.x, 6f, Mathf.Max(6f, Screen.width - size.x - 6f));
            float y = _anchorScreenRect.yMax + pad;
            if (y + size.y > Screen.height - 6f)
            {
                y = Mathf.Max(6f, _anchorScreenRect.y - size.y - pad);
            }

            _currentWindowRect = new Rect(x, y, size.x, size.y);

            if (e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                Vector2 screenMouse = ScreenSpaceDrawing.GetMouseScreenGUI();
                if (!_currentWindowRect.Contains(screenMouse) && !_anchorScreenRect.Contains(screenMouse))
                {
                    Close();
                    return;
                }
            }

            GUI.Window(PickerWindowId, _currentWindowRect, _cachedWindowDelegate, GUIContent.none, GUIStyle.none);
            LockUI.TrackWindowRect(_currentWindowRect);
            GUI.BringWindowToFront(PickerWindowId);
        }
        finally
        {
            GUI.matrix = prevMatrix;
        }
    }

    private static void DrawPickerWindow(int id)
    {
        if (!IsOpen) return;
        Color current = _getColor != null ? _getColor() : Color.white;
        Color border = ThemeData.AccentColor.a > 0.1f ? ThemeData.AccentColor : Color.white;
        _widget.Draw(
            _currentWindowRect,
            current,
            border,
            c => _onColorChanged?.Invoke(c),
            () =>
            {
                _onReset?.Invoke();
                if (_getColor != null) _widget.SyncFromColor(_getColor());
            },
            showAlpha: _showAlpha,
            showReset: true,
            resetLabel: "Reset",
            localCoords: true);
    }
}
