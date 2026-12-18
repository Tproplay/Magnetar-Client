using HarmonyLib;
using Magnetar_Client.UI.Setting;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class HomingProjectiles : Module
{
    // Mod Info
    public override string Name { get; set; } = "Homing Bullets";
    public override string Description { get; set; } = "Makes Plants fire Homing rounds.";
    public override string SearchHints { get; set; } = "homingbullets homingrounds trackingbullets targetingsystem " +
        "trackingrounds smartbullets seekerbullets seekershells seekerprojectiles bullettracking homingmod " +
        "homingplugin homingattack hommingbullets hommingrounds hominbullets homingbulits homingbullits " +
        "targetbullets targettingbullets autobullets guidedbullets guidedrounds missilebullets curvebullets " +
        "magneticbullets stickybullets lockonbullets lockonrounds precisionbullets";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static HomingProjectiles instance;
    public EntitySelectSetting selectedBulletsSetting;

    public HomingProjectiles()
    {
        instance = this;

        CreateCategory("General");

        selectedBulletsSetting = new EntitySelectSetting("Projectiles", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            Tooltip = "Select which plant projectiles become homing"
        };

        selectedBulletsSetting.SelectAll(setDefault: true);

        Settings.Add(selectedBulletsSetting);

        EndCategory();

    }

    public override void OnLanguageChanged()
    {
        selectedBulletsSetting.CustomNames = TranslateEnum(typeof(BulletType));
    }


    // Mod Logic

    [HarmonyPatch(typeof(CreateBullet))]
    public static class CreateBulletPatch
    {
        [HarmonyPatch(nameof(CreateBullet.SetBullet))]
        [HarmonyPrefix]
        public static void SetBulletPrefix(ref BulletType theBulletType,ref BulletMoveWay theMovingWay, bool fromEnermy = false)
        {
            if (instance == null || !instance.Active || fromEnermy) return;
            if (!instance.selectedBulletsSetting.IsSelected((int)theBulletType)) return;

            theMovingWay = BulletMoveWay.Track;
        }
    }
}
