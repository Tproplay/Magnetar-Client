using System;
using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using UnityEngine;

namespace Magnetar_Client.Modules;

public class DimBackground : Module
{
    public const int ModeDim = 0;
    public const int ModeBlur = 1;
    public const int ModeBoth = 2;

    // Mod Info
    public override string Name { get; set; } = "Dim Background";
    public override string Description { get; set; } = "Dims or blurs the background while the module window is open.";
    public override string SearchHints { get; set; } = "dimbackground transparentbackground backgrounddim " +
        "backgroundtransparent dimmedbackground bgdim bgtransparent dimbg transparentbg darkerbackground " +
        "lowopacitybackground glassbackground clearbackground seethroughbackground dimbackround dimbackgound " +
        "transperent transparant transparents transperantbg transparantbg dimbackgorund opacitymultiplier hidebackground " +
        "nobackground backgroundopacity backgroundalpha backgroundshade backgrounddarken backgroundblur";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Misc;

    public override bool Active { get; set; } = true;
    public override bool DefaultActive { get; } = true;

    // Mod Data
    public static DimBackground instance;

    public SelectSetting ModeSetting;
    public IntSetting BlurFpsSetting;
    public FloatSetting DimOpacitySetting;

    private Texture2D _blurTexture;
    private GUIStyle _blurStyle;
    private int _lastWidth;
    private int _lastHeight;
    private bool _hasSnapshot;
    private float _lastUpdateTime;

    public GUIStyle BlurStyle => _blurTexture != null ? _blurStyle : null;

