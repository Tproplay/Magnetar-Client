using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.NEF;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using UnityEngine;

#if MELONLOADER
using Il2Cpp;
using Il2CppPlaceRule;
#elif BEPINEX
using PlaceRule;
#endif

namespace Magnetar_Client.Modules;

public class CustomRecipes : Module
{
    // Mod Info
    public override string Name { get; set; } = "Custom Recipes";
    public override string Description { get; set; } = "Allows you to add custom recipes (also visible in NEF).";
    public override string SearchHints { get; set; } = "customrecipes recipemaker recipeeditor customcrafting recipeconfig " +
        "fusionrecipes recipebook nefrecipes recipecustomizer customfusion recipeadd recipemanager craftingsystem recipeoverride" +
        " recipelist customcraft recipebuilder recipetags recipegenerator recipecheat";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data
    public static CustomRecipes instance;

    private const string KeyType = "Recipe Type";
    private const string KeySlotA = "Slot A";
    private const string KeySlotB = "Slot B";
    private const string KeySlotC = "Slot C";
    private const string KeyResult = "Result";
    private const string KeyBidirectional = "Bidirectional";

    private enum RecipeMode
    {
        Standard = 0,
        MixBomb = 1,
        PineFurnace = 2
    }

    private sealed class SectionControls
    {
        public readonly SelectSetting TypeSelect;
        public readonly EntitySelectSetting SlotA;
        public readonly EntitySelectSetting SlotB;
        public readonly EntitySelectSetting SlotC;
        public readonly EntitySelectSetting Result;
        public readonly BoolSetting Bidirectional;

        public SectionControls(
            SelectSetting typeSelect,
            EntitySelectSetting slotA,
            EntitySelectSetting slotB,
            EntitySelectSetting slotC,
            EntitySelectSetting result,
            BoolSetting bidirectional)
        {
            TypeSelect = typeSelect;
            SlotA = slotA;
            SlotB = slotB;
            SlotC = slotC;
            Result = result;
            Bidirectional = bidirectional;
        }

        public RecipeMode Mode => Enum.IsDefined(typeof(RecipeMode), TypeSelect.Value)
            ? (RecipeMode)TypeSelect.Value
            : RecipeMode.Standard;
    }

    private readonly struct MixBombRuleEntry
    {
        public readonly PlantType Left;
        public readonly PlantType Middle;
        public readonly PlantType Right;
        public readonly PlantType Result;

        public MixBombRuleEntry(PlantType left, PlantType middle, PlantType right, PlantType result)
        {
            Left = left;
            Middle = middle;
            Right = right;
            Result = result;
        }
    }

    public readonly struct DictionaryBackup<TValue>
    {
        public readonly PlantType Key;
        public readonly bool HadOriginal;
        public readonly TValue OriginalValue;

        public DictionaryBackup(PlantType key, bool hadOriginal, TValue originalValue)
        {
            Key = key;
            HadOriginal = hadOriginal;
            OriginalValue = originalValue;
        }
    }

    private sealed class FurnaceConversionEntry
    {
        public readonly Plant Plant;
        public float RemainingTime;

        public FurnaceConversionEntry(Plant plant, float remainingTime)
        {
            Plant = plant;
            RemainingTime = remainingTime;
        }
    }

    public SectionToggleSetting RecipeSections;

    private readonly ConditionalWeakTable<Setting, SectionControls> _controlsByType = new();
    private readonly Dictionary<(PlantType First, PlantType Second), PlantType> _standardLookup = new();
    private readonly Dictionary<PlantType, List<MixBombRuleEntry>> _mixBombByMiddle = new();
    private readonly Dictionary<PlantType, PlantType> _pineFurnaceRecipes = new();
    private readonly List<NEF.Data.NEFRecipes.CustomRecipe> _registeredNefRecipes = new();
    private readonly List<FurnaceConversionEntry> _activeFurnaceConversions = new();

    public CustomRecipes()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        RegisterTranslations(Translator.CreateDictionary(new[]
        {
            // Recipe type dropdown options
            "Standard (2-Plant)",
            "MixBomb (3-Plant)",
            "PineFurnace Absorption",

            // Dynamic section setting labels
            "Plant A",
            "Base Plant",
            "Plant B",
            "Used Plant",
            "Left Plant",
            "Middle Plant",
            "Right Plant",
            "Ingredient Plant",
            "Result Plant",
            "Result Card",
            KeyBidirectional,

            // Section header tags
            "2P",
            "2P Ordered",
            "MixBomb",
            "Furnace",
            "Recipe"
        }));

        CreateCategory("Recipes");

        RecipeSections = new SectionToggleSetting("Custom Recipes", _ => CreateRecipeSectionTemplate(), 0, defaultEnabled: true, onSectionToggled: (_, _) => OnRecipesChanged())
        {
            CustomSaveKey = "CustomRecipes",
            TranslateTitles = false,
            TitleFormatter = index => FormatSectionTitle(RecipeSections, index),
            OnSectionsChanged = OnRecipesChanged,
            Tooltip = "Manage custom fusion, MixBomb, and PineFurnace recipes"
        };
        AddSettings(RecipeSections);

