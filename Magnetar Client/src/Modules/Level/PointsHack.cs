using Magnetar_Client.UI.Setting;

namespace Magnetar_Client.Modules;

public class PointsHack : Module
{
    // Mod Info
    public override string Name { get; set; } = "Points Hack";
    public override string Description { get; set; } = "Now you can purchase any modifier.";
    public override string SearchHints { get; set; } = "unlimited points infinite points pts currency gold ifnite finite" +
        "ulimited limitless unrestricted endless pointsmultiplier pointmultiplier ptsmultiplier scoremultiplier scoreboost" +
        " pointsboost pointmultiplyer pointsmultiplyer pointmultipier pointsmultipier pointsmultyplier pointmultyplier" +
        " scoreincrease pointsbonus pointbonus pointx2 ptsbonus pointsfactor scorefactor";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod data
    public static PointsHack instance;

    public BoolSetting UnlimitedPoints;
    private float? _originalPointsAmount;
    private FloatSetting PointsSetting;
    private BoolSetting PreserveOriginalSetting;

    public BoolSetting PointsMultiplier;
    private FloatSetting PointsMultiplierSetting;
    private float? _pointsAmount;

    // State trackers for live toggling
    private bool _lastUnlimitedState;
    private bool _lastMultiplierState;

    public override bool Active { get; set; }

    public PointsHack()
    {
        instance = this;

        CreateCategory("Unlimited Points");

        UnlimitedPoints = new BoolSetting("Unlimited Points", true)
        {
            Tooltip = "Overrides the Points Value each frame with the Amount specified below"
        };
        PointsSetting = new FloatSetting("Points Amount", 0, 99999, 99999, 2)
        {
            Tooltip = "Target points amount to lock when Unlimited Points is enabled"
        };
        PreserveOriginalSetting = new BoolSetting("Preserve Original", true)
        {
            Tooltip = "If true, restores the points amount to what it was before enabling"
        };

        AddSettings(UnlimitedPoints, PointsSetting, PreserveOriginalSetting);
        EndCategory();

        CreateCategory("Points Multiplier");

        PointsMultiplier = new BoolSetting("Points Multiplier", false)
        {
            Tooltip = "Multiplies points gained while this option is enabled"
        };
        PointsMultiplierSetting = new FloatSetting("Multiplier", 0, 10, 2, 3)
        {
            Tooltip = "Multiplier applied to points gained when Points Multiplier is enabled"
        };

        AddSettings(PointsMultiplier, PointsMultiplierSetting);
        EndCategory();
    }

    // Mod Logic
    public override void OnDisable()
    {
        if (GameData.BoardInstanceIsNull) return;

        // Clean up Unlimited Points
        if (_lastUnlimitedState)
        {
            if (_originalPointsAmount.HasValue && PreserveOriginalSetting.Value)
                GameData.BoardInstance.thePoints = _originalPointsAmount.Value;

            _originalPointsAmount = null;
            _lastUnlimitedState = false;
        }

        // Clean up Multiplier Tracker
        _pointsAmount = null;
        _lastMultiplierState = false;
    }

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull) return;

        // --- Unlimited Points ---
        if (UnlimitedPoints.Value != _lastUnlimitedState)
        {
            if (UnlimitedPoints.Value) // Just turned ON
            {
                _originalPointsAmount = GameData.BoardInstance.thePoints;
            }
            else // Just turned OFF
            {
                if (_originalPointsAmount.HasValue && PreserveOriginalSetting.Value)
                    GameData.BoardInstance.thePoints = _originalPointsAmount.Value;

                _originalPointsAmount = null;
            }
            _lastUnlimitedState = UnlimitedPoints.Value;
        }

        // Execution
        if (UnlimitedPoints.Value)
        {
            GameData.BoardInstance.thePoints = PointsSetting.Value;
        }

        // --- Points Multiplier ---
        if (PointsMultiplier.Value != _lastMultiplierState)
        {
            if (PointsMultiplier.Value) // Just turned ON
            {
                _pointsAmount = GameData.BoardInstance.thePoints;
            }
            else // Just turned OFF
            {
                _pointsAmount = null;
            }
            _lastMultiplierState = PointsMultiplier.Value;
        }

        // Execution (Since Points don't have an efficiency field)
        if (PointsMultiplier.Value)
        {
            float points = GameData.BoardInstance.thePoints;

            if (!_pointsAmount.HasValue || points == PointsSetting.Value)
                _pointsAmount = points;

            if (points != _pointsAmount.Value)
            {
                if ((points - _pointsAmount.Value) > 0)
                    GameData.BoardInstance.thePoints += (points - _pointsAmount.Value) * (PointsMultiplierSetting.Value - 1);

                _pointsAmount = GameData.BoardInstance.thePoints;
            }
        }
    }
}