    public DimBackground()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.VanillaRuleId, ModuleFilterRegistry.ParallelUniverseRuleId);
        ClientConfig.dimBg = Active;
        HookMenuEvents();

        CreateCategory("General");

        ModeSetting = new SelectSetting("Mode", new Dictionary<int, string>
        {
            { ModeDim, "Dim" },
            { ModeBlur, "Blur" },
            { ModeBoth, "Both" }
        }, ModeDim)
        {
            Tooltip = "Choose whether the background is dimmed, blurred, or both",
            OnSelectionChanged = (_) => UpdateSettingVisibility()
        };

        BlurFpsSetting = new IntSetting("Blur FPS", 0, 60, 30)
        {
            Tooltip = "Refresh rate of the live background blur in FPS (0 = capture once on menu open)"
        };

        DimOpacitySetting = new FloatSetting("Dim Opacity", 0f, 1f, 0.45f, decimalPlaces: 2)
        {
            Tooltip = "Opacity of the dark dim overlay when Mode is set to Both"
        };

        AddSettings(ModeSetting, BlurFpsSetting, DimOpacitySetting);
        EndCategory();

        UpdateSettingVisibility();
    }

    public override void UpdateSettingVisibility()
    {
        base.UpdateSettingVisibility();
        int mode = ModeSetting?.Value ?? ModeDim;
        if (BlurFpsSetting != null)
            BlurFpsSetting.IsVisible = mode != ModeDim;
        if (DimOpacitySetting != null)
            DimOpacitySetting.IsVisible = mode == ModeBoth;
    }

    // Mod Logic
    public override void OnEnable()
    {
        ClientConfig.dimBg = true;
        HookMenuEvents();
        if (ClientConfig.InGUI)
        {
            LockUI.BlockCanvas = true;
        }
    }

    public override void OnDisable()
    {
        ClientConfig.dimBg = false;
        UnhookMenuEvents();
        if (ClientConfig.InGUI)
        {
            LockUI.BlockCanvas = false;
        }
        ReleaseBlurTexture();
    }

    private static void HookMenuEvents()
    {
        Actions.OnMenuOpen -= OnMenuOpenHandler;
        Actions.OnMenuClosed -= OnMenuClosedHandler;
        Actions.OnMenuOpen += OnMenuOpenHandler;
        Actions.OnMenuClosed += OnMenuClosedHandler;
    }

    private static void UnhookMenuEvents()
    {
        Actions.OnMenuOpen -= OnMenuOpenHandler;
        Actions.OnMenuClosed -= OnMenuClosedHandler;
    }

    private static void OnMenuOpenHandler()
    {
        if (instance != null && instance.Active)
        {
            LockUI.BlockCanvas = true;
        }
    }

    private static void OnMenuClosedHandler() => LockUI.BlockCanvas = false;

    public override void OnUpdate()
    {
        int mode = ModeSetting?.Value ?? ModeDim;
        if (mode == ModeDim)
        {
            ReleaseBlurTexture();
            return;
        }

        bool shouldRender = Core.HUDManager.forceShow || AnimationHandler.CurrentEasedDimAlpha > 0.001f;
        if (!shouldRender)
        {
            _hasSnapshot = false;
            return;
        }

        int outW = Math.Max(16, Screen.width / 2);
        int outH = Math.Max(16, Screen.height / 2);
        bool sizeChanged = _lastWidth != outW || _lastHeight != outH;

        int fps = BlurFpsSetting?.Value ?? 15;
        if (fps > 0)
        {
            float now = Time.unscaledTime;
            if (_hasSnapshot && !sizeChanged && now - _lastUpdateTime < 1f / fps)
                return;

            UpdateBlurTexture(true);
            _hasSnapshot = true;
            _lastUpdateTime = now;
        }
        else if (!_hasSnapshot || sizeChanged)
        {
            UpdateBlurTexture(false);
            _hasSnapshot = true;
        }
    }

    private void UpdateBlurTexture(bool fastCapture)
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        int capDiv = fastCapture ? 4 : 2;
        int capW = Math.Max(16, Screen.width / capDiv);
        int capH = Math.Max(16, Screen.height / capDiv);
        int qW = Math.Max(16, Screen.width / 4);
        int qH = Math.Max(16, Screen.height / 4);
        int outW = Math.Max(16, Screen.width / 2);
        int outH = Math.Max(16, Screen.height / 2);

        if (_blurTexture == null || _lastWidth != outW || _lastHeight != outH)
        {
            ReleaseBlurTexture();
            _blurTexture = new Texture2D(outW, outH, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            _blurStyle = new GUIStyle();
            _blurStyle.normal.background = _blurTexture;
            _lastWidth = outW;
            _lastHeight = outH;
        }

        RenderTexture prevTarget = cam.targetTexture;
        RenderTexture captureRT = RenderTexture.GetTemporary(capW, capH, 16, RenderTextureFormat.ARGB32);
        captureRT.filterMode = FilterMode.Bilinear;

        try
        {
            cam.targetTexture = captureRT;
            cam.Render();
        }
        finally
        {
            cam.targetTexture = prevTarget;
        }

        RenderTexture quarterRT = RenderTexture.GetTemporary(qW, qH, 0, RenderTextureFormat.ARGB32);
        quarterRT.filterMode = FilterMode.Bilinear;
        Graphics.Blit(captureRT, quarterRT);

        const int deepSteps = 2;
        var downChain = new RenderTexture[deepSteps];
        RenderTexture current = quarterRT;
        int cw = qW;
        int ch = qH;

        for (int i = 0; i < deepSteps; i++)
        {
            cw = Math.Max(4, cw / 2);
            ch = Math.Max(4, ch / 2);
            RenderTexture rt = RenderTexture.GetTemporary(cw, ch, 0, RenderTextureFormat.ARGB32);
            rt.filterMode = FilterMode.Bilinear;
            Graphics.Blit(current, rt);
            downChain[i] = rt;
            current = rt;
        }

        for (int i = deepSteps - 2; i >= 0; i--)
        {
            RenderTexture up = downChain[i];
            Graphics.Blit(current, up);
            RenderTexture.ReleaseTemporary(current);
            current = up;
        }

        Graphics.Blit(current, quarterRT);
        RenderTexture.ReleaseTemporary(current);
        RenderTexture.ReleaseTemporary(captureRT);

        // Two 1/4 <-> 1/2 sub-texel smoothing passes into 1/2-res output to eliminate pixelation
        RenderTexture outRT = RenderTexture.GetTemporary(outW, outH, 0, RenderTextureFormat.ARGB32);
        outRT.filterMode = FilterMode.Bilinear;
        Graphics.Blit(quarterRT, outRT);
        Graphics.Blit(outRT, quarterRT);
        Graphics.Blit(quarterRT, outRT);
        Graphics.Blit(outRT, quarterRT);
        Graphics.Blit(quarterRT, outRT);

        RenderTexture.ReleaseTemporary(quarterRT);

        RenderTexture prevRT = RenderTexture.active;
        RenderTexture.active = outRT;
        _blurTexture.ReadPixels(new Rect(0, 0, outW, outH), 0, 0);
        _blurTexture.Apply(false);
        RenderTexture.active = prevRT;
        RenderTexture.ReleaseTemporary(outRT);
    }

    private void ReleaseBlurTexture()
    {
        if (_blurTexture != null)
        {
            UnityEngine.Object.Destroy(_blurTexture);
            _blurTexture = null;
        }
        _blurStyle = null;
        _lastWidth = 0;
        _lastHeight = 0;
        _hasSnapshot = false;
    }
}
