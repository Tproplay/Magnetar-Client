using HarmonyLib;
using Magnetar_Client.UI.Setting;

using static Magnetar_Client.GameData;
using static Magnetar_Client.Utils.Maths;
using System;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Il2CppTMPro;
#elif BEPINEX || RELEASE_BEPINEX
using TMPro;
#endif

namespace Magnetar_Client.Modules;

public class BetterHealthDisplay : Module
{
    // Mod Info

    public override string Name { get; set; } = "Better Health Display";
    public override string Description { get; set; } = "Converts long health texts to a much more clear shorter form.";
    public override string SearchHints { get; set; } = "healthdisplay healthtext healthshow hpdisplay hptext betterhealth clearhealth" +
        " shorthealth healthform shorthp clearhp healthconverter texthp hpconverter shorttext healthui hpui hpvisual healthvisual " +
        "betterhp displayhealth healthshortener hp-display health-display texthp health-txt hptxt healthtxt";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Visual;

    public override bool Active { get; set; } = true; // On by default
    public override bool DefaultActive { get; } = true;

    // Mod Data
    public static BetterHealthDisplay instance;

    public BoolSetting ShowMaxHealth;
    public BoolSetting AutoEnable_ShowHp_Plant;
    public BoolSetting AutoEnable_ShowHp_Zombie;
    public EntitySelectSetting SelectedPlants;
    public EntitySelectSetting SelectedPuPlants;
    public EntitySelectSetting SelectedZombies;
    public EntitySelectSetting SelectedPuZombies;
    public BoolSetting SumHpSetting;

    public BoolSetting ShowControlledPlant;
    
