using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using System.Collections.Generic;
using UnityEngine;
#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

public class BulletStorm : Module
{
    public override string Name { get; set; } = "Bullet Storm";
    public override string Description { get; set; } = "Spawns configurable streams of bullets from custom spawn points.";
    public override string SearchHints { get; set; } = "bulletstorm bulletspawner projectileemitter bulletstreams" +
        " customspawnpoints bulletspray bulletbarrage danmaku bulletpattern projectilemanager bullethell" +
        " spawnbullets bulletshower bulletgenerator customprojectiles bulletemitter rapidfire projectilespawner" +
        " bulletconfig";
    public override ModuleCategory Category { get; set; } = ModuleCategory.Plant;

    public static BulletStorm instance;

    private const string KeyAreaType = "Area Type";
    private const string KeyPoint = "Point";
    private const string KeyLine = "Line";
    private const string KeyPolyLine = "PolyLine";
    private const string KeyBox = "Box";
    private const string KeyPolygon = "Polygon";
    private const string KeySpawnMode = "Spawn Mode";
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
    private const int AreaPolyLine = 2;
    private const int AreaBox = 3;
    private const int AreaPolygon = 4;
    private const int ModeRandom = 0;
    private const int ModeIncremental = 1;

    public SectionToggleSetting SpawnSections;

    private readonly Dictionary<SectionInstance, float> _timers = new();
    private readonly Dictionary<SectionInstance, float> _lineProgress = new();
    private readonly Dictionary<SectionInstance, Vector2> _areaCursor = new();

    public BulletStorm()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("Custom Spawn Points");

        SpawnSections = new SectionToggleSetting("Spawn Points", CreateSpawnSectionTemplate, 1, defaultEnabled: true)
        {
            CustomSaveKey = "SpawnPoints",
            TitleFormatter = index => $"Spawn Point #{index + 1}",
            OnSectionsChanged = SyncAllSectionVisibility,
            Tooltip = "Manage custom spawn point sections for spawning bullet streams"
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
        var areaType = new SelectSetting(KeyAreaType, new[] { "Point", "Line", "PolyLine", "Box", "Polygon" }, AreaPoint)
        {
            OnSelectionChanged = _ => SyncAllSectionVisibility(),
            Tooltip = "Select the geometric shape used as the bullet spawn area"
        };

        var point = new WorldPointSetting(KeyPoint, new Vector2(-5f, 0f))
        {
            Tooltip = "World position where bullets are spawned"
        };
        var line = new WorldLineSetting(KeyLine, new Vector2(-5f, -3f), new Vector2(-5f, 2f))
        {
            Tooltip = "Line segment along which bullets are spawned"
        };
        var polyLine = new WorldPolyLineSetting(KeyPolyLine, new List<Vector2>
        {
            new(-5f, -2f),
            new(-3f, 0f),
            new(-5f, 2f)
        })
        {
            Tooltip = "Connected line segments along which bullets are spawned"
        };
        var box = new WorldBoxSetting(KeyBox, new Vector2(-4f, 0f), new Vector2(2f, 4f))
        {
            Tooltip = "Rectangular area within which bullets are spawned"
        };
        var polygon = new WorldPolygonSetting(KeyPolygon, new List<Vector2>
        {
            new(-5f, -2f),
            new(-3f, 0f),
            new(-5f, 2f)
        })
        {
            Tooltip = "Polygonal area within which bullets are spawned"
        };

        var spawnMode = new SelectSetting(KeySpawnMode, new[] { "Random", "Incremental" }, ModeRandom)
        {
            OnSelectionChanged = _ => SyncAllSectionVisibility(),
            Tooltip = "Choose whether spawn positions are picked randomly or sequentially across the area"
        };

        var incStep = new FloatSetting(KeyIncStep, 0.01f, 1f, 0.1f, 3)
        {
            Tooltip = "Normalized step size for incremental spawning across the area"
        };

        var bullets = new EntitySelectSetting(KeyBullets, EntitySelectSetting.Bullet)
        {
            CustomNames = TranslateEnum(typeof(BulletType)),
            SelectedValues = new HashSet<int> { 0 },
            Tooltip = "Select which bullet types to spawn"
        };
        bullets.SetCurrentAsDefault();

        var puBullets = new EntitySelectSetting(KeyPuBullets, EntitySelectSetting.PuBullet)
        {
            CustomNames = TranslateEnum(typeof(PuBulletType)),
            SelectedValues = new HashSet<int> { 0 },
            Tooltip = "Select which Parallel Universe bullet types to spawn"
        };
        puBullets.SetCurrentAsDefault();

        var interval = new FloatSetting(KeyInterval, 0.01f, 60f, 0.25f, 3)
        {
            Tooltip = "Time interval in seconds between each bullet spawn"
        };
        var burstCount = new IntSetting(KeyBurstCount, 1, 50, 1)
        {
            Tooltip = "Number of bullets spawned per interval"
        };
        var moveWay = new SelectSetting(KeyMoveWay, typeof(BulletMoveWay), (int)BulletMoveWay.MoveRight)
        {
            Tooltip = "Movement pattern assigned to spawned bullets"
        };

        var autoRow = new BoolSetting(KeyAutoRow, true)
        {
            OnValueChanged = _ => SyncAllSectionVisibility(),
            Tooltip = "Automatically determine the target row from the spawn Y position"
        };
        var row = new IntSetting(KeyRow, 0, 5, 0)
        {
            Tooltip = "Manual row index assigned to spawned bullets"
        };

        var fromEnemy = new BoolSetting(KeyFromEnemy, false)
        {
            Tooltip = "Spawn bullets as enemy projectiles that target plants"
        };

        var overrideDamage = new BoolSetting(KeyOverrideDamage, false)
        {
            OnValueChanged = _ => SyncAllSectionVisibility(),
            Tooltip = "Override the default damage of spawned bullets"
        };
        var damage = new IntSetting(KeyDamage, 0, 100000, 20)
        {
            Tooltip = "Custom damage dealt by each spawned bullet"
        };

        var list = new List<Setting>
        {
            areaType,
            point,
            line,
            polyLine,
            box,
            polygon,
            spawnMode,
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

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is ScreenSpaceSetting ss)
                ss.PreviewCondition = () => Active;
        }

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
        int spawnMode = ModeRandom;
        bool autoRow = true;
        bool overrideDamage = false;

