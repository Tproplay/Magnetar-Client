using HarmonyLib;
using Magnetar_Client.Utils;
using System;
using System.Collections.Generic;
using UnityEngine;

#if MELONLOADER || RELEASE_MELON
using Il2Cpp;
using PuPlant = Il2CppNewPVZ.PlantEntity;
using PuZombie = Il2CppNewPVZ.ZombieEntity;
using PuHealthComponent = Il2CppNewPVZ.HealthComponent;
using PuShootComponent = Il2CppNewPVZ.ShootComponent;
using PuProduceComponent = Il2CppNewPVZ.ProduceComponent;
using PuFirstArmorComponent = Il2CppNewPVZ.FirstArmorComponent;
using PuSecondArmorComponent = Il2CppNewPVZ.SecondArmorComponent;
#elif BEPINEX || RELEASE_BEPINEX
using PuPlant = NewPVZ.PlantEntity;
using PuZombie = NewPVZ.ZombieEntity;
using PuHealthComponent = NewPVZ.HealthComponent;
using PuShootComponent = NewPVZ.ShootComponent;
using PuProduceComponent = NewPVZ.ProduceComponent;
using PuFirstArmorComponent = NewPVZ.FirstArmorComponent;
using PuSecondArmorComponent = NewPVZ.SecondArmorComponent;
#endif

namespace Magnetar_Client.Api;

/// <summary>
/// Operations supported when registering a stat modifier in <see cref="EntityStatManager"/>.
/// Modifiers are keyed by <c>(Owner, Stat, Op)</c>, allowing a single module to hold
/// <see cref="PreAdd"/>, <see cref="Multiply"/>, and <see cref="PostAdd"/> on the same stat.
/// Evaluation order: BaseOverride -&gt; PreAdd -&gt; Multiply (Rate/Product) -&gt; PostAdd -&gt; Clamp.
/// </summary>
public enum ModifierOp
{
    /// <summary>Replaces the entity's effective base value before PreAdd and multipliers.</summary>
    BaseOverride,

    /// <summary>Flat addition applied to the effective base before multipliers.</summary>
    PreAdd,

    /// <summary>
    /// Scaling multiplier. Under <see cref="StatStackMode.HybridRate"/>: values &gt;= 1 stack additively
    /// onto base (1 + sum(m - 1)) and values &lt; 1 stack multiplicatively afterward, clamped to &gt;= 0.01.
    /// Under <see cref="StatStackMode.MultiplicativeOnly"/>: all values multiply together.
    /// </summary>
    Multiply,

    /// <summary>Flat addition applied after multipliers.</summary>
    PostAdd
}

/// <summary>
/// Controls how multiple <see cref="ModifierOp.Multiply"/> modifiers combine on a stat.
/// </summary>
public enum StatStackMode
{
    /// <summary>
    /// Values &gt;= 1 add onto base (1 + sum(m - 1)); values &lt; 1 multiply afterward; final factor clamped &gt;= 0.01.
    /// </summary>
    HybridRate,

    /// <summary>
    /// Pure product of all multipliers (e.g., two 0.5x scales = 0.25x).
    /// </summary>
    MultiplicativeOnly
}

/// <summary>
/// Distinguishes fixed spawn-time stats from dynamic values that the game mutates at runtime.
/// </summary>
public enum StatKind
{
    /// <summary>Captured once at spawn/registration (e.g. MaxHealth, AttackDamage, AttackInterval).</summary>
    Base,

    /// <summary>
    /// Re-captured whenever no active modifiers target this stat on the entity,
    /// preserving runtime game changes (e.g. slows, size changes, facing flips).
    /// </summary>
    Live
}

/// <summary>
/// Non-generic base descriptor for a tracked stat on <typeparamref name="TEntity"/>.
/// </summary>
public abstract class StatField<TEntity> where TEntity : class
{
    public string Id { get; }
    public StatStackMode StackMode { get; }
    public bool Inverted { get; }
    public StatKind Kind { get; }

    protected StatField(
        string id,
        StatStackMode stackMode = StatStackMode.HybridRate,
        bool inverted = false,
        StatKind kind = StatKind.Base)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Stat id cannot be empty.", nameof(id));
        Id = id;
        StackMode = stackMode;
        Inverted = inverted;
        Kind = kind;
    }

    internal abstract object CaptureState(TEntity entity);
    internal virtual bool IsApplicable(TEntity entity, object stateObj) => true;
    internal abstract void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd);
    internal abstract void AddToBase(TEntity entity, object stateObj, double delta);
    internal abstract void MultiplyBase(TEntity entity, object stateObj, double factor);
    internal abstract void SetBaseRaw(object stateObj, double value);
    internal abstract double GetBaseRaw(object stateObj);
}

internal sealed class ScalarStatState
{
    public double BaseValue;
}

internal sealed class Vector3StatState
{
    public Vector3 BaseValue;
}

internal sealed class PlantAnimSpeedState
{
    public double BasePlantSpeed;
    public double BaseAnimSpeed;
}

internal sealed class HealthPoolState
{
    public double BaseMax;
    public double LastMax;
    public double LastCurrent;
    public double CachedRatio = 1.0;
}

/// <summary>
/// Stat descriptor for an integer property on <typeparamref name="TEntity"/>.
/// </summary>
public sealed class IntStatField<TEntity> : StatField<TEntity> where TEntity : class
{
    private readonly Func<TEntity, int> _getter;
    private readonly Action<TEntity, int> _setter;
    private readonly int _minValue;
    private readonly Action<TEntity, int> _onApplied;

    public IntStatField(
        string id,
        Func<TEntity, int> getter,
        Action<TEntity, int> setter,
        int minValue = 0,
        StatStackMode stackMode = StatStackMode.HybridRate,
        bool inverted = false,
        StatKind kind = StatKind.Base,
        Action<TEntity, int> onApplied = null)
        : base(id, stackMode, inverted, kind)
    {
        _getter = getter ?? throw new ArgumentNullException(nameof(getter));
        _setter = setter ?? throw new ArgumentNullException(nameof(setter));
        _minValue = minValue;
        _onApplied = onApplied;
    }

    internal override object CaptureState(TEntity entity) =>
        new ScalarStatState { BaseValue = Math.Max(_minValue, _getter(entity)) };

