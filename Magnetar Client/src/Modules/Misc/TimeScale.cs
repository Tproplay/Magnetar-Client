using HarmonyLib;
using Magnetar_Client.UI.Setting;
using UnityEngine;
using System.Collections.Generic;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuBoardStatus = Il2CppNewPVZ.BoardStatus;
#elif BEPINEX || RELEASE_BEPINEX
using PuBoardStatus = NewPVZ.BoardStatus;
#endif

namespace Magnetar_Client.Modules;

public class TimeScale : Module
{
    // Mod Info
    public override string Name { get; set; } = "Time Scale";
    public override string Description { get; set; } = "Changes the Time scale.";
    public override string SearchHints { get; set; } = "timescale slowmo slowmotion slow-mo speedmultiplier " +
        "gamespeed timespeed slowmoion slowmoshun slowmow slomo slomotion slomow timesclae timescael timescal" +
        " timesclae speedfactor timescaleup timescaleslow timescalebot speedcontrol fastforward speedchange" +
        " bullettime speedup speeddown velocitycontrol timingmultiplier timefactor";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Misc;
    public override bool EnableInVanillaMode { get; set; } = true;

    // Mod data
    public static TimeScale instance;

    public FloatSetting TimeScaleSetting;

    public SectionSetting ButtonsSection;
    public BoolSetting ResetOnDoubleActive;
    public BoolSetting DisableOnGamePaused;
    public BoolSetting ReEnableAfterPause;

    public float TargetSpeed { get; private set; } = 1f;
    private bool wasPausedLastFrame;

    public TimeScale()
    {
        instance = this;

        CreateCategory("General");

        TimeScaleSetting = new FloatSetting("Time Scale (Engine)", 0f, 10f, 1f, 3, 0)
        {
            OnValueChanged = x =>
            {
                if (instance.Active && !IsGamePaused())
                {
                    TargetSpeed = x;
                    Time.timeScale = x;
                }
            },
            IsDisabled = true
        };
        AddSettings(TimeScaleSetting);

        EndCategory();
        CreateCategory("Buttons");

        ButtonsSection = new("Preferences",
            (index) => new List<Setting>
            {
                new FloatSetting("Speed setting", 0f, 10f, 1f, 3, 0),
                new BindSetting("Control button"),
            },
            0
            );
        
        AddSettings(ButtonsSection);
        EndCategory();
        CreateCategory("Extra");

        ResetOnDoubleActive = new BoolSetting("Reset on double click", true);
        DisableOnGamePaused = new BoolSetting("Disable on game paused", true);
        ReEnableAfterPause = new BoolSetting("Re-enable after pause", true);

        AddSettings(ResetOnDoubleActive, DisableOnGamePaused, ReEnableAfterPause);
        EndCategory();
    }

    public override void OnEnable()
    {
        TimeScaleSetting.IsDisabled = false;
    }

    public override void OnDisable()
    {
        TimeScaleSetting.IsDisabled = true;
        if (!IsGamePaused()) Time.timeScale = 1f;
    }

    public override void OnUpdateActive()
    {
        if (ClientConfig.InGUI) return;

        // Handle keybind shortcuts
        foreach (var section in ButtonsSection.Sections)
        {
            var key = ((BindSetting)section.Find("Control button")).BindKeys;
            if (GetKeyComboDown(key))
            {
                var speed = ((FloatSetting)section.Find("Speed setting")).Value;

                if (Mathf.Approximately(TargetSpeed, speed))
                {
                    if (ResetOnDoubleActive.Value) SetGameSpeed(1f);
                }
                else
                {
                    SetGameSpeed(speed);
                }

            }
        }
    }

    public override void OnUpdate()
    {
        base.OnUpdate();

        bool currentlyPaused = IsGamePaused();

        if (wasPausedLastFrame && !currentlyPaused)
        {
            if (Active && ReEnableAfterPause.Value)
            {
                Time.timeScale = TargetSpeed;
            }
        }

        wasPausedLastFrame = currentlyPaused;

        TimeScaleSetting.Value = Time.timeScale;
    }

    public void SetGameSpeed(float speed)
    {
        TargetSpeed = speed;

        if (DisableOnGamePaused.Value && IsGamePaused()) return;

        Time.timeScale = speed;
    }

    private bool IsGamePaused()
    {
        var status = GameAPP.theGameStatus;
        bool isPausedStatus = (status == GameStatus.OpenOptions || status == GameStatus.Pause)
            || (!GameData.PuBoardInstanceIsNull && GameData.PuBoardInstance.theStatus == PuBoardStatus.Pause);
        return Time.timeScale == 0f && isPausedStatus;
    }

    [HarmonyPatch(typeof(SlowTrigger), nameof(SlowTrigger.Clicking))]
    public static class SlowTriggerPatch
    {
        [HarmonyPrefix]
        public static bool Prefix()
        {
            if (instance == null || !instance.Active)
                return true;

            if (Mathf.Approximately(instance.TargetSpeed, 0.2f))
            {
                instance.SetGameSpeed(1.0f);
            }
            else
            {
                instance.SetGameSpeed(0.2f);
            }

            return false;
        }
    }
}
