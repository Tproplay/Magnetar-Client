using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class CustomCDCards : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Cards CD";
    public override string Description { get; set; } = "Modifies the Ingame SeedSlot Cards's Cooldown.";
    public override string SearchHints { get; set; } = "nocardscd cardscooldown customcardscd cardscd " +
        "zerocardscd nocardcoolndown cardcooldownreset fastcards instantcards cardbuff cardcdmod cardcdchanger " +
        "cardcdremover cardcolldown cardcooldon cardcooldwn cardcd cardcooldoun cardcdtimer cardcdreducion " +
        "cardcooldownreduction cardfast cardready cardunlimited cardinfinite cardinterval cardperiod cardspeed " +
        "cardspam cardfrequency";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Tools;

    // Mod Data
    public static CustomCDCards instance;

    public FloatSetting CustomCDSetting;

    public EntitySelectSetting selectedSeeds;
    public EntitySelectSetting selectedSeeds_dup;
    public EntitySelectSetting selectedPuSeeds;

    public CustomCDCards()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        selectedSeeds = new EntitySelectSetting("Cards", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType))
        };

        selectedSeeds.SelectAll();

        selectedSeeds_dup = new EntitySelectSetting("Duplicate Cards", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
        };

        selectedSeeds_dup.SelectAll();

        selectedPuSeeds = new EntitySelectSetting("PU Cards", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType))
        };

        selectedPuSeeds.SelectAll();

        CustomCDSetting = new FloatSetting("Custom CD Multiplier", 0.001f, 10, 1_000_000, 3, 0.001f);

        AddSettings(selectedSeeds, selectedSeeds_dup, selectedPuSeeds, CustomCDSetting);
        EndCategory();
    }

    // Mod Logics
    private Dictionary<CardUI, float> originalCD = new();

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull || InGameUI.Instance == null || InGameUI.Instance.Cards.Count == 0)
        {
            originalCD.Clear();
            return;
        }

        float customCD = CustomCDSetting.Value;

        foreach (CardUI card in InGameUI.Instance.Cards)
        {
            if (card == null) continue;

            // Save original cd
            if (!originalCD.ContainsKey(card))
            {
                originalCD[card] = card.fullCD;
            }

            // If card is original
            if (!card.isExtra)
            {
                if (!selectedSeeds.IsSelected((int)card.thePlantType)) continue;

                if (!selectedSeeds.IsSelected((int)card.thePlantType) &&
                    originalCD.ContainsKey(card))
                {
                    card.fullCD = originalCD[card];
                    originalCD.Remove(card);
                }
            }

            // If card is duplicate
            if (card.isExtra)
            {
                if (!selectedSeeds_dup.IsSelected((int)card.thePlantType)) continue;

                if (!selectedSeeds_dup.IsSelected((int)card.thePlantType) &&
                    originalCD.ContainsKey(card))
                {
                    card.fullCD = originalCD[card];
                    originalCD.Remove(card);
                }
            }

            if (card.fullCD != originalCD[card] / customCD)
            {
                card.fullCD = originalCD[card] / customCD;
            }
        }
    }

    public override void OnDisable()
    {
        foreach (var card in originalCD)
        {
            card.Key.fullCD = card.Value;
        }

        originalCD.Clear();
    }

    [HarmonyPatch(typeof(CardUI))]
    public static class CardUIPatch
    {
        [HarmonyPatch(nameof(CardUI.CDUpdate))]
        [HarmonyPostfix]
        public static void CCDUpdatePostfix(CardUI __instance)
        {
            if (__instance.CD > __instance.fullCD)
            {
                __instance.CD = __instance.fullCD;
            }
        }
    }

    [HarmonyPatch(typeof(PuCard))]
    public static class PuCardPatch
    {
        [HarmonyPatch(nameof(PuCard.CDUpdate))]
        [HarmonyPrefix]
        public static void CDUpdatePrefix(PuCard __instance, ref float dt)
        {
            if (instance == null || !instance.Active || __instance == null || __instance.zombieCard) return;
            if (instance.selectedPuSeeds.IsSelected((int)__instance.thePlantType))
            {
                dt *= instance.CustomCDSetting.Value;
            }
        }
    }
}
