using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System;
using System.Collections.Generic;
using UnityEngine;
#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class BulletStorm : Module
{
    public override string Name { get; set; } = "Bullet Storm";
    public override string Description { get; set; } = "Spawns configurable streams of bullets from custom points or lines.";
    public override string SearchHints { get; set; } = "bulletstorm bullet storm projectile spawner spawn bullets stream line point";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    public static BulletStorm instance;

    private const string KeyEnabled = "Enabled";
    private const string KeyAreaType = "Area Type";
    private const string KeyPoint = "Point";
    private const string KeyLineStart = "Line Start";
    private const string KeyLineEnd = "Line End";
    private const string KeyLineMode = "Line Mode";
    private const string KeyIncStep = "Incremental Step";
    private const string KeyBullets = "Bullets";
    private const string KeyPuBullets = "PU Bullets";
    private const string KeyInterval = "Interval (s)";
    private const string KeyBurstCount = "Bullets Per Spawn";
    private const string KeyMoveWay = "Move Way";
    private const string KeyAutoRow = "Auto Row from Y";
    private const string KeyRow = "Row";
    private const string KeyFromEnemy = "From Enemy";
    private const string KeyOverrideDamage = "Override Damage";
    private const string KeyDamage = "Damage";

    private const int AreaPoint = 0;
    private const int AreaLine = 1;
    private const int LineRandom = 0;
    private const int LineIncremental = 1;

    public SectionSetting SpawnSections;

    private readonly Dictionary<SectionInstance, float> _timers = new();
    private readonly Dictionary<SectionInstance, float> _lineProgress = new();

    public BulletStorm()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("Custom Spawn Points");

        SpawnSections = new SectionSetting("Spawn Points", CreateSpawnSectionTemplate, 1)
        {
            CustomSaveKey = "SpawnPoints",
            TitleFormatter = index => $"Spawn Point #{index + 1}",
            OnSectionsChanged = SyncAllSectionVisibility
        };
        AddSettings(SpawnSections);

        EndCategory();

        GameData.Actions.OnBoardDestroyed += ResetRuntimeState;
        GameData.Actions.OnBoardDied += ResetRuntimeState;
        GameData.Actions.OnPuBoardDestroyed += ResetRuntimeState;
        GameData.Actions.OnPuBoardDied += ResetRuntimeState;
    }

    private List<Setting> CreateSpawnSectionTemplate(int index)
    {
        var enabled = new BoolSetting(KeyEnabled, true);

        var areaType = new SelectSetting(KeyAreaType, new[] { "Point", "Line" }, AreaPoint)
        {
            OnSelectionChanged = _ => SyncAllSectionVisibility()
        };

        var point = new Vector2Setting(KeyPoint, new Vector2(-5f, 0f));
        var lineStart = new Vector2Setting(KeyLineStart, new Vector2(-5f, -3f));
        var lineEnd = new Vector2Setting(KeyLineEnd, new Vector2(-5f, 2f));

        var lineMode = new SelectSetting(KeyLineMode, new[] { "Random", "Incremental" }, LineRandom)
        {
            OnSelectionChanged = _ => SyncAllSectionVisibility()
        };

        var incStep = new FloatSetting(KeyIncStep, 0.01f, 1f, 0.1f, 3);

        var bullets = new EntitySelectSetting(KeyBullets, EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            SelectedValues = new HashSet<int> { 0 }
        };
        bullets.SetCurrentAsDefault();

        var puBullets = new EntitySelectSetting(KeyPuBullets, EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            SelectedValues = new HashSet<int> { 0 }
        };
        puBullets.SetCurrentAsDefault();

        var interval = new FloatSetting(KeyInterval, 0.01f, 60f, 0.25f, 3);
        var burstCount = new IntSetting(KeyBurstCount, 1, 50, 1);
        var moveWay = new SelectSetting(KeyMoveWay, typeof(BulletMoveWay), (int)BulletMoveWay.MoveRight);

        var autoRow = new BoolSetting(KeyAutoRow, true)
        {
            OnValueChanged = _ => SyncAllSectionVisibility()
        };
        var row = new IntSetting(KeyRow, 0, 5, 0);

        var fromEnemy = new BoolSetting(KeyFromEnemy, false);

        var overrideDamage = new BoolSetting(KeyOverrideDamage, false)
        {
            OnValueChanged = _ => SyncAllSectionVisibility()
        };
        var damage = new IntSetting(KeyDamage, 0, 100000, 20);

        var list = new List<Setting>
        {
            enabled,
            areaType,
            point,
            lineStart,
            lineEnd,
            lineMode,
            incStep,
            bullets,
            puBullets,
            interval,
            burstCount,
            moveWay,
            autoRow,
            row,
            fromEnemy,
            overrideDamage,
            damage
        };

        bool inPu = ModuleFilterRegistry.IsRuleActive(ModuleFilterRegistry.ParallelUniverseRuleId);
        ApplyVisibility(list, inPu);
        return list;
    }

    public override void UpdateSettingVisibility()
    {
        SyncAllSectionVisibility();
    }

    public override void OnSettingOpened()
    {
        SyncAllSectionVisibility();
    }

    public override void OnSettingsRestored()
    {
        SyncAllSectionVisibility();
    }

    public override void OnDisable()
    {
        ResetRuntimeState();
    }

    public override void OnLanguageChanged()
    {
        if (SpawnSections?.Sections == null) return;
        var bulletNames = TranslateEnum(typeof(BulletType));
        var puBulletNames = TranslateEnum(typeof(PuBulletType));

        for (int i = 0; i < SpawnSections.Sections.Count; i++)
        {
            var sec = SpawnSections.Sections[i];
            if (sec == null) continue;
            if (sec.Find<EntitySelectSetting>(KeyBullets, out var bullets))
                bullets.CustomNames = bulletNames;
            if (sec.Find<EntitySelectSetting>(KeyPuBullets, out var puBullets))
                puBullets.CustomNames = puBulletNames;
        }
    }

    private void SyncAllSectionVisibility()
    {
        if (SpawnSections?.Sections == null) return;
        bool inPu = ModuleFilterRegistry.IsRuleActive(ModuleFilterRegistry.ParallelUniverseRuleId);

        for (int i = 0; i < SpawnSections.Sections.Count; i++)
        {
            var sec = SpawnSections.Sections[i];
            if (sec?.ChildSettings == null) continue;
            ApplyVisibility(sec.ChildSettings, inPu);
        }
    }

    private static void ApplyVisibility(List<Setting> children, bool inPu)
    {
        if (children == null) return;

        int areaType = AreaPoint;
        int lineMode = LineRandom;
        bool autoRow = true;
        bool overrideDamage = false;

        for (int i = 0; i < children.Count; i++)
        {
            var s = children[i];
            if (s == null) continue;
            if (s.Name == KeyAreaType && s is SelectSetting areaSel) areaType = areaSel.Value;
            else if (s.Name == KeyLineMode && s is SelectSetting modeSel) lineMode = modeSel.Value;
            else if (s.Name == KeyAutoRow && s is BoolSetting autoBool) autoRow = autoBool.Value;
            else if (s.Name == KeyOverrideDamage && s is BoolSetting dmgBool) overrideDamage = dmgBool.Value;
        }

        for (int i = 0; i < children.Count; i++)
        {
            var s = children[i];
            if (s == null) continue;

            switch (s.Name)
            {
                case KeyPoint:
                    s.IsVisible = areaType == AreaPoint;
                    break;
                case KeyLineStart:
                case KeyLineEnd:
                case KeyLineMode:
                    s.IsVisible = areaType == AreaLine;
                    break;
                case KeyIncStep:
                    s.IsVisible = areaType == AreaLine && lineMode == LineIncremental;
                    break;
                case KeyBullets:
                case KeyMoveWay:
                    s.IsVisible = !inPu;
                    break;
                case KeyPuBullets:
                    s.IsVisible = inPu;
                    break;
                case KeyRow:
                    s.IsVisible = !autoRow;
                    break;
                case KeyDamage:
                    s.IsVisible = overrideDamage;
                    break;
            }
        }
    }

    private void ResetRuntimeState()
    {
        _timers.Clear();
        _lineProgress.Clear();
    }

    public override void OnUpdateActive()
    {
        bool hasNormalBoard = !GameData.BoardInstanceIsNull;
        bool hasPuBoard = !GameData.PuBoardInstanceIsNull;
        if (!hasNormalBoard && !hasPuBoard) return;
        if (SpawnSections?.Sections == null || SpawnSections.Sections.Count == 0) return;

        bool inPu = hasPuBoard && !hasNormalBoard;

        for (int i = 0; i < SpawnSections.Sections.Count; i++)
        {
            var sec = SpawnSections.Sections[i];
            if (sec == null) continue;
            if (!sec.Find<BoolSetting>(KeyEnabled, out var enabled) || !enabled.Value) continue;

            float interval = sec.Find<FloatSetting>(KeyInterval, out var intSet) ? Mathf.Max(0.01f, intSet.Value) : 0.25f;

            _timers.TryGetValue(sec, out float timer);
            timer += Time.deltaTime;
            if (timer < interval)
            {
                _timers[sec] = timer;
                continue;
            }

            int spawns = 0;
            while (timer >= interval && spawns < 5)
            {
                timer -= interval;
                spawns++;
                SpawnAtSection(sec, inPu);
            }
            if (timer >= interval) timer %= interval;
            _timers[sec] = timer;
        }
    }

    private void SpawnAtSection(SectionInstance sec, bool inPu)
    {
        Vector2 pos = NextSpawnPosition(sec);
        int burst = sec.Find<IntSetting>(KeyBurstCount, out var burstSet) ? Mathf.Max(1, burstSet.Value) : 1;
        bool autoRow = !sec.Find<BoolSetting>(KeyAutoRow, out var autoSet) || autoSet.Value;
        int manualRow = sec.Find<IntSetting>(KeyRow, out var rowSet) ? rowSet.Value : 0;
        bool fromEnemy = sec.Find<BoolSetting>(KeyFromEnemy, out var enemySet) && enemySet.Value;
        bool overrideDmg = sec.Find<BoolSetting>(KeyOverrideDamage, out var dmgToggle) && dmgToggle.Value;
        int customDmg = sec.Find<IntSetting>(KeyDamage, out var dmgSet) ? dmgSet.Value : 20;

        if (inPu)
        {
            if (PuEntityManager.Instance == null || PuBoard.Instance == null) return;
            if (!sec.Find<EntitySelectSetting>(KeyPuBullets, out var puBullets) || puBullets.SelectedValues.Count == 0) return;

            int row = autoRow
                ? (Pu.GridManager.Instance != null ? Mathf.Max(0, Pu.GridManager.Instance.GetRowFromY(pos.y)) : 0)
                : manualRow;
            var pool = GetPool(puBullets.SelectedValues);

            for (int i = 0; i < burst; i++)
            {
                var bulletType = (PuBulletType)pool[UnityEngine.Random.Range(0, pool.Length)];
                PuBullet bullet = PuEntityManager.Instance.CreateBullet(PuBoard.Instance, bulletType, row, new Vector3(pos.x, pos.y, 0f));
                if (bullet == null) continue;

                bullet.team = fromEnemy ? Pu.Team.AI : Pu.Team.Player;
                if (overrideDmg)
                {
                    var dmgComp = bullet.GetEntityComponent<PuDamageComponent>();
                    if (dmgComp != null) dmgComp.attackDamage = customDmg;
                }
            }
        }
        else
        {
            if (CreateBullet.Instance == null || Board.Instance == null) return;
            if (!sec.Find<EntitySelectSetting>(KeyBullets, out var bullets) || bullets.SelectedValues.Count == 0) return;

            int maxRow = Mathf.Max(0, (Board.Instance.roadType != null ? Board.Instance.roadType.Length : 5) - 1);
            int row = autoRow
                ? (Mouse.Instance != null ? Mathf.Clamp(Mouse.Instance.GetRowFromY(pos.x, pos.y), 0, maxRow) : 0)
                : Mathf.Clamp(manualRow, 0, maxRow);

            var moveWay = sec.Find<SelectSetting>(KeyMoveWay, out var moveSet)
                ? (BulletMoveWay)moveSet.Value
                : BulletMoveWay.MoveRight;

            var pool = GetPool(bullets.SelectedValues);

            for (int i = 0; i < burst; i++)
            {
                var bulletType = (BulletType)pool[UnityEngine.Random.Range(0, pool.Length)];
                Bullet bullet = CreateBullet.Instance.SetBullet(pos.x, pos.y, row, bulletType, moveWay, fromEnemy);
                if (bullet != null && overrideDmg)
                {
                    bullet.Damage = customDmg;
                }
            }
        }
    }

    private Vector2 NextSpawnPosition(SectionInstance sec)
    {
        int areaType = sec.Find<SelectSetting>(KeyAreaType, out var areaSet) ? areaSet.Value : AreaPoint;
        if (areaType == AreaPoint)
        {
            return sec.Find<Vector2Setting>(KeyPoint, out var pt) ? pt.Value : Vector2.zero;
        }

        Vector2 start = sec.Find<Vector2Setting>(KeyLineStart, out var startSet) ? startSet.Value : new Vector2(-5f, -3f);
        Vector2 end = sec.Find<Vector2Setting>(KeyLineEnd, out var endSet) ? endSet.Value : new Vector2(-5f, 2f);
        int lineMode = sec.Find<SelectSetting>(KeyLineMode, out var modeSet) ? modeSet.Value : LineRandom;

        if (lineMode == LineRandom)
        {
            return Vector2.Lerp(start, end, UnityEngine.Random.Range(0f, 1f));
        }

        float step = sec.Find<FloatSetting>(KeyIncStep, out var stepSet) ? Mathf.Max(0.001f, stepSet.Value) : 0.1f;
        _lineProgress.TryGetValue(sec, out float t);
        Vector2 pos = Vector2.Lerp(start, end, t);

        t += step;
        if (t >= 1f) t -= Mathf.Floor(t);
        _lineProgress[sec] = t;

        return pos;
    }

    private static int[] GetPool(HashSet<int> selected)
    {
        var arr = new int[selected.Count];
        selected.CopyTo(arr);
        return arr;
    }
}
