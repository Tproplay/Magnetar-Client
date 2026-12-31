using System;
using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using UnityEngine;

namespace Magnetar_Client.Modules;

/// <summary>
/// Shared Kill Zone / Trigger Zone configuration, visibility, 2D world-space hit-testing,
/// and per-entity zone membership tracking helpers.
/// </summary>
internal static class ZoneHelper
{
    public const int ModeGlobal = 0;
    public const int ModeZone = 1;
    public const int ModeBoth = 2;

    public const int ShapeBox = 0;
    public const int ShapePolygon = 1;
    public const int ShapeLine = 2;
    public const int ShapePolyLine = 3;

    public const string KeyShape = "Shape";
    public const string KeyBox = "Box";
    public const string KeyPolygon = "Polygon";
    public const string KeyLine = "Line";
    public const string KeyPolyLine = "PolyLine";
    public const string KeyLineThickness = "Line Thickness";
    public const string KeyEntities = "Entities";
    public const string KeyPuEntities = "PU Entities";
    public const string KeyPermanent = "Permanent";

    public static SelectSetting CreateModeSetting(string name, string zoneLabel, Action<int> onChanged = null)
    {
        return new SelectSetting(name, new[] { "Global", zoneLabel, "Both" }, ModeGlobal)
        {
            OnSelectionChanged = onChanged,
            Tooltip = $"Selects whether to apply globally, in {zoneLabel.ToLowerInvariant()}, or both"
        };
    }

    public static SectionToggleSetting CreateZonesSetting(
        string name,
        string customSaveKey,
        string titlePrefix,
        Func<int, List<Setting>> templateFactory,
        Action onSectionsChanged)
    {
        return new SectionToggleSetting(name, templateFactory, 0, defaultEnabled: true)
        {
            CustomSaveKey = customSaveKey,
            TitleFormatter = index => $"{titlePrefix} #{index + 1}",
            OnSectionsChanged = onSectionsChanged,
            Tooltip = $"Configures individual {titlePrefix.ToLowerInvariant()} areas and their target entities"
        };
    }

