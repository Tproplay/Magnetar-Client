using System.Collections.Generic;
using Magnetar_Client.UI.Setting;
using static Magnetar_Client.Utils.Translator;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppGameLevel.RogueShooting;
using Il2CppUI;
#elif BEPINEX || RELEASE_BEPINEX
using GameLevel.RogueShooting;
using UI;
#endif

namespace Magnetar_Client.Modules;

public partial class GodsEvolvedHack : Module
{
    public override string Name { get; set; } = "Gods Evolved Hack";
    public override string Description { get; set; } = "Various Utils to make Gods Evolved Easier";
    public override string SearchHints { get; set; } = "godsevolvedutil godsevolved helper utility cheats mod godsevolvedhack" +
        "godsevolvedmod trainer easetools assistant godsevolvedcheats godsevolvedtrainer utilitymod mods helpertools" +
        " gameutils godsevolvedhelper godsevolvedutilities qualityoflife qol devutils godsevolvedassist";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    public static GodsEvolvedHack instance;

    private readonly List<ILiveSetting> allLiveSettings = new();
    private readonly Dictionary<Quality, LiveFloatSetting> qualitySettings = new();

    // Quality Weight Settings
    public FloatSetting QualityDefaultWeight;
    public FloatSetting QualitySilverWeight;
    public FloatSetting QualityGoldtWeight;
    public FloatSetting QualityDiamondWeight;
    public FloatSetting QualityCurseWeight;
    public FloatSetting QualityIridescentWeight;
    public FloatSetting QualityRandomWeight;

    // Multiplier Settings
    public FloatSetting BaseDamageMultiplierSetting;
    public FloatSetting DamageMultiplier1Setting;
    public FloatSetting DamageMultiplier2Setting;
    public FloatSetting DamageMultiplier3Setting;
    public FloatSetting BaseHealthMultiplierSetting;
    public FloatSetting HealthMultiplier1Setting;
    public FloatSetting HealthMultiplier2Setting;
    public FloatSetting HealthMultiplier3Setting;
    public FloatSetting BaseSpeedMultiplierSetting;
    public FloatSetting SpeedMultiplier1Setting;
    public FloatSetting SpeedMultiplier2Setting;
    public FloatSetting SpeedMultiplier3Setting;

    // Live Combat & Stats Settings
    public BoolSetting UncrashableSetting;
    public FloatSetting ShieldHealthSetting;
    public FloatSetting ReviveCDSetting;
    public FloatSetting MaxPlantCountSetting;
    public FloatSetting DebuffPointSetting;
    public FloatSetting RefreshCountSetting;

    // Live Lucky & Pity Settings
    public FloatSetting LuckySetting;
    public FloatSetting LuckyMultiplierSetting;
    public FloatSetting MaxLuckySetting;
    public FloatSetting MinLuckySetting;
    public BoolSetting LuckyShowSetting;
    public FloatSetting PityThresholdSetting;
    public BoolSetting PityEnabledSetting;
    public BoolSetting SuperQualitativeSetting;

    // Live Level & Modes Settings
    public SelectSetting RandomTypeSetting;
    public MultiSelectSetting Scene1Setting;
    public MultiSelectSetting Scene2Setting;
    public MultiSelectSetting Scene3Setting;
    public FloatSetting MaxStageSetting;
    public FloatSetting StageSetting;
    public FloatSetting DifficultySetting;
    public BoolSetting EndlessSetting;
    public BoolSetting ContinuousMoveSetting;
    public BoolSetting CanTabSetting;
    public BoolSetting CheatHardSetting;
    public BoolSetting HellModeSetting;
    public BoolSetting SuperUpgradeSetting;
    public FloatSetting GodCoinRewardsSetting;

    private LiveBoolSetting superQualitativeLive;
    private LiveFloatSetting luckyMultiplierLive;

