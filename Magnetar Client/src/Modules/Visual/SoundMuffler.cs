using HarmonyLib;
using Magnetar_Client.UI.Setting;
using System;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuAudioManager = Il2CppNewPVZ.AudioManager;
using PuSoundType = Il2CppNewPVZ.SoundType;
#elif BEPINEX || RELEASE_BEPINEX
using PuAudioManager = NewPVZ.AudioManager;
using PuSoundType = NewPVZ.SoundType;
#endif

namespace Magnetar_Client.Modules;

public class SoundMuffler : Module
{
    // Mod Info
    public override string Name { get; set; } = "Sound Muffler";
    public override string Description { get; set; } = "Disable certain sounds from being played.";
    public override string SearchHints { get; set; } = "soundmuffler audiofilter soundmuffle muteaudio " +
        "soundblocker audiosettings volumecontrol soundmute noisecontrol disablesounds soundcleaner audioblock " +
        "soundfix muteeffects audiomute soundmanager customaudio soundfilter audiodampener soundkiller";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Visual;
    public override bool EnableInVanillaMode { get; set; } = true;

    // Mod Data

    public static SoundMuffler instance;

    public MultiSelectSetting blacklistedTypes;
    public MultiSelectSetting puBlacklistedTypes;

    public SoundMuffler()
    {
        instance = this;

        CreateCategory("General");

        blacklistedTypes = new MultiSelectSetting("Blacklisted", typeof(SoundType))
        {
            CustomNames = TranslateEnum(typeof(SoundType))
        };
        puBlacklistedTypes = new MultiSelectSetting("PU Blacklisted", typeof(PuSoundType))
        {
            CustomNames = TranslateEnum(typeof(PuSoundType))
        };
        AddSettings(blacklistedTypes, puBlacklistedTypes);

        EndCategory();
    }

    public override void OnLanguageChanged()
    {
        blacklistedTypes.CustomNames = TranslateEnum(typeof(SoundType));
        puBlacklistedTypes.CustomNames = TranslateEnum(typeof(PuSoundType));
    }

    // Mod Logic

    [HarmonyPatch(typeof(GameAPP))]
    public static class GameAppPatch
    {
        [HarmonyPatch(nameof(GameAPP.PlaySound), new Type[] { typeof(int), typeof(float), typeof(float) })]
        [HarmonyPrefix]
        public static bool PlaySoundIntPatch(int theSoundID, float theVolume, float pitch)
        {
            if (instance == null || !instance.Active ||
                !instance.blacklistedTypes.IsSelected(theSoundID)) return true;

            return false;

            
        }
    }

    [HarmonyPatch(typeof(PuAudioManager))]
    public static class PuAudioManagerPatch
    {
        [HarmonyPatch(nameof(PuAudioManager.PlaySound))]
        [HarmonyPrefix]
        public static bool PlaySoundPrefix(PuSoundType soundType)
        {
            if (instance == null || !instance.Active ||
                !instance.puBlacklistedTypes.IsSelected((int)soundType)) return true;

            return false;
        }
    }
    
}