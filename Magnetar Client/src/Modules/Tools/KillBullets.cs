#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

namespace Magnetar_Client.Modules;

public class KillBullets : Module
{
    // Mod Info
    public override string Name { get; set; } = "Kill All Bullets";
    public override string Description { get; set; } = "Kills the selected bullet(s) while the module is active.";
    public override string SearchHints { get; set; } = "killallbullets killbullets bulletkiller removebullets " +
        "deletebullets bulletremoval bulletslayer destroybullets exterminatebullets bulletexterminator bulletclear " +
        "clearbullets wipebullets bulletwipe bulletdeath deathbullets killprojectiles destroyprojectiles " +
        "clearprojectiles removeprojectiles";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data

    public static KillBullets instance;

    public EntitySelectSetting BulletsSelectedSetting;
    public EntitySelectSetting PuBulletsSelectedSetting;

    public BoolSetting AutoTurnOff;
    public override bool Active { get; set; }
    private float _deltaTime;

    public KillBullets()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        BulletsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType))
        };
        BulletsSelectedSetting.SelectAll(setDefault: true);

        PuBulletsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType))
        };
        PuBulletsSelectedSetting.SelectAll(setDefault: true);

        AddSettings(BulletsSelectedSetting, PuBulletsSelectedSetting);
        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", true);
        AddSettings(AutoTurnOff);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        BulletsSelectedSetting.IsVisible = !inPu;
        PuBulletsSelectedSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        BulletsSelectedSetting.CustomNames = TranslateEnum(typeof(BulletType));
        PuBulletsSelectedSetting.CustomNames = TranslateEnum(typeof(PuBulletType));
    }

    public override void OnEnable()
    {
        _deltaTime = 0f;
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        // Handle auto turn off
        if (AutoTurnOff.Value)
        {
            _deltaTime += Time.deltaTime;
            if (_deltaTime > 0.3f)
            {
                Active = false;
                _deltaTime = 0f;
            }
        }

        if (!BoardInstanceIsNull && BoardInstance != null && BoardInstance.boardEntity != null && BoardInstance.boardEntity.bulletArray != null)
        {
            var bullets = BoardInstance.boardEntity.bulletArray;
            for (int i = bullets.Count - 1; i >= 0; i--)
            {
                Bullet bullet = bullets[i];
                if (bullet != null && BulletsSelectedSetting.IsSelected((int)bullet.theBulletType))
                {
                    bullet.Die();
                }
            }
        }

        if (!PuBoardInstanceIsNull && PuBoardInstance != null && PuBoardInstance.bullets != null)
        {
            var puBullets = PuBoardInstance.bullets;
            for (int i = puBullets.Count - 1; i >= 0; i--)
            {
                PuBullet bullet = puBullets[i]?.TryCast<PuBullet>();
                if (bullet != null && !bullet.IsDead && PuBulletsSelectedSetting.IsSelected((int)bullet.bulletType))
                {
                    bullet.Die();
                }
            }
        }
    }
}
