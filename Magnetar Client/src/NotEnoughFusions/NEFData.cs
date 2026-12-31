using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Magnetar_Client.NEF.Data.NEFRecipes;
using Magnetar_Client.UI;
using static Magnetar_Client.Utils.Translator;
using Magnetar_Client.Core;


#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.NEF;

public static class NEFData
{
    // API CONFIGURATION
    public static HashSet<int> BannedPlants = new();
    public static HashSet<int> SearchHiddenPlants = new();
    public static Dictionary<int, string> CustomNames = new();
    public static Dictionary<int, string> ZombieNames = new();
    public static List<CustomRecipe> AddedRecipes = new();

    public static int NextCustomPlantId = 30000;

    // Internal Data State
    public static bool hasSyncedCustomizeLib;

    public static List<RecipeEntity> searchResults = new();
    public static List<RecipeNode> currentPyramidRoots = new();
    public static RecipeEntity usageViewTarget;
    public static List<CustomRecipe> currentUsages = new();

    public static HashSet<int> LegacyLoadEntities = new();

    public static float lastCalculatedScale = 1.0f;

    public class RecipeNode
    {
        public RecipeEntity Entity;
        public RecipeNode ParentA;
        public RecipeNode ParentB;
        public RecipeNode ParentC;
        public float RenderX;
        public float RenderY;

        public bool IsTriple => ParentC != null;
        public bool IsSingle => ParentA != null && ParentB == null;

        public string EdgeMessage = "";
        public Color EdgeMessageColor = Color.white;
    }

    public static void Init()
    {
        LegacyLoadEntities.UnionWith(new HashSet<int>
        {
            (int)PlantType.HelmetPlant, (int)PlantType.DoomSeed,
            (int)PlantType.IceNut
        });

        // Cache native names
        foreach (PlantType pt in Enum.GetValues(typeof(PlantType)))
        {
            if (!CustomNames.ContainsKey((int)pt)) CustomNames[(int)pt] = pt.ToString();
        }
        foreach (var Entry in TranslateEnum(typeof(PlantType)))
        {
            CustomNames[Entry.Key] = Entry.Value;
        }

        foreach (ZombieType zt in Enum.GetValues(typeof(ZombieType)))
        {
            if (!ZombieNames.ContainsKey((int)zt)) ZombieNames[(int)zt] = zt.ToString();
        }
        foreach (var entry in TranslateEnum(typeof(ZombieType)))
        {
            ZombieNames[entry.Key] = entry.Value;
        }
        
    }

    public static void SyncCustomizeLib()
    {
        try
        {
            Api.CustomEntities.CustomEntityRegistry.SyncAll();

            foreach (var entry in Api.CustomEntities.CustomEntityRegistry.GetEntries(UI.Setting.EntityType.Plant))
            {
                if (CustomNames.ContainsKey(entry.Id)) continue;

                string translated = Translate(entry.Name);
                CustomNames[entry.Id] = string.Equals(translated, entry.Name, StringComparison.Ordinal)
                    ? entry.Name
                    : translated;
            }

            foreach (var fusion in Api.CustomEntities.CustomEntityRegistry.CustomFusions)
            {
                if (!CustomNames.ContainsKey(fusion.ResultId)) CustomNames[fusion.ResultId] = $"Unknown Target #{fusion.ResultId}";
                if (!CustomNames.ContainsKey(fusion.IngredientA)) CustomNames[fusion.IngredientA] = $"Unknown Ingredient #{fusion.IngredientA}";
                if (!CustomNames.ContainsKey(fusion.IngredientB)) CustomNames[fusion.IngredientB] = $"Unknown Ingredient #{fusion.IngredientB}";

                AddedRecipes.Add(new CustomRecipe
                {
                    Result = RecipeEntity.Custom(fusion.ResultId),
                    ParentA = RecipeEntity.Custom(fusion.IngredientA),
                    ParentB = RecipeEntity.Custom(fusion.IngredientB)
                });
            }

            Magnetar_Client.Utils.Magnetar_Logger.DebugLogger.Msg($"[NEF] Scrape Complete! Synced {CustomNames.Count(k => k.Key >= 3000)} entities and {AddedRecipes.Count} recipes.");
        }
        catch (Exception ex)
        {
            Magnetar_Client.Utils.Magnetar_Logger.DebugLogger.Error($"[NEF] Failed to sync custom entity registries: {ex.Message}");
        }
    }

