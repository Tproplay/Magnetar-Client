using Magnetar_Client.Api;
using Magnetar_Client.Core.ModuleManager_;
using Magnetar_Client.Modules;
using Magnetar_Client.UI;
using Magnetar_Client.UI.WindowDrawing;
using Magnetar_Client.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using static Magnetar_Client.UI.WindowDrawing.DrawSetting;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core;

public static class ModuleManager
{
    public enum WindowType
    {
        Modules,
        Settings,
        SelectionGUI,
    }

    public const string Group = "ModuleManager";

    public static bool IsInitialized { get; private set; }
    public static readonly object ModulesLock = new();
    public static readonly List<Modules.Module> Modules = new();

    public static Modules.Module[] GetModulesSnapshot()
    {
        lock (ModulesLock)
        {
            return Modules.ToArray();
        }
    }
    public static WindowType CurrentWindow { get; set; } = WindowType.Modules;
    public static Modules.Module ActiveSettingsModule { get; set; }

    /// <summary>
    /// Attempts to retrieve the current screen-space rectangle of the settings window for <paramref name="mod"/>.
    /// </summary>
    public static bool TryGetSettingsWindowRect(Modules.Module mod, out Rect rect)
        => SettingsWindowDrawer.TryGetSettingsWindowRect(mod, out rect);
#if !ANDROID
    private const float _baseSettingsWidth = 630f;
#else
    private const float _baseSettingsWidth = 760f; // Wide enough for mobile displays
#endif
    public static float SettingsWidth => GUIManager.S(_baseSettingsWidth);
    public static float ScrollSensitivity
    {
        get => GUIManager.S(_baseScrollSensitivity);
        set => _baseScrollSensitivity = value;
    }
    public static float MultiSelectWindowWidth
    {
        get => GUIManager.S(_baseMultiSelectWindowWidth);
        set => _baseMultiSelectWindowWidth = value;
    }
    public static float MultiSelectWindowHeight
    {
        get => Mathf.Min(GUIManager.S(_baseMultiSelectWindowHeight), ClientConfig.NativeHeight * 0.8f);
        set => _baseMultiSelectWindowHeight = value;
    }
    internal static bool resetWindowPos;

    public static float PopupSpeed = 13f;

    // Search Window
    public static float SearchAnimationSpeed = 15f;
    public static float SearchWidthMultiplier = 1.5f;

    // Settings Window
    public static float MaxSettingsWindowHeightPct = 0.8f;
    public static float SettingsScrollLerpSpeed = 15f;

    private static float _baseScrollSensitivity = 25f;

    // Multi-Select Window (Capped at 80% of screen height)
    private static float _baseMultiSelectWindowWidth = 500f;

    private static float _baseMultiSelectWindowHeight = 800f;

    public static void Init()
    {
        ModuleCategory.Init();
        EntityStatManager.Init();

        #region Register All Internal Modules
        Type[] exportedTypes;
        try
        {
            exportedTypes = Assembly.GetExecutingAssembly().GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            exportedTypes = ex.Types.Where(t => t != null).ToArray();
        }

        var moduleTypes = exportedTypes
            .Where(t => t.IsClass
                        && !t.IsAbstract
                        && typeof(Modules.Module).IsAssignableFrom(t)
                        && t.Namespace != null
                        && t.Namespace.StartsWith("Magnetar_Client.Modules", StringComparison.Ordinal))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var type in moduleTypes)
        {
            RegisterModule(type);
        }
        #endregion

        IsInitialized = true;
        Translator.InvalidateBlacklist();
        Translator.LinkModuleTranslations();
        SortModules();

        CategoryWindowDrawer.InitializeLayout();
        MultiSelectWindowDrawer.InitializeLayout();
        SearchWindowDrawer.Initialize();

        ServiceRegistry.Register(new ModuleManagerService());
        ServiceRegistry.Register(new ParallelUniverseWatcher());

        AnimationHandler.SetViewImmediate(Group, WindowType.Modules.ToString(), 1f);

        TabType.MODULES.OnDeselected = () =>
        {
            MultiSelectTabStorage.SaveState(TabType.MODULES);
            AnimationHandler.FadeView(Group, CurrentWindow.ToString(), 0f);
        };