    public static List<Setting> CreateSectionTemplate(
        Magnetar_Client.UI.Setting.EntityType entityType,
        Dictionary<int, string> entityNames,
        Magnetar_Client.UI.Setting.EntityType puEntityType,
        Dictionary<int, string> puEntityNames,
        Action onVisibilityChanged,
        Func<bool> previewCondition = null,
        bool includePermanent = false,
        params Setting[] extraSettings)
    {
        var shape = new SelectSetting(KeyShape, new[] { "Box", "Polygon", "Line", "PolyLine" }, ShapeBox)
        {
            OnSelectionChanged = _ => onVisibilityChanged?.Invoke(),
            Tooltip = "Selects the 2D world-space shape used for this zone"
        };

        var box = new WorldBoxSetting(KeyBox, new Vector2(0f, 0f), new Vector2(2f, 3f))
        {
            Tooltip = "Defines the rectangular bounds of this zone in world space"
        };
        var polygon = new WorldPolygonSetting(KeyPolygon, new List<Vector2>
        {
            new(-1.5f, -1.5f),
            new(0f, 1.5f),
            new(1.5f, -1.5f)
        })
        {
            Tooltip = "Defines the polygon vertices of this zone in world space"
        };
        var line = new WorldLineSetting(KeyLine, new Vector2(0f, -2.5f), new Vector2(0f, 2.5f))
        {
            Tooltip = "Defines the line segment of this zone in world space"
        };
        var polyLine = new WorldPolyLineSetting(KeyPolyLine, new List<Vector2>
        {
            new(0f, -2.5f),
            new(0.5f, 0f),
            new(0f, 2.5f)
        })
        {
            Tooltip = "Defines the multi-segment polyline of this zone in world space"
        };
        var lineThickness = new FloatSetting(KeyLineThickness, 0.05f, 3f, 0.35f, 2)
        {
            Tooltip = "Hit radius around the line or polyline in world units"
        };

        var entities = new EntitySelectSetting(KeyEntities, entityType)
        {
            CustomNames = entityNames,
            Tooltip = "Selects which standard entities are affected by this zone"
        };
        entities.SelectAll(setDefault: true);

        var puEntities = new EntitySelectSetting(KeyPuEntities, puEntityType)
        {
            CustomNames = puEntityNames,
            Tooltip = "Selects which Parallel Universe entities are affected by this zone"
        };
        puEntities.SelectAll(setDefault: true);

        var list = new List<Setting>
        {
            shape,
            box,
            polygon,
            line,
            polyLine,
            lineThickness,
            entities,
            puEntities
        };

        if (includePermanent)
        {
            list.Add(new BoolSetting(KeyPermanent, false)
            {
                Tooltip = "Keeps the zone effect permanently on entities even after they leave"
            });
        }

        if (extraSettings != null)
        {
            for (int i = 0; i < extraSettings.Length; i++)
            {
                if (extraSettings[i] != null) list.Add(extraSettings[i]);
            }
        }

        if (previewCondition != null)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] is ScreenSpaceSetting ss) ss.PreviewCondition = previewCondition;
            }
        }

        bool inPu = ModuleFilterRegistry.IsRuleActive(ModuleFilterRegistry.ParallelUniverseRuleId);
        ApplySectionVisibility(list, inPu, true);
        return list;
    }

    public static void SyncAllSectionVisibility(SectionToggleSetting zones)
    {
        if (zones?.Sections == null) return;
        bool inPu = ModuleFilterRegistry.IsRuleActive(ModuleFilterRegistry.ParallelUniverseRuleId);
        bool zonesVisible = zones.IsVisible;
        for (int i = 0; i < zones.Sections.Count; i++)
        {
            var sec = zones.Sections[i];
            if (sec?.ChildSettings == null) continue;
            ApplySectionVisibility(sec.ChildSettings, inPu, zonesVisible);
        }
    }

    public static void ApplySectionVisibility(List<Setting> children, bool inPu, bool zonesVisible = true)
    {
        if (children == null) return;

        int shape = ShapeBox;
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is SelectSetting sel && sel.Name == KeyShape)
            {
                shape = sel.Value;
                break;
            }
        }

        for (int i = 0; i < children.Count; i++)
        {
            Setting s = children[i];
            if (s == null) continue;

            switch (s.Name)
            {
                case KeyBox:
                    s.IsVisible = zonesVisible && shape == ShapeBox;
                    break;
                case KeyPolygon:
                    s.IsVisible = zonesVisible && shape == ShapePolygon;
                    break;
                case KeyLine:
                    s.IsVisible = zonesVisible && shape == ShapeLine;
                    break;
                case KeyPolyLine:
                    s.IsVisible = zonesVisible && shape == ShapePolyLine;
                    break;
                case KeyLineThickness:
                    s.IsVisible = zonesVisible && (shape == ShapeLine || shape == ShapePolyLine);
                    break;
                case KeyEntities:
                    s.IsVisible = zonesVisible && !inPu;
                    break;
                case KeyPuEntities:
                    s.IsVisible = zonesVisible && inPu;
                    break;
                default:
                    s.IsVisible = zonesVisible;
                    break;
            }
        }
    }

    public static void UpdateSectionLanguage(
        SectionToggleSetting zones,
        Dictionary<int, string> entityNames,
        Dictionary<int, string> puEntityNames)
    {
        if (zones?.Sections == null) return;
        for (int i = 0; i < zones.Sections.Count; i++)
        {
            var sec = zones.Sections[i];
            if (sec == null) continue;
            if (sec.Find<EntitySelectSetting>(KeyEntities, out var entities))
                entities.CustomNames = entityNames;
            if (sec.Find<EntitySelectSetting>(KeyPuEntities, out var puEntities))
                puEntities.CustomNames = puEntityNames;
        }
    }

    public static SectionInstance FindMatchingZone(
        SectionToggleSetting zones,
        Vector2 pos,
        int typeId,
        bool isPu,
        Vector2? prevPos = null)
    {
        if (zones?.Sections == null || zones.Sections.Count == 0) return null;
        string entityKey = isPu ? KeyPuEntities : KeyEntities;

        for (int i = zones.Sections.Count - 1; i >= 0; i--)
        {
            var sec = zones.Sections[i];
            if (!sec.IsEnabled) continue;
            if (!sec.Find<EntitySelectSetting>(entityKey, out var entities) || !entities.IsSelected(typeId))
                continue;
            if (IsHit(sec, pos, prevPos))
                return sec;
        }
        return null;
    }

    public static bool IsHit(SectionInstance sec, Vector2 pos, Vector2? prevPos = null)
    {
        if (sec == null || !sec.IsEnabled) return false;
        if (!sec.Find<SelectSetting>(KeyShape, out var shapeSel)) return false;

        switch (shapeSel.Value)
        {
            case ShapeBox:
                if (!sec.Find<WorldBoxSetting>(KeyBox, out var box)) return false;
                return box.Value.Contains(pos) || (prevPos.HasValue && SegmentIntersectsBox(prevPos.Value, pos, box.Value));

            case ShapePolygon:
                if (!sec.Find<WorldPolygonSetting>(KeyPolygon, out var polygon)) return false;
                return polygon.Contains(pos);

            case ShapeLine:
                if (!sec.Find<WorldLineSetting>(KeyLine, out var line)) return false;
                float lineThickness = sec.Find<FloatSetting>(KeyLineThickness, out var lt) ? lt.Value : 0.35f;
                return line.Value.DistanceTo(pos) <= lineThickness
                    || (prevPos.HasValue && SegmentsIntersect(prevPos.Value, pos, line.Value.Start, line.Value.End));

            case ShapePolyLine:
                if (!sec.Find<WorldPolyLineSetting>(KeyPolyLine, out var polyLine)) return false;
                float polyThickness = sec.Find<FloatSetting>(KeyLineThickness, out var pt) ? pt.Value : 0.35f;
                return polyLine.DistanceTo(pos) <= polyThickness
                    || (prevPos.HasValue && SegmentIntersectsPolyLine(prevPos.Value, pos, polyLine.Value));

            default:
                return false;
        }
    }

    private static bool SegmentIntersectsPolyLine(Vector2 p0, Vector2 p1, List<Vector2> pts)
    {
        if (pts == null || pts.Count < 2) return false;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            if (SegmentsIntersect(p0, p1, pts[i], pts[i + 1])) return true;
        }
        return false;
    }

    private static bool SegmentIntersectsBox(Vector2 p0, Vector2 p1, WorldBox box)
    {
        Vector2 min = box.Min;
        Vector2 max = box.Max;

        float dx = p1.x - p0.x;
        float dy = p1.y - p0.y;
        float tMin = 0f;
        float tMax = 1f;

        if (!ClipAxis(dx, min.x - p0.x, max.x - p0.x, ref tMin, ref tMax)) return false;
        if (!ClipAxis(dy, min.y - p0.y, max.y - p0.y, ref tMin, ref tMax)) return false;
        return tMin <= tMax;
    }

    private static bool ClipAxis(float d, float qMin, float qMax, ref float tMin, ref float tMax)
    {
        if (Mathf.Abs(d) < 1e-6f)
        {
            return qMin <= 0f && qMax >= 0f;
        }

        float invD = 1f / d;
        float t1 = qMin * invD;
        float t2 = qMax * invD;
        if (t1 > t2) (t1, t2) = (t2, t1);
        tMin = Mathf.Max(tMin, t1);
        tMax = Mathf.Min(tMax, t2);
        return tMin <= tMax;
    }

    private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float d1 = Cross(c, d, a);
        float d2 = Cross(c, d, b);
        float d3 = Cross(a, b, c);
        float d4 = Cross(a, b, d);

        if (((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) &&
            ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f)))
        {
            return true;
        }

        return Mathf.Approximately(d1, 0f) && OnSegment(c, d, a)
            || Mathf.Approximately(d2, 0f) && OnSegment(c, d, b)
            || Mathf.Approximately(d3, 0f) && OnSegment(a, b, c)
            || Mathf.Approximately(d4, 0f) && OnSegment(a, b, d);
    }

    private static float Cross(Vector2 a, Vector2 b, Vector2 p) =>
        (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);

    private static bool OnSegment(Vector2 a, Vector2 b, Vector2 p) =>
        p.x >= Mathf.Min(a.x, b.x) - 1e-5f && p.x <= Mathf.Max(a.x, b.x) + 1e-5f &&
        p.y >= Mathf.Min(a.y, b.y) - 1e-5f && p.y <= Mathf.Max(a.y, b.y) + 1e-5f;
}