    internal override void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd)
    {
        var state = (ScalarStatState)stateObj;
        double effectiveBase = hasBaseOverride ? baseOverride : state.BaseValue;
        double scaled = Inverted
            ? ((effectiveBase + preAdd) / factor) + postAdd
            : ((effectiveBase + preAdd) * factor) + postAdd;

        int result = Math.Max(_minValue, (int)Math.Round(scaled));
        _setter(entity, result);
        _onApplied?.Invoke(entity, result);
    }

    internal override void AddToBase(TEntity entity, object stateObj, double delta)
    {
        var state = (ScalarStatState)stateObj;
        state.BaseValue = Math.Max(_minValue, state.BaseValue + Math.Round(delta));
    }

    internal override void MultiplyBase(TEntity entity, object stateObj, double factor)
    {
        var state = (ScalarStatState)stateObj;
        state.BaseValue = Math.Max(_minValue, Math.Round(state.BaseValue * factor));
    }

    internal override void SetBaseRaw(object stateObj, double value) =>
        ((ScalarStatState)stateObj).BaseValue = Math.Max(_minValue, Math.Round(value));

    internal override double GetBaseRaw(object stateObj) => ((ScalarStatState)stateObj).BaseValue;
}

/// <summary>
/// Stat descriptor for a floating-point property on <typeparamref name="TEntity"/>.
/// Supports <see cref="StatField{TEntity}.Inverted"/> for rate-to-interval stats (interval = baseInterval / finalRate).
/// </summary>
public sealed class FloatStatField<TEntity> : StatField<TEntity> where TEntity : class
{
    private readonly Func<TEntity, double> _getter;
    private readonly Action<TEntity, float> _setter;
    private readonly double _minValue;
    private readonly double _defaultIfNonPositive;
    private readonly bool _skipIfNonPositive;
    private readonly Action<TEntity, float> _onApplied;

    public FloatStatField(
        string id,
        Func<TEntity, double> getter,
        Action<TEntity, float> setter,
        double minValue = 0.01,
        double defaultIfNonPositive = 0.0,
        bool skipIfNonPositive = false,
        StatStackMode stackMode = StatStackMode.HybridRate,
        bool inverted = false,
        StatKind kind = StatKind.Base,
        Action<TEntity, float> onApplied = null)
        : base(id, stackMode, inverted, kind)
    {
        _getter = getter ?? throw new ArgumentNullException(nameof(getter));
        _setter = setter ?? throw new ArgumentNullException(nameof(setter));
        _minValue = minValue;
        _defaultIfNonPositive = defaultIfNonPositive;
        _skipIfNonPositive = skipIfNonPositive;
        _onApplied = onApplied;
    }

    internal override object CaptureState(TEntity entity)
    {
        double raw = _getter(entity);
        if (!_skipIfNonPositive && raw <= 0.0 && _defaultIfNonPositive > 0.0)
        {
            raw = _defaultIfNonPositive;
        }
        return new ScalarStatState { BaseValue = raw };
    }

    internal override bool IsApplicable(TEntity entity, object stateObj)
    {
        if (!_skipIfNonPositive) return true;
        return ((ScalarStatState)stateObj).BaseValue > 0.0;
    }

    internal override void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd)
    {
        var state = (ScalarStatState)stateObj;
        double effectiveBase = hasBaseOverride ? baseOverride : state.BaseValue;
        double scaled = Inverted
            ? ((effectiveBase + preAdd) / factor) + postAdd
            : ((effectiveBase + preAdd) * factor) + postAdd;

        float result = (float)Math.Max(_minValue, scaled);
        _setter(entity, result);
        _onApplied?.Invoke(entity, result);
    }

    internal override void AddToBase(TEntity entity, object stateObj, double delta)
    {
        var state = (ScalarStatState)stateObj;
        state.BaseValue = Math.Max(_minValue, state.BaseValue + delta);
    }

    internal override void MultiplyBase(TEntity entity, object stateObj, double factor)
    {
        var state = (ScalarStatState)stateObj;
        state.BaseValue = Math.Max(_minValue, state.BaseValue * factor);
    }

    internal override void SetBaseRaw(object stateObj, double value) =>
        ((ScalarStatState)stateObj).BaseValue = Math.Max(_minValue, value);

    internal override double GetBaseRaw(object stateObj) => ((ScalarStatState)stateObj).BaseValue;
}

/// <summary>
/// Stat descriptor for a <see cref="Vector3"/> scale property on <typeparamref name="TEntity"/>.
/// Uses <see cref="StatStackMode.MultiplicativeOnly"/> and <see cref="StatKind.Live"/> by default.
/// </summary>
public sealed class Vector3StatField<TEntity> : StatField<TEntity> where TEntity : class
{
    private readonly Func<TEntity, Vector3> _getter;
    private readonly Action<TEntity, Vector3> _setter;

    public Vector3StatField(
        string id,
        Func<TEntity, Vector3> getter,
        Action<TEntity, Vector3> setter,
        StatStackMode stackMode = StatStackMode.MultiplicativeOnly,
        StatKind kind = StatKind.Live)
        : base(id, stackMode, inverted: false, kind)
    {
        _getter = getter ?? throw new ArgumentNullException(nameof(getter));
        _setter = setter ?? throw new ArgumentNullException(nameof(setter));
    }

    internal override object CaptureState(TEntity entity) =>
        new Vector3StatState { BaseValue = _getter(entity) };

    internal override void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd)
    {
        var state = (Vector3StatState)stateObj;
        Vector3 baseVec = hasBaseOverride ? new Vector3((float)baseOverride, (float)baseOverride, state.BaseValue.z) : state.BaseValue;
        Vector3 scaled = (baseVec + new Vector3((float)preAdd, (float)preAdd, 0f)) * (float)factor + new Vector3((float)postAdd, (float)postAdd, 0f);
        if (_getter(entity) != scaled)
        {
            _setter(entity, scaled);
        }
    }

    internal override void AddToBase(TEntity entity, object stateObj, double delta)
    {
        var state = (Vector3StatState)stateObj;
        float d = (float)delta;
        state.BaseValue += new Vector3(d, d, 0f);
    }

    internal override void MultiplyBase(TEntity entity, object stateObj, double factor)
    {
        var state = (Vector3StatState)stateObj;
        state.BaseValue *= (float)factor;
    }

    internal override void SetBaseRaw(object stateObj, double value) =>
        ((Vector3StatState)stateObj).BaseValue = new Vector3((float)value, (float)value, ((Vector3StatState)stateObj).BaseValue.z);

    internal override double GetBaseRaw(object stateObj) => ((Vector3StatState)stateObj).BaseValue.x;
}

/// <summary>
/// Generic descriptor for entity animation speed, capturing and restoring both
/// an entity's internal speed field and its <see cref="Animator.speed"/> independently.
/// </summary>
public class AnimSpeedStatField<TEntity> : StatField<TEntity> where TEntity : class
{
    private readonly Func<TEntity, float> _getSpeed;
    private readonly Action<TEntity, float> _setSpeed;
    private readonly Func<TEntity, Animator> _getAnimator;

    public AnimSpeedStatField(
        string id,
        Func<TEntity, float> getSpeed,
        Action<TEntity, float> setSpeed,
        Func<TEntity, Animator> getAnimator)
        : base(id, StatStackMode.HybridRate, inverted: false, StatKind.Live)
    {
        _getSpeed = getSpeed;
        _setSpeed = setSpeed;
        _getAnimator = getAnimator;
    }

