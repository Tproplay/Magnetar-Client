using System.Collections.Generic;
using Magnetar_Client.Api;
using Magnetar_Client.UI.Setting;
using UnityEngine;

using static Magnetar_Client.GameData;

#if MELONLOADER
using Il2Cpp;
#endif

namespace Magnetar_Client.Modules;

/// <summary>
/// Debug visual module that renders 2D collider outlines and <c>transform.position</c> origins
/// for plants, zombies, and bullets in both standard and Parallel Universe boards.
/// </summary>
public class Hitboxes : Module
{
    private const int CircleSegments = 20;
    private const float OriginCrossHalfPx = 4f;
    private const float DisabledAlphaMultiplier = 0.4f;

    public override string Name { get; set; } = "Hitboxes";
    public override string Description { get; set; } = "Displays 2D collider outlines and transform origins for plants, zombies, and bullets.";
    public override string SearchHints { get; set; } = "hitbox hitboxes collider colliders debug bounds outline box circle " +
        "zone killzone triggerzone origin pivot plant zombie bullet visualizer";

    public override ModuleCategory Category { get; set; } = ModuleCategory.Visual;

    public static Hitboxes instance;

    public BoolSetting ShowPlants;
    public BoolSetting ShowZombies;
    public BoolSetting ShowBullets;
    public BoolSetting ShowOriginPoint;
    public BoolSetting IncludeChildColliders;
    public BoolSetting ShowDisabledColliders;
    public FloatSetting LineThickness;

    public ColorSetting PlantColor;
    public ColorSetting ZombieColor;
    public ColorSetting BulletColor;
    public ColorSetting ZombieBulletColor;
    public ColorSetting OriginColor;

    private readonly HashSet<System.IntPtr> _drawnColliders = new();
    private bool _isHooked;

    public Hitboxes()
    {
        instance = this;
        AllowInMode(ModuleFilterRegistry.VanillaRuleId, ModuleFilterRegistry.ParallelUniverseRuleId);

        CreateCategory("General");

        ShowPlants = new BoolSetting("Show Plants", true)
        {
            Tooltip = "Renders 2D collider outlines for active plants"
        };
        ShowZombies = new BoolSetting("Show Zombies", true)
        {
            Tooltip = "Renders 2D collider outlines for active zombies"
        };
        ShowBullets = new BoolSetting("Show Bullets", true)
        {
            Tooltip = "Renders 2D collider outlines for active bullets"
        };
        ShowOriginPoint = new BoolSetting("Show Origin Point", true)
        {
            Tooltip = "Draws a crosshair at each entity's transform.position (the point tested by ZoneHelper)"
        };
        IncludeChildColliders = new BoolSetting("Include Child Colliders", false)
        {
            Tooltip = "Draws all active child Collider2D components instead of only the primary collider"
        };
        ShowDisabledColliders = new BoolSetting("Show Disabled Colliders", false)
        {
            Tooltip = "Also renders disabled Collider2D components with reduced opacity"
        };
        LineThickness = new FloatSetting("Line Thickness", 0.5f, 5f, 1.5f, 1)
        {
            Tooltip = "Outline stroke width in screen pixels"
        };

        AddSettings(
            ShowPlants,
            ShowZombies,
            ShowBullets,
            ShowOriginPoint,
            IncludeChildColliders,
            ShowDisabledColliders,
            LineThickness);
        EndCategory();

        CreateCategory("Colors", defaultExpanded: false);

        PlantColor = new ColorSetting("Plant Color", new Color(0.2f, 1f, 0.35f, 0.9f))
        {
            Tooltip = "Outline color used for plant hitboxes"
        };
        ZombieColor = new ColorSetting("Zombie Color", new Color(1f, 0.25f, 0.25f, 0.9f))
        {
            Tooltip = "Outline color used for zombie hitboxes"
        };
        BulletColor = new ColorSetting("Bullet Color", new Color(0.2f, 0.85f, 1f, 0.9f))
        {
            Tooltip = "Outline color used for plant bullet hitboxes"
        };
        ZombieBulletColor = new ColorSetting("Zombie Bullet Color", new Color(1f, 0.65f, 0.1f, 0.9f))
        {
            Tooltip = "Outline color used for zombie bullet hitboxes"
        };
        OriginColor = new ColorSetting("Origin Color", new Color(1f, 0.95f, 0.2f, 1f))
        {
            Tooltip = "Color of the transform.position origin crosshair"
        };

        AddSettings(PlantColor, ZombieColor, BulletColor, ZombieBulletColor, OriginColor);
        EndCategory();
    }

