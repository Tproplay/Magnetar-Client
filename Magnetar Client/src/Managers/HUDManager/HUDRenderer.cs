using Magnetar_Client.HUDElements;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.UI.Themes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using static Magnetar_Client.Utils.Magnetar_Logger;

namespace Magnetar_Client.Core.HUDManager_;

public static class HUDRenderer
{
    public static readonly object ElementsLock = new();
    public static List<HudElement> Elements = new();

    public static HudElement[] GetElementsSnapshot()
    {
        lock (ElementsLock)
        {
            return Elements.ToArray();
        }
    }
    public static StringMultiSelectSetting HudToggles = new("Active Elements")
    {
        CustomNames = new Dictionary<string, string>(),
        DisplayAlphabetically = true,
    };
    private static bool isMasterVisible;

    public static int currentWindowId = 4000;

    public static void Init()
    {
        var types = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => t.IsSubclassOf(typeof(HudElement)) && !t.IsAbstract && t != typeof(OnScreenButtonElement));

        foreach (var type in types)
        {
            RegisterElement(type);
        }

        DebugLogger.Msg($"Registered {Elements.Count} HUD elements");
    }

    public static void RegisterElement(Type element)
    {
        HudElement instance = (HudElement)Activator.CreateInstance(element);
        instance.WindowId = currentWindowId;
        lock (ElementsLock)
        {
            Elements.Add(instance);
        }
        HudToggles.AddOption(instance.Name, instance.Name);
        HudToggles.CustomNames[instance.Name] = instance.Name;
        currentWindowId++;
    }

    public static void RegisterDynamicElement(HudElement instance, string displayName = null, bool selected = false)
    {
        if (instance == null) return;
        instance.WindowId = currentWindowId++;
        lock (ElementsLock)
        {
            Elements.Add(instance);
        }

        string label = string.IsNullOrEmpty(displayName) ? instance.Name : displayName;
        HudToggles.AddOption(instance.Name, label);
        HudToggles.CustomNames[instance.Name] = label;
        if (selected)
        {
            HudToggles.SelectedValues.Add(instance.Name);
        }
    }

    public static void UnregisterDynamicElement(HudElement instance)
    {
        if (instance == null) return;
        lock (ElementsLock)
        {
            Elements.Remove(instance);
        }
        HudToggles?.Options?.Remove(instance.Name);
        HudToggles?.CustomNames?.Remove(instance.Name);
        HudToggles?.SelectedValues?.Remove(instance.Name);
    }

    public static void RenderOverlay()
    {
        isMasterVisible = HUDManager.Enabled;

        if (ClientConfig.showgui && ClientConfig.CurrentTab != TabType.HUD)
        {
            isMasterVisible = false;
        }

        if (!isMasterVisible) return;

        for (int i = 0; i < Elements.Count; i++)
        {
            var element = Elements[i];
            if (element == null) continue;

            bool isElementEnabled = HudToggles != null && HudToggles.IsSelected(element.Name);

            if (isElementEnabled)
            {
                try
                {
                    element.Render();
                }
                catch (Exception ex)
                {
                    DebugLogger.Error($"[HUDRenderer] CRASH in element '{element.Name}': {ex}");
                }
            }
        }
    }

    public static void UpdateElements()
    {
        if (!isMasterVisible) return;

        for (int i = 0; i < Elements.Count; i++)
        {
            var element = Elements[i];
            if (element == null) continue;

            bool isElementEnabled = isMasterVisible && HudToggles.IsSelected(element.Name);
            element.HandleLifecycle(isElementEnabled);
        }
    }
}