    internal override object CaptureState(TEntity entity)
    {
        float entitySpeed = _getSpeed(entity);
        var anim = _getAnimator(entity);
        float animSpeed = anim != null ? anim.speed : entitySpeed;

        return new PlantAnimSpeedState
        {
            BasePlantSpeed = entitySpeed,
            BaseAnimSpeed = animSpeed
        };
    }

    internal override void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd)
    {
        var state = (PlantAnimSpeedState)stateObj;
        double basePlant = hasBaseOverride ? baseOverride : state.BasePlantSpeed;
        double baseAnim = hasBaseOverride ? baseOverride : state.BaseAnimSpeed;

        bool isIdentity = !hasBaseOverride && preAdd == 0.0 && postAdd == 0.0 && Math.Abs(factor - 1.0) < 1e-6;

        float newPlantSpeed = isIdentity
            ? (float)state.BasePlantSpeed
            : (float)Math.Max(0.01, ((basePlant + preAdd) * factor) + postAdd);

        if (_getSpeed(entity) != newPlantSpeed)
        {
            _setSpeed(entity, newPlantSpeed);
        }

        var anim = _getAnimator(entity);
        if (anim != null)
        {
            float newAnimSpeed = isIdentity
                ? (float)state.BaseAnimSpeed
                : (float)Math.Max(0.01, ((baseAnim + preAdd) * factor) + postAdd);

            if (anim.speed != newAnimSpeed)
            {
                anim.speed = newAnimSpeed;
            }
        }
    }

    internal override void AddToBase(TEntity entity, object stateObj, double delta)
    {
        var state = (PlantAnimSpeedState)stateObj;
        state.BasePlantSpeed = Math.Max(0.01, state.BasePlantSpeed + delta);
        state.BaseAnimSpeed = Math.Max(0.01, state.BaseAnimSpeed + delta);
    }

    internal override void MultiplyBase(TEntity entity, object stateObj, double factor)
    {
        var state = (PlantAnimSpeedState)stateObj;
        state.BasePlantSpeed = Math.Max(0.01, state.BasePlantSpeed * factor);
        state.BaseAnimSpeed = Math.Max(0.01, state.BaseAnimSpeed * factor);
    }

    internal override void SetBaseRaw(object stateObj, double value)
    {
        var state = (PlantAnimSpeedState)stateObj;
        double clamped = Math.Max(0.01, value);
        state.BasePlantSpeed = clamped;
        state.BaseAnimSpeed = clamped;
    }

    internal override double GetBaseRaw(object stateObj) => ((PlantAnimSpeedState)stateObj).BasePlantSpeed;
}

/// <summary>
/// Specialized descriptor for <see cref="Plant"/> animation speed, capturing and restoring
/// both <c>thePlantSpeed</c> and the <see cref="Animator.speed"/> independently if they differ.
/// </summary>
public sealed class PlantAnimSpeedStatField : AnimSpeedStatField<Plant>
{
    public PlantAnimSpeedStatField(string id)
        : base(id, p => p.thePlantSpeed, (p, v) => p.thePlantSpeed = v, p => p.anim ?? p.GetComponent<Animator>())
    {
    }
}

/// <summary>
/// Stat descriptor for a paired (MaxHealth, CurrentHealth) pool on <typeparamref name="TEntity"/>.
/// Uses <see cref="double"/> precision and caches the HP ratio to prevent rounding drift across module toggles.
/// </summary>
public sealed class HealthPoolStatField<TEntity> : StatField<TEntity> where TEntity : class
{
    private readonly Func<TEntity, double> _getMax;
    private readonly Action<TEntity, double> _setMax;
    private readonly Func<TEntity, double> _getCurrent;
    private readonly Action<TEntity, double> _setCurrent;
    private readonly double _minMax;
    private readonly Action<TEntity> _onApplied;

    public HealthPoolStatField(
        string id,
        Func<TEntity, double> getMax,
        Action<TEntity, double> setMax,
        Func<TEntity, double> getCurrent,
        Action<TEntity, double> setCurrent,
        double minMax = 1.0,
        StatStackMode stackMode = StatStackMode.HybridRate,
        Action<TEntity> onApplied = null)
        : base(id, stackMode, inverted: false, StatKind.Base)
    {
        _getMax = getMax ?? throw new ArgumentNullException(nameof(getMax));
        _setMax = setMax ?? throw new ArgumentNullException(nameof(setMax));
        _getCurrent = getCurrent ?? throw new ArgumentNullException(nameof(getCurrent));
        _setCurrent = setCurrent ?? throw new ArgumentNullException(nameof(setCurrent));
        _minMax = minMax;
        _onApplied = onApplied;
    }

    internal override object CaptureState(TEntity entity)
    {
        double maxHp = Math.Max(_minMax, _getMax(entity));
        double currHp = _getCurrent(entity);
        double ratio = maxHp > 0 ? Math.Clamp(currHp / maxHp, 0.0, 1.0) : 1.0;

        return new HealthPoolState
        {
            BaseMax = maxHp,
            LastMax = maxHp,
            LastCurrent = currHp,
            CachedRatio = ratio
        };
    }

    internal void ResetSyncFromEntity(TEntity entity, object stateObj, double newNativeMax)
    {
        var state = (HealthPoolState)stateObj;
        double maxHp = Math.Max(_minMax, Math.Round(newNativeMax));
        double currHp = _getCurrent(entity);

        state.BaseMax = maxHp;
        state.LastMax = maxHp;
        state.LastCurrent = currHp;
        state.CachedRatio = maxHp > 0 ? Math.Clamp(currHp / maxHp, 0.0, 1.0) : 1.0;
    }

    internal override void Apply(TEntity entity, object stateObj, bool hasBaseOverride, double baseOverride, double preAdd, double factor, double postAdd)
    {
        var state = (HealthPoolState)stateObj;
        double effectiveBase = hasBaseOverride ? baseOverride : state.BaseMax;
        double newMax = Math.Max(_minMax, Math.Round(((effectiveBase + preAdd) * factor) + postAdd));

        double prevMax = state.LastMax > 0 ? state.LastMax : _getMax(entity);
        double currHp = _getCurrent(entity);

        if (Math.Abs(newMax - prevMax) > 0.0001)
        {
            // Only recompute ratio when external gameplay damage/healing changed current HP
            if (Math.Abs(currHp - state.LastCurrent) > 0.5)
            {
                state.CachedRatio = prevMax > 0 ? Math.Clamp(currHp / prevMax, 0.0, 1.0) : 1.0;
            }

            _setMax(entity, newMax);
            state.LastMax = newMax;

            if (currHp > 0 && newMax > 0)
            {
                double scaledCurr = Math.Max(1.0, Math.Round(newMax * state.CachedRatio));
                _setCurrent(entity, scaledCurr);
                state.LastCurrent = scaledCurr;
            }
            else if (newMax <= 0)
            {
                _setCurrent(entity, 0.0);
                state.LastCurrent = 0.0;
            }
            else
            {
                state.LastCurrent = currHp;
            }

            _onApplied?.Invoke(entity);
        }
        else if (Math.Abs(_getMax(entity) - newMax) > 0.0001)
        {
            _setMax(entity, newMax);
            state.LastMax = newMax;
            _onApplied?.Invoke(entity);
        }
    }

