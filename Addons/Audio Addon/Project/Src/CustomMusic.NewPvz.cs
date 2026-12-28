using System;
using System.Collections.Generic;
using HarmonyLib;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using Pu = Il2CppNewPVZ;
#else
using Pu = NewPVZ;
#endif

namespace AudioAddon;

public partial class CustomMusic
{
    public static Pu.MusicType CurrentPuPlayingTrack = Pu.MusicType.MainMenu;
    public readonly Dictionary<Pu.MusicType, SingleSelectSetting> PuTrackSettings = new();

    private static bool _isPuAudioActive;
    private static Pu.MusicType? _pendingPuPlayTrack;
    private static Pu.AudioManager _lastPuAudioManager;
    private static Pu.Board _lastPuBoard;

    private sealed class PuMusicSnapshot
    {
        public AudioClip PreMusic;
        public AudioClip MusicClip;
        public AudioClip MusicClipDrum;
        public float StartTime;
    }

    private static readonly Dictionary<Pu.MusicType, PuMusicSnapshot> _puVanillaSnapshots = new();

    private void BuildPuTrackSettings()
    {
        var puSettings = new List<Setting>();

        foreach (var value in Enum.GetValues(typeof(Pu.MusicType)))
        {
            var track = (Pu.MusicType)value;
            string trackName = track.ToString();
            int defaultIndex = FindDefaultOptionIndex(trackName);

            var setting = new SingleSelectSetting($"PU: {trackName}", _optionsDict, defaultIndex)
            {
                AllowNone = false,
                Tooltip = $"Select the replacement music track for Parallel Universe {trackName}.",
                OnSelectionChanged = (newVal) =>
                {
                    ApplyPuTrackOverride(track, newVal);
                }
            };

            PuTrackSettings[track] = setting;
            puSettings.Add(setting);
        }

        if (puSettings.Count > 0)
        {
            CreateCategory("Parallel Universe");
            AddSettings(puSettings.ToArray());
            EndCategory();
        }
    }

    private void RefreshPuTrackSettingsAfterBundleLoaded()
    {
        foreach (var value in Enum.GetValues(typeof(Pu.MusicType)))
        {
            var track = (Pu.MusicType)value;
            string trackName = track.ToString();

            if (PuTrackSettings.TryGetValue(track, out var setting))
            {
                setting.Options = new Dictionary<int, string>(_optionsDict);

                if (setting.Value == 0)
                {
                    int matchIdx = FindDefaultOptionIndex(trackName, defaultSoundtrackOnly: true);
                    if (matchIdx > 0)
                    {
                        setting.Value = matchIdx;
                    }
                }
            }
        }
    }

    private static Pu.AudioManager GetActivePuAudioManager()
    {
        try
        {
            return Pu.GameAPP.audioManager ?? _lastPuAudioManager;
        }
        catch
        {
            return _lastPuAudioManager;
        }
    }

    private static void SnapshotPuVanillaMusics(Pu.AudioManager audioMgr)
    {
        if (audioMgr == null || audioMgr.musics == null) return;

        foreach (var value in Enum.GetValues(typeof(Pu.MusicType)))
        {
            var track = (Pu.MusicType)value;
            if (_puVanillaSnapshots.ContainsKey(track)) continue;

            if (audioMgr.musics.TryGetValue(track, out var asset) && asset != null)
            {
                _puVanillaSnapshots[track] = new PuMusicSnapshot
                {
                    PreMusic = asset.preMusic,
                    MusicClip = asset.musicClip,
                    MusicClipDrum = asset.musicClip_drum,
                    StartTime = asset.startTime
                };
            }
        }
    }

    private static void RestorePuAssetFromSnapshot(Pu.AudioManager audioMgr, Pu.MusicType track)
    {
        if (audioMgr?.musics == null) return;
        if (_puVanillaSnapshots.TryGetValue(track, out var snap) &&
            audioMgr.musics.TryGetValue(track, out var asset) && asset != null)
        {
            asset.preMusic = snap.PreMusic;
            asset.musicClip = snap.MusicClip;
            asset.musicClip_drum = snap.MusicClipDrum;
            asset.startTime = snap.StartTime;
        }
    }

