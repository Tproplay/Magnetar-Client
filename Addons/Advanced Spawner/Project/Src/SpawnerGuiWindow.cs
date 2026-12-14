using System;
using Magnetar_Client;
using Magnetar_Client.Core;
using Magnetar_Client.UI;
using Magnetar_Client.UI.Themes;
using UnityEngine;

#if MELONLOADER
using Il2Cpp;
#endif

namespace AdvancedSpawner;

/// <summary>
/// Independent CustomWindow hosting the Normal and Parallel Universe spawner sections.
/// </summary>
public class SpawnerGuiWindow : CustomWindow
{
    private readonly AdvancedSpawnerModule _owner;

    public SpawnerGuiWindow(AdvancedSpawnerModule owner)
        : base("Normal Spawner", null, 460f, 0f)
    {
        _owner = owner;
        TranslateTitle = false;
        CanPin = true;
        SaveSettings = true;
    }

    public void SyncState()
    {
        bool isPu = _owner.IsPuMode;
        CustomTitle = isPu ? "Parallel Universe Spawner" : "Normal Spawner";
        bool hideOnClose = _owner.HideOnMenuCloseSetting?.Value ?? true;
        ShowOutsideGUI = !hideOnClose;
        CloseWithSettings = hideOnClose;
    }

    protected override void OnOpen()
    {
        SyncState();
        _owner.ApplyModeVisibility();
        _owner.RefreshGuiButtonText();
    }

    protected override void OnClose()
    {
        _owner.RefreshGuiButtonText();
    }

    public override void DrawContent(ref float y, float width)
    {
        SyncState();

        float indent = ClientConfig.indent;
        float spacing = ClientConfig.spacing;
        float elemH = ClientConfig.elementHeight;
        float contentW = width - indent * 2f;
        float halfW = (contentW - GUIManager.S(6f)) / 2f;

        y += spacing;

        if (_owner.IsPuMode)
        {
            int row = _owner.PuRowSetting.Value;
            float col = _owner.PuColSetting.Value;
            int count = _owner.PuCountSetting.Value;

            if (DrawActionButton(new Rect(indent, y, halfW, elemH), "Spawn Plant (PU)"))
                _owner.SpawnPuPlant(_owner.SelectedPuPlant, col, row, count);

            if (DrawActionButton(new Rect(indent + halfW + GUIManager.S(6f), y, halfW, elemH), "Spawn Zombie (PU)"))
                _owner.SpawnPuZombie(_owner.SelectedPuZombie, col, row, count);

            y += elemH + spacing;

            if (DrawActionButton(new Rect(indent, y, halfW, elemH), "Clear Plants (PU)"))
                _owner.ClearAllPuPlants();

            if (DrawActionButton(new Rect(indent + halfW + GUIManager.S(6f), y, halfW, elemH), "Clear Zombies (PU)"))
                _owner.ClearAllPuZombies();

            y += elemH + spacing;
        }
        else
        {
            int row = _owner.NormalRowSetting.Value;
            float col = _owner.NormalColSetting.Value;
            int count = _owner.NormalCountSetting.Value;
            bool hypno = _owner.NormalHypnoSetting.Value;
            bool pot = _owner.NormalPotSetting.Value;

            if (DrawActionButton(new Rect(indent, y, halfW, elemH), "Spawn Plant"))
                _owner.SpawnNormalPlant(_owner.SelectedNormalPlant, col, row, count, pot);

            if (DrawActionButton(new Rect(indent + halfW + GUIManager.S(6f), y, halfW, elemH), "Spawn Zombie"))
                AdvancedSpawnerModule.SpawnNormalZombie(_owner.SelectedNormalZombie, col, row, count, hypno, pot);

            y += elemH + spacing;

            if (DrawActionButton(new Rect(indent, y, halfW, elemH), "Spawn Zomboss 1"))
                AdvancedSpawnerModule.SpawnNormalZombie(ZombieType.ZombieBoss, col, row, count, hypno, pot);

            if (DrawActionButton(new Rect(indent + halfW + GUIManager.S(6f), y, halfW, elemH), "Spawn Zomboss 2"))
                AdvancedSpawnerModule.SpawnNormalZombie(ZombieType.ZombieBoss2, col, row, count, hypno, pot);

            y += elemH + spacing;

            if (DrawActionButton(new Rect(indent, y, halfW, elemH), "Clear All Plants"))
                _owner.ClearAllNormalPlants();

            if (DrawActionButton(new Rect(indent + halfW + GUIManager.S(6f), y, halfW, elemH), "Clear All Zombies"))
                _owner.ClearAllNormalZombies();

            y += elemH + spacing;
        }

        if (DrawActionButton(new Rect(indent, y, contentW, elemH), "Toggle Time Freeze"))
            Time.timeScale = Time.timeScale != 0 ? 0f : 1f;

        y += elemH + spacing;
    }

    private static bool DrawActionButton(Rect rect, string text)
    {
        Event e = Event.current;
        GUI.Box(rect, text, ThemeManager.ButtonSettingStyle);

        if (e != null && e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
        {
            e.Use();
            return true;
        }
        return false;
    }
}