    public BetterHealthDisplay()
    {
        instance = this;
        AllowInMode(Api.ModuleFilterRegistry.VanillaRuleId, Api.ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        SumHpSetting = new BoolSetting("Combine HP and Shield", true)
        {
            Tooltip = "Combines base health, armor, and shield into a single number instead of showing them separately",
            OnValueChanged = UpdateTexts
        };
        

        AddSettings(SumHpSetting);

        EndCategory();

        CreateCategory("Plants");

        ShowMaxHealth = new BoolSetting("Show Max Health", false)
        {
            Tooltip = "Displays maximum health alongside current health",
            OnValueChanged = UpdateTexts
        };

        SelectedPlants = new EntitySelectSetting("Whitelist Plants", EntitySelectSetting.Plant)
        {
            Tooltip = "Selects which plants display health text",
            CustomNames = TranslateEnum(typeof(PlantType)),
            Blacklist = Banned.PlantTypeBanned,
        };
        SelectedPlants.SelectAll(setDefault: true);

        SelectedPuPlants = new EntitySelectSetting("Whitelist PU Plants", EntitySelectSetting.PuPlant)
        {
            Tooltip = "Selects which Parallel Universe plants display health text",
            CustomNames = TranslateEnum(typeof(PuPlantType)),
        };
        SelectedPuPlants.SelectAll(setDefault: true);

        AddSettings(SelectedPlants, SelectedPuPlants, ShowMaxHealth);

        EndCategory();

        CreateCategory("Zombies");

        SelectedZombies = new EntitySelectSetting("Whitelist Zombies", EntitySelectSetting.Zombie)
        {
            Tooltip = "Selects which zombies display health text",
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
        };
        SelectedZombies.SelectAll(setDefault: true);

        SelectedPuZombies = new EntitySelectSetting("Whitelist PU Zombies", EntitySelectSetting.PuZombie)
        {
            Tooltip = "Selects which Parallel Universe zombies display health text",
            CustomNames = TranslateEnum(typeof(PuZombieType)),
        };
        SelectedPuZombies.SelectAll(setDefault: true);

        AddSettings(SelectedZombies, SelectedPuZombies);

        EndCategory();

        CreateCategory("Extra");

        AutoEnable_ShowHp_Plant = new BoolSetting("Auto Enable Plant Hp", false)
        {
            Tooltip = "Automatically enables plant health display when entering a board"
        };
        AutoEnable_ShowHp_Zombie = new BoolSetting("Auto Enable Zombie Hp", false)
        {
            Tooltip = "Automatically enables zombie health display when entering a board"
        };

        ShowControlledPlant = new BoolSetting("Show Star icon on Controlled Plant", true)
        {
            Tooltip = "Displays a yellow star icon above the currently controlled plant",
            OnValueChanged = UpdateTexts
        };
        AddSettings(AutoEnable_ShowHp_Plant, AutoEnable_ShowHp_Zombie, ShowControlledPlant);
        EndCategory();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        SelectedPlants.IsVisible = !inPu;
        SelectedPuPlants.IsVisible = inPu;
        SelectedZombies.IsVisible = !inPu;
        SelectedPuZombies.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        SelectedPlants.CustomNames = TranslateEnum(typeof(PlantType));
        SelectedPuPlants.CustomNames = TranslateEnum(typeof(PuPlantType));
        SelectedZombies.CustomNames = TranslateEnum(typeof(ZombieType));
        SelectedPuZombies.CustomNames = TranslateEnum(typeof(PuZombieType));
    }

    // Mod Logic

    static void UpdateTexts()
    {
        foreach (Plant plant in PlantList)
        {
            plant.UpdateText();
        }

        foreach (Zombie zombie in ZombieList)
        {
            zombie.UpdateHealthText();
        }

        if (!PuBoardInstanceIsNull && PuBoardInstance?.HealthDisplay?.targets != null)
        {
            foreach (var kv in PuBoardInstance.HealthDisplay.targets)
            {
                if (kv.Value == null) continue;
                kv.Value.shownHealth = -1;
                if (kv.Value.PlantView != null)
                {
                    kv.Value.PlantView.shownHealth = -1;
                }
                kv.Value.UpdateHealthText();
            }
        }
    }

    static void UpdateTexts<T>(T input)
    {
        UpdateTexts(); 
    }

    // Ensure the effect is seen immediately

    public override void OnEnable() { UpdateTexts(); }
    public override void OnDisable() { UpdateTexts(); }


    // Patches

    [HarmonyPatch(typeof(Plant))]
    public static class PlantTextPatch
    {
        [HarmonyPatch(nameof(Plant.UpdateText))]
        [HarmonyPostfix]
        public static void UpdateTextPostfix(Plant __instance)
        {
            if (instance == null || !instance.Active) return;
            if (__instance.healthSlider == null) return;

            var textComponents = __instance.healthSlider.GetComponentsInChildren<TMP_Text>(true);

            string rawHpString = __instance.thePlantHealth.ToString();

            if (!instance.SelectedPlants.IsSelected((int)__instance.thePlantType))
            {
                foreach (var textComp in textComponents)
                {
                    textComp.text = String.Empty;
                }
                return;
            }

            foreach (var textComp in textComponents)
            {
                string rawText = textComp.text ?? string.Empty;
                string cleanText = System.Text.RegularExpressions.Regex.Replace(rawText, "<.*?>", string.Empty);

                if (cleanText == rawHpString || cleanText.Contains("/") || cleanText.Contains("+"))
                {
                    string leftSide = cleanText.Split('/')[0].Trim();

                    string[] plusParts = leftSide.Split('+');
                    string formattedCurrent;

                    if (instance.SumHpSetting.Value && plusParts.Length > 1)
                    {
                        int sum = 0;
                        foreach (var part in plusParts)
                        {
                            if (int.TryParse(part.Trim(), out int val))
                            {
                                sum += val;
                            }
                        }
                        formattedCurrent = FormatInternational(sum);
                    }
                    else
                    {
                        var formattedList = new System.Collections.Generic.List<string>();
                        foreach (var part in plusParts)
                        {
                            if (int.TryParse(part.Trim(), out int val))
                            {
                                formattedList.Add(FormatInternational(val));
                            }
                            else
                            {
                                formattedList.Add(part.Trim());
                            }
                        }
                        formattedCurrent = string.Join("+", formattedList);
                    }

                    string finalText = formattedCurrent;

                    if (instance.ShowMaxHealth.Value)
                    {
                        string formattedMax = FormatInternational(__instance.thePlantMaxHealth);
                        finalText = $"{formattedCurrent} / {formattedMax}";
                    }

                    if (instance.ShowControlledPlant.Value && BoardInstance.controledPlant == __instance)
                    {
                        finalText = $"<size=200%><color=yellow>★</color>\n{finalText}</size>";
                    }
                    
                    textComp.text = finalText;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Zombie))]
    public static class ZombieTextPatch
    {
        [HarmonyPatch(nameof(Zombie.UpdateHealthText))]
        [HarmonyPostfix]
        public static void UpdateHealthTextPostfix(Zombie __instance)
        {
            if (instance == null || !instance.Active) return;

            if (__instance.healthText == null) return;

            if (!instance.SelectedZombies.IsSelected((int)__instance.theZombieType))
            {
                __instance.healthText.text = string.Empty;
                return;
            }

            // Grab the total health (Base Health + Armor 1 + Armor 2)
            // And Display only them
            long currentHp = __instance.CurrentAllHealth;
            long maxHp = __instance.TotalAllHealth;

            string formattedCurrent = FormatInternational(currentHp);
            string finalText = formattedCurrent;

            if (instance.ShowMaxHealth.Value)
            {
                string formattedMax = FormatInternational(maxHp);
                finalText = $"{formattedCurrent} / {formattedMax}";
            }
            
            __instance.healthText.text = finalText;
        }
    }


    [HarmonyPatch(typeof(Board))]
    public class BoardPatch
    {
        [HarmonyPatch(nameof(Board.Awake))]
        [HarmonyPostfix]
        static void AwakePostFix(Board __instance)
        {
            if (instance == null || !instance.Active) return;
            if (instance.AutoEnable_ShowHp_Plant.Value) __instance.showPlantHealth = 1;
            if (instance.AutoEnable_ShowHp_Zombie.Value) __instance.showZombieHealth = true;
        }
    }

    [HarmonyPatch(typeof(PuBoard))]
    public class PuBoardPatch
    {
        [HarmonyPatch("Awake")]
        [HarmonyPostfix]
        static void AwakePostfix(PuBoard __instance)
        {
            if (instance == null || !instance.Active) return;
            if (instance.AutoEnable_ShowHp_Plant.Value) __instance.showPlantHealth = 1;
            if (instance.AutoEnable_ShowHp_Zombie.Value) __instance.showZombieHealth = true;
        }
    }

    [HarmonyPatch(typeof(Pu.BoardHealthDisplay.Target))]
    public static class PuHealthTargetPatch
    {
        [HarmonyPatch(nameof(Pu.BoardHealthDisplay.Target.UpdateHealthText))]
        [HarmonyPostfix]
        public static void UpdateHealthTextPostfix(Pu.BoardHealthDisplay.Target __instance)
        {
            if (instance == null || !instance.Active || __instance == null || __instance.Health == null) return;

            int baseHp = UnityEngine.Mathf.CeilToInt(__instance.Health.Health);
            int baseMax = UnityEngine.Mathf.CeilToInt(__instance.Health.MaxHealth);
            int armorHp = __instance.armor != null ? UnityEngine.Mathf.CeilToInt(__instance.armor.Health) : 0;
            int armorMax = __instance.armor != null ? UnityEngine.Mathf.CeilToInt(__instance.armor.maxHealth) : 0;
            int shieldHp = __instance.shield != null ? UnityEngine.Mathf.CeilToInt(__instance.shield.Health) : 0;
            int shieldMax = __instance.shield != null ? UnityEngine.Mathf.CeilToInt(__instance.shield.maxHealth) : 0;

            if (__instance.plant != null)
            {
                if (__instance.PlantView == null) return;

                if (!instance.SelectedPuPlants.IsSelected((int)__instance.plant.thePlantType))
                {
                    if (__instance.PlantView.fillText != null) __instance.PlantView.fillText.text = string.Empty;
                    if (__instance.PlantView.healthText != null) __instance.PlantView.healthText.text = string.Empty;
                    return;
                }

                int extraHp = armorHp + shieldHp;
                string formattedCurrent = (instance.SumHpSetting.Value || extraHp <= 0)
                    ? FormatInternational((long)baseHp + extraHp)
                    : $"{FormatInternational(baseHp)}+{FormatInternational(extraHp)}";

                string finalText = formattedCurrent;
                if (instance.ShowMaxHealth.Value)
                {
                    string formattedMax = FormatInternational((long)baseMax + armorMax + shieldMax);
                    finalText = $"{formattedCurrent} / {formattedMax}";
                }

                if (__instance.PlantView.fillText != null) __instance.PlantView.fillText.text = finalText;
                if (__instance.PlantView.healthText != null) __instance.PlantView.healthText.text = finalText;
            }
            else if (__instance.ZombieText != null)
            {
                var zombie = __instance.Entity?.TryCast<PuZombie>();
                if (zombie != null && !instance.SelectedPuZombies.IsSelected((int)zombie.theZombieType))
                {
                    __instance.ZombieText.text = string.Empty;
                    return;
                }

                long currentHp = (long)baseHp + armorHp + shieldHp;
                long maxHp = (long)baseMax + armorMax + shieldMax;

                string formattedCurrent = FormatInternational(currentHp);
                string finalText = instance.ShowMaxHealth.Value
                    ? $"{formattedCurrent} / {FormatInternational(maxHp)}"
                    : formattedCurrent;

                __instance.ZombieText.text = finalText;
            }
        }
    }
}