    private static readonly Dictionary<Type, Dictionary<int, string>> _nefEnumCache = new();

    public static void OnLanguageChanged()
    {
        _nefEnumCache.Clear();

        CustomNames ??= new Dictionary<int, string>();

        // 1. Translate PlantType enums scoped to the NEF domain
        foreach (var entry in TranslateEnum(typeof(PlantType)))
        {
            CustomNames[entry.Key] = entry.Value;
        }

        // 2. Translate ZombieType enums scoped to the NEF domain (if used in recipes/usages)
        foreach (var entry in TranslateEnum(typeof(ZombieType)))
        {
            ZombieNames[entry.Key] = entry.Value;
        }

        // 3. Refresh active tree layouts and search results with new localized strings
        if (currentPyramidRoots != null && currentPyramidRoots.Count > 0)
        {
            RelayoutCurrentTrees();
        }

        PerformSearch();
    }

    public static RecipeEntity RegisterCustomEntity(string displayName, string texturePath, bool legacyLoad = false)
    {
        int id = NextCustomPlantId++;
        CustomNames[id] = displayName;
        ResourceManager.PlantTextureOverrides[id] = texturePath;

        if (legacyLoad)
        {
            LegacyLoadEntities.Add(id);
        }

        return RecipeEntity.Custom(id);
    }

    public static string GetEntityName(RecipeEntity ent)
    {
        if (ent.IsZombie)
        {
            if (ZombieNames.TryGetValue(ent.Id, out string zombieName)) return zombieName;
            return ((ZombieType)ent.Id).ToString();
        }

        if (CustomNames.TryGetValue(ent.Id, out string customName)) return customName;
        return ((PlantType)ent.Id).ToString();
    }

    public static void PerformSearch()
    {
        if (!hasSyncedCustomizeLib)
        {
            SyncCustomizeLib();
            hasSyncedCustomizeLib = true;
        }

        searchResults.Clear();
        if (!PlantMixTreeManager.IsInitialized) return;

        string query = NEFGUI.searchQuery.ToLower();
        HashSet<int> seenIds = new();

        foreach (PlantType pt in Enum.GetValues(typeof(PlantType)))
        {
            int id = (int)pt;
            if (BannedPlants.Contains(id) || SearchHiddenPlants.Contains(id)) continue;

            if (!seenIds.Add(id)) continue;

            RecipeEntity ent = RecipeEntity.Plant(pt);
            if (string.IsNullOrEmpty(query) || GetEntityName(ent).ToLower().Contains(query))
            {
                searchResults.Add(ent);
            }
        }

        foreach (var kvp in CustomNames)
        {
            if (seenIds.Contains(kvp.Key)) continue;

            if (!Enum.IsDefined(typeof(PlantType), kvp.Key) || kvp.Key >= 3000)
            {
                if (BannedPlants.Contains(kvp.Key) || SearchHiddenPlants.Contains(kvp.Key)) continue;

                seenIds.Add(kvp.Key);

                RecipeEntity customEnt = RecipeEntity.Custom(kvp.Key);
                if (string.IsNullOrEmpty(query) || kvp.Value.ToLower().Contains(query))
                {
                    searchResults.Add(customEnt);
                }
            }
        }
    }

