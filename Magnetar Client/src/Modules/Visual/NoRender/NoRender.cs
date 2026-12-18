using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using Magnetar_Client.Utils;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public partial class NoRender : Module
{
    // Mod Info
    public override string Name { get; set; } = "No Render";
    public override string Description { get; set; } = "Now you can see your lawn.";
    public override string SearchHints { get; set; } = "norender blank lawn invisible invisibleplants novisual" +
        " clear lawn invisiblezombies hiderender hidedisplay nographics seelawn hidden lawnclear hidetexture " +
        "graphicsoff renderdisable norendering invisibletextures clearfield plantshide zombieshide blankfield " +
        "hidelawn seebackground hiderenderer seeground norend hidedraw no particles remove particles particletypes remove" +
        "particles disable particles clear particles";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Visual;

    // Mod Data
    public static NoRender instance;

    public MultiSelectSetting ParticlesSetting;
    public MultiSelectSetting ParticleTypeSetting;
    public MultiSelectSetting GameObjectsSetting;
    public EntitySelectSetting BulletSetting;
    public EntitySelectSetting PuBulletSetting;
    public MultiSelectSetting EffectSetting;
    public MultiSelectSetting OtherSetting;

    public BoolSetting ScreenShakeSetting;

    private readonly Dictionary<int, string> fxDatabase = new();
    private readonly Dictionary<string, int> fxNameToId = new(System.StringComparer.OrdinalIgnoreCase);
    private int nextId;
    private float _particleScanTimer;

    public NoRender()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.VanillaRuleId, ModuleFilterRegistry.ParallelUniverseRuleId);

        var strings = new string[]
        {
            "Ice shroom effect", "Doom shroom effect", "Jalapeno fire line", "Doom shroom smoke cloud", "Falling Sun",
            "Falling Coin", "Fertilizer",
        };

        RegisterTranslations(Translator.CreateDictionary(strings));

        CreateCategory("General");

        Dictionary<int, string> menuNames = new();

        if (File.Exists(PathsManager.FXDataPath))
        {
            try
            {
                string json = File.ReadAllText(PathsManager.FXDataPath);
                List<string> loadedEffects = Newtonsoft.Json.JsonConvert.DeserializeObject<List<string>>(json);

                if (loadedEffects != null)
                {
                    foreach (string effect in loadedEffects)
                    {
                        fxDatabase.Add(nextId, effect);
                        fxNameToId[effect] = nextId;
                        menuNames.Add(nextId, effect);
                        nextId++;
                    }
                }
            }
            catch { }
        }

        if (menuNames.Count == 0) menuNames[-1] = "Empty";

        ParticlesSetting = new MultiSelectSetting("Particles")
        {
            Tooltip = "Selects which particle systems are hidden and cleared",
            Options = menuNames,
            OnSelectionChanged = (effectId, selected) =>
            {
                if (!Active || GameData.BoardInstanceIsNull) return;
                bool dirty = false;
                foreach (var ps in Object.FindObjectsOfType<ParticleSystem>())
                {
                    if (ps == null || ps.gameObject == null) continue;
                    string psName = ps.gameObject.name;
                    if (psName.EndsWith("(Clone)")) psName = psName.Substring(0, psName.Length - 7);
                    if (GetOrRegisterEffect(psName, ref dirty) != effectId) continue;
                    ps.emission.enabled = !selected;
                    if (selected) ps.Clear();
                }
                if (dirty) SaveToJson();
            },
            Width = 90,
        };

        ParticleTypeSetting = new MultiSelectSetting("Particle Types", typeof(ParticleType))
        {
            Tooltip = "Selects which particle types are prevented from spawning visibly",
            CustomNames = TranslateEnum(typeof(ParticleType)),
            Width = 90,
        };

        GameObjectsSetting = new MultiSelectSetting("Game Objects", typeof(BucketType))
        {
            Tooltip = "Selects which dropped bucket or item types are hidden",
            CustomNames = TranslateEnum(typeof(BucketType)),
            OnSelectionChanged = (bucketTypeId, selected) =>
            {
                if (!Active || GameData.BoardInstanceIsNull) return;
                foreach (var bucket in GameObject.FindObjectsOfType<Bucket>())
                {
                    if (bucket == null || bucket is Fertilize || (int)bucket.theBucketType != bucketTypeId) continue;
                    foreach (var r in bucket.GetComponentsInChildren<Renderer>(true))
                        if (r != null) r.enabled = !selected;
                }
            },
            Width = 90,
        };

        BulletSetting = new EntitySelectSetting("Bullets", EntitySelectSetting.Bullet)
        {
            Tooltip = "Selects which projectiles are hidden from view",
            CustomNames = TranslateEnum(typeof(BulletType)),
            OnSelectionChanged = (bulletTypeId, selected) =>
            {
                if (!Active || GameData.BoardInstanceIsNull) return;
                foreach (var kv in BulletPatch.RendererCache)
                {
                    if (kv.Key == null || (int)kv.Key.theBulletType != bulletTypeId) continue;
                    foreach (var r in kv.Value)
                        if (r != null) r.enabled = !selected;
                }
            },
            Width = 90,
        };

        EffectSetting = new MultiSelectSetting("Effects")
        {
            Tooltip = "Selects which special visual effects are hidden",
            Options = new Dictionary<int, string>
            {
                { 1, "Ice shroom effect" },
                { 2, "Doom shroom effect" },
                { 3, "Jalapeno fire line" },
                { 4, "Doom shroom smoke cloud" }
            },
            OnSelectionChanged = (effectId, selected) =>
            {
                if (!Active || GameData.BoardInstanceIsNull) return;
                if (effectId == 1)
                {
                    foreach (var ice in GameObject.FindObjectsOfType<IceExplodeControl>())
                    {
                        if (ice == null) continue;
                        var sr = ice.GetComponent<SpriteRenderer>();
                        if (sr != null) sr.enabled = !selected;
                    }
                }
                else if (effectId == 2 || effectId == 4)
                {
                    foreach (var doom in GameObject.FindObjectsOfType<Particle_doom>())
                    {
                        if (doom == null) continue;
                        if (effectId == 2)
                        {
                            var sprit = doom.transform.Find("sprit");
                            if (sprit != null) sprit.gameObject.active = !selected;
                        }
                        else
                        {
                            for (int i = 0; i < doom.transform.childCount; i++)
                            {
                                Transform child = doom.transform.GetChild(i);
                                if (child != null && child.gameObject != null)
                                    child.gameObject.active = !selected;
                            }
                        }
                    }
                }
            },
            Width = 90,
        };

        OtherSetting = new MultiSelectSetting("Others")
        {
            Tooltip = "Selects whether falling sun, coins, or fertilizer are hidden",
            Options = new Dictionary<int, string>
            {
                { 0, "Falling Sun" },
                { 1, "Falling Coin" },
                { 2, "Fertilizer" },
            },
            OnSelectionChanged = (otherId, selected) =>
            {
                if (!Active || GameData.BoardInstanceIsNull) return;
                if (otherId == 0)
                {
                    foreach (var sun in GameObject.FindObjectsOfType<CoinSun>())
                    {
                        if (sun == null) continue;
                        foreach (var sr in sun.GetComponentsInChildren<SpriteRenderer>())
                            if (sr != null) sr.enabled = !selected;
                    }
                }
                else if (otherId == 1)
                {
                    foreach (var coin in GameObject.FindObjectsOfType<CoinMoney>())
                    {
                        if (coin == null) continue;
                        foreach (var sr in coin.GetComponentsInChildren<SpriteRenderer>())
                            if (sr != null) sr.enabled = !selected;
                    }
                }
                else if (otherId == 2)
                {
                    foreach (var fert in GameObject.FindObjectsOfType<Fertilize>())
                    {
                        if (fert == null) continue;
                        foreach (var r in fert.GetComponentsInChildren<Renderer>(true))
                            if (r != null) r.enabled = !selected;
                    }
                }
            },
            Width = 90,
        };

        PuBulletSetting = new EntitySelectSetting("PU Bullets", EntitySelectSetting.PuBullet)
        {
            Tooltip = "Selects which Parallel Universe projectiles are hidden from view",
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            OnSelectionChanged = (bulletTypeId, selected) =>
            {
                if (!Active || GameData.PuBoardInstanceIsNull) return;
                foreach (var kv in PuBulletRenderPatch.RendererCache)
                {
                    if (kv.Key == null || (int)kv.Key.bulletType != bulletTypeId) continue;
                    foreach (var r in kv.Value)
                        if (r != null) r.enabled = !selected;
                }
            },
            Width = 90,
        };

        AddSettings(ParticlesSetting, ParticleTypeSetting, GameObjectsSetting, BulletSetting, PuBulletSetting, EffectSetting, OtherSetting);
        EndCategory();

        CreateCategory("Extra");

        ScreenShakeSetting = new BoolSetting("Disable Screen Shake effect", false)
        {
            Tooltip = "Disables camera screen shake effects"
        };

        AddSettings(ScreenShakeSetting);
        EndCategory();

        GameData.Actions.OnBoardDestroyed += () => BulletPatch.RendererCache.Clear();
        GameData.Actions.OnPuBoardDestroyed += () => PuBulletRenderPatch.RendererCache.Clear();
    }

    public override void UpdateSettingVisibility()
    {
        bool inPu = Api.ModuleFilterRegistry.IsRuleActive(Api.ModuleFilterRegistry.ParallelUniverseRuleId);
        BulletSetting.IsVisible = !inPu;
        PuBulletSetting.IsVisible = inPu;
    }

    public override void OnLanguageChanged()
    {
        GameObjectsSetting.CustomNames = TranslateEnum(typeof(BucketType));
        BulletSetting.CustomNames = TranslateEnum(typeof(BulletType));
        PuBulletSetting.CustomNames = TranslateEnum(typeof(PuBulletType));

        EffectSetting.CustomNames = EffectSetting.Options
            .ToDictionary(kvp => kvp.Key, kvp => Translate(kvp.Value));

        OtherSetting.CustomNames = OtherSetting.Options
            .ToDictionary(kvp => kvp.Key, kvp => Translate(kvp.Value));
    }

    public override void OnUpdateActive()
    {
        if (GameData.BoardInstanceIsNull) return;

        if (ParticlesSetting.SelectedValues.Count != 0)
        {
            _particleScanTimer += Time.deltaTime;
            if (_particleScanTimer < 0.25f) return;
            _particleScanTimer = 0f;

            bool isFileDirty = false;
            var allParticleSystems = Object.FindObjectsOfType<ParticleSystem>();

            foreach (var ps in allParticleSystems)
            {
                if (ps == null || ps.gameObject == null) continue;

                string name = ps.gameObject.name;
                if (name.EndsWith("(Clone)")) name = name.Substring(0, name.Length - 7);

                int effectId = GetOrRegisterEffect(name, ref isFileDirty);

                if (ParticlesSetting.IsSelected(effectId))
                {
                    ps.emission.enabled = false;
                    ps.Clear();
                }
            }

            if (isFileDirty) SaveToJson();
        }
    }

    private int GetOrRegisterEffect(string effectName, ref bool isFileDirty)
    {
        if (fxNameToId.TryGetValue(effectName, out int existingId))
        {
            return existingId;
        }

        int newId = nextId++;
        fxDatabase.Add(newId, effectName);
        fxNameToId[effectName] = newId;
        ParticlesSetting.Options.Add(newId, effectName);

        isFileDirty = true;
        return newId;
    }

    private void SaveToJson()
    {
        List<string> effectsList = new(fxDatabase.Values);
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(effectsList, Newtonsoft.Json.Formatting.Indented);
        File.WriteAllText(PathsManager.FXDataPath, json);
    }

    public override void OnDisable()
    {
        var allParticleSystems = Object.FindObjectsOfType<ParticleSystem>();
        foreach (var ps in allParticleSystems)
        {
            if (ps != null && ps.gameObject != null)
            {
                string psName = ps.gameObject.name;
                if (psName.EndsWith("(Clone)")) psName = psName.Substring(0, psName.Length - 7);
                if (fxNameToId.TryGetValue(psName, out int effectId) && ParticlesSetting.IsSelected(effectId))
                {
                    ps.emission.enabled = true;
                }
            }
        }

        // Buckets
        var buckets = GameObject.FindObjectsOfType<Bucket>();
        foreach (var bucket in buckets)
        {
            var renderers = bucket.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                if (renderer != null) renderer.enabled = true;
            }
        }

        // Bullets
        foreach (var bullet in BulletPatch.RendererCache.Keys)
        {
            if (bullet == null) continue;
            foreach (var renderer in BulletPatch.RendererCache[bullet])
            {
                if (renderer != null) renderer.enabled = true;
            }
        }

        // PU Bullets
        foreach (var kv in PuBulletRenderPatch.RendererCache)
        {
            if (kv.Key == null) continue;
            foreach (var renderer in kv.Value)
            {
                if (renderer != null) renderer.enabled = true;
            }
        }
    }

    public override void OnEnable()
    {
        // Buckets
        var buckets = GameObject.FindObjectsOfType<Bucket>();
        foreach (var bucket in buckets)
        {
            if (bucket is Fertilize) continue;
            if (GameObjectsSetting.IsSelected((int)bucket.theBucketType))
            {
                var renderers = bucket.GetComponentsInChildren<Renderer>(true);
                foreach (var renderer in renderers)
                {
                    if (renderer != null) renderer.enabled = false;
                }
            }
        }

        if (OtherSetting.IsSelected(2))
        {
            foreach (var fert in GameObject.FindObjectsOfType<Fertilize>())
            {
                if (fert == null) continue;
                foreach (var renderer in fert.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer != null) renderer.enabled = false;
                }
            }
        }

        // Bullets
        foreach (var bullet in BulletPatch.RendererCache.Keys)
        {
            if (bullet == null || !BulletSetting.IsSelected((int)bullet.theBulletType)) continue;
            foreach (var renderer in BulletPatch.RendererCache[bullet])
            {
                if (renderer != null) renderer.enabled = false;
            }
        }

        // PU Bullets
        foreach (var kv in PuBulletRenderPatch.RendererCache)
        {
            if (kv.Key == null || !PuBulletSetting.IsSelected((int)kv.Key.bulletType)) continue;
            foreach (var renderer in kv.Value)
            {
                if (renderer != null) renderer.enabled = false;
            }
        }
    }
}
