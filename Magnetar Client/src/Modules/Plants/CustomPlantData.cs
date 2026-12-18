using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using UnityEngine;



#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppGameLevel;
#elif BEPINEX || RELEASE_BEPINEX
using GameLevel;
#endif

namespace Magnetar_Client.Modules;

public class CustomPlantData : Module
{
    // Mod Info
    public override string Name { get; set; } = "Custom Plant Data";
    public override string Description { get; set; } = "Allows you to modify base plant stats.";
    public override string SearchHints { get; set; } = "customplantdata plantdata plantdamage adjustdamage damage " +
        "attackspeed attackinterval atkspeed cooldown cd produceinterval maxhealth planthealth suncost cost " +
        "starbound staradvanture leveldata plantstats plantmodifier planteditor";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    // Mod Data
    public static CustomPlantData instance;

    private const string KeyPlant = "Plant";
    private const string KeyDamage = "Base Damage";
    private const string KeyAttackInterval = "Attack Interval";
    private const string KeyProduceInterval = "Produce Interval";
    private const string KeyMaxHealth = "Max Health";
    private const string KeyCooldown = "Cooldown";
    private const string KeyCost = "Sun Cost";

    public BoolSetting OverrideLevelData;
    public SectionSetting NormalSections;
    public SectionSetting StarboundSections;

    private readonly Dictionary<PlantType, PlantOverrideData> _normalOverrides = new();
    private readonly Dictionary<PlantType, PlantOverrideData> _starboundOverrides = new();
    private readonly Dictionary<(bool IsStarbound, PlantType Type), PlantDataManager.PlantData> _cachedPatchedData = new();
    private readonly HashSet<PlantType> _activeRegisteredStatTypes = new();
    private readonly Dictionary<CardUI, OriginalCardStats> _originalCards = new();

    public readonly struct PlantOverrideData
    {
        public readonly int AttackDamage;
        public readonly float AttackInterval;
        public readonly float ProduceInterval;
        public readonly int MaxHealth;
        public readonly float Cooldown;
        public readonly int Cost;

        public PlantOverrideData(
            int attackDamage,
            float attackInterval,
            float produceInterval,
            int maxHealth,
            float cooldown,
            int cost)
        {
            AttackDamage = attackDamage;
            AttackInterval = attackInterval;
            ProduceInterval = produceInterval;
            MaxHealth = maxHealth;
            Cooldown = cooldown;
            Cost = cost;
        }

        public void ApplyTo(PlantDataManager.PlantData target)
        {
            target.attackDamage = AttackDamage;
            target.attackInterval = AttackInterval;
            target.produceInterval = ProduceInterval;
            target.maxHealth = MaxHealth;
            target.cd = Cooldown;
            target.cost = Cost;
        }
    }

    private readonly struct OriginalCardStats
    {
        public readonly float FullCD;
        public readonly int SeedCost;

        public OriginalCardStats(float fullCD, int seedCost)
        {
            FullCD = fullCD;
            SeedCost = seedCost;
        }
    }