    private AudioClip TryResolveCompanionDrumClip(string sourceKey)
    {
        if (string.IsNullOrEmpty(sourceKey)) return null;

        string baseName = null;
        if (sourceKey.StartsWith(VanillaPrefix, StringComparison.OrdinalIgnoreCase))
        {
            baseName = sourceKey.Substring(VanillaPrefix.Length);
        }
        else if (AudioClipLoader.MusicBundledTracks.TryGetValue(sourceKey, out var bTrack))
        {
            baseName = bTrack.CleanName;
        }

        if (string.IsNullOrEmpty(baseName) || baseName.EndsWith("_drum", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string drumName = baseName + "_drum";
        if (sourceKey.StartsWith(VanillaPrefix, StringComparison.OrdinalIgnoreCase))
        {
            if (Enum.TryParse<MusicType>(drumName, true, out var drumEnum))
            {
                return GetVanillaMusic(drumEnum);
            }
            return null;
        }

        var drumTrack = AudioClipLoader.MusicBundledTracks.TryGetValue(drumName, out var direct)
            ? direct
            : null;
        if (drumTrack != null)
        {
            return AudioClipLoader.LoadAudioClip(drumName);
        }

        return null;
    }

    private void ApplyCustomClipToPuAsset(Pu.AudioManager audioMgr, Pu.MusicType track, AudioClip clip, string sourceKey)
    {
        if (audioMgr?.musics == null || clip == null) return;
        SnapshotPuVanillaMusics(audioMgr);

        if (audioMgr.musics.TryGetValue(track, out var asset) && asset != null)
        {
            asset.musicClip = clip;
            asset.preMusic = null;
            asset.startTime = 0f;
            asset.musicClip_drum = TryResolveCompanionDrumClip(sourceKey);
        }
    }

    public void ApplyPuTrackOverride(Pu.MusicType track, int optionIndex)
    {
        var audioMgr = GetActivePuAudioManager();
        if (audioMgr == null || audioMgr.musics == null) return;

        SnapshotPuVanillaMusics(audioMgr);

        if (!Active || optionIndex <= 0 || optionIndex - 1 >= _audioFiles.Count)
        {
            RestorePuAssetFromSnapshot(audioMgr, track);
            if (_isPuAudioActive && CurrentPuPlayingTrack == track)
            {
                audioMgr.PlayMusic(track, _lastPuBoard);
            }
            return;
        }

        string sourceKey = _audioFiles[optionIndex - 1];
        if (TryGetClipImmediate(sourceKey, out var cached))
        {
            ApplyCustomClipToPuAsset(audioMgr, track, cached, sourceKey);
            if (_isPuAudioActive && CurrentPuPlayingTrack == track)
            {
                audioMgr.PlayMusic(track, _lastPuBoard);
            }
            return;
        }

        LoadClipAsync(sourceKey, (clip) =>
        {
            if (clip != null && Active)
            {
                ApplyCustomClipToPuAsset(audioMgr, track, clip, sourceKey);
                if (_isPuAudioActive && CurrentPuPlayingTrack == track)
                {
                    audioMgr.PlayMusic(track, _lastPuBoard);
                }
            }
        });
    }

    public void ApplyCurrentPuTrackOverride(Pu.AudioManager audioMgr = null)
    {
        audioMgr ??= GetActivePuAudioManager();
        if (audioMgr == null || audioMgr.musics == null || !Active) return;

        SnapshotPuVanillaMusics(audioMgr);

        var track = CurrentPuPlayingTrack;
        if (!PuTrackSettings.TryGetValue(track, out var setting) || setting.Value <= 0)
        {
            RestorePuAssetFromSnapshot(audioMgr, track);
            if (_isPuAudioActive)
            {
                audioMgr.PlayMusic(track, _lastPuBoard);
            }
            return;
        }

        int idx = setting.Value - 1;
        if (idx >= 0 && idx < _audioFiles.Count)
        {
            string sourceKey = _audioFiles[idx];
            if (TryGetClipImmediate(sourceKey, out var cached))
            {
                ApplyCustomClipToPuAsset(audioMgr, track, cached, sourceKey);
                if (_isPuAudioActive)
                {
                    audioMgr.PlayMusic(track, _lastPuBoard);
                }
            }
            else
            {
                _activeLoadHandle?.Stop();
                _activeLoadHandle = LoadClipAsync(sourceKey, (clip) =>
                {
                    if (clip != null && Active)
                    {
                        ApplyCustomClipToPuAsset(audioMgr, track, clip, sourceKey);
                        if (_isPuAudioActive && CurrentPuPlayingTrack == track)
                        {
                            audioMgr.PlayMusic(track, _lastPuBoard);
                        }
                    }
                });
            }
        }
    }

    public void RestorePuVanillaMusics(Pu.AudioManager audioMgr = null)
    {
        audioMgr ??= GetActivePuAudioManager();
        if (audioMgr == null || audioMgr.musics == null) return;

        foreach (var value in Enum.GetValues(typeof(Pu.MusicType)))
        {
            RestorePuAssetFromSnapshot(audioMgr, (Pu.MusicType)value);
        }

        if (_isPuAudioActive)
        {
            audioMgr.PlayMusic(CurrentPuPlayingTrack, _lastPuBoard);
        }
    }

    [HarmonyPatch(typeof(Pu.AudioManager))]
    public static class PuAudioManagerPatch
    {
        [HarmonyPatch(nameof(Pu.AudioManager.LoadMusics))]
        [HarmonyPostfix]
        public static void LoadMusicsPostfix(Pu.AudioManager __instance)
        {
            try
            {
                _lastPuAudioManager = __instance;
                SnapshotPuVanillaMusics(__instance);
            }
            catch (Exception ex)
            {
                MagnetarApi.LogError($"[Audio Addon] Failed in PuAudioManager.LoadMusicsPostfix: {ex.Message}");
            }
        }

        [HarmonyPatch(nameof(Pu.AudioManager.PlayMusic), new Type[] { typeof(Pu.MusicType), typeof(Pu.Board) })]
        [HarmonyPrefix]
        public static bool PlayMusicPrefix(Pu.AudioManager __instance, Pu.MusicType musicType, Pu.Board board)
        {
            try
            {
                _lastPuAudioManager = __instance;
                _lastPuBoard = board;
                _isPuAudioActive = true;
                CurrentPuPlayingTrack = musicType;

                if (Instance == null) return true;

                SnapshotPuVanillaMusics(__instance);

                if (!Instance.Active)
                {
                    RestorePuAssetFromSnapshot(__instance, musicType);
                    return true;
                }

                if (_isInitializingBundles && _hasLocalBundles)
                {
                    _pendingPuPlayTrack = musicType;
                    __instance.StopMusic();
                    return false;
                }

                if (Instance.PuTrackSettings.TryGetValue(musicType, out var setting))
                {
                    if (setting.Value == 0)
                    {
                        RestorePuAssetFromSnapshot(__instance, musicType);
                        return true;
                    }

                    int fileIdx = setting.Value - 1;
                    if (fileIdx >= 0 && fileIdx < Instance._audioFiles.Count)
                    {
                        string sourceKey = Instance._audioFiles[fileIdx];
                        if (TryGetClipImmediate(sourceKey, out var cached))
                        {
                            Instance.ApplyCustomClipToPuAsset(__instance, musicType, cached, sourceKey);
                            return true;
                        }
                        else
                        {
                            _pendingPuPlayTrack = musicType;
                            __instance.StopMusic();

                            LoadClipAsync(sourceKey, (clip) =>
                            {
                                if (clip != null && Instance != null && Instance.Active)
                                {
                                    Instance.ApplyCustomClipToPuAsset(__instance, musicType, clip, sourceKey);
                                    if (_isPuAudioActive && CurrentPuPlayingTrack == musicType)
                                    {
                                        __instance.PlayMusic(musicType, _lastPuBoard);
                                    }
                                }
                            });
                            return false;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MagnetarApi.LogError($"[Audio Addon] Failed in PuAudioManager.PlayMusicPrefix: {ex.Message}");
            }

            return true;
        }
    }
}