    internal override void AddToBase(TEntity entity, object stateObj, double delta)
    {
        var state = (HealthPoolState)stateObj;
        state.BaseMax = Math.Max(_minMax, state.BaseMax + Math.Round(delta));
    }

    internal override void MultiplyBase(TEntity entity, object stateObj, double factor)
    {
        var state = (HealthPoolState)stateObj;
        state.BaseMax = Math.Max(_minMax, Math.Round(state.BaseMax * factor));
    }

    internal override void SetBaseRaw(object stateObj, double value) =>
        ((HealthPoolState)stateObj).BaseMax = Math.Max(_minMax, Math.Round(value));

    internal override double GetBaseRaw(object stateObj) => ((HealthPoolState)stateObj).BaseMax;
}

/// <summary>
/// Built-in stat descriptors for <see cref="Plant"/>.
/// </summary>
public static class PlantStats
{
    public static readonly HealthPoolStatField<Plant> MaxHealth = new(
        "Plant.MaxHealth",
        p => p.thePlantMaxHealth,
        (p, v) => p.thePlantMaxHealth = (int)Math.Round(v),
        p => p.thePlantHealth,
        (p, v) => p.thePlantHealth = (int)Math.Round(v),
        minMax: 1.0);

    public static readonly IntStatField<Plant> Damage = new(
        "Plant.Damage",
        p => p.attackDamage,
        (p, v) => p.attackDamage = v,
        minValue: 0);

    public static readonly FloatStatField<Plant> AttackInterval = new(
        "Plant.AttackInterval",
        p => p.thePlantAttackInterval,
        (p, v) => p.thePlantAttackInterval = v,
        minValue: 0.01,
        skipIfNonPositive: true,
        stackMode: StatStackMode.HybridRate,
        inverted: true,
        onApplied: (p, v) =>
        {
            if (p.thePlantAttackCountDown > v) p.thePlantAttackCountDown = v;
        });

    public static readonly FloatStatField<Plant> ProduceInterval = new(
        "Plant.ProduceInterval",
        p => p.thePlantProduceInterval,
        (p, v) => p.thePlantProduceInterval = v,
        minValue: 0.01,
        skipIfNonPositive: true,
        stackMode: StatStackMode.HybridRate,
        inverted: true,
        onApplied: (p, v) =>
        {
            if (p.thePlantProduceCountDown > v) p.thePlantProduceCountDown = v;
        });

    public static readonly PlantAnimSpeedStatField AnimationSpeed = new("Plant.AnimationSpeed");

    public static readonly Vector3StatField<Plant> Scale = new(
        "Plant.Scale",
        p => p.transform != null ? p.transform.localScale : Vector3.one,
        (p, v) => { if (p.transform != null) p.transform.localScale = v; },
        StatStackMode.MultiplicativeOnly,
        StatKind.Live);
}

/// <summary>
/// Built-in stat descriptors for <see cref="Zombie"/>.
/// </summary>
public static class ZombieStats
{
    public static readonly HealthPoolStatField<Zombie> MaxHealth = new(
        "Zombie.MaxHealth",
        z => z.theMaxHealth,
        (z, v) => z.theMaxHealth = (long)Math.Round(v),
        z => z.theHealth,
        (z, v) => z.theHealth = (long)Math.Round(v),
        minMax: 1.0,
        onApplied: z => z.UpdateHealthText());

    public static readonly HealthPoolStatField<Zombie> Armor1Max = new(
        "Zombie.Armor1Max",
        z => z.theFirstArmorMaxHealth,
        (z, v) => z.theFirstArmorMaxHealth = (int)Math.Round(v),
        z => z.theFirstArmorHealth,
        (z, v) => z.theFirstArmorHealth = (int)Math.Round(v),
        minMax: 0.0);

    public static readonly HealthPoolStatField<Zombie> Armor2Max = new(
        "Zombie.Armor2Max",
        z => z.theSecondArmorMaxHealth,
        (z, v) => z.theSecondArmorMaxHealth = (int)Math.Round(v),
        z => z.theSecondArmorHealth,
        (z, v) => z.theSecondArmorHealth = (int)Math.Round(v),
        minMax: 0.0);

    public static readonly FloatStatField<Zombie> Speed = new(
        "Zombie.Speed",
        z => z.uniqueSpeed,
        (z, v) => { if (z.uniqueSpeed != v) z.uniqueSpeed = v; },
        minValue: 0.01,
        defaultIfNonPositive: 1.0,
        kind: StatKind.Live);

    public static readonly IntStatField<Zombie> AttackDamage = new(
        "Zombie.AttackDamage",
        z => z.theAttackDamage,
        (z, v) => z.theAttackDamage = v,
        minValue: 0);

    public static readonly Vector3StatField<Zombie> Scale = new(
        "Zombie.Scale",
        z => z.transform != null ? z.transform.localScale : Vector3.one,
        (z, v) => { if (z.transform != null) z.transform.localScale = v; },
        StatStackMode.MultiplicativeOnly,
        StatKind.Live);
}

/// <summary>
/// Built-in stat descriptors for NewPVZ <see cref="PuPlant"/>.
/// </summary>
public static class PuPlantStats
{
    public static readonly HealthPoolStatField<PuPlant> MaxHealth = new(
        "PuPlant.MaxHealth",
        p => { var hc = p.GetEntityComponent<PuHealthComponent>(); return hc != null ? hc.MaxHealth : 0.0; },
        (p, v) => { var hc = p.GetEntityComponent<PuHealthComponent>(); if (hc != null) hc.MaxHealth = (float)v; },
        p => { var hc = p.GetEntityComponent<PuHealthComponent>(); return hc != null ? hc.Health : 0.0; },
        (p, v) => { var hc = p.GetEntityComponent<PuHealthComponent>(); if (hc != null) hc.Health = (float)v; },
        minMax: 1.0);

    public static readonly FloatStatField<PuPlant> Damage = new(
        "PuPlant.Damage",
        p => { var sc = p.GetEntityComponent<PuShootComponent>(); return sc != null ? sc.shootDamage : 0f; },
        (p, v) => { var sc = p.GetEntityComponent<PuShootComponent>(); if (sc != null) sc.shootDamage = v; },
        minValue: 0.0);