    public GodsEvolvedHack()
    {
        instance = this;

        CreateCategory("Quality Weight");
        QualityDefaultWeight = CreateWeightSetting("Default Quality Weight", Quality.Default, 50).Setting;
        QualityDefaultWeight.Tooltip = "Spawn weight for Default quality buffs";
        QualitySilverWeight = CreateWeightSetting("Silver Quality Weight", Quality.silver, 50).Setting;
        QualitySilverWeight.Tooltip = "Spawn weight for Silver quality buffs";
        QualityGoldtWeight = CreateWeightSetting("Gold Quality Weight", Quality.gold, 50).Setting;
        QualityGoldtWeight.Tooltip = "Spawn weight for Gold quality buffs";
        QualityDiamondWeight = CreateWeightSetting("Diamond Quality Weight", Quality.diamond, 50).Setting;
        QualityDiamondWeight.Tooltip = "Spawn weight for Diamond quality buffs";
        QualityIridescentWeight = CreateWeightSetting("Prismatic Quality Weight", Quality.iridescent, 0).Setting;
        QualityIridescentWeight.Tooltip = "Spawn weight for Prismatic quality buffs";
        QualityCurseWeight = CreateWeightSetting("Curse Quality Weight", Quality.curse, 0).Setting;
        QualityCurseWeight.Tooltip = "Spawn weight for Curse quality buffs";
        QualityRandomWeight = CreateWeightSetting("Random Quality Weight", Quality.random, 0).Setting;
        QualityRandomWeight.Tooltip = "Spawn weight for Random quality buffs";

        AddSettings(
            QualityDefaultWeight,
            QualitySilverWeight,
            QualityGoldtWeight,
            QualityDiamondWeight,
            QualityIridescentWeight,
            QualityCurseWeight,
            QualityRandomWeight
        );
        EndCategory();

        CreateCategory("Multipliers");
        BaseDamageMultiplierSetting = CreateLiveFloatSetting("Base Damage Multiplier", 0, 10, 1, 2, 0, 100,
            m => m.BaseDamageMultiplier, (m, v) => m.BaseDamageMultiplier = v).Setting;
        BaseDamageMultiplierSetting.Tooltip = "Base damage multiplier for Gods Evolved";
        DamageMultiplier1Setting = CreateLiveFloatSetting("Damage Multiplier 1", 0, 10, 1, 2, 0, 100,
            m => m.damageMultiplier1, (m, v) => m.damageMultiplier1 = v).Setting;
        DamageMultiplier1Setting.Tooltip = "Damage multiplier for stage 1";
        DamageMultiplier2Setting = CreateLiveFloatSetting("Damage Multiplier 2", 0, 10, 1, 2, 0, 100,
            m => m.damageMultiplier2, (m, v) => m.damageMultiplier2 = v).Setting;
        DamageMultiplier2Setting.Tooltip = "Damage multiplier for stage 2";
        DamageMultiplier3Setting = CreateLiveFloatSetting("Damage Multiplier 3", 0, 10, 1, 2, 0, 100,
            m => m.damageMultiplier3, (m, v) => m.damageMultiplier3 = v).Setting;
        DamageMultiplier3Setting.Tooltip = "Damage multiplier for stage 3";

        BaseHealthMultiplierSetting = CreateLiveFloatSetting("Base Health Multiplier", 0, 10, 1, 2, 0, 100,
            m => m.BaseHealthMulitpier, (m, v) => m.BaseHealthMulitpier = v).Setting;
        BaseHealthMultiplierSetting.Tooltip = "Base zombie health multiplier for Gods Evolved";
        HealthMultiplier1Setting = CreateLiveFloatSetting("Health Multiplier 1", 0, 10, 1, 2, 0, 100,
            m => m.healthMultiplier1, (m, v) => m.healthMultiplier1 = v).Setting;
        HealthMultiplier1Setting.Tooltip = "Zombie health multiplier for stage 1";
        HealthMultiplier2Setting = CreateLiveFloatSetting("Health Multiplier 2", 0, 10, 1, 2, 0, 100,
            m => m.healthMultiplier2, (m, v) => m.healthMultiplier2 = v).Setting;
        HealthMultiplier2Setting.Tooltip = "Zombie health multiplier for stage 2";
        HealthMultiplier3Setting = CreateLiveFloatSetting("Health Multiplier 3", 0, 10, 1, 2, 0, 100,
            m => m.healthMultiplier3, (m, v) => m.healthMultiplier3 = v).Setting;
        HealthMultiplier3Setting.Tooltip = "Zombie health multiplier for stage 3";

        BaseSpeedMultiplierSetting = CreateLiveFloatSetting("Base Speed Multiplier", 0, 10, 1, 2, 0, 100,
            m => m.BaseSpeedMultiplier, (m, v) => m.BaseSpeedMultiplier = v).Setting;
        BaseSpeedMultiplierSetting.Tooltip = "Base zombie speed multiplier for Gods Evolved";
        SpeedMultiplier1Setting = CreateLiveFloatSetting("Speed Multiplier 1", 0, 10, 1, 2, 0, 100,
            m => m.speedMultiplier1, (m, v) => m.speedMultiplier1 = v).Setting;
        SpeedMultiplier1Setting.Tooltip = "Zombie speed multiplier for stage 1";
        SpeedMultiplier2Setting = CreateLiveFloatSetting("Speed Multiplier 2", 0, 10, 1, 2, 0, 100,
            m => m.speedMultiplier2, (m, v) => m.speedMultiplier2 = v).Setting;
        SpeedMultiplier2Setting.Tooltip = "Zombie speed multiplier for stage 2";
        SpeedMultiplier3Setting = CreateLiveFloatSetting("Speed Multiplier 3", 0, 10, 1, 2, 0, 100,
            m => m.speedMultiplier3, (m, v) => m.speedMultiplier3 = v).Setting;
        SpeedMultiplier3Setting.Tooltip = "Zombie speed multiplier for stage 3";

        AddSettings(
            BaseDamageMultiplierSetting,
            DamageMultiplier1Setting,
            DamageMultiplier2Setting,
            DamageMultiplier3Setting,
            BaseHealthMultiplierSetting,
            HealthMultiplier1Setting,
            HealthMultiplier2Setting,
            HealthMultiplier3Setting,
            BaseSpeedMultiplierSetting,
            SpeedMultiplier1Setting,
            SpeedMultiplier2Setting,
            SpeedMultiplier3Setting
        );
        EndCategory();

        CreateCategory("Combat & Stats");
        UncrashableSetting = CreateLiveBoolSetting("Uncrushable", false,
            m => m.uncrashable, (m, v) => m.uncrashable = v).Setting;
        UncrashableSetting.Tooltip = "Makes the player immune to crushing damage";
        ShieldHealthSetting = CreateLiveFloatSetting("Shield Health", 0, 100000, 0, 2, 0, float.MaxValue,
            m => m.shieldHealth, (m, v) => m.shieldHealth = v).Setting;
        ShieldHealthSetting.Tooltip = "Current shield health value";
        ReviveCDSetting = CreateLiveFloatSetting("Revive CD", 0, 3, 3, 3, 0, 60,
            m => m.reviveTimer / 1000f, (m, v) => m.reviveTimer = v * 1000f).Setting;
        ReviveCDSetting.Tooltip = "Cooldown in seconds before reviving";
        MaxPlantCountSetting = CreateLiveFloatSetting("Max Plant Count", 1, 5, 5, 0, 1, int.MaxValue,
            m => m.maxPlantCount, (m, v) => m.maxPlantCount = (int)v).Setting;
        MaxPlantCountSetting.Tooltip = "Maximum number of plants allowed on the board";
        DebuffPointSetting = CreateLiveFloatSetting("Debuff Point", 0, 2000, 0, 0, 0, int.MaxValue,
            m => m.debuffPoint, (m, v) => m.debuffPoint = (int)v).Setting;
        DebuffPointSetting.Tooltip = "Current debuff point total";
        RefreshCountSetting = CreateLiveFloatSetting("Refresh Count", 0, 10, 0, 0, 0, int.MaxValue,
            m => m.refreshCount, (m, v) => m.refreshCount = (int)v).Setting;
        RefreshCountSetting.Tooltip = "Remaining buff refresh count";

        AddSettings(UncrashableSetting, ShieldHealthSetting, ReviveCDSetting, MaxPlantCountSetting, DebuffPointSetting, RefreshCountSetting);
        EndCategory();

        CreateCategory("Lucky & Pity");
        LuckySetting = CreateLiveFloatSetting("Lucky", -100, 100, 0, 2, -10000, 10000,
            m => m.Lucky, (m, v) => m.Lucky = v).Setting;
        LuckySetting.Tooltip = "Current luck value affecting buff quality rolls";
        luckyMultiplierLive = CreateLiveFloatSetting("Lucky Multiplier", 0, 10, 1, 2, 0, 1000,
            m => m.LuckyMultiplier, null);
        LuckyMultiplierSetting = luckyMultiplierLive.Setting;
        LuckyMultiplierSetting.Tooltip = "Multiplier applied to luck gains";
        MaxLuckySetting = CreateLiveFloatSetting("Max Luck Points", 0, 100, 10, 2, 0, 10000,
            m => m.maxLucky, (m, v) => m.maxLucky = v).Setting;
        MaxLuckySetting.Tooltip = "Maximum possible luck points";
        MinLuckySetting = CreateLiveFloatSetting("Min Luck Points", -100, 100, -10, 2, -10000, 10000,
            m => m.minLucky, (m, v) => m.minLucky = v).Setting;
        MinLuckySetting.Tooltip = "Minimum possible luck points";
        LuckyShowSetting = CreateLiveBoolSetting("Show Luck Point", false,
            m => m.luckyShow, (m, v) => m.luckyShow = v).Setting;
        LuckyShowSetting.Tooltip = "Displays the current luck points on screen";
        PityThresholdSetting = CreateLiveFloatSetting("Pity Threshold", 0, 100, 10, 0, 0, 10000,
            m => m.pityThreshold, (m, v) => m.pityThreshold = (int)v).Setting;
        PityThresholdSetting.Tooltip = "Number of rolls before pity triggers";
        PityEnabledSetting = CreateLiveBoolSetting("Pity Enabled", true,
            m => m.pityEnabled, (m, v) => m.pityEnabled = v).Setting;
        PityEnabledSetting.Tooltip = "Enables the pity system for buff quality rolls";
        superQualitativeLive = CreateLiveBoolSetting("Super Qualitative", false,
            m => m.SuperQualitative, null);
        SuperQualitativeSetting = superQualitativeLive.Setting;
        SuperQualitativeSetting.Tooltip = "Enables Super Qualitative buff rolls";

        AddSettings(LuckySetting, LuckyMultiplierSetting, MaxLuckySetting, MinLuckySetting, LuckyShowSetting, PityThresholdSetting, PityEnabledSetting, SuperQualitativeSetting);
        EndCategory();

        CreateCategory("Level & Modes");
        RandomTypeSetting = CreateLiveSelectSetting("Random Zombie Type", typeof(RandomZombieType), (int)RandomZombieType.Default,
            m => (int)ShootingManager.randomType, (m, v) => ShootingManager.randomType = (RandomZombieType)v).Setting;
        RandomTypeSetting.Tooltip = "Selects the random zombie spawn mode";
        Scene1Setting = CreateLiveMultiSelectSetting("Scene 1", typeof(SceneType), (int)SceneType.Day,
            m => (int)m.scene1, (m, v) => m.scene1 = (SceneType)v, 120f).Setting;
        Scene1Setting.Tooltip = "Selects the map scene for stage 1";
        Scene2Setting = CreateLiveMultiSelectSetting("Scene 2", typeof(SceneType), (int)SceneType.Pool,
            m => (int)m.scene2, (m, v) => m.scene2 = (SceneType)v, 120f).Setting;
        Scene2Setting.Tooltip = "Selects the map scene for stage 2";
        Scene3Setting = CreateLiveMultiSelectSetting("Scene 3", typeof(SceneType), (int)SceneType.NormalBeach,
            m => (int)m.scene3, (m, v) => m.scene3 = (SceneType)v, 120f).Setting;
        Scene3Setting.Tooltip = "Selects the map scene for stage 3";
        MaxStageSetting = CreateLiveFloatSetting("Max Stage", 1, 3, 3, 0, 1, 3,
            m => m.maxStage, (m, v) => m.maxStage = (int)v).Setting;
        MaxStageSetting.Tooltip = "Maximum number of stages in the run";
        StageSetting = CreateLiveFloatSetting("Current Stage", 1, 3, 1, 0, 1, 10,
            m => m.stage, (m, v) => m.stage = (int)v).Setting;
        StageSetting.Tooltip = "Current stage number";
        DifficultySetting = CreateLiveFloatSetting("Difficulty", 0, 10, 0, 0, 0, 100,
            m => m.difficulty, (m, v) => m.difficulty = (int)v).Setting;
        DifficultySetting.Tooltip = "Current difficulty level";
        EndlessSetting = CreateLiveBoolSetting("Endless Mode", false,
            m => m.endless, (m, v) => m.endless = v).Setting;
        EndlessSetting.Tooltip = "Enables endless mode";
        ContinuousMoveSetting = CreateLiveBoolSetting("Continuous Move", false,
            m => m.continuousMove, (m, v) => m.continuousMove = v).Setting;
        ContinuousMoveSetting.Tooltip = "Enables continuous movement";
        CanTabSetting = CreateLiveBoolSetting("Can Tab", false,
            m => m.canTab, (m, v) => m.canTab = v).Setting;
        CanTabSetting.Tooltip = "Allows switching tabs during gameplay";
        CheatHardSetting = CreateLiveBoolSetting("Cheat Hard", false,
            m => m.cheatHard, (m, v) => m.cheatHard = v).Setting;
        CheatHardSetting.Tooltip = "Enables hard cheat mode";
        HellModeSetting = CreateLiveBoolSetting("Hell Mode", false,
            m => m.hellMode, (m, v) => m.hellMode = v).Setting;
        HellModeSetting.Tooltip = "Enables Hell Mode difficulty";
        SuperUpgradeSetting = CreateLiveBoolSetting("Super Upgrade", false,
            m => m.superUpgrade, (m, v) => m.superUpgrade = v).Setting;
        SuperUpgradeSetting.Tooltip = "Enables Super Upgrade mode";
        GodCoinRewardsSetting = CreateLiveFloatSetting("God Coin Rewards", 0, 100000, 0, 0, 0, 9999999,
            GetGodCoinRewards, SetGodCoinRewards).Setting;
        GodCoinRewardsSetting.Tooltip = "Total God Coin rewards awarded";

        AddSettings(
            RandomTypeSetting,
            Scene1Setting,
            Scene2Setting,
            Scene3Setting,
            MaxStageSetting,
            StageSetting,
            DifficultySetting,
            EndlessSetting,
            ContinuousMoveSetting,
            CanTabSetting,
            CheatHardSetting,
            HellModeSetting,
            SuperUpgradeSetting,
            GodCoinRewardsSetting
        );
        EndCategory();
    }