        for (int i = 0; i < children.Count; i++)
        {
            var s = children[i];
            if (s == null) continue;
            if (s.Name == KeyAreaType && s is SelectSetting areaSel) areaType = areaSel.Value;
            else if (s.Name == KeySpawnMode && s is SelectSetting modeSel) spawnMode = modeSel.Value;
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
                case KeyLine:
                    s.IsVisible = areaType == AreaLine;
                    break;
                case KeyPolyLine:
                    s.IsVisible = areaType == AreaPolyLine;
                    break;
                case KeyBox:
                    s.IsVisible = areaType == AreaBox;
                    break;
                case KeyPolygon:
                    s.IsVisible = areaType == AreaPolygon;
                    break;
                case KeySpawnMode:
                    s.IsVisible = areaType != AreaPoint;
                    break;
                case KeyIncStep:
                    s.IsVisible = areaType != AreaPoint && spawnMode == ModeIncremental;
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
        _areaCursor.Clear();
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
            if (sec == null || !sec.IsEnabled) continue;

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
        int spawnMode = sec.Find<SelectSetting>(KeySpawnMode, out var modeSet) ? modeSet.Value : ModeRandom;
        float step = sec.Find<FloatSetting>(KeyIncStep, out var stepSet) ? Mathf.Max(0.001f, stepSet.Value) : 0.1f;

        switch (areaType)
        {
            case AreaPoint:
                return sec.Find<WorldPointSetting>(KeyPoint, out var pt) ? pt.Value : Vector2.zero;

            case AreaLine:
            {
                WorldLine line = sec.Find<WorldLineSetting>(KeyLine, out var lineSet)
                    ? lineSet.Value
                    : new WorldLine(new Vector2(-5f, -3f), new Vector2(-5f, 2f));

                if (spawnMode == ModeRandom)
                    return Vector2.Lerp(line.Start, line.End, UnityEngine.Random.Range(0f, 1f));

                float t = NextNormalizedProgress(sec, step);
                return Vector2.Lerp(line.Start, line.End, t);
            }

            case AreaPolyLine:
            {
                var pts = sec.Find<WorldPolyLineSetting>(KeyPolyLine, out var polyLineSet) ? polyLineSet.Value : null;
                if (pts == null || pts.Count == 0) return Vector2.zero;
                if (pts.Count == 1) return pts[0];

                float t = spawnMode == ModeRandom
                    ? UnityEngine.Random.Range(0f, 1f)
                    : NextNormalizedProgress(sec, step);
                return SamplePolyLine(pts, t);
            }

            case AreaBox:
            {
                WorldBox box = sec.Find<WorldBoxSetting>(KeyBox, out var boxSet)
                    ? boxSet.Value
                    : new WorldBox(new Vector2(-4f, 0f), new Vector2(2f, 4f));
                Vector2 min = box.Min;
                Vector2 max = box.Max;

                if (spawnMode == ModeRandom)
                {
                    return new Vector2(
                        UnityEngine.Random.Range(min.x, max.x),
                        UnityEngine.Random.Range(min.y, max.y));
                }

                return NextRectScanPoint(sec, new Rect(min.x, min.y, box.Size.x, box.Size.y), step);
            }

            case AreaPolygon:
            {
                var poly = sec.Find<WorldPolygonSetting>(KeyPolygon, out var polySet) ? polySet : null;
                if (poly == null || poly.Value == null || poly.Value.Count < 3) return Vector2.zero;

                Rect bounds = poly.Bounds;
                if (spawnMode == ModeRandom)
                {
                    for (int attempt = 0; attempt < 32; attempt++)
                    {
                        var candidate = new Vector2(
                            UnityEngine.Random.Range(bounds.xMin, bounds.xMax),
                            UnityEngine.Random.Range(bounds.yMin, bounds.yMax));
                        if (poly.Contains(candidate)) return candidate;
                    }
                    return poly.Centroid;
                }

                for (int attempt = 0; attempt < 64; attempt++)
                {
                    Vector2 candidate = NextRectScanPoint(sec, bounds, step);
                    if (poly.Contains(candidate)) return candidate;
                }
                return poly.Centroid;
            }

            default:
                return Vector2.zero;
        }
    }