    public static readonly FloatStatField<PuPlant> AttackInterval = new(
        "PuPlant.AttackInterval",
        p => { var sc = p.GetEntityComponent<PuShootComponent>(); return sc != null ? sc.shootInterval : 0f; },
        (p, v) => { var sc = p.GetEntityComponent<PuShootComponent>(); if (sc != null) sc.shootInterval = v; },
        minValue: 0.01,
        skipIfNonPositive: true,
        stackMode: StatStackMode.HybridRate,
        inverted: true,
        onApplied: (p, v) =>
        {
            var sc = p.GetEntityComponent<PuShootComponent>();
            if (sc != null && sc.shootTimer > v) sc.shootTimer = v;
        });

    public static readonly FloatStatField<PuPlant> ProduceInterval = new(
        "PuPlant.ProduceInterval",
        p => { var pc = p.GetEntityComponent<PuProduceComponent>(); return pc != null ? pc.produceInterval : 0f; },
        (p, v) => { var pc = p.GetEntityComponent<PuProduceComponent>(); if (pc != null) pc.produceInterval = v; },
        minValue: 0.01,
        skipIfNonPositive: true,
        stackMode: StatStackMode.HybridRate,
        inverted: true,
        onApplied: (p, v) =>
        {
            var pc = p.GetEntityComponent<PuProduceComponent>();
            if (pc != null && pc.produceTimer > v) pc.produceTimer = v;
        });

    public static readonly AnimSpeedStatField<PuPlant> AnimationSpeed = new(
        "PuPlant.AnimationSpeed",
        p => p.Speed,
        (p, v) => p.Speed = v,
        p => p.Animator);

    public static readonly Vector3StatField<PuPlant> Scale = new(
        "PuPlant.Scale",
        p => p.transform != null ? p.transform.localScale : Vector3.one,
        (p, v) => { if (p.transform != null) p.transform.localScale = v; },
        StatStackMode.MultiplicativeOnly,
        StatKind.Live);
}

/// <summary>
/// Built-in stat descriptors for NewPVZ <see cref="PuZombie"/>.
/// </summary>
public static class PuZombieStats
{
    public static readonly HealthPoolStatField<PuZombie> MaxHealth = new(
        "PuZombie.MaxHealth",
        z => { var hc = z.GetEntityComponent<PuHealthComponent>(); return hc != null ? hc.MaxHealth : 0.0; },
        (z, v) => { var hc = z.GetEntityComponent<PuHealthComponent>(); if (hc != null) hc.MaxHealth = (float)v; },
        z => { var hc = z.GetEntityComponent<PuHealthComponent>(); return hc != null ? hc.Health : 0.0; },
        (z, v) => { var hc = z.GetEntityComponent<PuHealthComponent>(); if (hc != null) hc.Health = (float)v; },
        minMax: 1.0);

    public static readonly HealthPoolStatField<PuZombie> Armor1Max = new(
        "PuZombie.Armor1Max",
        z => { var a = z.GetEntityComponent<PuHealthComponent>()?.FirstArmor; return a != null ? a.maxHealth : 0.0; },
        (z, v) => { var a = z.GetEntityComponent<PuHealthComponent>()?.FirstArmor; if (a != null) a.maxHealth = (float)v; },
        z => { var a = z.GetEntityComponent<PuHealthComponent>()?.FirstArmor; return a != null ? a.Health : 0.0; },
        (z, v) => { var a = z.GetEntityComponent<PuHealthComponent>()?.FirstArmor; if (a != null) a.Health = (float)v; },
        minMax: 0.0);

    public static readonly HealthPoolStatField<PuZombie> Armor2Max = new(
        "PuZombie.Armor2Max",
        z => { var a = z.GetEntityComponent<PuHealthComponent>()?.SecondArmor; return a != null ? a.maxHealth : 0.0; },
        (z, v) => { var a = z.GetEntityComponent<PuHealthComponent>()?.SecondArmor; if (a != null) a.maxHealth = (float)v; },
        z => { var a = z.GetEntityComponent<PuHealthComponent>()?.SecondArmor; return a != null ? a.Health : 0.0; },
        (z, v) => { var a = z.GetEntityComponent<PuHealthComponent>()?.SecondArmor; if (a != null) a.Health = (float)v; },
        minMax: 0.0);

    public static readonly FloatStatField<PuZombie> Speed = new(
        "PuZombie.Speed",
        z => z.Speed,
        (z, v) => { if (z.Speed != v) z.Speed = v; },
        minValue: 0.01,
        defaultIfNonPositive: 1.0,
        kind: StatKind.Live);

    public static readonly Vector3StatField<PuZombie> Scale = new(
        "PuZombie.Scale",
        z => z.transform != null ? z.transform.localScale : Vector3.one,
        (z, v) => { if (z.transform != null) z.transform.localScale = v; },
        StatStackMode.MultiplicativeOnly,
        StatKind.Live);
}

/// <summary>
/// Unified, extensible stat manager for Plants, Zombies, and arbitrary addon entities.
/// Maintains baselines and recomputes stats deterministically from modifiers keyed by (Owner, Stat, Op).
/// </summary>
public static class EntityStatManager
{
    private interface IEntityTracker
    {
        void Clear();
        void EvaluateAll();
    }

    private sealed class TrackedEntry<TEntity> where TEntity : class
    {
        public TEntity Entity;
        public bool IsUnityObject;
        public int UnityInstanceId;
        public bool HasLoggedError;
        public readonly Dictionary<StatField<TEntity>, object> States = new();
        public readonly HashSet<StatField<TEntity>> AppliedStats = new();
    }

    private readonly struct ModifierEntry<TEntity> where TEntity : class
    {
        public readonly string Owner;
        public readonly StatField<TEntity> Stat;
        public readonly ModifierOp Op;
        public readonly double Value;
        public readonly Func<TEntity, double> ValueSelector;
        public readonly Func<TEntity, bool> Filter;

        public ModifierEntry(string owner, StatField<TEntity> stat, ModifierOp op, double value, Func<TEntity, double> valueSelector, Func<TEntity, bool> filter)
        {
            Owner = owner;
            Stat = stat;
            Op = op;
            Value = value;
            ValueSelector = valueSelector;
            Filter = filter;
        }
    }

    private sealed class EntityTracker<TEntity> : IEntityTracker where TEntity : class
    {
        private readonly Dictionary<int, TrackedEntry<TEntity>> _unityTracked = new();
        private readonly Dictionary<TEntity, TrackedEntry<TEntity>> _managedTracked = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<(string Owner, StatField<TEntity> Stat, ModifierOp Op), ModifierEntry<TEntity>> _modifiers = new();
        private readonly HashSet<StatField<TEntity>> _activeStats = new();
        private readonly List<TrackedEntry<TEntity>> _evalSnapshot = new();
        private readonly List<(string Owner, StatField<TEntity> Stat, ModifierOp Op)> _removeBuffer = new();
        private readonly Func<TEntity, bool> _isAlive;
        private readonly Action _autoPopulate;

