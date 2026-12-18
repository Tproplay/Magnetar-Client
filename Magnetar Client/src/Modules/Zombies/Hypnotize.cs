using System.Collections.Generic;
using UnityEngine;
using Magnetar_Client.UI.Setting;

using static Magnetar_Client.GameData;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class HypnotizeZombies : Module
{
    // Mod Info
    public override string Name { get; set; } = "Hypnotize All Zombies";
    public override string Description { get; set; } = "Hypnotizes the selected zombie(s) while the module is active.";
    public override string SearchHints { get; set; } = "hypnotizeallzombies hypnozombies zombieshypnotize hypnotisezombies" +
        " charmzombies zombiecharm mindcontrolzombies zombiesmindcontrol allyzombies zombiealliance brainwashzombies " +
        "turnzombies hypnotizezombie hypnozombie hipnotizezombies hipnozombies hypnatizezombies hypnotiseallzombies " +
        "hypnotisedzombies hypnoallzombies zombiehypnotizer zombiehypnosis zombiespell zombieconvert convertzombies " +
        "friendlyzombies zombiebrainwash zombiemind hypnotiseallzombie";


    public override ModuleCategory Category { get; set; } = ModuleCategory.Zombie;

    // Mod Data

    public static HypnotizeZombies instance;

    public SelectSetting TriggerMode;
    public EntitySelectSetting ZombiesSelectedSetting;
    public SectionToggleSetting TriggerZones;

    public readonly bool TurnOffAfterUse = true;
    public BoolSetting AutoTurnOff;

    private float _deltaTime;

    public HypnotizeZombies()
    {
        instance = this;

        CreateCategory("General");

        TriggerMode = ZoneHelper.CreateModeSetting("Trigger Mode", "Trigger Zone", _ => UpdateSettingVisibility());
        TriggerMode.Tooltip = "Choose whether zombies are hypnotized globally, inside zones, or both";

        ZombiesSelectedSetting = new EntitySelectSetting("Entities", EntitySelectSetting.Zombie)
        {
            CustomNames = TranslateEnum(typeof(ZombieType)),
            Blacklist = Banned.ZombieTypeBanned,
            Tooltip = "Zombies to hypnotize in global mode",
        };
        ZombiesSelectedSetting.SelectAll(setDefault: true);

        AddSettings(TriggerMode, ZombiesSelectedSetting);
        EndCategory();

        CreateCategory("Trigger Zones");

        TriggerZones = ZoneHelper.CreateZonesSetting(
            "Trigger Zones",
            "TriggerZones",
            "Trigger Zone",
            CreateTriggerZoneTemplate,
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones));
        TriggerZones.Tooltip = "Custom zones that hypnotize matching zombies when they enter";
        AddSettings(TriggerZones);
        EndCategory();

        CreateCategory("Extra");

        AutoTurnOff = new BoolSetting("Auto Turn Off", TurnOffAfterUse)
        {
            Tooltip = "Automatically turns off the module after 0.3s in global mode"
        };
        AddSettings(AutoTurnOff);
        EndCategory();
    }

    private List<Setting> CreateTriggerZoneTemplate(int index)
    {
        var list = ZoneHelper.CreateSectionTemplate(
            EntitySelectSetting.Zombie,
            TranslateEnum(typeof(ZombieType)),
            EntitySelectSetting.PuZombie,
            TranslateEnum(typeof(PuZombieType)),
            () => ZoneHelper.SyncAllSectionVisibility(TriggerZones),
            () => Active,
            includePermanent: false);

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is EntitySelectSetting es && es.Name == ZoneHelper.KeyEntities)
            {
                es.Blacklist = Banned.ZombieTypeBanned;
                break;
            }
        }
        return list;
    }

    public override void UpdateSettingVisibility()
    {
        bool showGlobal = TriggerMode.Value != ZoneHelper.ModeZone;
        bool showZones = TriggerMode.Value != ZoneHelper.ModeGlobal;
        bool showExtra = TriggerMode.Value == ZoneHelper.ModeGlobal;

        ZombiesSelectedSetting.IsVisible = showGlobal;
        SetCategoryVisible("Trigger Zones", showZones);
        TriggerZones.IsVisible = showZones;
        SetCategoryVisible("Extra", showExtra);
        AutoTurnOff.IsVisible = showExtra;
        ZoneHelper.SyncAllSectionVisibility(TriggerZones);
    }

    public override void OnSettingOpened() => UpdateSettingVisibility();

    public override void OnSettingsRestored() => UpdateSettingVisibility();

    public override void OnLanguageChanged()
    {
        var zombieNames = TranslateEnum(typeof(ZombieType));
        ZombiesSelectedSetting.CustomNames = zombieNames;
        ZoneHelper.UpdateSectionLanguage(TriggerZones, zombieNames, TranslateEnum(typeof(PuZombieType)));
    }

    public override void OnEnable()
    {
        _deltaTime = 0f;
    }

    // Mod Logic
    public override void OnUpdateActive()
    {
        int mode = TriggerMode.Value;

        // Handle auto turn off only in Global mode
        if (AutoTurnOff.Value && mode == ZoneHelper.ModeGlobal)
        {
            _deltaTime += Time.deltaTime;
            if (_deltaTime > 0.3f)
            {
                Active = false;
                _deltaTime = 0f;
            }
        }

        if (BoardInstanceIsNull) return;

        bool runGlobal = mode == ZoneHelper.ModeGlobal || mode == ZoneHelper.ModeBoth;
        bool runZones = mode == ZoneHelper.ModeZone || mode == ZoneHelper.ModeBoth;

        var zombies = ZombieList;
        for (int i = zombies.Count - 1; i >= 0; i--)
        {
            var zombie = zombies[i];
            if (zombie == null) continue;

            int typeId = (int)zombie.theZombieType;
            bool hypnotize = (runGlobal && ZombiesSelectedSetting.IsSelected(typeId))
                || (runZones && ZoneHelper.FindMatchingZone(TriggerZones, zombie.transform.position, typeId, false) != null);

            if (hypnotize)
            {
                zombie.SetMindControl(1);
            }
        }
    }
}
