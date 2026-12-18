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
            CustomNames = TranslateEnum(typeof(PlantType)),
            Tooltip = "Selects which standard plant cards have their cooldown modified"
        };

        selectedSeeds.SelectAll();

        selectedSeeds_dup = new EntitySelectSetting("Duplicate Cards", EntitySelectSetting.Plant)
        {
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            Tooltip = "Selects which duplicate/extra plant cards have their cooldown modified"
        };

        selectedSeeds_dup.SelectAll();

        selectedPuSeeds = new EntitySelectSetting("PU Cards", EntitySelectSetting.PuPlant)
        {
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            Tooltip = "Selects which Parallel Universe plant cards have their cooldown modified"
        };

        selectedPuSeeds.SelectAll();

        CustomCDSetting = new FloatSetting("Custom CD Multiplier", 0.001f, 10, 1_000_000, 3, 0.001f)
        {
            Tooltip = "Divides selected card cooldowns by this multiplier"
        };

        AddSettings(selectedSeeds, selectedSeeds_dup, selectedPuSeeds, CustomCDSetting);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        selectedSeeds.IsVisible = !inPu;
        selectedSeeds_dup.IsVisible = !inPu;
        selectedPuSeeds.IsVisible = inPu;
    }

    // Mod Logics
    private readonly Dictionary<CardUI, float> originalCD = new();
    private readonly Dictionary<PuCard, float> originalPuCD = new();

    public override void OnUpdateActive()
    {
        float customCD = CustomCDSetting.Value;

        UpdateLegacyCards(customCD);
        UpdatePuCards(customCD);
    }

    private void UpdateLegacyCards(float customCD)
    {
        if (GameData.BoardInstanceIsNull || InGameUI.Instance == null || InGameUI.Instance.Cards.Count == 0)
        {
            originalCD.Clear();
            return;
        }

        foreach (CardUI card in InGameUI.Instance.Cards)
        {
            if (card == null) continue;

            if (!originalCD.ContainsKey(card))
            {
                originalCD[card] = card.fullCD;
            }

            bool isSelected = card.isExtra
                ? selectedSeeds_dup.IsSelected((int)card.thePlantType)
                : selectedSeeds.IsSelected((int)card.thePlantType);

            if (!isSelected)
            {
                card.fullCD = originalCD[card];
                originalCD.Remove(card);
                continue;
            }

            float targetCD = originalCD[card] / customCD;
            if (card.fullCD != targetCD)
            {
                card.fullCD = targetCD;
            }
        }
    }

    private void UpdatePuCards(float customCD)
    {
        if (GameData.PuBoardInstanceIsNull)
        {
            originalPuCD.Clear();
            return;
        }

        var seedBankCards = GameData.PuBoardInstance.inGameUI?.seedBankCards;
        if (seedBankCards == null || seedBankCards.Count == 0)
        {
            originalPuCD.Clear();
            return;
        }

        for (int i = 0; i < seedBankCards.Count; i++)
        {
            var display = seedBankCards[i];
            if (display?.cards == null) continue;

            for (int j = 0; j < display.cards.Count; j++)
            {
                var card = display.cards[j];
                if (card == null || card.zombieCard) continue;

                if (!originalPuCD.TryGetValue(card, out float baseMaxCD))
                {
                    baseMaxCD = card.maxCD;
                    originalPuCD[card] = baseMaxCD;
                }

                if (!selectedPuSeeds.IsSelected((int)card.thePlantType))
                {
                    card.maxCD = baseMaxCD;
                    originalPuCD.Remove(card);
                    continue;
                }

                float targetMaxCD = baseMaxCD / customCD;
                if (card.maxCD != targetMaxCD)
                {
                    card.maxCD = targetMaxCD;
                }

                if (card.CD > card.maxCD)
                {
                    card.CD = card.maxCD;
                }
            }
        }
    }

    public override void OnDisable()
    {
        foreach (var card in originalCD)
        {
            if (card.Key != null) card.Key.fullCD = card.Value;
        }
        originalCD.Clear();

        foreach (var card in originalPuCD)
        {
            if (card.Key != null) card.Key.maxCD = card.Value;
        }
        originalPuCD.Clear();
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
}