        public EntityTracker(Func<TEntity, bool> isAlive = null, Action autoPopulate = null)
        {
            _isAlive = isAlive;
            _autoPopulate = autoPopulate;
        }

        public void Clear()
        {
            _unityTracked.Clear();
            _managedTracked.Clear();
        }

        private static bool IsUnityDead(TEntity entity)
        {
            if (entity == null) return true;
            if (entity is Component c) return c == null || c.gameObject == null;
            if (entity is UnityEngine.Object uo) return uo == null;
            return false;
        }

        private bool TryGetEntry(TEntity entity, out TrackedEntry<TEntity> entry)
        {
            if (entity is UnityEngine.Object uo)
            {
                return _unityTracked.TryGetValue(uo.GetInstanceID(), out entry);
            }
            return _managedTracked.TryGetValue(entity, out entry);
        }

        private void RemoveEntry(TrackedEntry<TEntity> entry)
        {
            if (entry.IsUnityObject)
            {
                _unityTracked.Remove(entry.UnityInstanceId);
            }
            else if (entry.Entity != null)
            {
                _managedTracked.Remove(entry.Entity);
            }
        }

        public TrackedEntry<TEntity> Register(TEntity entity, bool evaluate = true)
        {
            if (IsUnityDead(entity)) return null;

            if (TryGetEntry(entity, out var existing))
            {
                return existing;
            }

            bool isUnity = entity is UnityEngine.Object;
            int instanceId = isUnity ? ((UnityEngine.Object)(object)entity).GetInstanceID() : 0;

            var entry = new TrackedEntry<TEntity>
            {
                Entity = entity,
                IsUnityObject = isUnity,
                UnityInstanceId = instanceId
            };

            foreach (var stat in _activeStats)
            {
                entry.States[stat] = stat.CaptureState(entity);
            }

            if (isUnity) _unityTracked[instanceId] = entry;
            else _managedTracked[entity] = entry;

            if (evaluate) EvaluateEntry(entry);
            return entry;
        }

        public void ReRegister(TEntity entity)
        {
            if (entity == null) return;
            Unregister(entity);
            Register(entity, evaluate: true);
        }

        public void Unregister(TEntity entity)
        {
            if (entity == null) return;
            if (entity is UnityEngine.Object uo)
            {
                _unityTracked.Remove(uo.GetInstanceID());
            }
            else
            {
                _managedTracked.Remove(entity);
            }
        }

        public void SetModifier(string owner, StatField<TEntity> stat, ModifierOp op, double value, Func<TEntity, bool> filter)
        {
            if (string.IsNullOrEmpty(owner) || stat == null) return;
            _activeStats.Add(stat);
            _modifiers[(owner, stat, op)] = new ModifierEntry<TEntity>(owner, stat, op, value, null, filter);
            EvaluateAll();
        }

        public void SetModifier(string owner, StatField<TEntity> stat, ModifierOp op, Func<TEntity, double> valueSelector, Func<TEntity, bool> filter)
        {
            if (string.IsNullOrEmpty(owner) || stat == null || valueSelector == null) return;
            _activeStats.Add(stat);
            _modifiers[(owner, stat, op)] = new ModifierEntry<TEntity>(owner, stat, op, 0.0, valueSelector, filter);
            EvaluateAll();
        }

        public void RemoveModifier(string owner, StatField<TEntity> stat, ModifierOp op)
        {
            if (string.IsNullOrEmpty(owner) || stat == null) return;
            if (_modifiers.Remove((owner, stat, op)))
            {
                EvaluateAll();
            }
        }

        public void RemoveModifier(string owner, StatField<TEntity> stat)
        {
            if (string.IsNullOrEmpty(owner) || stat == null) return;

            _removeBuffer.Clear();
            foreach (var key in _modifiers.Keys)
            {
                if (key.Owner == owner && ReferenceEquals(key.Stat, stat))
                {
                    _removeBuffer.Add(key);
                }
            }

            if (_removeBuffer.Count == 0) return;
            for (int i = 0; i < _removeBuffer.Count; i++)
            {
                _modifiers.Remove(_removeBuffer[i]);
            }
            _removeBuffer.Clear();
            EvaluateAll();
        }

        public void AddBase(TEntity entity, StatField<TEntity> stat, double delta)
        {
            if (entity == null || stat == null) return;
            var entry = Register(entity, evaluate: false);
            if (entry == null) return;

            _activeStats.Add(stat);
            if (!entry.States.TryGetValue(stat, out var state))
            {
                state = stat.CaptureState(entity);
                entry.States[stat] = state;
            }
            stat.AddToBase(entity, state, delta);
            entry.AppliedStats.Add(stat);
        }

        public void MultiplyBase(TEntity entity, StatField<TEntity> stat, double factor)
        {
            if (entity == null || stat == null) return;
            var entry = Register(entity, evaluate: false);
            if (entry == null) return;

            _activeStats.Add(stat);
            if (!entry.States.TryGetValue(stat, out var state))
            {
                state = stat.CaptureState(entity);
                entry.States[stat] = state;
            }
            stat.MultiplyBase(entity, state, factor);
            entry.AppliedStats.Add(stat);
        }

        public void SetBaseRaw(TEntity entity, StatField<TEntity> stat, double value)
        {
            if (entity == null || stat == null) return;
            var entry = Register(entity, evaluate: false);
            if (entry == null) return;

            _activeStats.Add(stat);
            if (!entry.States.TryGetValue(stat, out var state))
            {
                state = stat.CaptureState(entity);
                entry.States[stat] = state;
            }
            stat.SetBaseRaw(state, value);
        }

        public void ResetHealthPoolFromEntity(TEntity entity, HealthPoolStatField<TEntity> stat, double newNativeMax)
        {
            if (entity == null || stat == null) return;
            if (!TryGetEntry(entity, out var entry)) return;
            if (!entry.States.TryGetValue(stat, out var state))
            {
                state = stat.CaptureState(entity);
                entry.States[stat] = state;
            }
            stat.ResetSyncFromEntity(entity, state, newNativeMax);
        }

        public bool TryGetBaseRaw(TEntity entity, StatField<TEntity> stat, out double baseVal)
        {
            baseVal = 0.0;
            if (entity == null || stat == null) return false;
            if (!TryGetEntry(entity, out var entry)) return false;
            if (!entry.States.TryGetValue(stat, out var state)) return false;
            baseVal = stat.GetBaseRaw(state);
            return true;
        }

        public void Evaluate(TEntity entity)
        {
            if (entity == null) return;
            if (TryGetEntry(entity, out var entry))
            {
                EvaluateEntry(entry);
            }
        }

