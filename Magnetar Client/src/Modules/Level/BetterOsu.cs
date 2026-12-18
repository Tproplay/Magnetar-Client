using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

using static Magnetar_Client.Utils.Magnetar_Logger;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppRhythmGame;
#elif BEPINEX || RELEASE_BEPINEX
using RhythmGame;
#endif

namespace Magnetar_Client.Modules;
#if false
public class BetterOsu : Module
{
    // Mod Info
    public override string Name { get; set; } = "Better Osu";
    public override string Description { get; set; } = "Makes Explode-O-su Better.\n" +
        "Increases Stats of Bullets as the current combo Increases.";
    public override string SearchHints { get; set; } = "betterosu osuplus osupro osuextended improvedosu bestosu " +
        "osufix osutweak osulite osupremuim betterosuo betterossu betterosuu bedterosu betertosu bestterosu superosu " +
        "eliteosu osuremastered perfectosu osunext osucustom osuoptimized osurefined osuadvanced osutools osugameplay " +
        "osufaster osusmooth";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Level;

    // Mod data

    public static BetterOsu instance;
    
    public int currentCombo;
    public BoolSetting HelperPetSetting;
    public MultiSelectSetting PetTypeSetting;

    public IntSetting BulletsDamageIncreaseSetting;
    public BoolSetting RandomBulletSetting;

    public EntitySelectSetting selectBulletsSetting;


    public BetterOsu()
    {
        instance = this;

        CreateCategory("General");

        BulletsDamageIncreaseSetting = new IntSetting("Increase Bullet Damage", 1, 200, 50)
        {
            Tooltip = "Extra damage added to bullets per combo point",
        };
        
        HelperPetSetting = new BoolSetting("Spawn Helper Pet", false)
        {
            Tooltip = "If On, Spawns a Pet"
        };

        PetTypeSetting = new MultiSelectSetting("Pet Type", typeof(PetType))
        {
            MaxSelection = 1,
            CustomNames = TranslateEnum(typeof(PetType)),
            Tooltip = "Selects which mini pet type to spawn"
        };

        PetTypeSetting.Select((int)PetType.PetSnowBoss);

        RandomBulletSetting = new BoolSetting("Random Bullets", false)
        {
            Tooltip = "Replaces fired bullets with random allowed bullet types"
        };

        selectBulletsSetting = new EntitySelectSetting("Allowed bullets", EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            Tooltip = "Selects which bullet types can be chosen when Random Bullets is enabled"
        };

        selectBulletsSetting.SelectAll(setDefault: true);

        AddSettings(
            BulletsDamageIncreaseSetting,
            HelperPetSetting,
            PetTypeSetting,
            RandomBulletSetting,
            selectBulletsSetting);
        EndCategory();

    }

    public override void OnLanguageChanged()
    {
        PetTypeSetting.CustomNames = TranslateEnum(typeof(PetType));
        selectBulletsSetting.CustomNames = TranslateEnum(typeof(BulletType));
    }

    float DamageBuff = 1;
    public int SpawnedPets;

    // Mod Logic

    public void ResetData()
    {
        originalDamage.Clear();
        currentCombo = 0;
        SpawnedPets = 0;
    }

    public override void OnUpdateActive()
    {
        RhythmGameManager rhythmGameManager = RhythmGameManager.Instance;

        if (rhythmGameManager == null || GameData.BoardInstanceIsNull)
        {
            if (originalDamage.Count == 0 && currentCombo == 0 && SpawnedPets == 0) return;

            ResetData();
            return;
        }

        if (rhythmGameManager.CurrentTime == 0)
        {
            ResetData();
            return;

        }

        //MiniPet

        if (HelperPetSetting.Value)
        {
            if (SpawnedPets == 0)
            {
                Vector2 centerWorldPos = Camera.main.ViewportToWorldPoint(new Vector3(0.5f, 0.5f, Camera.main.nearClipPlane));
                MiniPet pet = MiniPet.SetPet(GameData.BoardInstance, centerWorldPos, (PetType)PetTypeSetting.SelectedValues.First());
                SpawnedPets++;

                DebugLogger.Msg("[Better Osu] Spawned Pet");
            }
        }

        if (!HelperPetSetting.Value)
        {
            if (SpawnedPets > 0)
            {
                MiniPet pet = GameObject.FindObjectOfType<MiniPet>();
                UnityEngine.Object.Destroy(pet);
                pet.gameObject.SetActive(false);
                SpawnedPets--;
            }
        }

        // Bullet Damage
        currentCombo = rhythmGameManager.comboManager.currentCombo;
        DamageBuff = (float)currentCombo / instance.BulletsDamageIncreaseSetting.Value;


    }

    public override void OnDisable()
    {
        if (SpawnedPets > 0)
        {
            MiniPet pet = GameObject.FindObjectOfType<MiniPet>();
            UnityEngine.Object.Destroy(pet);
            pet.gameObject.SetActive(false);
            SpawnedPets--;
        }

        ResetData();
    }

    static Dictionary<Bullet, int> originalDamage = new();

    [HarmonyPatch(typeof(Bullet))]
    public static class BulletPatch
    {

        [HarmonyPatch(nameof(Bullet.FixedUpdate))]
        [HarmonyPrefix]
        public static void UpdatePatch(Bullet __instance)
        {
            if (GameData.BoardInstanceIsNull || instance == null) return;
            if (!instance.Active || !GameData.BoardInstance.boardTag.rhythmGame) return;

            if (instance.BulletsDamageIncreaseSetting.Value <= instance.currentCombo)
            {

                if (!originalDamage.ContainsKey(__instance))
                {
                    originalDamage.Add(__instance, __instance.Damage);
                }

                if (instance.DamageBuff > 1 && __instance.Damage != (int)(originalDamage[__instance] * instance.DamageBuff))
                {
                    __instance.Damage = (int)(originalDamage[__instance] * instance.DamageBuff);
                }
            }
        }

        [HarmonyPatch(nameof(Bullet.Die))]
        [HarmonyPostfix]
        public static void DiePatch(Bullet __instance)
        {
            if (originalDamage.ContainsKey(__instance))
            {
                originalDamage.Remove(__instance);
            }
        }

    }

    [HarmonyPatch(typeof(CreateBullet))]
    public static class CreateBulletPatch
    {

        [HarmonyPatch(nameof(CreateBullet.SetBullet))]
        [HarmonyPrefix]
        public static void SetBulletPrefix(ref BulletType theBulletType, bool fromEnermy)
        {
            if (instance == null || GameData.BoardInstanceIsNull || !instance.Active ||
                RhythmGameManager.Instance == null || !instance.RandomBulletSetting.Value|| 
                fromEnermy) return;

            // Ensure only change the cherry bullet
            if (theBulletType != BulletType.Bullet_superCherry) return;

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

    [HarmonyPatch(typeof(Board))]
    public static class BoardPatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPostfix]
        public static void AwakePatch()
        {
            if (instance == null) return;
            instance.ResetData();
        }

        [HarmonyPatch(nameof(Board.OnDestroy))]
        [HarmonyPostfix]
        public static void OnDestroyPatch()
        {
            if (instance == null) return;
            instance.ResetData();
        }
    }
    

}
#endif