    public override void OnLanguageChanged()
    {
        if (RandomTypeSetting != null)
            RandomTypeSetting.CustomNames = TranslateEnum(typeof(RandomZombieType));
        if (Scene1Setting != null)
            Scene1Setting.CustomNames = TranslateEnum(typeof(SceneType));
        if (Scene2Setting != null)
            Scene2Setting.CustomNames = TranslateEnum(typeof(SceneType));
        if (Scene3Setting != null)
            Scene3Setting.CustomNames = TranslateEnum(typeof(SceneType));
    }

    public override void OnEnable()
    {
        foreach (var ls in allLiveSettings)
        {
            ls.SetDisabled(false);
            ls.IsLocked = false;
        }

        if (ShootingManager.Instance != null)
        {
            CaptureOriginals(ShootingManager.Instance);
            SyncUnlockedFromGame();
        }
    }

    public override void OnDisable()
    {
        if (ShootingManager.Instance != null)
        {
            RestoreOriginals(ShootingManager.Instance);
        }

        foreach (var ls in allLiveSettings)
        {
            ls.IsLocked = false;
            ls.SetDisabled(true);
            ls.ResetSlider();
        }
    }

    public override void OnUpdateActive()
    {
        if (ShootingManager.Instance == null) return;

        foreach (var ls in allLiveSettings)
        {
            if (ls.IsLocked)
            {
                ls.ApplyToGame(ShootingManager.Instance);
            }
        }
    }

    public override void OnSettingOpened() => SyncUnlockedFromGame();
    public override void OnSettingUpdate() => SyncUnlockedFromGame();
}