        public void EvaluateAll()
        {
            _autoPopulate?.Invoke();

            _evalSnapshot.Clear();
            foreach (var kvp in _unityTracked) _evalSnapshot.Add(kvp.Value);
            foreach (var kvp in _managedTracked) _evalSnapshot.Add(kvp.Value);

            try
            {
                for (int i = 0; i < _evalSnapshot.Count; i++)
                {
                    var entry = _evalSnapshot[i];
                    try
                    {
                        if (IsUnityDead(entry.Entity))
                        {
                            RemoveEntry(entry);
                            continue;
                        }

                        EvaluateEntry(entry);
                    }
                    catch (Exception ex)
                    {
                        HandleEntryException(entry, ex);
                    }
                }
            }
            finally
            {
                _evalSnapshot.Clear();
            }
        }

        private void HandleEntryException(TrackedEntry<TEntity> entry, Exception ex)
        {
            if (!entry.HasLoggedError)
            {
                entry.HasLoggedError = true;
                Magnetar_Logger.DebugLogger.Error($"[EntityStatManager] Failed evaluating {typeof(TEntity).Name}: {ex.Message}");
            }

            try
            {
                if (IsUnityDead(entry.Entity))
                {
                    RemoveEntry(entry);
                }
            }
            catch
            {
                RemoveEntry(entry);
            }
        }

        private void EvaluateEntry(TrackedEntry<TEntity> entry)
        {
            TEntity entity = entry.Entity;
            if (IsUnityDead(entity))
            {
                RemoveEntry(entry);
                return;
            }
            if (_isAlive != null && !_isAlive(entity)) return;

            bool prevInternal = _isEvaluatingInternally;
            _isEvaluatingInternally = true;
            try
            {
                foreach (var stat in _activeStats)
                {
                    if (!entry.States.TryGetValue(stat, out var state))
                    {
                        state = stat.CaptureState(entity);
                        entry.States[stat] = state;
                    }

                    if (!stat.IsApplicable(entity, state)) continue;

                    bool hasAnyModifier = ComputeStat(
                        entity,
                        stat,
                        out bool hasBaseOverride,
                        out double baseOverride,
                        out double preAdd,
                        out double factor,
                        out double postAdd);

                    if (!hasAnyModifier)
                    {
                        if (entry.AppliedStats.Remove(stat))
                        {
                            stat.Apply(entity, state, hasBaseOverride: false, baseOverride: 0.0, preAdd: 0.0, factor: 1.0, postAdd: 0.0);
                        }
                        else if (stat.Kind == StatKind.Live)
                        {
                            entry.States[stat] = stat.CaptureState(entity);
                        }
                        continue;
                    }

                    stat.Apply(entity, state, hasBaseOverride, baseOverride, preAdd, factor, postAdd);
                    entry.AppliedStats.Add(stat);
                }
            }
            catch (Exception ex)
            {
                HandleEntryException(entry, ex);
            }
            finally
            {
                _isEvaluatingInternally = prevInternal;
            }
        }

        private bool ComputeStat(
            TEntity entity,
            StatField<TEntity> stat,
            out bool hasBaseOverride,
            out double baseOverride,
            out double preAdd,
            out double factor,
            out double postAdd)
        {
            hasBaseOverride = false;
            baseOverride = 0.0;
            preAdd = 0.0;
            postAdd = 0.0;

            bool matched = false;
            double additiveSum = 0.0;
            double debuffProduct = 1.0;
            double multProduct = 1.0;

            foreach (var kvp in _modifiers)
            {
                var mod = kvp.Value;
                if (!ReferenceEquals(mod.Stat, stat)) continue;
                if (mod.Filter != null && !mod.Filter(entity)) continue;

                matched = true;
                double val = mod.ValueSelector != null ? mod.ValueSelector(entity) : mod.Value;

                switch (mod.Op)
                {
                    case ModifierOp.BaseOverride:
                        hasBaseOverride = true;
                        baseOverride = val;
                        break;

                    case ModifierOp.PreAdd:
                        preAdd += val;
                        break;

                    case ModifierOp.PostAdd:
                        postAdd += val;
                        break;

                    case ModifierOp.Multiply:
                        if (stat.StackMode == StatStackMode.MultiplicativeOnly)
                        {
                            multProduct *= val;
                        }
                        else
                        {
                            if (val >= 1.0)
                            {
                                additiveSum += (val - 1.0);
                            }
                            else
                            {
                                debuffProduct *= Math.Max(0.0, val);
                            }
                        }
                        break;
                }
            }

            if (stat.StackMode == StatStackMode.MultiplicativeOnly)
            {
                factor = Math.Max(0.01, multProduct);
            }
            else
            {
                double combined = (1.0 + additiveSum) * debuffProduct;
                factor = Math.Max(0.01, combined);
            }

            return matched;
        }
    }

    private static readonly Dictionary<Type, IEntityTracker> _trackers = new();
    private static bool _initialized;
    internal static bool _isEvaluatingInternally;

    static EntityStatManager()
    {
        Init();
    }

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;