/// <summary>
/// Tracks per-entity zone membership and permanent zone attachments, reporting
/// transitions so callers only re-evaluate stats when an entity enters, exits, or switches zones.
/// </summary>
internal sealed class ZoneTracker
{
    private readonly Dictionary<IntPtr, SectionInstance> _inZone = new();
    private readonly Dictionary<IntPtr, SectionInstance> _permanent = new();
    private readonly Dictionary<IntPtr, SectionInstance> _lastEffective = new();

    public bool Update(IntPtr ptr, SectionInstance matchedZone, out SectionInstance effectiveZone)
    {
        if (matchedZone != null)
        {
            _inZone[ptr] = matchedZone;
            if (matchedZone.Find<BoolSetting>(ZoneHelper.KeyPermanent, out var perm) && perm.Value)
            {
                _permanent[ptr] = matchedZone;
            }
        }
        else
        {
            _inZone.Remove(ptr);
        }

        effectiveZone = _inZone.TryGetValue(ptr, out var iz)
            ? iz
            : (_permanent.TryGetValue(ptr, out var pz) ? pz : null);

        _lastEffective.TryGetValue(ptr, out var prev);
        if (ReferenceEquals(prev, effectiveZone)) return false;

        if (effectiveZone != null) _lastEffective[ptr] = effectiveZone;
        else _lastEffective.Remove(ptr);
        return true;
    }

    public SectionInstance GetEffective(IntPtr ptr)
    {
        if (_inZone.TryGetValue(ptr, out var iz)) return iz;
        if (_permanent.TryGetValue(ptr, out var pz)) return pz;
        return null;
    }

    public void Clear()
    {
        _inZone.Clear();
        _permanent.Clear();
        _lastEffective.Clear();
    }
}
