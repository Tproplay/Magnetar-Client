using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

using static Magnetar_Client.Api.PathsManager;
using static Magnetar_Client.GameData;
using static Magnetar_Client.Utils.Magnetar_Logger;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class QuickZombieSetup : Module
{
    #region Module Info

    public override string Name { get; set; } = "Quick zombie setup";
    public override string Description { get; set; } = "Save/load a custom zombie setup loadout.";
    public override string SearchHints { get; set; } =
        "quickzombiesetup zombiesetup zombieloadout setupmanager savebuild loadbuild " +
        "setup presetmanager quickload quicksave spawnsetup configuration buildmanager setuploader loadouts " +
        "quick-zombie-setup customsetup setupsaver presetload";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Misc;

    #endregion

    #region Settings

    // Save category
    public StringSetting NameOfSave;
    public ButtonSetting SaveCurrentSetup;
    public ButtonSetting CopyCurrentCode;

    // Load category
    public BoolSetting ClearBeforeLoad;
    public BoolSetting IgnoreTerrain;
    public MultiSelectSetting SelectedLoadSetup;
    public ButtonSetting LoadSetup;
    public ButtonSetting LoadFromClipBoard;
    public ButtonSetting DeleteSelectedSetup;

    #endregion

    #region State

    public static QuickZombieSetup instance;

    private Dictionary<string, string> _savedSetups = new(StringComparer.OrdinalIgnoreCase);

    ICoroutineHandle _copyCoroutine;
    ICoroutineHandle _pasteCoroutine;

    #endregion

    #region Constructor

    public QuickZombieSetup()
    {
        instance = this;

        RegisterTranslations(Translator.CreateDictionary(new string[]
        {
            // Save
            "Copy To Clipboard",
            "Copied!",

            // Load
            "Load From Clipboard",
            "Loaded!",
        }));

        CreateCategory("Save");

        NameOfSave = new StringSetting("Name", "")
        {
            Tooltip = "Name to assign when saving or copying the current zombie setup"
        };
        SaveCurrentSetup = new ButtonSetting("Save Current Setup", SaveCurrentSetupCallBack, "Save")
        {
            Tooltip = "Saves all zombies currently on the lawn under the entered name"
        };
        CopyCurrentCode = new ButtonSetting("Copy Current Setup Code", CopySetupCodeToClipBoard, "Copy To Clipboard")
        {
            Tooltip = "Copies the encoded setup of the current zombies to your clipboard",
            SaveButtonTranslation = false
        };

        AddSettings(
            NameOfSave,
            SaveCurrentSetup,
            CopyCurrentCode
        );

        EndCategory();

        CreateCategory("Load");

        ClearBeforeLoad = new BoolSetting("Clear Zombies Before Load", true)
        {
            Tooltip = "If On, kills all existing zombies on the lawn before loading a setup"
        };
        IgnoreTerrain = new BoolSetting("Ignore Terrain", false)
        {
            Tooltip = "If On, passes ignoreTerrain = true when spawning zombies"
        };
        SelectedLoadSetup = new MultiSelectSetting("Setup")
        {
            Tooltip = "Select a saved zombie setup to load or delete",
            MaxSelection = 1
        };
        LoadSetup = new ButtonSetting("Load Selected Setup", LoadSelectedSetupCallBack, "Load")
        {
            Tooltip = "Spawns all zombies from the selected saved setup onto the lawn",
            IsDisabled = true
        };
        LoadFromClipBoard = new ButtonSetting("Load Setup From Clipboard", LoadSetupFromClipBoard, "Load From Clipboard")
        {
            Tooltip = "Decodes and spawns a zombie setup from your clipboard onto the lawn",
            SaveButtonTranslation = false,
            IsDisabled = true
        };
        DeleteSelectedSetup = new ButtonSetting("Delete Selected Setup", DeleteSelectedSetupCallBack, "<color=red>Delete</color>")
        {
            Tooltip = "Permanently deletes the currently selected saved zombie setup"
        };

        AddSettings(
            ClearBeforeLoad,
            IgnoreTerrain,
            SelectedLoadSetup,
            LoadSetup,
            LoadFromClipBoard,
            DeleteSelectedSetup
        );

        EndCategory();

        LoadSetupsFromDisk();
    }

    public override void OnEnable()
    {
        LoadSetup.IsDisabled = false;
        LoadFromClipBoard.IsDisabled = false;
    }

    public override void OnDisable()
    {
        LoadSetup.IsDisabled = true;
        LoadFromClipBoard.IsDisabled = true;
    }

    #endregion

    #region Save

    private void CopySetupCodeToClipBoard()
    {
        string saveName = string.IsNullOrEmpty(NameOfSave.Value.Trim()) ? "Untitled" : NameOfSave.Value.Trim();
        string code = GenerateSetupCode();
        GUIUtility.systemCopyBuffer = $"{saveName}::{code}";

        _copyCoroutine?.Stop();
        _copyCoroutine = CoroutineManager.Start(FlashButtonText(
            CopyCurrentCode,
            Translate("Copied!"),
            Translate("Copy To Clipboard"),
            1f,
            () => _copyCoroutine = null));
    }

    public void SaveCurrentSetupCallBack()
    {
        if (ZombieList == null || ZombieList.Count == 0)
        {
            DebugLogger.Warning("[QuickZombieSetup] No zombies found on the lawn to save.");
            return;
        }

        string saveName = NameOfSave.Value?.Trim();
        if (string.IsNullOrEmpty(saveName))
            saveName = $"ZombieSetup_{_savedSetups.Count + 1}";

        string code = GenerateSetupCode();
        if (string.IsNullOrEmpty(code))
        {
            DebugLogger.Error("[QuickZombieSetup] Failed to encode current zombie setup.");
            return;
        }

        _savedSetups[saveName] = code;
        SaveSetupsToDisk();
        RefreshLoadOptions();

        NameOfSave.Value = "";
        DebugLogger.Msg($"[QuickZombieSetup] Saved '{saveName}' ({ZombieList.Count} zombies).");
    }

    #endregion

    #region Load

    public void LoadSelectedSetupCallBack()
    {
        if (!Active)
        {
            DebugLogger.Warning("[QuickZombieSetup] Module is disabled. Turn the module ON to load setups.");
            return;
        }

        if (BoardInstanceIsNull || CreateZombie.Instance == null)
        {
            DebugLogger.Warning("[QuickZombieSetup] Board or CreateZombie instance is Null.");
            return;
        }

        string selectedName = GetSelectedSetupName();
        if (string.IsNullOrEmpty(selectedName))
        {
            DebugLogger.Warning("[QuickZombieSetup] No setup selected.");
            return;
        }

        if (!_savedSetups.TryGetValue(selectedName, out string code) || string.IsNullOrEmpty(code))
        {
            DebugLogger.Warning($"[QuickZombieSetup] Setup '{selectedName}' contains no data.");
            return;
        }

        int spawned = ApplySetupCode(code);
        DebugLogger.Msg($"[QuickZombieSetup] Loaded '{selectedName}' ({spawned} zombies spawned).");
    }

    public void LoadSetupFromClipBoard()
    {
        if (!Active)
        {
            DebugLogger.Warning("[QuickZombieSetup] Module is disabled. Turn the module ON to load setups.");
            return;
        }

        if (BoardInstanceIsNull || CreateZombie.Instance == null)
        {
            DebugLogger.Warning("[QuickZombieSetup] Board or CreateZombie instance is Null.");
            return;
        }

        string clipboard = GUIUtility.systemCopyBuffer;
        if (string.IsNullOrWhiteSpace(clipboard))
        {
            DebugLogger.Warning("[QuickZombieSetup] Clipboard is empty.");
            return;
        }

        // Expected format: "Name::code" or just "code" (bare code without name prefix)
        string code;
        string pastedName;

        int sep = clipboard.IndexOf("::", StringComparison.Ordinal);
        if (sep >= 0)
        {
            pastedName = clipboard[..sep].Trim();
            code = clipboard[(sep + 2)..].Trim();
        }
        else
        {
            pastedName = "Clipboard";
            code = clipboard.Trim();
        }

        if (string.IsNullOrEmpty(code))
        {
            DebugLogger.Warning("[QuickZombieSetup] Clipboard does not contain a valid setup code.");
            return;
        }

        int spawned = ApplySetupCode(code);
        if (spawned == 0)
        {
            DebugLogger.Warning("[QuickZombieSetup] No zombies could be decoded from the clipboard code.");
            return;
        }

        DebugLogger.Msg($"[QuickZombieSetup] Loaded '{pastedName}' from clipboard ({spawned} zombies spawned).");

        _pasteCoroutine?.Stop();
        _pasteCoroutine = CoroutineManager.Start(FlashButtonText(
            LoadFromClipBoard,
            Translate("Loaded!"),
            Translate("Load From Clipboard"),
            1f,
            () => _pasteCoroutine = null));
    }

    #endregion

    #region Delete

    public void DeleteSelectedSetupCallBack()
    {
        string selectedName = GetSelectedSetupName();
        if (string.IsNullOrEmpty(selectedName))
        {
            DebugLogger.Warning("[QuickZombieSetup] No setup selected to delete.");
            return;
        }

        if (_savedSetups.Remove(selectedName))
        {
            SaveSetupsToDisk();
            RefreshLoadOptions();
            SelectedLoadSetup.SelectedValues.Clear();
            DebugLogger.Msg($"[QuickZombieSetup] Deleted '{selectedName}'.");
        }
    }

    #endregion

    #region Code Generation & Application

    /// <summary>
    /// Encodes all zombies currently on the lawn as Base64 UTF-8 of "type,row,x,mc|...".
    /// </summary>
    public static string GenerateSetupCode()
    {
        if (ZombieList == null || ZombieList.Count == 0) return string.Empty;

        StringBuilder sb = new(ZombieList.Count * 16);

        for (int i = 0; i < ZombieList.Count; i++)
        {
            var zombie = ZombieList[i];
            if (zombie == null || zombie.transform == null) continue;

            if (sb.Length > 0) sb.Append('|');

            int zombieType = (int)zombie.theZombieType;
            int row = zombie.theZombieRow;
            string x = zombie.transform.position.x.ToString("0.00", CultureInfo.InvariantCulture);
            int mindControlled = zombie.isMindControlled ? 1 : 0;

            sb.Append(zombieType)
              .Append(',')
              .Append(row)
              .Append(',')
              .Append(x)
              .Append(',')
              .Append(mindControlled);
        }

        if (sb.Length == 0) return string.Empty;
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    /// <summary>
    /// Decodes a zombie setup code and spawns all zombies. Optionally clears existing zombies first.
    /// </summary>
    /// <returns>The number of zombies successfully spawned.</returns>
    private int ApplySetupCode(string code)
    {
        string payload;
        try
        {
            byte[] bytes = Convert.FromBase64String(code);
            payload = Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[QuickZombieSetup] Base64 decode failure: {ex.Message}");
            return 0;
        }

        if (ClearBeforeLoad.Value && ZombieList != null)
        {
            var snapshot = ZombieList.ToArray();
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (snapshot[i] != null)
                    snapshot[i].theHealth = 0;
            }
        }

        int spawned = 0;
        string[] tokens = payload.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < tokens.Length; i++)
        {
            try
            {
                string[] parts = tokens[i].Split(',');
                if (parts.Length < 4) continue;

                int zombieType = int.Parse(parts[0], CultureInfo.InvariantCulture);
                int row = int.Parse(parts[1], CultureInfo.InvariantCulture);
                float x = float.Parse(parts[2], CultureInfo.InvariantCulture);
                bool mindControlled = parts[3] == "1";

                SpawnZombie(row, zombieType, x, mindControlled, IgnoreTerrain.Value);
                spawned++;
            }
            catch (Exception ex)
            {
                DebugLogger.Error($"[QuickZombieSetup] Token decode failure on '{tokens[i]}': {ex.Message}");
            }
        }

        return spawned;
    }

    private static void SpawnZombie(int row, int zombieType, float x, bool mindControlled, bool ignoreTerrain)
        => CreateZombie.Instance.SetZombie(row, (ZombieType)zombieType, x, mindControlled, ignoreTerrain);

    #endregion

    #region Disk I/O

    private void LoadSetupsFromDisk()
    {
        try
        {
            if (File.Exists(SavedSetupZombiePath))
            {
                string json = File.ReadAllText(SavedSetupZombiePath);
                _savedSetups = JsonConvert.DeserializeObject<Dictionary<string, string>>(json)
                               ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[QuickZombieSetup] Failed to load setups from disk: {ex.Message}");
            _savedSetups = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        RefreshLoadOptions();
    }

    private void SaveSetupsToDisk()
    {
        try
        {
            File.WriteAllText(SavedSetupZombiePath, JsonConvert.SerializeObject(_savedSetups, Formatting.Indented));
        }
        catch (Exception ex)
        {
            DebugLogger.Error($"[QuickZombieSetup] Failed to save setups to disk: {ex.Message}");
        }
    }

    #endregion

    #region UI Helpers

    private void RefreshLoadOptions()
    {
        SelectedLoadSetup.Options.Clear();
        int id = 0;
        foreach (var kvp in _savedSetups)
            SelectedLoadSetup.AddOption(id++, kvp.Key);
    }

    private string GetSelectedSetupName()
    {
        if (SelectedLoadSetup.SelectedValues?.Count > 0)
        {
            int selectedId = SelectedLoadSetup.SelectedValues.First();
            if (SelectedLoadSetup.Options.TryGetValue(selectedId, out string name))
                return name;
        }
        return null;
    }

    /// <summary>
    /// Temporarily overrides a button's text, then restores it after <paramref name="duration"/> seconds.
    /// </summary>
    private static IEnumerator FlashButtonText(ButtonSetting button, string flash, string restore, float duration, Action onDone = null)
    {
        button.CustomButtonText = flash;
        yield return new WaitForSeconds(duration);
        button.CustomButtonText = restore;
        onDone?.Invoke();
    }

    #endregion
}