        // Auto-populate without immediate per-entity Evaluate because EvaluateAll evaluates every tracked entry right after
        _trackers[typeof(Plant)] = new EntityTracker<Plant>(
            isAlive: p => p != null && p.gameObject != null && !p.dying,
            autoPopulate: () =>
            {
                if (GameData.BoardInstanceIsNull) return;
                var tracker = (EntityTracker<Plant>)_trackers[typeof(Plant)];
                var list = GameData.PlantList;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p != null && p.gameObject != null) tracker.Register(p, evaluate: false);
                }
            });

        _trackers[typeof(Zombie)] = new EntityTracker<Zombie>(
            isAlive: z => z != null && z.gameObject != null && !z.beforeDying,
            autoPopulate: () =>
            {
                if (GameData.BoardInstanceIsNull) return;
                var tracker = (EntityTracker<Zombie>)_trackers[typeof(Zombie)];
                var list = GameData.ZombieList;
                for (int i = 0; i < list.Count; i++)
                {
                    var z = list[i];
                    if (z != null && z.gameObject != null) tracker.Register(z, evaluate: false);
                }
            });

        GameData.OnPlantSpawned += Register;
        GameData.OnPlantDie += Unregister;
        GameData.OnZombieSpawned += Register;
        GameData.OnZombieDie += Unregister;
        GameData.Actions.OnBoardDestroyed += ClearAll;
        GameData.Actions.OnBoardDied += ClearAll;

        _trackers[typeof(PuPlant)] = new EntityTracker<PuPlant>(
            isAlive: p => p != null && p.gameObject != null && !p.IsDead,
            autoPopulate: () =>
            {
                if (GameData.PuBoardInstanceIsNull) return;
                var tracker = (EntityTracker<PuPlant>)_trackers[typeof(PuPlant)];
                var list = GameData.PuPlantList;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    if (p != null && p.gameObject != null) tracker.Register(p, evaluate: false);
                }
            });

        _trackers[typeof(PuZombie)] = new EntityTracker<PuZombie>(
            isAlive: z => z != null && z.gameObject != null && !z.IsDead,
            autoPopulate: () =>
            {
                if (GameData.PuBoardInstanceIsNull) return;
                var tracker = (EntityTracker<PuZombie>)_trackers[typeof(PuZombie)];
                var list = GameData.PuZombieList;
                for (int i = 0; i < list.Count; i++)
                {
                    var z = list[i];
                    if (z != null && z.gameObject != null) tracker.Register(z, evaluate: false);
                }
            });

        GameData.OnPuPlantSpawned += Register;
        GameData.OnPuPlantDie += Unregister;
        GameData.OnPuZombieSpawned += Register;
        GameData.OnPuZombieDie += Unregister;
        GameData.Actions.OnPuBoardDestroyed += ClearAll;
        GameData.Actions.OnPuBoardDied += ClearAll;
    }

    private static EntityTracker<TEntity> GetTracker<TEntity>(Func<TEntity, bool> isAlive = null, Action autoPopulate = null) where TEntity : class
    {
        if (!_trackers.TryGetValue(typeof(TEntity), out var raw))
        {
            var created = new EntityTracker<TEntity>(isAlive, autoPopulate);
            _trackers[typeof(TEntity)] = created;
            return created;
        }
        return (EntityTracker<TEntity>)raw;
    }

    /// <summary>
    /// Clears all tracked entity instances across all entity types.
    /// </summary>
    public static void ClearAll()
    {
        foreach (var tracker in _trackers.Values)
        {
            tracker.Clear();
        }
    }

    /// <summary>
    /// Registers an entity instance and captures its baseline stats, then applies active modifiers.
    /// </summary>
    public static void Register<TEntity>(TEntity entity) where TEntity : class =>
        GetTracker<TEntity>().Register(entity, evaluate: true);

    /// <summary>
    /// Forces a fresh baseline capture for pooled/recycled entities (e.g. Bullet.InitData).
    /// </summary>
    public static void ReRegister<TEntity>(TEntity entity) where TEntity : class =>
        GetTracker<TEntity>().ReRegister(entity);

    /// <summary>
    /// Unregisters an entity when destroyed or despawned.
    /// </summary>
    public static void Unregister<TEntity>(TEntity entity) where TEntity : class =>
        GetTracker<TEntity>().Unregister(entity);

    /// <summary>
    /// Registers or updates a static modifier keyed by <c>(owner, stat, op)</c>
    /// and re-evaluates all tracked entities of that type.
    /// </summary>
    public static void SetModifier<TEntity>(string owner, StatField<TEntity> stat, ModifierOp op, double value, Func<TEntity, bool> filter = null) where TEntity : class =>
        GetTracker<TEntity>().SetModifier(owner, stat, op, value, filter);

    /// <summary>
    /// Registers or updates a dynamic per-entity modifier keyed by <c>(owner, stat, op)</c>
    /// and re-evaluates all tracked entities of that type.
    /// </summary>
    public static void SetModifier<TEntity>(string owner, StatField<TEntity> stat, ModifierOp op, Func<TEntity, double> valueSelector, Func<TEntity, bool> filter = null) where TEntity : class =>
        GetTracker<TEntity>().SetModifier(owner, stat, op, valueSelector, filter);

    /// <summary>
    /// Removes a specific modifier keyed by <c>(owner, stat, op)</c>
    /// and re-evaluates all tracked entities of that type.
    /// </summary>
    public static void RemoveModifier<TEntity>(string owner, StatField<TEntity> stat, ModifierOp op) where TEntity : class =>
        GetTracker<TEntity>().RemoveModifier(owner, stat, op);

    /// <summary>
    /// Removes all modifiers for <c>(owner, stat)</c> across all <see cref="ModifierOp"/>s
    /// and re-evaluates all tracked entities of that type.
    /// </summary>
    public static void RemoveModifier<TEntity>(string owner, StatField<TEntity> stat) where TEntity : class =>
        GetTracker<TEntity>().RemoveModifier(owner, stat);

    /// <summary>
    /// Permanently adds to an entity's captured baseline (e.g. ClampZombies absorption).
    /// </summary>
    public static void AddBase<TEntity>(TEntity entity, StatField<TEntity> stat, double delta) where TEntity : class =>
        GetTracker<TEntity>().AddBase(entity, stat, delta);

    /// <summary>
    /// Overwrites an entity's captured baseline value (e.g. snapping back to vanilla baseline after spawn-time template overrides).
    /// </summary>
    public static void SetBase<TEntity>(TEntity entity, StatField<TEntity> stat, double value) where TEntity : class =>
        GetTracker<TEntity>().SetBaseRaw(entity, stat, value);

    /// <summary>
    /// Permanently multiplies an entity's captured baseline.
    /// </summary>
    public static void MultiplyBase<TEntity>(TEntity entity, StatField<TEntity> stat, double factor) where TEntity : class =>
        GetTracker<TEntity>().MultiplyBase(entity, stat, factor);

    /// <summary>
    /// Re-evaluates all active modifiers on a single entity.
    /// </summary>
    public static void Evaluate<TEntity>(TEntity entity) where TEntity : class =>
        GetTracker<TEntity>().Evaluate(entity);

    /// <summary>
    /// Re-evaluates all active modifiers across all tracked entities of type <typeparamref name="TEntity"/>.
    /// </summary>
    public static void EvaluateAll<TEntity>() where TEntity : class =>
        GetTracker<TEntity>().EvaluateAll();

    [HarmonyPatch(typeof(Plant))]
    private static class NativePlantAdderSyncPatches
    {
        [HarmonyPatch(nameof(Plant.ModifyHealth))]
        [HarmonyPrefix]
        private static void ModifyHealthPrefix(Plant __instance, ref bool __state)
        {
            __state = false;
            if (_isEvaluatingInternally || __instance == null) return;

            var tracker = GetTracker<Plant>();
            if (tracker.TryGetBaseRaw(__instance, PlantStats.MaxHealth, out double baseMax))
            {
                // Temporarily restore unbuffed base so native ModifyHealth never stacks on client buffs
                __instance.thePlantMaxHealth = Math.Max(1, (int)Math.Round(baseMax));
                __state = true;
            }
        }

        [HarmonyPatch(nameof(Plant.ModifyHealth))]
        [HarmonyPostfix]
        private static void ModifyHealthPostfix(Plant __instance, bool __state)
        {
            if (_isEvaluatingInternally || __instance == null || !__state) return;

            int newNativeMax = Math.Max(1, __instance.thePlantMaxHealth);
            var tracker = GetTracker<Plant>();
            tracker.ResetHealthPoolFromEntity(__instance, PlantStats.MaxHealth, newNativeMax);
            tracker.Evaluate(__instance);
        }
    }
}