    public CustomPlantData()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        OverrideLevelData = new BoolSetting("Override Custom Level's Data", false)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            Tooltip = "Override plant stats even in custom levels that define their own plant data"
        };

        AddSettings(OverrideLevelData);
        EndCategory();

        CreateCategory("Normal Data");

        NormalSections = new SectionSetting("Normal Plants", _ => CreatePlantSectionTemplate(isStarbound: false), 0)
        {
            CustomSaveKey = "NormalData",
            TitleFormatter = index => FormatSectionTitle(NormalSections, index),
            OnSectionsChanged = () =>
            {
                RefreshSectionTitles(NormalSections);
                OnOverridesChanged();
            },
            Tooltip = "Configure custom stat overrides for standard mode plants"
        };

        AddSettings(NormalSections);
        EndCategory();

        CreateCategory("Starbound Data");

        StarboundSections = new SectionSetting("Starbound Plants", _ => CreatePlantSectionTemplate(isStarbound: true), 0)
        {
            CustomSaveKey = "StarboundData",
            TitleFormatter = index => FormatSectionTitle(StarboundSections, index),
            OnSectionsChanged = () =>
            {
                RefreshSectionTitles(StarboundSections);
                OnOverridesChanged();
            },
            Tooltip = "Configure custom stat overrides for Starbound mode plants"
        };

        AddSettings(StarboundSections);
        EndCategory();

        CreateCategory("PU Plant Data");

        PuSections = new SectionSetting("PU Plants", _ => CreatePuPlantSectionTemplate(), 0)
        {
            CustomSaveKey = "PuPlantData",
            TitleFormatter = index => FormatSectionTitle(PuSections, index),
            OnSectionsChanged = () =>
            {
                RefreshSectionTitles(PuSections);
                RebuildPuOverrides();
                if (Active) SyncPuPlantStatManagerModifiers();
            },
            Tooltip = "Configure custom stat overrides for Parallel Universe plants"
        };

        AddSettings(PuSections);
        EndCategory();
        GameData.Actions.OnPlantSpawned += OnPlantSpawned;
        GameData.Actions.OnBoardDestroyed += ClearTrackedEntities;
        GameData.Actions.OnBoardDied += ClearTrackedEntities;
        GameData.Actions.OnInGameUIDestroyed += ClearTrackedCards;
        GameData.Actions.OnInGameUIInstantiated += _ =>
        {
            if (Active) SyncCardEntities();
        };
    }

    private List<Setting> CreatePlantSectionTemplate(bool isStarbound)
    {
        var plantSelect = new EntitySelectSetting(KeyPlant, EntitySelectSetting.Plant)
        {
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            Blacklist = Banned.PlantTypeBanned,
            CustomNames = TranslateEnum(typeof(PlantType)),
            Tooltip = "Select the plant whose base stats you want to override"
        };

        var damage = new IntSetting(KeyDamage, 0, 5000, 0, 0, int.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            IsLogarithmic = false,
            Tooltip = "Override the plant's base attack damage"
        };
        var attackInterval = new FloatSetting(KeyAttackInterval, 0f, 30f, 0f, 3, 0f, float.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            Tooltip = "Override the plant's base attack interval in seconds"
        };
        var produceInterval = new FloatSetting(KeyProduceInterval, 0f, 60f, 0f, 3, 0f, float.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            Tooltip = "Override the plant's base production interval in seconds"
        };
        var maxHealth = new IntSetting(KeyMaxHealth, 0, 50000, 300, 0, int.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            IsLogarithmic = false,
            Tooltip = "Override the plant's maximum health"
        };
        var cooldown = new FloatSetting(KeyCooldown, 0f, 120f, 7.5f, 3, 0f, float.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            Tooltip = "Override the seed card recharge cooldown in seconds"
        };
        var cost = new IntSetting(KeyCost, 0, 1000, 100, 0, int.MaxValue)
        {
            OnValueChanged = _ => OnOverridesChanged(),
            IsLogarithmic = false,
            Tooltip = "Override the sun cost of the plant's seed card"
        };

        plantSelect.OnSelectionChanged = (plantId, isSelected) =>
        {
            SectionSetting owner = isStarbound ? StarboundSections : NormalSections;
            SectionInstance section = FindOwningSection(owner, plantSelect);

            if (!isSelected)
            {
                if (section != null)
                {
                    int idx = owner.Sections.IndexOf(section);
                    section.Title = $"Section #{idx + 1}";
                }
                OnOverridesChanged();
                return;
            }

            PlantType plantType = (PlantType)plantId;
            if (section != null)
            {
                section.Title = plantSelect.GetDisplayName(plantId);
            }

            if (TryGetManagerPlantData(plantType, isStarbound, out var data))
            {
                damage.DefaultValue = data.attackDamage;
                damage.SetDirect(data.attackDamage);

                attackInterval.DefaultValue = data.attackInterval;
                attackInterval.SetDirect(data.attackInterval);

                produceInterval.DefaultValue = data.produceInterval;
                produceInterval.SetDirect(data.produceInterval);

                maxHealth.DefaultValue = data.maxHealth;
                maxHealth.SetDirect(data.maxHealth);

                cooldown.DefaultValue = data.cd;
                cooldown.SetDirect(data.cd);

                cost.DefaultValue = data.cost;
                cost.SetDirect(data.cost);
            }

            OnOverridesChanged();
        };

        return new List<Setting>
        {
            plantSelect,
            damage,
            attackInterval,
            produceInterval,
            maxHealth,
            cooldown,
            cost
        };
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        SetCategoryVisible("Normal Data", !inPu);
        SetCategoryVisible("Starbound Data", !inPu);
        SetCategoryVisible("PU Plant Data", inPu);
        NormalSections.IsVisible = !inPu;
        StarboundSections.IsVisible = !inPu;
        PuSections.IsVisible = inPu;
    }

    public override void OnSettingOpened()
    {
        RefreshSectionMetadata(NormalSections, isStarbound: false);
        RefreshSectionMetadata(StarboundSections, isStarbound: true);
    }

    public override void OnLanguageChanged()
    {
        RefreshSectionMetadata(NormalSections, isStarbound: false);
        RefreshSectionMetadata(StarboundSections, isStarbound: true);
    }

    public override void OnEnable()
    {
        RebuildOverrideCaches();
        SyncPlantStatManagerModifiers();
        SyncCardEntities();
    }

    public override void OnDisable()
    {
        _cachedPatchedData.Clear();
        RestorePlantStatManagerModifiers();
        RestoreCardEntities();
    }

    private void OnOverridesChanged()
    {
        RebuildOverrideCaches();
        if (Active)
        {
            SyncPlantStatManagerModifiers();
            SyncCardEntities();
        }
        else
        {
            RestorePlantStatManagerModifiers();
            RestoreCardEntities();
        }
    }

    private void RebuildOverrideCaches()
    {
        _cachedPatchedData.Clear();
        RebuildOverrideCache(NormalSections, _normalOverrides);
        RebuildOverrideCache(StarboundSections, _starboundOverrides);
    }

    private static void RebuildOverrideCache(SectionSetting sectionSetting, Dictionary<PlantType, PlantOverrideData> target)
    {
        target.Clear();
        if (sectionSetting?.Sections == null) return;

        // Higher-index sections overwrite lower-index sections for duplicate plant types
        for (int i = 0; i < sectionSetting.Sections.Count; i++)
        {
            var sec = sectionSetting.Sections[i];
            if (sec == null) continue;

            if (!sec.Find<EntitySelectSetting>(KeyPlant, out var plantSelect) || plantSelect.SelectedValues.Count == 0)
            {
                continue;
            }

            PlantType plantType = (PlantType)plantSelect.SelectedValues.First();
            int dmg = sec.Find<IntSetting>(KeyDamage)?.Value ?? 0;
            float atkInterval = sec.Find<FloatSetting>(KeyAttackInterval)?.Value ?? 0f;
            float prodInterval = sec.Find<FloatSetting>(KeyProduceInterval)?.Value ?? 0f;
            int maxHp = sec.Find<IntSetting>(KeyMaxHealth)?.Value ?? 300;
            float cd = sec.Find<FloatSetting>(KeyCooldown)?.Value ?? 7.5f;
            int sunCost = sec.Find<IntSetting>(KeyCost)?.Value ?? 100;

            target[plantType] = new PlantOverrideData(dmg, atkInterval, prodInterval, maxHp, cd, sunCost);
        }
    }

    private static SectionInstance FindOwningSection(SectionSetting group, EntitySelectSetting plantSelect)
    {
        if (group?.Sections == null) return null;

        for (int i = 0; i < group.Sections.Count; i++)
        {
            var sec = group.Sections[i];
            if (sec != null && ReferenceEquals(sec.Find(KeyPlant), plantSelect))
            {
                return sec;
            }
        }
        return null;
    }

    private static string FormatSectionTitle(SectionSetting group, int index)
    {
        if (group?.Sections != null && index >= 0 && index < group.Sections.Count)
        {
            var sec = group.Sections[index];
            if (sec != null && sec.Find<EntitySelectSetting>(KeyPlant, out var plantSelect) && plantSelect.SelectedValues.Count > 0)
            {
                int id = plantSelect.SelectedValues.First();
                return plantSelect.GetDisplayName(id);
            }
        }
        return $"Section #{index + 1}";
    }

    private static void RefreshSectionTitles(SectionSetting group)
    {
        if (group?.Sections == null) return;

        for (int i = 0; i < group.Sections.Count; i++)
        {
            var sec = group.Sections[i];
            if (sec != null)
            {
                sec.Title = FormatSectionTitle(group, i);
            }
        }
    }

    private void RefreshSectionMetadata(SectionSetting group, bool isStarbound)
    {
        if (group?.Sections == null) return;

        Dictionary<int, string> translatedNames = TranslateEnum(typeof(PlantType));

        for (int i = 0; i < group.Sections.Count; i++)
        {
            var sec = group.Sections[i];
            if (sec == null) continue;

            if (sec.Find<EntitySelectSetting>(KeyPlant, out var plantSelect))
            {
                plantSelect.CustomNames = translatedNames;
                if (plantSelect.SelectedValues.Count > 0)
                {
                    int id = plantSelect.SelectedValues.First();
                    sec.Title = plantSelect.GetDisplayName(id);

                    if (TryGetManagerPlantData((PlantType)id, isStarbound, out var origData))
                    {
                        if (sec.Find<IntSetting>(KeyDamage, out var dmg)) dmg.DefaultValue = origData.attackDamage;
                        if (sec.Find<FloatSetting>(KeyAttackInterval, out var atk)) atk.DefaultValue = origData.attackInterval;
                        if (sec.Find<FloatSetting>(KeyProduceInterval, out var prod)) prod.DefaultValue = origData.produceInterval;
                        if (sec.Find<IntSetting>(KeyMaxHealth, out var hp)) hp.DefaultValue = origData.maxHealth;
                        if (sec.Find<FloatSetting>(KeyCooldown, out var cd)) cd.DefaultValue = origData.cd;
                        if (sec.Find<IntSetting>(KeyCost, out var cost)) cost.DefaultValue = origData.cost;
                    }
                }
                else
                {
                    sec.Title = $"Section #{i + 1}";
                }
            }
        }
    }

    private static bool TryGetManagerPlantData(PlantType plantType, bool isStarbound, out PlantDataManager.PlantData data)
    {
        data = null;
        try
        {
            if (isStarbound)
            {
                var modifiedDict = PlantDataManager.PlantData_Modified;
                if (modifiedDict != null && modifiedDict.TryGetValue(plantType, out data) && data != null)
                {
                    return true;
                }
            }

            var defaultDict = PlantDataManager.PlantData_Default;
            if (defaultDict != null && defaultDict.TryGetValue(plantType, out data) && data != null)
            {
                return true;
            }
        }
        catch
        {
            // PlantDataManager may not be initialized yet during very early startup
        }

        return false;
    }

    private static bool TryGetLevelDataPlantOverride(PlantType plantType, out PlantDataManager.PlantData levelPlantData)
    {
        levelPlantData = null;
        try
        {
            if (!LevelManager.TryGetLevelData(out var levelData) || levelData == null)
            {
                return false;
            }

            var plantDatas = levelData.PlantDatas;
            if (plantDatas == null) return false;

            for (int i = 0; i < plantDatas.Count; i++)
            {
                var entry = plantDatas[i];
                if (entry != null && entry.thePlantType == plantType)
                {
                    levelPlantData = entry;
                    return true;
                }
            }
        }
        catch
        {
            // Safe fallback if LevelManager is not ready
        }

        return false;
    }

    private static bool TryGetBaselinePlantData(PlantType plantType, out PlantDataManager.PlantData data)
    {
        if (TryGetLevelDataPlantOverride(plantType, out data))
        {
            return true;
        }

        bool isStarbound = GameAPP.theBoardType == LevelType.StarAdvanture;
        return TryGetManagerPlantData(plantType, isStarbound, out data);
    }

    private bool TryGetOverride(PlantType plantType, out PlantOverrideData overrideData, out bool isStarboundMode)
    {
        isStarboundMode = GameAPP.theBoardType == LevelType.StarAdvanture;
        overrideData = default;

        if (!OverrideLevelData.Value && TryGetLevelDataPlantOverride(plantType, out _))
        {
            return false;
        }

        var map = isStarboundMode ? _starboundOverrides : _normalOverrides;
        return map.TryGetValue(plantType, out overrideData);
    }

    private void ClearTrackedEntities()
    {
        _originalCards.Clear();
    }

    private void ClearTrackedCards()
    {
        _originalCards.Clear();
    }

    private void OnPlantSpawned(Plant p)
    {
        if (!Active || p == null) return;
        if (!TryGetOverride(p.thePlantType, out _, out _)) return;
        if (!TryGetBaselinePlantData(p.thePlantType, out var baseline)) return;

        // Restore true vanilla baseline in EntityStatManager so disabling CustomPlantData reverts to vanilla
        EntityStatManager.SetBase(p, PlantStats.MaxHealth, baseline.maxHealth);
        EntityStatManager.SetBase(p, PlantStats.Damage, baseline.attackDamage);
        EntityStatManager.SetBase(p, PlantStats.AttackInterval, baseline.attackInterval);
        EntityStatManager.SetBase(p, PlantStats.ProduceInterval, baseline.produceInterval);
        EntityStatManager.Evaluate(p);
    }

    private void SyncPlantStatManagerModifiers()
    {
        foreach (var type in _activeRegisteredStatTypes)
        {
            string key = "CustomPlantData_" + (int)type;
            EntityStatManager.RemoveModifier(key, PlantStats.MaxHealth);
            EntityStatManager.RemoveModifier(key, PlantStats.Damage);
            EntityStatManager.RemoveModifier(key, PlantStats.AttackInterval);
            EntityStatManager.RemoveModifier(key, PlantStats.ProduceInterval);
        }
        _activeRegisteredStatTypes.Clear();

        if (!Active) return;

        bool isStarbound = GameAPP.theBoardType == LevelType.StarAdvanture;
        var map = isStarbound ? _starboundOverrides : _normalOverrides;

        foreach (var kvp in map)
        {
            PlantType type = kvp.Key;
            PlantOverrideData ov = kvp.Value;
            if (!TryGetBaselinePlantData(type, out var baseline)) continue;

            string key = "CustomPlantData_" + (int)type;
            Func<Plant, bool> filter = p => p.thePlantType == type;

            if (ov.MaxHealth != baseline.maxHealth)
            {
                EntityStatManager.SetModifier(key, PlantStats.MaxHealth, ModifierOp.BaseOverride, ov.MaxHealth, filter);
            }
            if (ov.AttackDamage != baseline.attackDamage)
            {
                EntityStatManager.SetModifier(key, PlantStats.Damage, ModifierOp.BaseOverride, ov.AttackDamage, filter);
            }
            if (Math.Abs(ov.AttackInterval - baseline.attackInterval) > 0.001f && ov.AttackInterval > 0f)
            {
                EntityStatManager.SetModifier(key, PlantStats.AttackInterval, ModifierOp.BaseOverride, ov.AttackInterval, filter);
            }
            if (Math.Abs(ov.ProduceInterval - baseline.produceInterval) > 0.001f && ov.ProduceInterval > 0f)
            {
                EntityStatManager.SetModifier(key, PlantStats.ProduceInterval, ModifierOp.BaseOverride, ov.ProduceInterval, filter);
            }

            _activeRegisteredStatTypes.Add(type);
        }

        SyncPuPlantStatManagerModifiers();
    }

    private void RestorePlantStatManagerModifiers()
    {
        foreach (var type in _activeRegisteredStatTypes)
        {
            string key = "CustomPlantData_" + (int)type;
            EntityStatManager.RemoveModifier(key, PlantStats.MaxHealth);
            EntityStatManager.RemoveModifier(key, PlantStats.Damage);
            EntityStatManager.RemoveModifier(key, PlantStats.AttackInterval);
            EntityStatManager.RemoveModifier(key, PlantStats.ProduceInterval);
        }
        _activeRegisteredStatTypes.Clear();
        RestorePuPlantStatManagerModifiers();
    }

    private SectionSetting PuSections;
    private readonly Dictionary<PuPlantType, PlantOverrideData> _puOverrides = new();
    private readonly HashSet<PuPlantType> _activeRegisteredPuStatTypes = new();

    private List<Setting> CreatePuPlantSectionTemplate()
    {
        var plantSelect = new EntitySelectSetting(KeyPlant, EntitySelectSetting.PuPlant)
        {
            MaxSelection = 1,
            CloseOnSingleSelect = true,
            CustomNames = TranslateEnum(typeof(PuPlantType)),
            Tooltip = "Select the Parallel Universe plant whose base stats you want to override"
        };

        var maxHp = new IntSetting(KeyMaxHealth, 1, 100000, 300) { CustomSaveKey = "MaxHealth", SaveTranslation = false, Tooltip = "Override the plant's maximum health" };
        var atkDmg = new IntSetting(KeyDamage, 0, 100000, 20) { CustomSaveKey = "AttackDamage", SaveTranslation = false, Tooltip = "Override the plant's base attack damage" };
        var atkInt = new FloatSetting(KeyAttackInterval, 0f, 60f, 1.5f, 3) { CustomSaveKey = "AttackInterval", SaveTranslation = false, Tooltip = "Override the plant's base attack interval in seconds" };
        var prodInt = new FloatSetting(KeyProduceInterval, 0f, 120f, 24f, 3) { CustomSaveKey = "ProduceInterval", SaveTranslation = false, Tooltip = "Override the plant's base production interval in seconds" };
        var cost = new IntSetting(KeyCost, 0, 10000, 100) { CustomSaveKey = "Cost", SaveTranslation = false, Tooltip = "Override the sun cost of the plant's seed card" };
        var cd = new FloatSetting(KeyCooldown, 0f, 120f, 7.5f, 2) { CustomSaveKey = "Cooldown", SaveTranslation = false, Tooltip = "Override the seed card recharge cooldown in seconds" };

        plantSelect.OnSelectionChanged = (_, _) =>
        {
            if (plantSelect.SelectedValues.Count > 0 && PuEntityManager.Instance != null && PuEntityManager.Instance.plantDatas != null)
            {
                var pType = (PuPlantType)plantSelect.SelectedValues.First();
                if (PuEntityManager.Instance.plantDatas.TryGetValue(pType, out var asset) && asset != null)
                {
                    cost.Value = asset.cost;
                    cd.Value = asset.cd;
                    if (asset.entityComponents != null)
                    {
                        for (int i = 0; i < asset.entityComponents.Count; i++)
                        {
                            var comp = asset.entityComponents[i];
                            if (comp == null) continue;
                            var hc = comp.TryCast<PuHealthComponent>();
                            if (hc != null) maxHp.Value = Mathf.RoundToInt(hc.MaxHealth);
                            var sc = comp.TryCast<PuShootComponent>();
                            if (sc != null)
                            {
                                atkDmg.Value = Mathf.RoundToInt(sc.shootDamage);
                                atkInt.Value = sc.shootInterval;
                            }
                            var pc = comp.TryCast<PuProduceComponent>();
                            if (pc != null) prodInt.Value = pc.produceInterval;
                        }
                    }
                }
            }
            RefreshSectionTitles(PuSections);
            RebuildPuOverrides();
            if (Active) SyncPuPlantStatManagerModifiers();
        };

        void OnValChanged(float _) { RebuildPuOverrides(); if (Active) SyncPuPlantStatManagerModifiers(); }
        void OnIntChanged(int _) { RebuildPuOverrides(); if (Active) SyncPuPlantStatManagerModifiers(); }
        maxHp.OnValueChanged = OnIntChanged;
        atkDmg.OnValueChanged = OnIntChanged;
        atkInt.OnValueChanged = OnValChanged;
        prodInt.OnValueChanged = OnValChanged;
        cost.OnValueChanged = OnIntChanged;
        cd.OnValueChanged = OnValChanged;

        return new List<Setting> { plantSelect, maxHp, atkDmg, atkInt, prodInt, cost, cd };
    }

    private void RebuildPuOverrides()
    {
        _puOverrides.Clear();
        if (PuSections?.Sections == null) return;
        for (int i = 0; i < PuSections.Sections.Count; i++)
        {
            var sec = PuSections.Sections[i];
            if (sec == null) continue;
            if (!sec.Find<EntitySelectSetting>(KeyPlant, out var pSel) || pSel.SelectedValues.Count == 0) continue;
            var pType = (PuPlantType)pSel.SelectedValues.First();
            int dmg = sec.Find<IntSetting>(KeyDamage)?.Value ?? 20;
            float atkInt = sec.Find<FloatSetting>(KeyAttackInterval)?.Value ?? 1.5f;
            float prodInt = sec.Find<FloatSetting>(KeyProduceInterval)?.Value ?? 24f;
            int maxHp = sec.Find<IntSetting>(KeyMaxHealth)?.Value ?? 300;
            float cd = sec.Find<FloatSetting>(KeyCooldown)?.Value ?? 7.5f;
            int sunCost = sec.Find<IntSetting>(KeyCost)?.Value ?? 100;
            _puOverrides[pType] = new PlantOverrideData(dmg, atkInt, prodInt, maxHp, cd, sunCost);
        }
    }

    private void SyncPuPlantStatManagerModifiers()
    {
        RestorePuPlantStatManagerModifiers();
        if (!Active) return;

        foreach (var kvp in _puOverrides)
        {
            PuPlantType type = kvp.Key;
            PlantOverrideData ov = kvp.Value;
            string key = "CustomPuPlantData_" + (int)type;
            Func<PuPlant, bool> filter = p => p.thePlantType == type;

            EntityStatManager.SetModifier(key, PuPlantStats.MaxHealth, ModifierOp.BaseOverride, ov.MaxHealth, filter);
            EntityStatManager.SetModifier(key, PuPlantStats.Damage, ModifierOp.BaseOverride, ov.AttackDamage, filter);
            if (ov.AttackInterval > 0f)
                EntityStatManager.SetModifier(key, PuPlantStats.AttackInterval, ModifierOp.BaseOverride, ov.AttackInterval, filter);
            if (ov.ProduceInterval > 0f)
                EntityStatManager.SetModifier(key, PuPlantStats.ProduceInterval, ModifierOp.BaseOverride, ov.ProduceInterval, filter);

            _activeRegisteredPuStatTypes.Add(type);
        }
    }

    private void RestorePuPlantStatManagerModifiers()
    {
        foreach (var type in _activeRegisteredPuStatTypes)
        {
            string key = "CustomPuPlantData_" + (int)type;
            EntityStatManager.RemoveModifier(key, PuPlantStats.MaxHealth);
            EntityStatManager.RemoveModifier(key, PuPlantStats.Damage);
            EntityStatManager.RemoveModifier(key, PuPlantStats.AttackInterval);
            EntityStatManager.RemoveModifier(key, PuPlantStats.ProduceInterval);
        }
        _activeRegisteredPuStatTypes.Clear();
    }

    private void SyncCardEntities()
    {
        if (InGameUI.Instance != null && InGameUI.Instance.Cards != null)
        {
            foreach (CardUI card in InGameUI.Instance.Cards)
            {
                if (card == null || card.gameObject == null) continue;
                if (card.thePlantType == PlantType.Nothing || (int)card.thePlantType < 0) continue;

                if (TryGetOverride(card.thePlantType, out var ov, out _))
                {
                    if (!_originalCards.ContainsKey(card))
                    {
                        _originalCards[card] = new OriginalCardStats(card.fullCD, card.theSeedCost);
                    }

                    ApplyOverrideToCard(card, ov);
                }
                else if (_originalCards.TryGetValue(card, out var origCard))
                {
                    RestoreCard(card, origCard);
                    _originalCards.Remove(card);
                }
            }
        }
    }

    private void RestoreCardEntities()
    {
        foreach (var kvp in _originalCards)
        {
            CardUI card = kvp.Key;
            if (card == null || card.gameObject == null) continue;
            RestoreCard(card, kvp.Value);
        }
        _originalCards.Clear();
    }

    private static void ApplyOverrideToCard(CardUI card, PlantOverrideData ov)
    {
        card.fullCD = ov.Cooldown;
        if (card.CD > card.fullCD)
        {
            card.CD = card.fullCD;
        }

        card.theSeedCost = ov.Cost;
        if (card.textBg != null)
        {
            card.textBg.text = card.theSeedCost.ToString();
        }
    }

    private static void RestoreCard(CardUI card, OriginalCardStats orig)
    {
        card.fullCD = orig.FullCD;
        if (card.CD > card.fullCD)
        {
            card.CD = card.fullCD;
        }

        card.theSeedCost = orig.SeedCost;
        if (card.textBg != null)
        {
            card.textBg.text = card.theSeedCost.ToString();
        }
    }

    // Harmony Patches
    [HarmonyPatch(typeof(PlantDataManager), nameof(PlantDataManager.GetPlantData))]
    public static class PlantDataManagerGetPlantDataPatch
    {
        [HarmonyPostfix]
        public static void Postfix(PlantType plantType, ref PlantDataManager.PlantData __result)
        {
            if (instance == null || !instance.Active || __result == null) return;
            if (!instance.TryGetOverride(plantType, out var ov, out bool isStarboundMode)) return;

            var key = (isStarboundMode, plantType);
            if (!instance._cachedPatchedData.TryGetValue(key, out var patched) || patched == null)
            {
                patched = new PlantDataManager.PlantData(__result);
                instance._cachedPatchedData[key] = patched;
            }

            patched.thePlantType = plantType;
            ov.ApplyTo(patched);
            __result = patched;
        }
    }

    [HarmonyPatch(typeof(CardUI), "Start")]
    public static class CardUIStartPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CardUI __instance)
        {
            if (instance == null || !instance.Active || __instance == null) return;
            if (__instance.thePlantType == PlantType.Nothing || (int)__instance.thePlantType < 0) return;
            if (InGameUI.Instance == null || InGameUI.Instance.Cards == null || !InGameUI.Instance.Cards.Contains(__instance)) return;
            if (instance._originalCards.ContainsKey(__instance)) return;
            if (!instance.TryGetOverride(__instance.thePlantType, out var ov, out _)) return;
            if (!TryGetBaselinePlantData(__instance.thePlantType, out var baseData)) return;

            float origFullCD = ov.Cooldown > 0f
                ? __instance.fullCD * (baseData.cd / ov.Cooldown)
                : baseData.cd;
            int origCost = Mathf.Max(0, __instance.theSeedCost - ov.Cost + baseData.cost);

            instance._originalCards[__instance] = new OriginalCardStats(origFullCD, origCost);
        }
    }

    [HarmonyPatch(typeof(PuCard), nameof(PuCard.RefreshCostAndCD))]
    public static class PuCardRefreshCostAndCDPatch
    {
        [HarmonyPostfix]
        public static void Postfix(PuCard __instance)
        {
            if (instance == null || !instance.Active || __instance == null || __instance.zombieCard) return;
            if (instance._puOverrides.TryGetValue(__instance.thePlantType, out var ov))
            {
                __instance.cost = ov.Cost;
                __instance.maxCD = ov.Cooldown;
                if (__instance.CD > ov.Cooldown) __instance.CD = ov.Cooldown;
            }
        }
    }
}