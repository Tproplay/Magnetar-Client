using Magnetar_Client.UI.Setting;

namespace Magnetar_Client.Modules;

public class MoneyHack : Module
{
    // Mod Info
    public override string Name { get; set; } = "Money Hack";
    public override string Description { get; set; } = "Dave will become rich with this one.";
    public override string SearchHints { get; set; } = "unlimited money infinite money mny mney ifnite finite" +
        "ulimited limitless unrestricted endless moneymultiplier cashmultiplier moneyboost moneybonus moneyincrease" +
        " moneymultiplyer monymultiplier moenymultiplier moneymultipier moneymultaplier moneymulltiplier moneymultipyler" +
        " wealthmultiplier richesmultiplier coinmultiplier dollarmultiplier currencymultiplier moneyfactor moneyx2 cashboost";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod data
    public static MoneyHack instance;

    public BoolSetting UnlimitedMoney;
    private int? _originalMoneyAmount;
    private IntSetting moneySetting;
    private BoolSetting preserveOriginalSetting;

    public BoolSetting MoneyMultiplier;
    public FloatSetting moneyMultiplierSetting;

    // State trackers for live toggling
    private bool _lastUnlimitedState;
    private bool _lastMultiplierState;
    private float _originalMoneyEfficiency = 1f;

    public override bool Active { get; set; }

    public MoneyHack()
    {
        instance = this;

        CreateCategory("Unlimited Money");

        UnlimitedMoney = new BoolSetting("Unlimited Money", true)
        {
            Tooltip = "Overrides the Money Value each frame with the Amount specified below"
        };
        moneySetting = new IntSetting("Unlimited Money Amount", 0, 99999, 99999)
        {
            Tooltip = "Target money amount to lock when Unlimited Money is enabled"
        };
        preserveOriginalSetting = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "If true, sets the money amount back to what it was before enabling the module"
        };

        AddSettings(UnlimitedMoney, moneySetting, preserveOriginalSetting);
        EndCategory();

        CreateCategory("Money Multiplier");

        MoneyMultiplier = new BoolSetting("Money Multiplier", false)
        {
            Tooltip = "Multiplies the money gained while this option is enabled"
        };
        moneyMultiplierSetting = new FloatSetting("Multiplier", 0, 10, 2, 3)
        {
            Tooltip = "Multiplier applied to the money gained when Money Multiplier is enabled"
        };

        AddSettings(MoneyMultiplier, moneyMultiplierSetting);
        EndCategory();
    }

    // Mod Logic
    public override void OnDisable()
    {
        if (GameData.BoardInstanceIsNull) return;

        // Clean up Unlimited Money
        if (_lastUnlimitedState)
        {
            if (_originalMoneyAmount.HasValue && preserveOriginalSetting.Value)
                GameData.BoardInstance.theMoney = _originalMoneyAmount.Value;

            _originalMoneyAmount = null;
            _lastUnlimitedState = false;
        }

        // Clean up Multiplier
        if (_lastMultiplierState)
        {
            GameData.BoardInstance.moneyEfficiency = _originalMoneyEfficiency;
            _lastMultiplierState = false;
        }
    }

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull) return;

        // --- Unlimited Money ---
        if (UnlimitedMoney.Value != _lastUnlimitedState)
        {
            if (UnlimitedMoney.Value) // Just turned ON
            {
                _originalMoneyAmount = GameData.BoardInstance.theMoney;
            }
            else // Just turned OFF
            {
                if (_originalMoneyAmount.HasValue && preserveOriginalSetting.Value)
                    GameData.BoardInstance.theMoney = _originalMoneyAmount.Value;

                _originalMoneyAmount = null;
            }
            _lastUnlimitedState = UnlimitedMoney.Value;
        }

        // Execution
        if (UnlimitedMoney.Value)
        {
            GameData.BoardInstance.theMoney = moneySetting.Value;
        }

        // --- Money Multiplier ---
        if (MoneyMultiplier.Value != _lastMultiplierState)
        {
            if (MoneyMultiplier.Value) // Just turned ON
            {
                _originalMoneyEfficiency = GameData.BoardInstance.moneyEfficiency;
            }
            else // Just turned OFF
            {
                GameData.BoardInstance.moneyEfficiency = _originalMoneyEfficiency;
            }
            _lastMultiplierState = MoneyMultiplier.Value;
        }

        // Execution
        if (MoneyMultiplier.Value)
        {
            GameData.BoardInstance.moneyEfficiency = moneyMultiplierSetting.Value;
        }
    }
}