    public override void OnEnable()
    {
        HookGuiEvent();
    }

    public override void OnDisable()
    {
        UnhookGuiEvent();
    }

    private void HookGuiEvent()
    {
        if (_isHooked) return;
        Api.Actions.OnEarlyGUI -= DrawHitboxes;
        Api.Actions.OnEarlyGUI += DrawHitboxes;
        _isHooked = true;
    }

    private void UnhookGuiEvent()
    {
        if (!_isHooked) return;
        Api.Actions.OnEarlyGUI -= DrawHitboxes;
        _isHooked = false;
    }

    private void DrawHitboxes()
    {
        if (!Active) return;
        Event e = Event.current;
        if (e == null || e.type != EventType.Repaint) return;
        if (BoardInstanceIsNull && PuBoardInstanceIsNull) return;

        Camera cam = Camera.main;
        if (cam == null) return;

        Matrix4x4 prevMatrix = GUI.matrix;
        Color prevColor = GUI.color;
        GUI.matrix = Matrix4x4.identity;

        try
        {
            float thickness = Mathf.Max(0.5f, LineThickness.Value);
            bool drawOrigin = ShowOriginPoint.Value;
            bool includeChildren = IncludeChildColliders.Value;
            bool showDisabled = ShowDisabledColliders.Value;

            Color plantColor = PlantColor.Value;
            Color zombieColor = ZombieColor.Value;
            Color bulletColor = BulletColor.Value;
            Color zombieBulletColor = ZombieBulletColor.Value;
            Color originColor = OriginColor.Value;

            if (!BoardInstanceIsNull && BoardInstance != null)
            {
                DrawClassicEntities(cam, thickness, drawOrigin, includeChildren, showDisabled,
                    plantColor, zombieColor, bulletColor, zombieBulletColor, originColor);
            }

            if (!PuBoardInstanceIsNull && PuBoardInstance != null)
            {
                DrawPuEntities(cam, thickness, drawOrigin, includeChildren, showDisabled,
                    plantColor, zombieColor, bulletColor, zombieBulletColor, originColor);
            }
        }
        catch
        {
            // Ignore transient destroyed-object errors during board transitions.
        }
        finally
        {
            _drawnColliders.Clear();
            GUI.color = prevColor;
            GUI.matrix = prevMatrix;
        }
    }

    private void DrawClassicEntities(
        Camera cam,
        float thickness,
        bool drawOrigin,
        bool includeChildren,
        bool showDisabled,
        Color plantColor,
        Color zombieColor,
        Color bulletColor,
        Color zombieBulletColor,
        Color originColor)
    {
        if (ShowPlants.Value)
        {
            var plants = PlantList;
            for (int i = 0; i < plants.Count; i++)
            {
                Plant plant = plants[i];
                if (plant == null || plant.gameObject == null) continue;
                DrawComponentColliders(cam, plant, null, plantColor, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, plant.transform.position, originColor, thickness);
            }
        }

        if (ShowZombies.Value)
        {
            var zombies = ZombieList;
            for (int i = 0; i < zombies.Count; i++)
            {
                Zombie zombie = zombies[i];
                if (zombie == null || zombie.gameObject == null) continue;
                DrawComponentColliders(cam, zombie, zombie.col, zombieColor, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, zombie.transform.position, originColor, thickness);
            }
        }

        if (ShowBullets.Value && BoardInstance.boardEntity != null && BoardInstance.boardEntity.bulletArray != null)
        {
            var bullets = BoardInstance.boardEntity.bulletArray;
            for (int i = 0; i < bullets.Count; i++)
            {
                Bullet bullet = bullets[i];
                if (bullet == null || bullet.gameObject == null) continue;
                Color c = bullet.shootByZombie ? zombieBulletColor : bulletColor;
                DrawComponentColliders(cam, bullet, bullet.col, c, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, bullet.transform.position, originColor, thickness);
            }
        }
    }