    public static List<CustomRecipe> GetRecipesForPlant(RecipeEntity target)
    {
        List<CustomRecipe> recipes = new();
        HashSet<string> seenKeys = new();

        if (!target.IsZombie && PlantMixTreeManager.ChildToParents != null)
        {
            PlantType nativeTarget = (PlantType)target.Id;
            if (PlantMixTreeManager.ChildToParents.ContainsKey(nativeTarget))
            {
                foreach (var recipe in PlantMixTreeManager.ChildToParents[nativeTarget])
                {
                    if (BannedPlants.Contains((int)recipe.ParentA) || BannedPlants.Contains((int)recipe.ParentB)) continue;

                    string a = recipe.ParentA.ToString();
                    string b = recipe.ParentB.ToString();
                    string key = string.Compare(a, b) < 0 ? $"{a}_{b}" : $"{b}_{a}";

                    if (!seenKeys.Contains(key))
                    {
                        seenKeys.Add(key);
                        recipes.Add(new CustomRecipe
                        {
                            Result = target,
                            ParentA = RecipeEntity.Plant(recipe.ParentA),
                            ParentB = RecipeEntity.Plant(recipe.ParentB)
                        });
                    }
                }
            }
        }

        foreach (var custom in AddedRecipes)
        {
            if (custom.Result.Equals(target))
            {
                if (BannedPlants.Contains(custom.ParentA.Id) ||
                    (!custom.ParentB.IsNothing && BannedPlants.Contains(custom.ParentB.Id)) ||
                    (custom.IsTriple && BannedPlants.Contains(custom.ParentC.Id))) continue;

                string aString = $"{custom.ParentA.Id}_{(custom.ParentA.IsZombie ? "Z" : "P")}";
                string bString = $"{custom.ParentB.Id}_{(custom.ParentB.IsZombie ? "Z" : "P")}";
                string cString = custom.IsTriple ? $"{custom.ParentC.Id}_{(custom.ParentC.IsZombie ? "Z" : "P")}" : "NONE";

                string sortedParents = string.Compare(aString, bString) < 0
                    ? $"{aString}_{bString}"
                    : $"{bString}_{aString}";

                string key = $"{sortedParents}_{cString}";

                if (!seenKeys.Contains(key))
                {
                    seenKeys.Add(key);
                    recipes.Add(custom);
                }
            }
        }
        return recipes;
    }

    public static void RelayoutCurrentTrees()
    {
        if (currentPyramidRoots == null || currentPyramidRoots.Count == 0) return;

        // Spacing scales dynamically with GUI Scale to prevent overlap
        float spacingX = GUIManager.S(160f);
        float spacingY = GUIManager.S(160f);
        float treeGap = GUIManager.S(220f);

        float currentStartX = 0f;
        foreach (var root in currentPyramidRoots)
        {
            currentStartX = CalculateTreeLayout(root, currentStartX, 0f, spacingX, spacingY) + treeGap;
        }
        lastCalculatedScale = GUIManager.ScaleSetting.Value;
    }

    public static void GeneratePyramid(RecipeEntity target)
    {
        currentPyramidRoots.Clear();
        var recipes = GetRecipesForPlant(target);

        if (recipes.Count > 0)
        {
            foreach (var recipe in recipes)
            {
                RecipeNode root = new() { Entity = target };
                HashSet<RecipeEntity> tracker = new() { target };

                root.ParentA = BuildRecipeTree(recipe.ParentA, new HashSet<RecipeEntity>(tracker), target);

                if (!recipe.IsSingle)
                {
                    root.ParentB = BuildRecipeTree(recipe.ParentB, new HashSet<RecipeEntity>(tracker), target);
                }
                if (recipe.IsTriple)
                {
                    root.ParentC = BuildRecipeTree(recipe.ParentC, new HashSet<RecipeEntity>(tracker), target);
                }

                root.EdgeMessage = recipe.EdgeMessage;
                root.EdgeMessageColor = recipe.EdgeMessageColor;

                currentPyramidRoots.Add(root);
            }
        }
        else
        {
            currentPyramidRoots.Add(new RecipeNode { Entity = target });
        }

        RelayoutCurrentTrees();

        NEFGUI.pyramidPan = Vector2.zero;
        NEFGUI.pyramidZoom = 1.0f;
    }

