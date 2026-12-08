using System.Collections.Generic;
using Magnetar_Client.Modules;
using Magnetar_Client.UI.Setting;
using UnityEngine;

#if MELONLOADER
using Il2Cpp;
using PuBoard = Il2CppNewPVZ.Board;
using PuEntityManager = Il2CppNewPVZ.EntityManager;
using PuPlantType = Il2CppNewPVZ.PlantType;
using PuZombieType = Il2CppNewPVZ.ZombieType;
#elif BEPINEX
using PuBoard = NewPVZ.Board;
using PuEntityManager = NewPVZ.EntityManager;
using PuPlantType = NewPVZ.PlantType;
using PuZombieType = NewPVZ.ZombieType;
#endif

namespace AdvancedSpawner;

public class AdvancedSpawnerModule : Module
{
    public static AdvancedSpawnerModule Instance { get; private set; }

    public override string Name { get; set; } = "Advanced Spawner";
    public override string Description { get; set; } = "Advanced entity spawner with Normal and Parallel Universe (PU) modes" +
        " and a custom Spawner GUI.";
    public override string SearchHints { get; set; } = "advanced spawner spawn plant zombie pu parallel universe gui";
    public override string Author { get; set; } = "Tproplay";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Addon;
    public override bool EnableInVanillaMode { get; set; } = true;

    public const int ModeNormal = 0;
    public const int ModeParallelUniverse = 1;

    // Main Window Settings (Spawner GUI controls only)
    public ButtonGroupSetting ModeSelector;
    public ButtonSetting OpenSpawnerGuiButton;
    public BoolSetting HideOnMenuCloseSetting;

    // Companion CustomWindow
    public SpawnerGuiWindow SpawnerWindow;

    // Normal Mode Settings (hosted inside SpawnerWindow)
    public EntitySelectSetting NormalPlantSetting;
    public EntitySelectSetting NormalZombieSetting;
    public BoolSetting NormalHypnoSetting;
    public BoolSetting NormalPotSetting;
    public IntSetting NormalRowSetting;
    public FloatSetting NormalColSetting;
    public IntSetting NormalCountSetting;

    // Parallel Universe (PU) Mode Settings (hosted inside SpawnerWindow)
    public EntitySelectSetting PuPlantSetting;
    public EntitySelectSetting PuZombieSetting;
    public IntSetting PuRowSetting;
    public FloatSetting PuColSetting;
    public IntSetting PuCountSetting;

    private readonly List<Setting> _normalSettings = new();
    private readonly List<Setting> _puSettings = new();

    public PlantType SelectedNormalPlant = PlantType.Peashooter;
    public ZombieType SelectedNormalZombie = ZombieType.NormalZombie;
    public PuPlantType SelectedPuPlant = PuPlantType.Peashooter;
    public PuZombieType SelectedPuZombie = PuZombieType.Zombie_normal;

    public int ActiveMode => ModeSelector?.SelectedIndex ?? ModeNormal;
    public bool IsPuMode => ActiveMode == ModeParallelUniverse;