        EndCategory();

        CreateCategory("PU Recipes");

        PuRecipeSections = new SectionToggleSetting("PU Custom Recipes", _ => CreatePuRecipeSectionTemplate(), 0, defaultEnabled: true, onSectionToggled: (_, _) => RebuildPuLookup())
        {
            CustomSaveKey = "PuCustomRecipes",
            TranslateTitles = false,
            TitleFormatter = index => FormatPuSectionTitle(PuRecipeSections, index),
            OnSectionsChanged = RebuildPuLookup,
            Tooltip = "Manage custom Parallel Universe plant fusion recipes"
        };
        AddSettings(PuRecipeSections);

        EndCategory();

        Actions.OnWarmUp += () =>
        {
            if (Active)
            {
                RebuildAndSync();
                RebuildPuLookup();
                SyncPuFusionRecipes();
            }
        };

        GameData.Actions.OnBoardDestroyed += ClearTrackedConversions;
        GameData.Actions.OnBoardDied += ClearTrackedConversions;
    }

    private SectionToggleSetting PuRecipeSections;
    private readonly Dictionary<(PuPlantType, PuPlantType), PuPlantType> _puStandardLookup = new();

    private List<Setting> CreatePuRecipeSectionTemplate()
    {
        var plantNames = TranslateEnum(typeof(PuPlantType));
        var slotA = new EntitySelectSetting(KeySlotA, EntitySelectSetting.PuPlant)
        {
            CustomSaveKey = "PuPlantA",
            SaveTranslation = false,
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            CustomNames = plantNames,
            CustomName = Translate("Plant A"),
            OnSelectionChanged = (_, _) => RebuildPuLookup(),
            Tooltip = "Select the first ingredient plant for this fusion recipe"
        };
        var slotB = new EntitySelectSetting(KeySlotB, EntitySelectSetting.PuPlant)
        {
            CustomSaveKey = "PuPlantB",
            SaveTranslation = false,
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            CustomNames = plantNames,
            CustomName = Translate("Plant B"),
            OnSelectionChanged = (_, _) => RebuildPuLookup(),
            Tooltip = "Select the second ingredient plant for this fusion recipe"
        };
        var result = new EntitySelectSetting(KeyResult, EntitySelectSetting.PuPlant)
        {
            CustomSaveKey = "PuResult",
            SaveTranslation = false,
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            CustomNames = plantNames,
            CustomName = Translate("Result Plant"),
            OnSelectionChanged = (_, _) => RebuildPuLookup(),
            Tooltip = "Select the resulting plant produced by this fusion recipe"
        };
        var bidirectional = new BoolSetting(KeyBidirectional, true)
        {
            CustomSaveKey = "PuBidirectional",
            SaveTranslation = false,
            CustomName = Translate(KeyBidirectional),
            OnValueChanged = _ => RebuildPuLookup(),
            Tooltip = "Allow fusing Plant A onto Plant B or Plant B onto Plant A"
        };

        return new List<Setting> { slotA, slotB, result, bidirectional };
    }

    private string FormatPuSectionTitle(SectionSetting parent, int index)
    {
        if (parent == null || index < 0 || index >= parent.Sections.Count) return $"PU {Translate("Recipe")} {index + 1}";
        var sec = parent.Sections[index];
        var names = TranslateEnum(typeof(PuPlantType));
        string a = sec.Find<EntitySelectSetting>(KeySlotA, out var sA) && sA.SelectedValues.Count > 0 ? names.GetValueOrDefault(sA.SelectedValues.First(), "?") : "?";
        string b = sec.Find<EntitySelectSetting>(KeySlotB, out var sB) && sB.SelectedValues.Count > 0 ? names.GetValueOrDefault(sB.SelectedValues.First(), "?") : "?";
        string r = sec.Find<EntitySelectSetting>(KeyResult, out var sR) && sR.SelectedValues.Count > 0 ? names.GetValueOrDefault(sR.SelectedValues.First(), "?") : "?";
        return $"[PU] {a} + {b} -> {r}";
    }

    private void RebuildPuLookup()
    {
        _puStandardLookup.Clear();
        if (!Active || PuRecipeSections == null)
        {
            RestorePuFusionRecipes();
            return;
        }

        foreach (var sec in PuRecipeSections.Sections)
        {
            if (!sec.IsEnabled) continue;
            if (!sec.Find<EntitySelectSetting>(KeySlotA, out var sA) || sA.SelectedValues.Count == 0) continue;
            if (!sec.Find<EntitySelectSetting>(KeySlotB, out var sB) || sB.SelectedValues.Count == 0) continue;
            if (!sec.Find<EntitySelectSetting>(KeyResult, out var sR) || sR.SelectedValues.Count == 0) continue;

            var a = (PuPlantType)sA.SelectedValues.First();
            var b = (PuPlantType)sB.SelectedValues.First();
            var r = (PuPlantType)sR.SelectedValues.First();
            bool bi = sec.Find<BoolSetting>(KeyBidirectional, out var bSet) && bSet.Value;

            _puStandardLookup[(a, b)] = r;
            if (bi) _puStandardLookup.TryAdd((b, a), r);
        }

        SyncPuFusionRecipes();
    }

    private readonly List<(Il2CppSystem.ValueTuple<PlantType, PlantType> Key, bool HadOriginal, PlantType OriginalValue)> _mixDataBackups = new();
    private readonly List<(Il2CppSystem.ValueTuple<PuPlantType, PuPlantType> Key, bool HadOriginal, PuPlantType OriginalValue)> _puFusionBackups = new();

    private void SyncMixDataRecipes()
    {
        RestoreMixDataRecipes();
        if (!Active || MixData._recipes == null || _standardLookup.Count == 0) return;

        foreach (var kvp in _standardLookup)
        {
            var key = new Il2CppSystem.ValueTuple<PlantType, PlantType>(kvp.Key.Item1, kvp.Key.Item2);
            bool hadOrig = MixData._recipes.TryGetValue(key, out PlantType orig);
            _mixDataBackups.Add((key, hadOrig, orig));
            MixData._recipes[key] = kvp.Value;
        }
    }

    private void RestoreMixDataRecipes()
    {
        if (_mixDataBackups.Count == 0) return;
        if (MixData._recipes != null)
        {
            for (int i = _mixDataBackups.Count - 1; i >= 0; i--)
            {
                var entry = _mixDataBackups[i];
                if (entry.HadOriginal)
                    MixData._recipes[entry.Key] = entry.OriginalValue;
                else
                    MixData._recipes.Remove(entry.Key);
            }
        }
        _mixDataBackups.Clear();
    }

    private void SyncPuFusionRecipes()
    {
        RestorePuFusionRecipes();
        var dic = PuEntityManager.Instance?.fusionRecipes;
        if (!Active || dic == null || _puStandardLookup.Count == 0) return;

        foreach (var kvp in _puStandardLookup)
        {
            var key = new Il2CppSystem.ValueTuple<PuPlantType, PuPlantType>(kvp.Key.Item1, kvp.Key.Item2);
            bool hadOrig = dic.TryGetValue(key, out PuPlantType orig);
            _puFusionBackups.Add((key, hadOrig, orig));
            dic[key] = kvp.Value;
        }
    }

    private void RestorePuFusionRecipes()
    {
        if (_puFusionBackups.Count == 0) return;
        var dic = PuEntityManager.Instance?.fusionRecipes;
        if (dic != null)
        {
            for (int i = _puFusionBackups.Count - 1; i >= 0; i--)
            {
                var entry = _puFusionBackups[i];
                if (entry.HadOriginal)
                    dic[entry.Key] = entry.OriginalValue;
                else
                    dic.Remove(entry.Key);
            }
        }
        _puFusionBackups.Clear();
    }

    private Dictionary<int, string> BuildTypeCustomNames()
    {
        return new Dictionary<int, string>
        {
            { (int)RecipeMode.Standard, Translate("Standard (2-Plant)") },
            { (int)RecipeMode.MixBomb, Translate("MixBomb (3-Plant)") },
            { (int)RecipeMode.PineFurnace, Translate("PineFurnace Absorption") }
        };
    }

    private List<Setting> CreateRecipeSectionTemplate()
    {
        var typeOptions = new Dictionary<int, string>
        {
            { (int)RecipeMode.Standard, "Standard (2-Plant)" },
            { (int)RecipeMode.MixBomb, "MixBomb (3-Plant)" },
            { (int)RecipeMode.PineFurnace, "PineFurnace Absorption" }
        };

        var typeSelect = new SelectSetting(KeyType, typeOptions, (int)RecipeMode.Standard)
        {
            CustomSaveKey = "Type",
            CustomNames = BuildTypeCustomNames(),
            OnSelectionChanged = _ => OnRecipesChanged(),
            Tooltip = "Choose whether this recipe is a standard fusion, MixBomb, or PineFurnace recipe"
        };

        var plantNames = TranslateEnum(typeof(PlantType));
        var slotA = CreatePlantSelector(KeySlotA, "PlantA", plantNames, "Select the first or left ingredient plant for this recipe");
        slotA.CustomName = Translate("Plant A");
        var slotB = CreatePlantSelector(KeySlotB, "PlantB", plantNames, "Select the second or middle ingredient plant for this recipe");
        slotB.CustomName = Translate("Plant B");
        var slotC = CreatePlantSelector(KeySlotC, "PlantC", plantNames, "Select the right ingredient plant for this MixBomb recipe");
        slotC.CustomName = Translate("Right Plant");
        var result = CreatePlantSelector(KeyResult, "Result", plantNames, "Select the resulting plant or seed card produced by this recipe");
        result.CustomName = Translate("Result Plant");

        var bidirectional = new BoolSetting(KeyBidirectional, true)
        {
            CustomSaveKey = "Bidirectional",
            SaveTranslation = false,
            CustomName = Translate(KeyBidirectional),
            OnValueChanged = _ => OnRecipesChanged(),
            Tooltip = "Allow fusing in either order between the two ingredient plants"
        };

        var ctrls = new SectionControls(typeSelect, slotA, slotB, slotC, result, bidirectional);
        _controlsByType.AddOrUpdate(typeSelect, ctrls);

        return new List<Setting>
        {
            typeSelect,
            slotA,
            slotB,
            slotC,
            result,
            bidirectional
        };
    }

    private EntitySelectSetting CreatePlantSelector(string name, string saveKey, Dictionary<int, string> plantNames, string tooltip)
    {
        return new EntitySelectSetting(name, EntitySelectSetting.Plant)
        {
            CustomSaveKey = saveKey,
            SaveTranslation = false,
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = plantNames,
            OnSelectionChanged = (_, _) => OnRecipesChanged(),
            Tooltip = tooltip
        };
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        SetCategoryVisible("Recipes", !inPu);
        SetCategoryVisible("PU Recipes", inPu);
        RecipeSections.IsVisible = !inPu;
        PuRecipeSections.IsVisible = inPu;
    }

    public override void OnSettingOpened()
    {
        RefreshAllLocalizedNames();
        SyncAllSections();
    }

    public override void OnLanguageChanged()
    {
        RefreshAllLocalizedNames();
        SyncAllSections();
    }

    public override void OnSettingsRestored()
    {
        SyncAllSections();
        if (Active)
        {
            RebuildAndSync();
            RebuildPuLookup();
            SyncPuFusionRecipes();
        }
    }

    public override void OnEnable()
    {
        RebuildAndSync();
        RebuildPuLookup();
    }

    public override void OnDisable()
    {
        RestoreMixDataRecipes();
        RestorePuFusionRecipes();
        _standardLookup.Clear();
        _puStandardLookup.Clear();
        _mixBombByMiddle.Clear();
        _pineFurnaceRecipes.Clear();
        ClearNefRecipes();
    }

    public override void OnUpdate()
    {
        if (_activeFurnaceConversions.Count == 0) return;

        if (Board.Instance == null || CreatePlant.Instance == null)
        {
            _activeFurnaceConversions.Clear();
            return;
        }

        if (GameAPP.theGameStatus != GameStatus.InGame) return;

        float dt = Time.deltaTime;
        for (int i = _activeFurnaceConversions.Count - 1; i >= 0; i--)
        {
            var entry = _activeFurnaceConversions[i];
            Plant plant = entry.Plant;
            if (plant == null || plant.thePlantHealth <= 0)
            {
                _activeFurnaceConversions.RemoveAt(i);
                continue;
            }

            entry.RemainingTime -= dt;
            if (entry.RemainingTime > 0f) continue;

            int col = plant.thePlantColumn;
            int row = plant.thePlantRow;
            _activeFurnaceConversions.RemoveAt(i);

            plant.Die(Plant.DieReason.Default);
            CreatePlant.Instance.SetPlant(col, row, PlantType.PineFurnace, isFreeSet: true, withEffect: true);
        }
    }

    private void ClearTrackedConversions()
    {
        _activeFurnaceConversions.Clear();
    }

    private void TrackFurnaceConversion(Plant spawned, PlantType ingredientType)
    {
        if (spawned == null || spawned is AdvancedFurnuce) return;

        var data = PlantDataManager.GetPlantData(ingredientType);
        int ingredientCost = data != null ? data.cost : 0;

        // Match vanilla PineFurnace/AdvancedFurnuce duration: Max(1, (int)(cost * 0.34f)) ticks * 3s cycle
        int ticks = Math.Max(1, (int)(ingredientCost * 0.34f));
        _activeFurnaceConversions.Add(new FurnaceConversionEntry(spawned, ticks * 3f));
    }

    private void OnRecipesChanged()
    {
        SyncAllSections();
        if (Active)
        {
            RebuildAndSync();
        }
    }

    private void RebuildAndSync()
    {
        RebuildRecipeLookups();
        SyncMixDataRecipes();
        SyncNefRecipes();
    }

    private SectionControls ResolveSectionControls(SectionInstance section)
    {
        if (section == null) return null;
        if (section.Tag is SectionControls cached) return cached;

        var typeSetting = section.Find(KeyType);
        if (typeSetting != null && _controlsByType.TryGetValue(typeSetting, out var ctrls))
        {
            section.Tag = ctrls;
            return ctrls;
        }
        return null;
    }

    private void SyncAllSections()
    {
        if (RecipeSections?.Sections == null) return;

        for (int i = 0; i < RecipeSections.Sections.Count; i++)
        {
            var section = RecipeSections.Sections[i];
            var ctrls = ResolveSectionControls(section);
            if (ctrls == null) continue;

            ApplySectionLayout(section, ctrls);
            section.Title = FormatSectionTitle(section, ctrls, i);
        }
    }

    private void RefreshAllLocalizedNames()
    {
        if (RecipeSections?.Sections == null) return;

        var plantNames = TranslateEnum(typeof(PlantType));
        var typeNames = BuildTypeCustomNames();
        for (int i = 0; i < RecipeSections.Sections.Count; i++)
        {
            var ctrls = ResolveSectionControls(RecipeSections.Sections[i]);
            if (ctrls == null) continue;

            ctrls.SlotA.CustomNames = plantNames;
            ctrls.SlotB.CustomNames = plantNames;
            ctrls.SlotC.CustomNames = plantNames;
            ctrls.Result.CustomNames = plantNames;
            ctrls.TypeSelect.CustomNames = typeNames;
        }
    }

    private void ApplySectionLayout(SectionInstance section, SectionControls ctrls)
    {
        section.ChildSettings.Clear();
        section.ChildSettings.Add(ctrls.TypeSelect);

        switch (ctrls.Mode)
        {
            case RecipeMode.Standard:
                bool bidirectional = ctrls.Bidirectional.Value;
                ctrls.SlotA.CustomName = Translate(bidirectional ? "Plant A" : "Base Plant");
                ctrls.SlotB.CustomName = Translate(bidirectional ? "Plant B" : "Used Plant");
                ctrls.Result.CustomName = Translate("Result Plant");
                ctrls.Bidirectional.CustomName = Translate(KeyBidirectional);

                section.ChildSettings.Add(ctrls.SlotA);
                section.ChildSettings.Add(ctrls.SlotB);
                section.ChildSettings.Add(ctrls.Result);
                section.ChildSettings.Add(ctrls.Bidirectional);
                break;

            case RecipeMode.MixBomb:
                ctrls.SlotA.CustomName = Translate("Left Plant");
                ctrls.SlotB.CustomName = Translate("Middle Plant");
                ctrls.SlotC.CustomName = Translate("Right Plant");
                ctrls.Result.CustomName = Translate("Result Card");

                section.ChildSettings.Add(ctrls.SlotA);
                section.ChildSettings.Add(ctrls.SlotB);
                section.ChildSettings.Add(ctrls.SlotC);
                section.ChildSettings.Add(ctrls.Result);
                break;

            case RecipeMode.PineFurnace:
                ctrls.SlotA.CustomName = Translate("Ingredient Plant");
                ctrls.Result.CustomName = Translate("Result Plant");

                section.ChildSettings.Add(ctrls.SlotA);
                section.ChildSettings.Add(ctrls.Result);
                break;
        }
    }

    private string FormatSectionTitle(SectionSetting group, int index)
    {
        if (group?.Sections == null || index < 0 || index >= group.Sections.Count)
            return $"{Translate("Recipe")} #{index + 1}";

        var section = group.Sections[index];
        var ctrls = ResolveSectionControls(section);
        return FormatSectionTitle(section, ctrls, index);
    }

    private string FormatSectionTitle(SectionInstance section, SectionControls ctrls, int index)
    {
        if (section == null || ctrls == null) return $"{Translate("Recipe")} #{index + 1}";

        string a = GetSlotLabel(ctrls.SlotA);
        string b = GetSlotLabel(ctrls.SlotB);
        string c = GetSlotLabel(ctrls.SlotC);
        string res = GetSlotLabel(ctrls.Result);

        return ctrls.Mode switch
        {
            RecipeMode.MixBomb => $"[{Translate("MixBomb")}] {a} + {b} + {c} -> {res}",
            RecipeMode.PineFurnace => $"[{Translate("Furnace")}] {a} -> {res}",
            _ => ctrls.Bidirectional.Value
                ? $"[{Translate("2P")}] {a} + {b} -> {res}"
                : $"[{Translate("2P Ordered")}] {a} + {b} -> {res}"
        };
    }

    private static string GetSlotLabel(EntitySelectSetting slot)
    {
        if (slot == null || slot.SelectedValues.Count == 0) return "?";
        return slot.GetDisplayName(slot.SelectedValues.First());
    }

    private static bool TryGetSelectedPlant(EntitySelectSetting slot, out PlantType plantType)
    {
        if (slot != null && slot.SelectedValues.Count > 0)
        {
            plantType = (PlantType)slot.SelectedValues.First();
            return plantType != PlantType.Nothing;
        }
        plantType = PlantType.Nothing;
        return false;
    }

    private void RebuildRecipeLookups()
    {
        _standardLookup.Clear();
        _mixBombByMiddle.Clear();
        _pineFurnaceRecipes.Clear();

        if (RecipeSections?.Sections == null) return;

        for (int i = 0; i < RecipeSections.Sections.Count; i++)
        {
            var section = RecipeSections.Sections[i];
            if (!section.IsEnabled) continue;
            var ctrls = ResolveSectionControls(section);
            if (ctrls == null) continue;

            if (!TryGetSelectedPlant(ctrls.SlotA, out PlantType a) ||
                !TryGetSelectedPlant(ctrls.Result, out PlantType result))
            {
                continue;
            }

            switch (ctrls.Mode)
            {
                case RecipeMode.Standard:
                    if (!TryGetSelectedPlant(ctrls.SlotB, out PlantType b)) continue;
                    _standardLookup[(a, b)] = result;
                    if (ctrls.Bidirectional.Value)
                    {
                        _standardLookup[(b, a)] = result;
                    }
                    break;

                case RecipeMode.MixBomb:
                    if (!TryGetSelectedPlant(ctrls.SlotB, out PlantType middle) ||
                        !TryGetSelectedPlant(ctrls.SlotC, out PlantType right))
                    {
                        continue;
                    }

                    if (!_mixBombByMiddle.TryGetValue(middle, out var list))
                    {
                        list = new List<MixBombRuleEntry>();
                        _mixBombByMiddle[middle] = list;
                    }

                    // Keep most recent definition first for matching combinations
                    list.RemoveAll(e => e.Left == a && e.Right == right);
                    list.Insert(0, new MixBombRuleEntry(a, middle, right, result));
                    break;

                case RecipeMode.PineFurnace:
                    _pineFurnaceRecipes[a] = result;
                    break;
            }
        }
    }

    private void ClearNefRecipes()
    {
        if (_registeredNefRecipes.Count > 0)
        {
            for (int i = 0; i < _registeredNefRecipes.Count; i++)
            {
                NEFData.AddedRecipes.Remove(_registeredNefRecipes[i]);
            }
            _registeredNefRecipes.Clear();
        }
        RefreshActiveNefViews();
    }

    private void SyncNefRecipes()
    {
        for (int i = 0; i < _registeredNefRecipes.Count; i++)
        {
            NEFData.AddedRecipes.Remove(_registeredNefRecipes[i]);
        }
        _registeredNefRecipes.Clear();

        if (!Active || RecipeSections?.Sections == null)
        {
            RefreshActiveNefViews();
            return;
        }

        for (int i = 0; i < RecipeSections.Sections.Count; i++)
        {
            var section = RecipeSections.Sections[i];
            if (!section.IsEnabled) continue;
            var ctrls = ResolveSectionControls(section);
            if (ctrls == null) continue;

            if (!TryGetSelectedPlant(ctrls.SlotA, out PlantType a) ||
                !TryGetSelectedPlant(ctrls.Result, out PlantType result))
            {
                continue;
            }

            NEF.Data.NEFRecipes.CustomRecipe customRecipe = null;

            switch (ctrls.Mode)
            {
                case RecipeMode.Standard:
                    if (!TryGetSelectedPlant(ctrls.SlotB, out PlantType b)) continue;
                    customRecipe = new NEF.Data.NEFRecipes.CustomRecipe
                    {
                        Result = NEF.Data.NEFRecipes.RecipeEntity.Plant(result),
                        ParentA = NEF.Data.NEFRecipes.RecipeEntity.Plant(a),
                        ParentB = NEF.Data.NEFRecipes.RecipeEntity.Plant(b)
                    };
                    break;

                case RecipeMode.MixBomb:
                    if (!TryGetSelectedPlant(ctrls.SlotB, out PlantType middle) ||
                        !TryGetSelectedPlant(ctrls.SlotC, out PlantType right))
                    {
                        continue;
                    }
                    customRecipe = new NEF.Data.NEFRecipes.CustomRecipe
                    {
                        Result = NEF.Data.NEFRecipes.RecipeEntity.Plant(result),
                        ParentA = NEF.Data.NEFRecipes.RecipeEntity.Plant(a),
                        ParentB = NEF.Data.NEFRecipes.RecipeEntity.Plant(middle),
                        ParentC = NEF.Data.NEFRecipes.RecipeEntity.Plant(right)
                    };
                    break;

                case RecipeMode.PineFurnace:
                    customRecipe = new NEF.Data.NEFRecipes.CustomRecipe
                    {
                        Result = NEF.Data.NEFRecipes.RecipeEntity.Plant(result),
                        ParentA = NEF.Data.NEFRecipes.RecipeEntity.Plant(PlantType.PineFurnace),
                        ParentB = NEF.Data.NEFRecipes.RecipeEntity.Plant(a)
                    };
                    break;
            }

            if (customRecipe != null)
            {
                _registeredNefRecipes.Add(customRecipe);
                NEFData.AddedRecipes.Add(customRecipe);
            }
        }

        RefreshActiveNefViews();
    }

    private static void RefreshActiveNefViews()
    {
        if (NEFData.currentPyramidRoots != null && NEFData.currentPyramidRoots.Count > 0)
        {
            NEFData.GeneratePyramid(NEFData.currentPyramidRoots[0].Entity);
        }

        if (NEFGUI.showUsagesView && NEFData.usageViewTarget.Id >= 0)
        {
            NEFData.GenerateUsagesView(NEFData.usageViewTarget);
        }
    }

    private static void RestoreDictionary<TValue>(
        Il2CppSystem.Collections.Generic.Dictionary<PlantType, TValue> dict,
        List<DictionaryBackup<TValue>> backups)
    {
        if (dict == null || backups == null) return;

        for (int i = backups.Count - 1; i >= 0; i--)
        {
            var entry = backups[i];
            if (entry.HadOriginal)
            {
                dict[entry.Key] = entry.OriginalValue;
            }
            else
            {
                dict.Remove(entry.Key);
            }
        }
    }

    private static bool TryFindBestMixBombRule(
        Plant middlePlant,
        List<MixBombRuleEntry> rules,
        out MixBombRuleEntry matchedRule,
        out bool isComplete)
    {
        Board board = Board.Instance;
        if (board != null && middlePlant != null)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if (Lawnf.GetCertainPlant(middlePlant.thePlantColumn - 1, middlePlant.thePlantRow, rule.Left, board) != null &&
                    Lawnf.GetCertainPlant(middlePlant.thePlantColumn + 1, middlePlant.thePlantRow, rule.Right, board) != null)
                {
                    matchedRule = rule;
                    isComplete = true;
                    return true;
                }
            }
        }

        if (rules.Count > 0)
        {
            matchedRule = rules[0];
            isComplete = false;
            return true;
        }

        matchedRule = default;
        isComplete = false;
        return false;
    }

    // Harmony Patches
    [HarmonyPatch(typeof(MixBombRule), nameof(MixBombRule.Check))]
    public static class MixBombRuleCheckPatch
    {
        [HarmonyPostfix]
        public static void Postfix(BoardGrid grid, ref bool __result)
        {
            if (__result || instance == null || !instance.Active || grid == null) return;
            if (instance._mixBombByMiddle.Count == 0) return;

            var plants = grid.plantList;
            if (plants == null) return;

            for (int i = 0; i < plants.Count; i++)
            {
                Plant plant = plants[i];
                if (plant != null && instance._mixBombByMiddle.ContainsKey(plant.thePlantType))
                {
                    __result = true;
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(MixBomb), "AttributeEvent")]
    public static class MixBombAttributeEventPatch
    {
        [HarmonyPrefix]
        public static void Prefix(MixBomb __instance, out List<DictionaryBackup<Il2CppSystem.Collections.Generic.List<PlantType>>> __state)
        {
            __state = null;
            if (instance == null || !instance.Active || __instance == null) return;
            if (instance._mixBombByMiddle.Count == 0 || MixBomb.Recipe == null) return;

            var tilePlants = Lawnf.Get1x1Plants(__instance.thePlantColumn, __instance.thePlantRow);
            if (tilePlants == null || tilePlants.Count == 0) return;

            var backups = new List<DictionaryBackup<Il2CppSystem.Collections.Generic.List<PlantType>>>();
            var handledMiddleTypes = new HashSet<PlantType>();

            for (int i = 0; i < tilePlants.Count; i++)
            {
                Plant plant = tilePlants[i];
                if (plant == null) continue;

                PlantType middleType = plant.thePlantType;
                if (!handledMiddleTypes.Add(middleType)) continue;
                if (!instance._mixBombByMiddle.TryGetValue(middleType, out var rules)) continue;
                if (!TryFindBestMixBombRule(plant, rules, out var chosenRule, out bool isComplete)) continue;

                // Preserve vanilla MixBomb hint/fallback when custom trio isn't complete
                bool hadOriginal = MixBomb.Recipe.TryGetValue(middleType, out var originalList);
                if (!isComplete && hadOriginal) continue;

                backups.Add(new DictionaryBackup<Il2CppSystem.Collections.Generic.List<PlantType>>(
                    middleType,
                    hadOriginal,
                    originalList));

                var overrideList = new Il2CppSystem.Collections.Generic.List<PlantType>();
                overrideList.Add(chosenRule.Left);
                overrideList.Add(chosenRule.Right);
                overrideList.Add(chosenRule.Result);
                MixBomb.Recipe[middleType] = overrideList;
            }

            if (backups.Count > 0)
            {
                __state = backups;
            }
        }

        [HarmonyPostfix]
        public static void Postfix(List<DictionaryBackup<Il2CppSystem.Collections.Generic.List<PlantType>>> __state)
        {
            RestoreDictionary(MixBomb.Recipe, __state);
        }
    }

    [HarmonyPatch(typeof(CreatePlant), nameof(CreatePlant.SetPlant))]
    public static class CreatePlantSetPlantPatch
    {
        [HarmonyPostfix]
        public static void Postfix(PlantType theSeedType, Plant __result)
        {
            if (PineFurnaceAttributeEventPatch.PendingResult == PlantType.Nothing || __result == null) return;
            if (theSeedType == PineFurnaceAttributeEventPatch.PendingResult)
            {
                PineFurnaceAttributeEventPatch.CapturedSpawn = __result;
            }
        }
    }

    [HarmonyPatch(typeof(PineFurnace), "AttributeEvent")]
    public static class PineFurnaceAttributeEventPatch
    {
        [ThreadStatic]
        internal static PlantType PendingIngredient = PlantType.Nothing;

        [ThreadStatic]
        internal static PlantType PendingResult = PlantType.Nothing;

        [ThreadStatic]
        internal static Plant CapturedSpawn;

        [HarmonyPrefix]
        public static void Prefix(PineFurnace __instance, out List<DictionaryBackup<PlantType>> __state)
        {
            __state = null;
            PendingIngredient = PlantType.Nothing;
            PendingResult = PlantType.Nothing;
            CapturedSpawn = null;

            if (instance == null || !instance.Active || __instance == null) return;
            if (instance._pineFurnaceRecipes.Count == 0 || PineFurnace.mixDic == null) return;

            var tilePlants = Lawnf.Get1x1Plants(__instance.thePlantColumn, __instance.thePlantRow);
            if (tilePlants != null)
            {
                for (int i = 0; i < tilePlants.Count; i++)
                {
                    Plant plant = tilePlants[i];
                    if (plant == null) continue;

                    if (instance._pineFurnaceRecipes.TryGetValue(plant.thePlantType, out PlantType customResult))
                    {
                        PendingIngredient = plant.thePlantType;
                        PendingResult = customResult;
                        break;
                    }

                    if (PineFurnace.mixDic.ContainsKey(plant.thePlantType))
                    {
                        break;
                    }
                }
            }

            var backups = new List<DictionaryBackup<PlantType>>(instance._pineFurnaceRecipes.Count);
            foreach (var kvp in instance._pineFurnaceRecipes)
            {
                bool hadOriginal = PineFurnace.mixDic.TryGetValue(kvp.Key, out PlantType originalResult);
                backups.Add(new DictionaryBackup<PlantType>(kvp.Key, hadOriginal, originalResult));
                PineFurnace.mixDic[kvp.Key] = kvp.Value;
            }

            if (backups.Count > 0)
            {
                __state = backups;
            }
        }

        [HarmonyPostfix]
        public static void Postfix(List<DictionaryBackup<PlantType>> __state)
        {
            try
            {
                RestoreDictionary(PineFurnace.mixDic, __state);
                if (instance != null && CapturedSpawn != null && PendingIngredient != PlantType.Nothing)
                {
                    instance.TrackFurnaceConversion(CapturedSpawn, PendingIngredient);
                }
            }
            finally
            {
                PendingIngredient = PlantType.Nothing;
                PendingResult = PlantType.Nothing;
                CapturedSpawn = null;
            }
        }
    }

    [HarmonyPatch(typeof(MixData), nameof(MixData.TryGetMix))]
    public static class MixDataTryGetMixPatch
    {
        [HarmonyPrefix]
        public static bool Prefix(PlantType a, PlantType b, ref PlantType c, bool order, ref bool __result)
        {
            if (instance == null || !instance.Active || instance._standardLookup.Count == 0)
                return true;

            if (instance._standardLookup.TryGetValue((a, b), out PlantType result))
            {
                c = result;
                __result = true;
                return false;
            }

            if (!order && instance._standardLookup.TryGetValue((b, a), out PlantType revResult))
            {
                c = revResult;
                __result = true;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(PuEntityManager))]
    public static class PuEntityManagerPatch
    {
        [HarmonyPatch(nameof(PuEntityManager.TryGetFusionResult))]
        [HarmonyPrefix]
        public static bool TryGetFusionResultPrefix(
            PuPlantType incoming,
            PuPlantType existing,
            ref PuPlantType result,
            ref bool __result)
        {
            if (instance != null && instance.Active &&
                instance._puStandardLookup.TryGetValue((incoming, existing), out var customResult))
            {
                result = customResult;
                __result = true;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pu.GameLevel.DaytimeProgress))]
    public static class PuDaytimeProgressPatch
    {
        [HarmonyPatch(nameof(Pu.GameLevel.DaytimeProgress.IsRecipeUnlocked))]
        [HarmonyPostfix]
        public static void IsRecipeUnlockedPostfix(PuPlantType result, ref bool __result)
        {
            if (__result || instance == null || !instance.Active) return;
            if (instance._puStandardLookup.ContainsValue(result))
            {
                __result = true;
            }
        }
    }
}
