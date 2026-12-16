using HarmonyLib;
using Magnetar_Client.UI.Setting;


#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif
namespace Magnetar_Client.Modules;

public class GodMode : Module
{
    // Mod Info
    public override string Name { get; set; } = "God Mode";
    public override string Description { get; set; } = "Makes Plants Invincible.";
    public override string SearchHints { get; set; } = "godmode godmod invincibilty invinsible invincabel unkillable " +
        "nodamage immortal immortel invincibillity goddmode godmdoe invuln invulnerable invunrable invun invinc plantgod " +
        "plantinvincibility invensible invonceable invinci godmodecheat no-die infinitelife god-mode invinciblity godmodde";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data

    public static GodMode instance;

    public EntitySelectSetting PlantsSelectedSetting;
    public EntitySelectSetting PuPlantsSelectedSetting;

    public BoolSetting ImmuneToDamage;
    public BoolSetting ImmuneToVehicle;
    public BoolSetting ImmuneToShovel;


    public GodMode()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        PlantsSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType))
        };

        PlantsSelectedSetting.SelectAll(setDefault: true);

        PuPlantsSelectedSetting = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType))
        };

        PuPlantsSelectedSetting.SelectAll(setDefault: true);

        ImmuneToDamage = new BoolSetting("Immune To Damage", true);
        ImmuneToVehicle = new BoolSetting("Immune To Vehicle", true);
        ImmuneToShovel = new BoolSetting("Immune To Shovel", true);

        AddSettings(PlantsSelectedSetting, PuPlantsSelectedSetting, ImmuneToDamage, ImmuneToVehicle, ImmuneToShovel);

        EndCategory();

    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        PlantsSelectedSetting.IsVisible = !inPu;
        PuPlantsSelectedSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        PlantsSelectedSetting.CustomNames = TranslateEnum(typeof(PlantType));
        PuPlantsSelectedSetting.CustomNames = TranslateEnum(typeof(PuPlantType));
    }


    // Mod Logic


    [HarmonyPatch(typeof(Plant))]
    public static class PlantGodModePatch
    {
        [HarmonyPatch(nameof(Plant.RealTakeDamage))]
        [HarmonyPrefix]
        public static bool RealTakeDamagePrefix(Plant __instance, int damage)
        {
            if (instance == null || GameData.BoardInstanceIsNull) return true;
            if (!instance.Active || !instance.ImmuneToDamage.Value) return true;

            if (instance.PlantsSelectedSetting.IsSelected((int)__instance.thePlantType))
                return false;

            return true;
        }

        [HarmonyPatch(nameof(Plant.TakeDamage))]
        [HarmonyPrefix]
        public static bool TakeDamagePrefix(Plant __instance, int damage, int damageType)
        {
            if (instance == null || GameData.BoardInstanceIsNull) return true;
            if (!instance.Active || !instance.ImmuneToDamage.Value) return true;

            if (instance.PlantsSelectedSetting.IsSelected((int)__instance.thePlantType))
                return false;

            return true;
        }
        
        [HarmonyPatch(nameof(Plant.Crashed))]
        [HarmonyPrefix]
        public static bool CrashedPatch(Plant __instance, int level, int soundID, Zombie zombie)
        {
            if (instance == null || GameData.BoardInstanceIsNull) return true;
            if (!instance.Active || !instance.ImmuneToVehicle.Value) return true;

            if (instance.PlantsSelectedSetting.IsSelected((int)__instance.thePlantType))
                return false;

            return true;
        }

        [HarmonyPatch(nameof(Plant.Die))]
        [HarmonyPrefix]
        public static bool DiePatch(Plant __instance, Plant.DieReason reason)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active) return true;

            if (instance.PlantsSelectedSetting.IsSelected((int)__instance.thePlantType))
            {
                if (reason == Plant.DieReason.ByShovel)
                {
                    if (!instance.ImmuneToShovel.Value) return true;
                    Shovel shovel = Shovel.Instance;

                    if (shovel == null) return false;
                    if (!shovel.isActiveAndEnabled || shovel.isPickUp) return false;

                    // Only works if the shovel is used by Player
                    if (shovel.mouse.theMouseColumn == __instance.thePlantColumn &&
                        shovel.mouse.theMouseRow == __instance.thePlantRow) return true;
                    if (TypeMgr.FlyingPlants(__instance.thePlantType))
                    {
                        if (shovel.mouse.theMouseColumn == __instance.thePlantColumn &&
                        shovel.mouse.theMouseRow == (__instance.thePlantRow - 1)) return true;
                    }
                    
                    return false;
                }
                return true;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PuHealthComponent))]
    public static class PuPlantGodModePatch
    {
        [HarmonyPatch(nameof(PuHealthComponent.TakeDamage))]
        [HarmonyPrefix]
        public static bool TakeDamagePrefix(PuHealthComponent __instance)
        {
            if (instance == null || GameData.PuBoardInstanceIsNull) return true;
            if (!instance.Active || !instance.ImmuneToDamage.Value) return true;

            var plant = __instance?.Entity?.TryCast<PuPlant>();
            if (plant != null && instance.PuPlantsSelectedSetting.IsSelected((int)plant.thePlantType))
            {
                return false;
            }

            return true;
        }
    }
    
}