    public AdvancedSpawnerModule()
    {
        Instance = this;

        // Main Advanced Spawner window: only Spawner GUI window settings
        ModeSelector = new ButtonGroupSetting("Spawner Mode", "Normal", "Parallel Universe")
        {
            OnSelectionChanged = _ =>
            {
                ApplyModeVisibility();
                SpawnerWindow?.SyncState();
            }
        };
        OpenSpawnerGuiButton = new ButtonSetting("Spawner GUI", () =>
        {
            SpawnerWindow?.Toggle();
            RefreshGuiButtonText();
        }, "Open Spawner GUI");
        HideOnMenuCloseSetting = new BoolSetting("Hide on Menu Close", true)
        {
            OnValueChanged = _ => SpawnerWindow?.SyncState()
        };

        AddSettings(ModeSelector, OpenSpawnerGuiButton, HideOnMenuCloseSetting);

        // Normal Spawner settings (hosted inside SpawnerWindow)
        NormalPlantSetting = new EntitySelectSetting("Select Plant", EntitySelectSetting.Plant)
        {
            MaxSelection = 1,
            Blacklist = Banned.PlantTypeBanned,
            OnSelectionChanged = (id, selected) =>
            {
                if (selected) SelectedNormalPlant = (PlantType)id;
            }
        };
        NormalPlantSetting.Select((int)SelectedNormalPlant);

        NormalZombieSetting = new EntitySelectSetting("Select Zombie", EntitySelectSetting.Zombie)
        {
            MaxSelection = 1,
            Blacklist = Banned.ZombieTypeBanned,
            OnSelectionChanged = (id, selected) =>
            {
                if (selected) SelectedNormalZombie = (ZombieType)id;
            }
        };
        NormalZombieSetting.Select((int)SelectedNormalZombie);

        NormalHypnoSetting = new BoolSetting("Hypnotized Zombie", false);
        NormalPotSetting   = new BoolSetting("Spawn in Pot", false);
        NormalRowSetting   = new IntSetting("Row", 0, 5, 0, 0, 5, true, false);
        NormalColSetting   = new FloatSetting("Column", 0f, 9f, 0f, 1, 0f, 9f, true, false);
        NormalCountSetting = new IntSetting("Spawn Count", 1, 20, 1, 1, 100, true, false);

        // Parallel Universe Spawner settings (hosted inside SpawnerWindow)
        PuPlantSetting = new EntitySelectSetting("Select Plant (PU)", EntitySelectSetting.PuPlant)
        {
            MaxSelection = 1,
            OnSelectionChanged = (id, selected) =>
            {
                if (selected) SelectedPuPlant = (PuPlantType)id;
            }
        };
        PuPlantSetting.Select((int)SelectedPuPlant);

        PuZombieSetting = new EntitySelectSetting("Select Zombie (PU)", EntitySelectSetting.PuZombie)
        {
            MaxSelection = 1,
            OnSelectionChanged = (id, selected) =>
            {
                if (selected) SelectedPuZombie = (PuZombieType)id;
            }
        };
        PuZombieSetting.Select((int)SelectedPuZombie);

        PuRowSetting = new IntSetting("Row (PU)", 0, 5, 0, 0, 5, true, false);
        PuColSetting = new FloatSetting("Column (PU)", 0f, 9f, 0f, 1, 0f, 9f, true, false);
        PuCountSetting = new IntSetting("Spawn Count (PU)", 1, 20, 1, 1, 100, true, false);

        _normalSettings.AddRange(
        [
            NormalPlantSetting,
            NormalZombieSetting,
            NormalHypnoSetting,
            NormalPotSetting,
            NormalRowSetting,
            NormalColSetting,
            NormalCountSetting
        ]);

        _puSettings.AddRange(
        [
            PuPlantSetting,
            PuZombieSetting,
            PuRowSetting,
            PuColSetting,
            PuCountSetting
        ]);

        SpawnerWindow = new SpawnerGuiWindow(this);
        SpawnerWindow.AddSettings(_normalSettings.ToArray());
        SpawnerWindow.AddSettings(_puSettings.ToArray());
        AddCustomWindow(SpawnerWindow);

        ApplyModeVisibility();
        SpawnerWindow.SyncState();
    }

    public void ApplyModeVisibility()
    {
        bool normal = !IsPuMode;
        for (int i = 0; i < _normalSettings.Count; i++) _normalSettings[i].IsVisible = normal;
        for (int i = 0; i < _puSettings.Count; i++) _puSettings[i].IsVisible = !normal;
    }

    public void RefreshGuiButtonText()
    {
        if (OpenSpawnerGuiButton != null && SpawnerWindow != null)
        {
            OpenSpawnerGuiButton.ButtonText = SpawnerWindow.IsOpen ? "Close Spawner GUI" : "Open Spawner GUI";
        }
    }