    private static RecipeNode BuildRecipeTree(RecipeEntity target, HashSet<RecipeEntity> visitedAncestors, RecipeEntity rootPlant)
    {
        RecipeNode node = new() { Entity = target };
        if (visitedAncestors.Contains(target)) return node;
        visitedAncestors.Add(target);

        var recipes = GetRecipesForPlant(target);
        if (recipes.Count > 0)
        {
            var recipe = recipes[0];
            bool hasLoop = visitedAncestors.Contains(recipe.ParentA) ||
                           (!recipe.IsSingle && visitedAncestors.Contains(recipe.ParentB)) ||
                           (recipe.IsTriple && visitedAncestors.Contains(recipe.ParentC)) ||
                           recipe.ParentA.Equals(rootPlant) ||
                           (!recipe.IsSingle && recipe.ParentB.Equals(rootPlant)) ||
                           (recipe.IsTriple && recipe.ParentC.Equals(rootPlant));

            if (!hasLoop && (!recipe.ParentA.Equals(target) && (recipe.IsSingle || !recipe.ParentB.Equals(target))))
            {
                node.ParentA = BuildRecipeTree(recipe.ParentA, new HashSet<RecipeEntity>(visitedAncestors), rootPlant);

                if (!recipe.IsSingle)
                {
                    node.ParentB = BuildRecipeTree(recipe.ParentB, new HashSet<RecipeEntity>(visitedAncestors), rootPlant);
                }
                if (recipe.IsTriple)
                {
                    node.ParentC = BuildRecipeTree(recipe.ParentC, new HashSet<RecipeEntity>(visitedAncestors), rootPlant);
                }

                node.EdgeMessage = recipe.EdgeMessage;
                node.EdgeMessageColor = recipe.EdgeMessageColor;
            }
        }
        return node;
    }

    private static float CalculateTreeLayout(RecipeNode node, float startX, float currentY, float xSpacing, float ySpacing)
    {
        if (node == null) return startX;
        node.RenderY = currentY;

        if (node.ParentA == null && node.ParentB == null && node.ParentC == null)
        {
            node.RenderX = startX;
            return startX + xSpacing;
        }

        if (node.IsSingle)
        {
            float nextX = CalculateTreeLayout(node.ParentA, startX, currentY + ySpacing, xSpacing, ySpacing);
            node.RenderX = node.ParentA.RenderX;
            return nextX;
        }

        if (node.IsTriple)
        {
            float nextX = CalculateTreeLayout(node.ParentA, startX, currentY + ySpacing, xSpacing, ySpacing);
            float midX = CalculateTreeLayout(node.ParentB, nextX, currentY + ySpacing, xSpacing, ySpacing);
            float finalX = CalculateTreeLayout(node.ParentC, midX, currentY + ySpacing, xSpacing, ySpacing);

            if (node.ParentB != null)
                node.RenderX = node.ParentB.RenderX;
            else
                node.RenderX = (node.ParentA.RenderX + node.ParentC.RenderX) / 2f;

            return finalX;
        }
        else
        {
            float nextX = CalculateTreeLayout(node.ParentA, startX, currentY + ySpacing, xSpacing, ySpacing);
            float finalX = CalculateTreeLayout(node.ParentB, nextX, currentY + ySpacing, xSpacing, ySpacing);

            node.RenderX = (node.ParentA.RenderX + node.ParentB.RenderX) / 2f;
            return finalX;
        }
    }

    public static void GenerateUsagesView(RecipeEntity target)
    {
        usageViewTarget = target;
        currentUsages.Clear();
        NEFGUI.usageScrollY = 0f;
        NEFGUI.showUsagesView = true;

        HashSet<RecipeEntity> uniqueResults = new();

        if (!target.IsZombie && target.Id < 3000 && PlantMixTreeManager.ChildToParents != null)
        {
            PlantType ptTarget = (PlantType)target.Id;
            foreach (var kvp in PlantMixTreeManager.ChildToParents)
            {
                foreach (var recipe in kvp.Value)
                {
                    if (recipe.ParentA == ptTarget || recipe.ParentB == ptTarget)
                    {
                        RecipeEntity resultEnt = RecipeEntity.Plant(kvp.Key);
                        if (uniqueResults.Add(resultEnt))
                        {
                            currentUsages.Add(new CustomRecipe
                            {
                                Result = resultEnt,
                                ParentA = RecipeEntity.Plant(recipe.ParentA),
                                ParentB = RecipeEntity.Plant(recipe.ParentB)
                            });
                        }
                    }
                }
            }
        }

        foreach (var custom in AddedRecipes)
        {
            if (custom.ParentA.Equals(target) || custom.ParentB.Equals(target) || (custom.IsTriple && custom.ParentC.Equals(target)))
            {
                if (uniqueResults.Add(custom.Result))
                {
                    currentUsages.Add(custom);
                }
            }
        }
    }
}