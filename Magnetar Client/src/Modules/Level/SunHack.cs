using System;
using HarmonyLib;
using Magnetar_Client.UI.Setting;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class SunHack : Module
{
    // Mod Info
    public override string Name { get; set; } = "Sun Hack";
    public override string Description { get; set; } = "Gives you unlimited sun.";
    public override string SearchHints { get; set; } = "unlimited sun infinite sun snu sum ifnite finite sun" +
        "ulimited sun limitless sun unrestricted sun endless sun sunmultiplier solarmultiplier Money Hack Money Cheat " +
        "sunboost sunbonus sunpowerup sonmultiplier sunmultiplyer sunmultipliar sunmultipier sunmultyplier sunmulltiplier" +
        " sunmultaplier lightmultiplier raymultiplier sunfactor sunamplifier sunintensifier sunenhancer solmultiplier sunx2";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod data
    public static SunHack instance;

    public BoolSetting UnlimitedSun;
    private int? _originalSunAmount;
    private IntSetting sunSetting;
    private BoolSetting preserveOriginalSetting;

    public BoolSetting SunMultipier;
    private FloatSetting sunMultiplierSetting;

    // State trackers for live toggling
    private bool _lastUnlimitedState;
    private bool _lastMultiplierState;
    private float _originalSunEfficiency = 1f;

    // extra
    public BoolSetting Active_AutoSunCD;
    public FloatSetting AutoSunCD;
    public BoolSetting AllowSunDropAnywhere;
    public BoolSetting DisableAutoSun;

    public SunHack()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("Unlimited Sun");

        UnlimitedSun = new BoolSetting("Unlimited Sun", true)
        {
            Tooltip = "Overrides the sun value each frame with the amount specified below"
        };
        sunSetting = new IntSetting("Sun Amount", 0, 50000, 50000)
        {
            Tooltip = "Target sun amount to lock when Unlimited Sun is enabled"
        };
        preserveOriginalSetting = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "If true, restores the sun amount to what it was before enabling"
        };

        AddSettings(UnlimitedSun, sunSetting, preserveOriginalSetting);
        EndCategory();

        CreateCategory("Sun Multiplier");

        SunMultipier = new BoolSetting("Sun Multiplier", false)
        {
            Tooltip = "Multiplies sun gained while this option is enabled"
        };
        sunMultiplierSetting = new FloatSetting("Multiplier", 0, 10, 2, 3)
        {
            Tooltip = "Multiplier applied to sun gained when Sun Multiplier is enabled"
        };

        AddSettings(SunMultipier, sunMultiplierSetting);
        EndCategory();

        CreateCategory("Extra");

        Active_AutoSunCD = new BoolSetting("Custom Automatic sun drop cd", false)
        {
            Tooltip = "Overrides the automatic falling sun cooldown with the value below"
        };
        AutoSunCD = new FloatSetting("Automatic sun drop cd", 0, 20, 7.5f, 3, 0)
        {
            Tooltip = "Maximum cooldown in seconds between automatic falling sun drops"
        };
        AllowSunDropAnywhere = new BoolSetting("Allow Sun drop anywhere", false)
        {
            OnValueChanged = disableAutoSun,
            Tooltip = "Forces falling sun to drop even in levels where auto sun is normally disabled"
        };
        DisableAutoSun = new BoolSetting("Force disable auto sun", false)
        {
            Tooltip = "Force disables automatic falling sun"
        };

        AddSettings(Active_AutoSunCD, AutoSunCD, AllowSunDropAnywhere);
        EndCategory();

        GameData.Actions.OnBoardInstantiated += (_) => { wasAutoSun = true; };
        GameData.Actions.OnPuBoardInstantiated += (_) =>
        {
            _lastUnlimitedState = false;
            _originalSunAmount = null;
        };
    }

    // Mod Logic

    private static float last_fallsuncd;
    private static bool wasAutoSun = true;

    public override void OnUpdateActive()
    {
        if (!GameData.PuBoardInstanceIsNull)
        {
            UpdateNewPvz(GameData.PuBoardInstance);
            return;
        }

        if (GameData.BoardInstanceIsNull) return;

        // --- Unlimited Sun ---
        if (UnlimitedSun.Value != _lastUnlimitedState)
        {
            if (UnlimitedSun.Value) // Just turned ON
            {
                _originalSunAmount = GameData.BoardInstance.theSun;
            }
            else // Just turned OFF
            {
                if (_originalSunAmount.HasValue && preserveOriginalSetting.Value)
                    GameData.BoardInstance.theSun = _originalSunAmount.Value;

                _originalSunAmount = null;
            }
            _lastUnlimitedState = UnlimitedSun.Value;
        }

        // Execution
        if (UnlimitedSun.Value)
        {
            GameData.BoardInstance.theSun = sunSetting.Value;
        }

        // --- Sun Multiplier ---
        if (SunMultipier.Value != _lastMultiplierState)
        {
            if (SunMultipier.Value) // Just turned ON
            {
                _originalSunEfficiency = GameData.BoardInstance.sunEfficiency;
            }
            else // Just turned OFF
            {
                GameData.BoardInstance.sunEfficiency = _originalSunEfficiency;
            }
            _lastMultiplierState = SunMultipier.Value;
        }

        // Execution
        if (SunMultipier.Value)
        {
            GameData.BoardInstance.sunEfficiency = sunMultiplierSetting.Value;
        }

        // Auto Sun Drop
        if (Active_AutoSunCD.Value)
        {
            if (GameData.BoardInstance.theFallingSunCountDown > Math.Min(AutoSunCD.Value, last_fallsuncd))
                GameData.BoardInstance.theFallingSunCountDown = AutoSunCD.Value;

            // Update fall sun cd manually (if allow sun drop anywhere)
            if (AllowSunDropAnywhere.Value && last_fallsuncd == GameData.BoardInstance.theFallingSunCountDown && Time.timeScale != 0)
                GameData.BoardInstance.theFallingSunCountDown -= Time.deltaTime;

            last_fallsuncd = GameData.BoardInstance.theFallingSunCountDown;
        }

        if (AllowSunDropAnywhere.Value)
        {
            if (!GameData.BoardInstance.fallSun)
            {
                wasAutoSun = false;
                GameData.BoardInstance.fallSun = true;
            }

            if (GameData.BoardInstance.theFallingSunCountDown <= 0 && GameAPP.theGameStatus == GameStatus.InGame)
            {
                int col = UnityEngine.Random.RandomRangeInt(3, 10);
                createManualFallSun(col);
                GameData.BoardInstance.theFallingSunCountDown = 7.5f;
            }
        }
    }

    public override void OnDisable()
    {
        if (!GameData.PuBoardInstanceIsNull)
        {
            if (_lastUnlimitedState)
            {
                if (_originalSunAmount.HasValue && preserveOriginalSetting.Value)
                {
                    GameData.PuBoardInstance.theSun = _originalSunAmount.Value;
                    GameData.PuBoardInstance.RefreshSun();
                }

                _originalSunAmount = null;
                _lastUnlimitedState = false;
            }
            _lastMultiplierState = false;
        }

        if (!GameData.BoardInstanceIsNull)
        {
            // Clean up Unlimited Sun
            if (_lastUnlimitedState)
            {
                if (_originalSunAmount.HasValue && preserveOriginalSetting.Value)
                    GameData.BoardInstance.theSun = _originalSunAmount.Value;

                _originalSunAmount = null;
                _lastUnlimitedState = false;
            }

            // Clean up Multiplier
            if (_lastMultiplierState)
            {
                GameData.BoardInstance.sunEfficiency = _originalSunEfficiency;
                _lastMultiplierState = false;
            }
        }

        disableAutoSun();
    }

    public void disableAutoSun(bool enable = false)
    {
        if (enable) return;

        if (!GameData.BoardInstanceIsNull) GameData.BoardInstance.fallSun = wasAutoSun;
        wasAutoSun = true;
    }

    public void createManualFallSun(int col)
    {
        CreateItem.Instance.SetCoin(col, -1, 0, 1);
    }

    private void UpdateNewPvz(PuBoard board)
    {
        if (UnlimitedSun.Value != _lastUnlimitedState)
        {
            if (UnlimitedSun.Value)
            {
                _originalSunAmount = board.theSun;
            }
            else
            {
                if (_originalSunAmount.HasValue && preserveOriginalSetting.Value)
                {
                    board.theSun = _originalSunAmount.Value;
                    board.RefreshSun();
                }
                _originalSunAmount = null;
            }
            _lastUnlimitedState = UnlimitedSun.Value;
        }

        if (UnlimitedSun.Value && board.theSun != sunSetting.Value)
        {
            board.theSun = sunSetting.Value;
            board.RefreshSun();
        }
    }

    [HarmonyPatch(typeof(PuBoard), nameof(PuBoard.GetSun))]
    public static class NewPvzGetSunPatch
    {
        [HarmonyPrefix]
        public static void Prefix(ref int value)
        {
            if (instance == null || !instance.Active) return;
            if (!instance.SunMultipier.Value || instance.UnlimitedSun.Value) return;
            if (value <= 0) return;

            value = Mathf.Max(1, Mathf.RoundToInt(value * instance.sunMultiplierSetting.Value));
        }
    }
}