    private void DrawPuEntities(
        Camera cam,
        float thickness,
        bool drawOrigin,
        bool includeChildren,
        bool showDisabled,
        Color plantColor,
        Color zombieColor,
        Color bulletColor,
        Color zombieBulletColor,
        Color originColor)
    {
        if (ShowPlants.Value)
        {
            var puPlants = PuPlantList;
            for (int i = 0; i < puPlants.Count; i++)
            {
                PuPlant plant = puPlants[i];
                if (plant == null || plant.IsDead || plant.gameObject == null) continue;
                DrawComponentColliders(cam, plant, null, plantColor, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, plant.transform.position, originColor, thickness);
            }
        }

        if (ShowZombies.Value)
        {
            var puZombies = PuZombieList;
            for (int i = 0; i < puZombies.Count; i++)
            {
                PuZombie zombie = puZombies[i];
                if (zombie == null || zombie.IsDead || zombie.gameObject == null) continue;
                DrawComponentColliders(cam, zombie, zombie.DamageCollider, zombieColor, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, zombie.transform.position, originColor, thickness);
            }
        }

        if (ShowBullets.Value && PuBoardInstance.bullets != null)
        {
            var puBullets = PuBoardInstance.bullets;
            for (int i = 0; i < puBullets.Count; i++)
            {
                PuBullet bullet = puBullets[i]?.TryCast<PuBullet>();
                if (bullet == null || bullet.IsDead || bullet.gameObject == null) continue;
                Color c = bullet.team == Pu.Team.AI ? zombieBulletColor : bulletColor;
                DrawComponentColliders(cam, bullet, null, c, thickness, includeChildren, showDisabled);
                if (drawOrigin) DrawOriginCross(cam, bullet.transform.position, originColor, thickness);
            }
        }
    }

    private void DrawComponentColliders(
        Camera cam,
        Component owner,
        Collider2D primary,
        Color color,
        float thickness,
        bool includeChildren,
        bool showDisabled)
    {
        _drawnColliders.Clear();

        if (primary != null)
        {
            DrawColliderIfEligible(cam, primary, color, thickness, showDisabled);
            _drawnColliders.Add(primary.Pointer);
            if (!includeChildren) return;
        }

        if (!includeChildren)
        {
            var rootCols = owner.GetComponents<Collider2D>();
            if (rootCols != null && rootCols.Length > 0)
            {
                for (int i = 0; i < rootCols.Length; i++)
                {
                    Collider2D col = rootCols[i];
                    if (col == null || !_drawnColliders.Add(col.Pointer)) continue;
                    DrawColliderIfEligible(cam, col, color, thickness, showDisabled);
                }
                return;
            }
        }

        var childCols = owner.GetComponentsInChildren<Collider2D>(showDisabled);
        if (childCols == null) return;
        for (int i = 0; i < childCols.Length; i++)
        {
            Collider2D col = childCols[i];
            if (col == null || !_drawnColliders.Add(col.Pointer)) continue;
            DrawColliderIfEligible(cam, col, color, thickness, showDisabled);
        }
    }

    private static void DrawColliderIfEligible(
        Camera cam,
        Collider2D col,
        Color color,
        float thickness,
        bool showDisabled)
    {
        if (col == null) return;
        if (!col.enabled && !showDisabled) return;

        Color drawColor = col.enabled
            ? color
            : new Color(color.r, color.g, color.b, color.a * DisabledAlphaMultiplier);

        BoxCollider2D box = col.TryCast<BoxCollider2D>();
        if (box != null)
        {
            DrawBoxCollider(cam, box, drawColor, thickness);
            return;
        }

        CircleCollider2D circle = col.TryCast<CircleCollider2D>();
        if (circle != null)
        {
            DrawCircleCollider(cam, circle, drawColor, thickness);
            return;
        }

        DrawBoundsOutline(cam, col.bounds, drawColor, thickness);
    }

