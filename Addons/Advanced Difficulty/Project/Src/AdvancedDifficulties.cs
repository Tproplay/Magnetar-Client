using System.Collections.Generic;
using AdvancedDifficulty.Config;
using Magnetar_Client.Modules;
using Magnetar_Client.UI.Setting;
using UnityEngine;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#elif BEPINEX || RELEASE_BEPINEX
#endif

namespace AdvancedDifficulty;

public class AdvancedDifficulties : Module
{
    // Mod Info
    public override string Name { get; set; } = "Advanced Difficulties";
    public override string Description { get; set; } = "Allows you to modify difficulty settings.";
    public override string SearchHints { get; set; } = "advanceddifficulties advanceddifficuties advanceddifficulty customdifficulty difficultymodifier difficultysettings scaledifficulty" +
        " difficultyeditor game difficultyconfig difficultychanger hardmod easymod difficultybalancer customdifficultycustomizer" +
        " diffeditor difficultyoverride adjustmentmod challengedifficulty difficultyselector diffmanager customchallenge";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Addon;

    // Mod Data
    public static AdvancedDifficulties instance;
    public static int MaxDifficulty = 5;

    public BoolSetting AllowSkinDifficultychange;
    public IntSetting MaxDifficultySetting;

    public LabelSetting AdvancedLabel;
    public SectionSetting CustomDifficultySection;

    public AdvancedDifficulties()
    {
        instance = this;

        CreateCategory("General");

        AllowSkinDifficultychange = new("Allow changing difficulty in skin levels", true)
        {
            Tooltip = "Unlocks the difficulty slider in Skin levels instead of forcing difficulty 5."
        };

        MaxDifficultySetting = new("Max Game Difficulty", 0, 15, 6, 0)
        {
            Tooltip = "Maximum difficulty level selectable on the difficulty slider (0–15).",
            OnValueChanged = (value) =>
            {
                MaxDifficulty = value;
                DifficultyConfigManager.InvalidateCache();
            },
        };

        AddSettings(AllowSkinDifficultychange, MaxDifficultySetting);
        EndCategory();

        CreateCategory("Advanced");

        AdvancedLabel = new(
            "This section allows you to register your own custom difficulty.\n" +
            "Difficulty 6 is already coded, you may overwrite the values\n" +
            "through Custom Difficulty Config.\n" +
            "On Difficulty 5:\n" +
            "   Zombie Insta-kill Threshold % = 40\n" +
            "   Odyssey Health multiplier = 1.5\n" +
            "   Hypnosis Resistance % = 50\n" +
            "On Difficulty 6:\n" +
            "   First Wave Arrival Time = 10\n" +
            "   Zombie Speed Multiplier = 1.4\n" +
            "   Wave Interval = 3");

        CustomDifficultySection = new("Custom Difficulty Config",
            (index) =>
            {
                var settings = new List<Setting>
                {
                    new IntSetting("Difficulty level", 6, 15, 7, 0)
                    {
                        Tooltip = "Target difficulty level ID (6–15) this profile applies to.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new StringSetting("Difficulty Name", $"Custom difficulty: {index}")
                    {
                        Tooltip = "Label shown on the difficulty slider. Supports Unity rich text tags.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Zombie Speed Multiplier", 0, 3, -1, 3)
                    {
                        Tooltip = "Multiplies base zombie movement speed. Set to 0 or negative to use the game default.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Damage Reduction %", 0, 100, 60, 3, 0, 100)
                    {
                        Tooltip = "Percentage of incoming damage reduced on zombies (0% = full damage, 100% = immune).",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Zombie Spawn Multiplier", 0.2f, 5, -1, 3, 0)
                    {
                        Tooltip = "Multiplies the number of zombies spawned per wave. Set to 0 or negative to use the game default.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Zombie Insta-kill Threshold %", 0, 100, 40, 3, 0, 100)
                    {
                        Tooltip = "Percent of a charred/explosive hit's damage used to check if a zombie is insta-killed.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new BoolSetting("Insta-kill ignore armor", false)
                    {
                        Tooltip = "If enabled, insta-kill checks only the zombie's base health and ignores first armor health.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("First Wave Arrival Time", 0, 20, -1, 3)
                    {
                        Tooltip = "Delay in seconds before the first wave spawns. Set to negative to use Wave Interval or game default.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Wave Interval", 0, 20, -1, 3)
                    {
                        Tooltip = "Time in seconds between zombie waves. Set to 0 or negative to use the game default.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Odyssey Health multiplier", 1, 5, 1.5f, 3, 0.01f)
                    {
                        Tooltip = "Scales zombie health multiplier in Odyssey/Travel mode relative to the default 1.5x.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Convyer Interval", 0, 10, -1, 3)
                    {
                        Tooltip = "Time in seconds between conveyor belt seed drops. Set to negative to use the game default.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                    new FloatSetting("Hypnosis Resistance %", 0, 100, 50, 3, 0, 100)
                    {
                        Tooltip = "Chance for zombies to resist standard mind control / hypnosis effects. Bypassed by forced hypnosis.",
                        OnValueChanged = _ => DifficultyConfigManager.InvalidateCache()
                    },
                };
                return settings;
            }, 0)
        {
            Tooltip = "Add custom difficulty profiles to override gameplay values for specific difficulty levels.",
            OnSectionsChanged = DifficultyConfigManager.InvalidateCache
        };

        AddSettings(AdvancedLabel, CustomDifficultySection);
        EndCategory();
    }

    // Mod Logic
    public override void OnEnable()
    {
        MaxDifficulty = MaxDifficultySetting.Value;
        DifficultyConfigManager.InvalidateCache();
    }

    public override void OnDisable()
    {
        MaxDifficulty = 5;
        DifficultyConfigManager.InvalidateCache();
    }

    public override void OnUpdateActive()
    {
    }

    public struct BoardConfig
    {
        public float conveyInterval;
        public float firstWaveArrivedTimer;
        public float zombieSpeedMultiplier;
        public float waveInterval;
        public float zombieCountMultiplier;
    }
}