        TabType.MODULES.OnSelected = () =>
        {
            MultiSelectTabStorage.RestoreState(TabType.MODULES);
            AnimationHandler.SwitchView(Group, CurrentWindow.ToString());
        };

        SaveLoad.RegisterHandler(new ModuleSaveHandler());

        DebugLogger.Msg($"Loaded {Modules.Count} modules");
    }

    public static void RegisterModule(Type type)
    {
        if (type == null)
        {
            DebugLogger.Error("[ModuleManager] Cannot register a null module type.");
            return;
        }

        if (!typeof(Modules.Module).IsAssignableFrom(type) || type.IsAbstract || !type.IsClass)
        {
            DebugLogger.Error($"[ModuleManager] Type '{type.FullName}' must be a non-abstract class derived from '{nameof(Magnetar_Client.Modules.Module)}'.");
            return;
        }

        if (Modules.Exists(m => m.GetType() == type))
        {
            DebugLogger.Warning($"[ModuleManager] Module '{type.Name}' is already registered. Skipping.");
            return;
        }

        try
        {
            var instance = (Modules.Module)Activator.CreateInstance(type);
            lock (ModulesLock)
            {
                Modules.Add(instance);
            }

            if (IsInitialized)
            {
                ModuleSaveHandler.RestoreIfCached(instance);
                Translator.InvalidateBlacklist();
                Translator.LinkModuleTranslations();
                SortModules();
                CategoryWindowDrawer.EnsureCategoryInitialized(instance.Category);
            }
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[ModuleManager] Failed to instantiate and register '{type.FullName}': {ex}");
        }
    }

    public static void SortModules()
    {
        lock (ModulesLock)
        {
            Modules.Sort((a, b) => string.Compare(
                a?.Name ?? string.Empty,
                b?.Name ?? string.Empty,
                StringComparison.OrdinalIgnoreCase));
        }
    }

    public static void OpenModuleSettings(Modules.Module mod)
    {
        if (mod == null) return;
        if (!ModuleFilterRegistry.IsAllowed(mod)) return;

        MobileInputHandler.Reset();
        if (ActiveSettingsModule != mod) ResetInputBind();

        if (ActiveSettingsModule != null && ActiveSettingsModule != mod)
        {
            ActiveSettingsModule.ShowSettings = false;
        }

        CurrentWindow = WindowType.Settings;
        ActiveSettingsModule = mod;

        mod.ShowSettings = true;
        resetWindowPos = true;

        AnimationHandler.SwitchView(Group, CurrentWindow.ToString());
    }

    public static void CloseModuleSettings()
    {
        if (ActiveSettingsModule != null)
        {
            ActiveSettingsModule.ShowSettings = false;
            ActiveSettingsModule = null;
        }

        ResetInputBind();
        CurrentWindow = WindowType.Modules;
        AnimationHandler.SwitchView(Group, CurrentWindow.ToString());
    }

    public static void Render()
    {
        Event currentEvent = Event.current;
        MobileInputHandler.Update(currentEvent);

        if (AnimationHandler.GetViewAlpha(Group, WindowType.Modules.ToString()) > 0.001f)
        {
            SearchWindowDrawer.Render(currentEvent);
            CategoryWindowDrawer.Render();
        }

        if (AnimationHandler.GetViewAlpha(Group, WindowType.Settings.ToString()) > 0.001f)
        {
            SettingsWindowDrawer.Render(currentEvent);
        }

        if (AnimationHandler.GetViewAlpha(Group, WindowType.SelectionGUI.ToString()) > 0.001f)
        {
            MultiSelectWindowDrawer.Render(currentEvent);
        }

        RenderModulesGUI();
    }

    public static void RenderModulesGUI()
    {
        if (Modules == null) return;
        for (int i = 0; i < Modules.Count; i++)
        {
            Modules[i]?.OnGUI();
        }
    }

    public static void OnUpdate()
    {
        if (!ClientConfig.InGUI)
        {
            HandleHotkeys();
        }

        if (Modules == null) return;
        for (int i = 0; i < Modules.Count; i++)
        {
            Modules[i]?.OnUpdate();
        }
    }

    private static void HandleHotkeys()
    {
        if (IsFocused) return;

        foreach (var mod in Modules)
        {
            if (mod == null || mod.KeyBind == null) continue;

            bool hasKeys = mod.BindKeys != null && mod.BindKeys.Count > 0;
            bool allKeysHeld = hasKeys;
            bool anyKeyJustPressed = false;
            bool anyKeyJustReleased = false;

            if (hasKeys)
            {
                foreach (KeyCode key in mod.BindKeys)
                {
                    if (!Input.GetKey(key)) allKeysHeld = false;
                    if (Input.GetKeyDown(key)) anyKeyJustPressed = true;
                    if (Input.GetKeyUp(key)) anyKeyJustReleased = true;
                }
            }

            if (mod.KeyBind.VirtualHeld) allKeysHeld = true;
            if (mod.KeyBind.VirtualDown) anyKeyJustPressed = true;
            if (mod.KeyBind.VirtualUp) anyKeyJustReleased = true;

            if (!hasKeys && !mod.KeyBind.VirtualHeld && !mod.KeyBind.VirtualDown && !mod.KeyBind.VirtualUp)
                continue;

            if (mod.HoldMode)
            {
                if (allKeysHeld && anyKeyJustPressed && !mod.Active)
                {
                    if (ModuleFilterRegistry.IsAllowed(mod)) mod.Toggle();
                }
                else if (mod.Active && anyKeyJustReleased)
                {
                    if (ModuleFilterRegistry.IsAllowed(mod)) mod.Toggle();
                }
            }
            else
            {
                if (allKeysHeld && anyKeyJustPressed)
                {
                    if (ModuleFilterRegistry.IsAllowed(mod)) mod.Toggle();
                }
            }
        }
    }

    public static void ResetToDefault()
    {
        if (Modules == null) return;

        foreach (var mod in Modules)
        {
            if (mod == null) continue;

            if (mod.Active)
            {
                mod.Active = false;
                try { mod.OnDisable(); } catch { }

            }

            mod.KeyBind?.Reset();
            mod.HoldMode = mod.DefaultHoldMode;
            if (mod.Active != mod.DefaultActive)
            {
                if (ModuleFilterRegistry.IsAllowed(mod))
                {
                    mod.Toggle();
                }
            }

            if (mod.Settings != null)
            {
                foreach (var setting in mod.Settings)
                {
                    try { setting?.Reset(); } catch { }
                }
            }

            if (mod.CustomWindows != null)
            {
                foreach (var window in mod.CustomWindows)
                {
                    try { window?.ResetSettings(); } catch { }
                }
            }
        }
    }

    private class ModuleManagerService : IWarmUp, IUpdatable, IMenuRenderable, ICloseHandler, ILanguageAware
    {
        public string Name => "ModuleManager";
        public int Priority => ServicePriority.Modules;

        public void OnWarmUp() => Render();
        public void OnUpdate() => ModuleManager.OnUpdate();
        public void OnMenuGUI()
        {
            AnimationHandler.RenderWithTabAlpha(TabType.MODULES, Render);
        }

        public bool OnEscapePressed()
        {
            if (ClientConfig.CurrentTab != TabType.MODULES) return false;

            if (DrawSetting.IsFocused)
            {
                DrawSetting.ResetInputBind();
                return true;
            }

            if (CurrentWindow != WindowType.Modules)
            {
                switch (CurrentWindow)
                {
                    case WindowType.Settings:
                        CloseModuleSettings();
                        break;
                    case WindowType.SelectionGUI:
                        CurrentWindow = WindowType.Settings;
                        break;
                }

                AnimationHandler.SwitchView(Group, CurrentWindow.ToString());
                return true;
            }

            return false;
        }

        public void OnLanguageChanged()
        {
            ModuleTranslationHandler.OnLanguageChanged();
            SortModules();
        }

        public bool CanClose()
        {
            if (ClientConfig.CurrentTab == TabType.MODULES)
            {
                return CurrentWindow == WindowType.Modules && !DrawSetting.IsFocused;
            }
            return true;
        }
    }
}