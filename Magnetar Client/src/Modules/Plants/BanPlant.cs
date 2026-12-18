using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class BanPlant : Module
{
    // Mod Info
    public override string Name { get; set; } = "Ban Plants";
    public override string Description { get; set; } = "Bans the selected Plant(s) in the seed selection phase.";
    public override string SearchHints { get; set; } = "banplants plantban seedban banseed disableplants " +
        "removeplants plantremoval plantblock blockplants seedblock banplant plantbanmod seedfilter" +
        " filterplants disableseed blockseed plantselectionban banlist plantblacklist banselections " +
        "seedbanmod banplantsmod plantblocker banselected removeplant seedlimit banplantselect banfeature";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data
    public static BanPlant instance;
    public EntitySelectSetting selectedPlants;
    public EntitySelectSetting selectedPuPlants;

    // Fast O(1) Cache for active card instances
    public static readonly HashSet<CardUI> ActiveCards = new();
    public static readonly HashSet<PuCard> ActivePuCards = new();

    public BanPlant()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        selectedPlants = new EntitySelectSetting("Entities", EntitySelectSetting.Plant)
        {
            CustomNames = TranslateEnum(typeof(PlantType)),
            Blacklist = Banned.PlantTypeBanned,
            OnSelectionChanged = UpdateSelection,
            Tooltip = "Select plants to ban during the seed selection phase"
        };

        selectedPuPlants = new EntitySelectSetting("PU Entities", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            OnSelectionChanged = UpdatePuSelection,
            Tooltip = "Select Parallel Universe plants to ban during the seed selection phase"
        };

        AddSettings(selectedPlants, selectedPuPlants);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        selectedPlants.IsVisible = !inPu;
        selectedPuPlants.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        selectedPlants.CustomNames = TranslateEnum(typeof(PlantType));
        selectedPuPlants.CustomNames = TranslateEnum(typeof(PuPlantType));
    }

    private void UpdateSelection(int id, bool val)
    {
        if (!Active) return;

        // Iterate only over cached active cards without scene traversal
        foreach (var card in ActiveCards)
        {
            if (card != null && (int)card.thePlantType == id)
            {
                BanCard(card, val);
            }
        }
    }

    private void UpdatePuSelection(int id, bool val)
    {
        if (!Active) return;

        foreach (var card in ActivePuCards)
        {
            if (card != null && !card.zombieCard && (int)card.thePlantType == id)
            {
                BanPuCard(card, val);
            }
        }
    }

    public override void OnEnable()
    {
        ApplyAllCards(true);
    }

    public override void OnDisable()
    {
        ApplyAllCards(false);
    }

    private void ApplyAllCards(bool isEnabling)
    {
        foreach (var card in ActiveCards)
        {
            if (card == null) continue;

            bool shouldBan = isEnabling && selectedPlants.IsSelected((int)card.thePlantType);
            BanCard(card, shouldBan);
        }

        foreach (var card in ActivePuCards)
        {
            if (card == null || card.zombieCard) continue;

            bool shouldBan = isEnabling && selectedPuPlants.IsSelected((int)card.thePlantType);
            BanPuCard(card, shouldBan);
        }
    }

    public static void BanCard(CardUI card, bool value)
    {
        if (card == null) return;

        var shadow = card.transform.Find("Shadow");
        if (shadow != null)
        {
            shadow.gameObject.SetActive(value);
        }
    }

    public static void BanPuCard(PuCard card, bool value)
    {
        if (card == null) return;

        if (card.interactMask != null)
        {
            card.interactMask.gameObject.SetActive(value);
        }
    }

    // ==========================================
    // Harmony Patches
    // ==========================================

    [HarmonyPatch(typeof(CardUI))]
    public static class CardUIPatches
    {
        // Register card into cache on creation and apply ban state immediately
        [HarmonyPatch(nameof(CardUI.Awake))]
        [HarmonyPostfix]
        public static void AwakePostfix(CardUI __instance)
        {
            if (__instance == null) return;

            ActiveCards.Add(__instance);

            if (instance != null && instance.Active)
            {
                bool shouldBan = instance.selectedPlants.IsSelected((int)__instance.thePlantType);
                BanCard(__instance, shouldBan);
            }
        }

        // Deregister card from cache when destroyed
        [HarmonyPatch(nameof(CardUI.OnDestroy))]
        [HarmonyPrefix]
        public static void OnDestroyPrefix(CardUI __instance)
        {
            if (__instance != null)
            {
                ActiveCards.Remove(__instance);
            }
        }

        // Block click execution on banned cards
        [HarmonyPatch(nameof(CardUI.OnMouseDown))]
        [HarmonyPrefix]
        public static bool OnMouseDownPrefix(CardUI __instance)
        {
            if (__instance == null || instance == null || !instance.Active) return true;

            if (instance.selectedPlants.IsSelected((int)__instance.thePlantType))
            {
                GameAPP.PlaySound(SoundType.Buzzer);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PuCard))]
    public static class PuCardPatches
    {
        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        public static void StartPostfix(PuCard __instance)
        {
            if (__instance == null) return;
            ActivePuCards.Add(__instance);

            if (instance != null && instance.Active && !__instance.zombieCard)
            {
                bool shouldBan = instance.selectedPuPlants.IsSelected((int)__instance.thePlantType);
                BanPuCard(__instance, shouldBan);
            }
        }

        [HarmonyPatch("OnDisable")]
        [HarmonyPrefix]
        public static void OnDisablePrefix(PuCard __instance)
        {
            if (__instance != null) ActivePuCards.Remove(__instance);
        }

        [HarmonyPatch(nameof(PuCard.RefreshDisplay))]
        [HarmonyPostfix]
        public static void RefreshDisplayPostfix(PuCard __instance)
        {
            if (__instance == null || instance == null || !instance.Active || __instance.zombieCard) return;
            if (instance.selectedPuPlants.IsSelected((int)__instance.thePlantType))
            {
                BanPuCard(__instance, true);
            }
        }

        [HarmonyPatch(nameof(PuCard.CanPick))]
        [HarmonyPostfix]
        public static void CanPickPostfix(PuCard __instance, ref bool __result)
        {
            if (__instance == null || instance == null || !instance.Active || __instance.zombieCard) return;
            if (instance.selectedPuPlants.IsSelected((int)__instance.thePlantType))
            {
                __result = false;
            }
        }

        [HarmonyPatch(nameof(PuCard.OnPointerDown))]
        [HarmonyPrefix]
        public static bool OnPointerDownPrefix(PuCard __instance)
        {
            if (__instance == null || instance == null || !instance.Active || __instance.zombieCard) return true;
            if (instance.selectedPuPlants.IsSelected((int)__instance.thePlantType))
            {
                return false;
            }
            return true;
        }
    }
}