    private float NextNormalizedProgress(SectionInstance sec, float step)
    {
        _lineProgress.TryGetValue(sec, out float t);
        float current = t;
        t += step;
        if (t >= 1f) t -= Mathf.Floor(t);
        _lineProgress[sec] = t;
        return current;
    }

    private Vector2 NextRectScanPoint(SectionInstance sec, Rect bounds, float normalizedStep)
    {
        float stepX = Mathf.Max(0.05f, bounds.width * normalizedStep);
        float stepY = Mathf.Max(0.05f, bounds.height * normalizedStep);

        if (!_areaCursor.TryGetValue(sec, out Vector2 cursor) || !bounds.Contains(cursor))
        {
            cursor = new Vector2(bounds.xMin, bounds.yMin);
        }

        Vector2 current = cursor;
        cursor.x += stepX;
        if (cursor.x > bounds.xMax)
        {
            cursor.x = bounds.xMin;
            cursor.y += stepY;
            if (cursor.y > bounds.yMax)
            {
                cursor.y = bounds.yMin;
            }
        }
        _areaCursor[sec] = cursor;
        return current;
    }

    private static Vector2 SamplePolyLine(List<Vector2> pts, float t)
    {
        float total = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
            total += Vector2.Distance(pts[i], pts[i + 1]);

        if (total <= 1e-5f) return pts[0];

        float target = Mathf.Clamp01(t) * total;
        float accum = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float segLen = Vector2.Distance(pts[i], pts[i + 1]);
            if (accum + segLen >= target && segLen > 1e-5f)
            {
                float localT = (target - accum) / segLen;
                return Vector2.Lerp(pts[i], pts[i + 1], localT);
            }
            accum += segLen;
        }
        return pts[pts.Count - 1];
    }

    private static int[] GetPool(HashSet<int> selected)
    {
        var arr = new int[selected.Count];
        selected.CopyTo(arr);
        return arr;
    }
}
