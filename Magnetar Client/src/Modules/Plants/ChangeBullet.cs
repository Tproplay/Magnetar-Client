using Magnetar_Client.UI.Setting;
using System.Linq;
using HarmonyLib;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class ChangeBullet : Module
{
    // Mod Info
    public override string Name { get; set; } = "Change Bullets";
    public override string Description { get; set; } = "Changes the Bullet that Plant(s) shoot.";
    public override string SearchHints { get; set; } = "changebullets bulletchanger projectilechanger " +
        "bulletswap projectileswap changebullet switchbullets bulletskins bullettype projectiletype bulletmodifier " +
        "changeammo ammoswitch bulleteditor bulletcustomizer projectilecustomizer changebulletts changebullits " +
        "changebullits changebulits projectilemod ammomod bulletvariant projectileskin bulletoverride ammovariant " +
        "shootchange bulletprojectile bullettransformation bulletreplace";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static ChangeBullet instance;

    public EntitySelectSetting selectBulletsSetting;
    public EntitySelectSetting selectPuBulletsSetting;


    public ChangeBullet()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        selectBulletsSetting = new EntitySelectSetting("Allowed bullets", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            Tooltip = "Select which bullet types plants can randomly shoot"
        };

        selectBulletsSetting.SelectAll(setDefault: true);

        selectPuBulletsSetting = new EntitySelectSetting("PU Allowed bullets", EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            Tooltip = "Select which Parallel Universe bullet types plants can randomly shoot"
        };

        selectPuBulletsSetting.SelectAll(setDefault: true);

        AddSettings(selectBulletsSetting, selectPuBulletsSetting);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        selectBulletsSetting.IsVisible = !inPu;
        selectPuBulletsSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        selectBulletsSetting.CustomNames = TranslateEnum(typeof(BulletType));
        selectPuBulletsSetting.CustomNames = TranslateEnum(typeof(PuBulletType));
    }

    // Mod Logic

    [HarmonyPatch(typeof(CreateBullet))]
    public static class CreateBulletPatch
    {

        [HarmonyPatch(nameof(CreateBullet.SetBullet))]
        [HarmonyPrefix]
        public static void SetBulletPrefix(ref BulletType theBulletType, ref bool fromEnermy)
        {
            if (instance == null || GameData.BoardInstanceIsNull) return;
            if (!instance.Active || fromEnermy) return;

            BulletType newType = theBulletType;

            if (instance.selectBulletsSetting.SelectedValues.Count == 1)
                newType = (BulletType)instance.selectBulletsSetting.SelectedValues.First();

            if (instance.selectBulletsSetting.SelectedValues.Count > 1)
            {
                newType = (BulletType)instance.selectBulletsSetting.SelectedValues.ElementAt(
                    UnityEngine.Random.RandomRangeInt(0, instance.selectBulletsSetting.SelectedValues.Count));
            }
            if (instance.selectBulletsSetting.IsSelected((int)newType))
                theBulletType = newType;
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuEntityManagerPatch
    {
        [HarmonyPatch(nameof(PuEntityManager.CreateBullet))]
        [HarmonyPrefix]
        public static void CreateBulletPrefix(PuBoard board, ref PuBulletType bulletType)
        {
            if (instance == null || GameData.PuBoardInstanceIsNull || !instance.Active) return;

            PuBulletType newType = bulletType;

            if (instance.selectPuBulletsSetting.SelectedValues.Count == 1)
                newType = (PuBulletType)instance.selectPuBulletsSetting.SelectedValues.First();
            else if (instance.selectPuBulletsSetting.SelectedValues.Count > 1)
                newType = (PuBulletType)instance.selectPuBulletsSetting.SelectedValues.ElementAt(
                    UnityEngine.Random.RandomRangeInt(0, instance.selectPuBulletsSetting.SelectedValues.Count));

            if (instance.selectPuBulletsSetting.IsSelected((int)newType))
                bulletType = newType;
        }
    }
}