    private static void DrawBoxCollider(Camera cam, BoxCollider2D box, Color color, float thickness)
    {
        Vector2 half = box.size * 0.5f;
        Vector2 off = box.offset;
        Transform t = box.transform;

        Vector2 bl = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x - half.x, off.y - half.y, 0f)));
        Vector2 br = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x + half.x, off.y - half.y, 0f)));
        Vector2 tr = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x + half.x, off.y + half.y, 0f)));
        Vector2 tl = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x - half.x, off.y + half.y, 0f)));

        if (!IsAnyCornerVisible(bl, br, tr, tl)) return;

        ScreenSpaceDrawing.DrawLine(bl, br, color, thickness);
        ScreenSpaceDrawing.DrawLine(br, tr, color, thickness);
        ScreenSpaceDrawing.DrawLine(tr, tl, color, thickness);
        ScreenSpaceDrawing.DrawLine(tl, bl, color, thickness);
    }

    private static void DrawCircleCollider(Camera cam, CircleCollider2D circle, Color color, float thickness)
    {
        Vector2 off = circle.offset;
        float radius = circle.radius;
        Transform t = circle.transform;

        Vector2 centerScreen = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x, off.y, 0f)));
        if (centerScreen.x < -200f || centerScreen.x > Screen.width + 200f ||
            centerScreen.y < -200f || centerScreen.y > Screen.height + 200f)
        {
            return;
        }

        float step = (Mathf.PI * 2f) / CircleSegments;
        Vector2 prev = WorldToScreenGUI(cam, t.TransformPoint(new Vector3(off.x + radius, off.y, 0f)));
        for (int i = 1; i <= CircleSegments; i++)
        {
            float angle = step * i;
            Vector3 local = new(off.x + Mathf.Cos(angle) * radius, off.y + Mathf.Sin(angle) * radius, 0f);
            Vector2 curr = WorldToScreenGUI(cam, t.TransformPoint(local));
            ScreenSpaceDrawing.DrawLine(prev, curr, color, thickness);
            prev = curr;
        }
    }

    private static void DrawBoundsOutline(Camera cam, Bounds bounds, Color color, float thickness)
    {
        Vector3 min = bounds.min;
        Vector3 max = bounds.max;
        float z = bounds.center.z;

        Vector2 bl = WorldToScreenGUI(cam, new Vector3(min.x, min.y, z));
        Vector2 br = WorldToScreenGUI(cam, new Vector3(max.x, min.y, z));
        Vector2 tr = WorldToScreenGUI(cam, new Vector3(max.x, max.y, z));
        Vector2 tl = WorldToScreenGUI(cam, new Vector3(min.x, max.y, z));

        if (!IsAnyCornerVisible(bl, br, tr, tl)) return;

        ScreenSpaceDrawing.DrawLine(bl, br, color, thickness);
        ScreenSpaceDrawing.DrawLine(br, tr, color, thickness);
        ScreenSpaceDrawing.DrawLine(tr, tl, color, thickness);
        ScreenSpaceDrawing.DrawLine(tl, bl, color, thickness);
    }

    private static void DrawOriginCross(Camera cam, Vector3 worldPos, Color color, float thickness)
    {
        Vector2 sp = WorldToScreenGUI(cam, worldPos);
        if (sp.x < -OriginCrossHalfPx || sp.x > Screen.width + OriginCrossHalfPx ||
            sp.y < -OriginCrossHalfPx || sp.y > Screen.height + OriginCrossHalfPx)
        {
            return;
        }

        ScreenSpaceDrawing.DrawLine(
            new Vector2(sp.x - OriginCrossHalfPx, sp.y),
            new Vector2(sp.x + OriginCrossHalfPx, sp.y),
            color,
            thickness);
        ScreenSpaceDrawing.DrawLine(
            new Vector2(sp.x, sp.y - OriginCrossHalfPx),
            new Vector2(sp.x, sp.y + OriginCrossHalfPx),
            color,
            thickness);
    }

    private static Vector2 WorldToScreenGUI(Camera cam, Vector3 worldPos)
    {
        Vector3 sp = cam.WorldToScreenPoint(worldPos);
        return new Vector2(sp.x, Screen.height - sp.y);
    }

    private static bool IsAnyCornerVisible(Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl)
    {
        float maxX = Screen.width;
        float maxY = Screen.height;
        return !(Mathf.Max(bl.x, Mathf.Max(br.x, Mathf.Max(tr.x, tl.x))) < 0f ||
                 Mathf.Min(bl.x, Mathf.Min(br.x, Mathf.Min(tr.x, tl.x))) > maxX ||
                 Mathf.Max(bl.y, Mathf.Max(br.y, Mathf.Max(tr.y, tl.y))) < 0f ||
                 Mathf.Min(bl.y, Mathf.Min(br.y, Mathf.Min(tr.y, tl.y))) > maxY);
    }
}