    public override void OnLanguageChanged()
    {
        NormalPlantSetting?.CustomNames = TranslateEnum(typeof(PlantType));
        NormalZombieSetting?.CustomNames = TranslateEnum(typeof(ZombieType));
        PuPlantSetting?.CustomNames = TranslateEnum(typeof(PuPlantType));
        PuZombieSetting?.CustomNames = TranslateEnum(typeof(PuZombieType));
    }

    public void SpawnNormalPlant(PlantType plantType, float col, int row, int count = 1, bool asPot = false)
    {
        if (Board.Instance == null) return;
        int plantCol = Mathf.Clamp(Mathf.FloorToInt(col), 0, 8);
        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            if (asPot)
            {
                ScaryPotManager.CreateScaryPot(plantType, plantCol, row);
            }
            else
            {
                CreatePlant.Instance?.SetPlant(plantCol, row, plantType);
            }
        }
    }

    public static void SpawnNormalZombie(ZombieType zombieType, float col, int row, int count = 1, bool hypno = false, bool asPot = false)
    {
        if (Board.Instance == null) return;
        int c0 = Mathf.Clamp(Mathf.FloorToInt(col), 0, 8);
        float frac = Mathf.Clamp01(col - c0);
        float x = Mouse.Instance != null
            ? Mathf.Lerp(Mouse.Instance.GetBoxXFromColumn(c0), Mouse.Instance.GetBoxXFromColumn(c0 + 1), frac)
            : 0f;

        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            if (asPot)
            {
                ScaryPotManager.CreateScaryPot(zombieType, c0, row);
            }
            else if (CreateZombie.Instance != null)
            {
                if (hypno)
                    CreateZombie.Instance.SetZombieWithMindControl(row, zombieType, x);
                else
                    CreateZombie.Instance.SetZombie(row, zombieType, x);
            }
        }
    }

    public void SpawnPuPlant(PuPlantType plantType, float col, int row, int count = 1)
    {
        var board = PuBoard.Instance;
        if (board == null || PuEntityManager.Instance == null) return;
        int plantCol = Mathf.Clamp(Mathf.FloorToInt(col), 0, 8);
        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            PuEntityManager.Instance.CreatePlant(board, plantType, plantCol, row);
        }
    }

    public void SpawnPuZombie(PuZombieType zombieType, float col, int row, int count = 1)
    {
        var board = PuBoard.Instance;
        if (board == null || PuEntityManager.Instance == null) return;
        int c0 = Mathf.Clamp(Mathf.FloorToInt(col), 0, 8);
        float frac = Mathf.Clamp01(col - c0);
        float x0 = PuEntityManager.Instance.GetPlantPosition(c0, row).x;
        float x1 = PuEntityManager.Instance.GetPlantPosition(c0 + 1, row).x;
        float x = Mathf.Lerp(x0, x1, frac);

        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            PuEntityManager.Instance.CreateZombie(board, zombieType, x, row);
        }
    }

    public void ClearAllNormalPlants()
    {
        if (Board.Instance == null) return;
        var all = UnityEngine.Object.FindObjectsOfType<Plant>();
        for (int i = 0; i < all.Length; i++) all[i].Die(Plant.DieReason.BySelf);
    }

    public void ClearAllNormalZombies()
    {
        if (Board.Instance == null) return;
        var all = UnityEngine.Object.FindObjectsOfType<Zombie>();
        for (int i = 0; i < all.Length; i++) all[i].theHealth = 0;
    }

    public void ClearAllPuPlants()
    {
        var board = PuBoard.Instance;
        if (board?.plants == null) return;
        for (int i = board.plants.Count - 1; i >= 0; i--)
        {
            board.plants[i]?.Die();
        }
    }

    public void ClearAllPuZombies()
    {
        var board = PuBoard.Instance;
        if (board?.zombies == null) return;
        for (int i = board.zombies.Count - 1; i >= 0; i--)
        {
            board.zombies[i]?.Die();
        }
    }
}
