using System;
using Magnetar_Client.UI.Setting;
using UnityEngine;
using SettingEntityType = Magnetar_Client.UI.Setting.EntityType;

namespace Magnetar_Client.Api.CustomEntities;

/// <summary>
/// Metadata describing a runtime-registered modded entity (Plant, Zombie, or Bullet).
/// </summary>
public sealed class CustomEntityEntry
{
    public int Id { get; }
    public SettingEntityType Kind { get; }
    public string Name { get; }
    public string SourceMod { get; }
    public Func<Texture2D> TextureFactory { get; }

    public CustomEntityEntry(int id, SettingEntityType kind, string name, string sourceMod, Func<Texture2D> textureFactory = null)
    {
        Id = id;
        Kind = kind;
        Name = name;
        SourceMod = sourceMod;
        TextureFactory = textureFactory;
    }
}

/// <summary>
/// Describes a 2-plant fusion recipe registered by an external modding library.
/// </summary>
public readonly struct CustomFusionEntry
{
    public readonly int ResultId;
    public readonly int IngredientA;
    public readonly int IngredientB;
    public readonly string SourceMod;

    public CustomFusionEntry(int resultId, int ingredientA, int ingredientB, string sourceMod)
    {
        ResultId = resultId;
        IngredientA = ingredientA;
        IngredientB = ingredientB;
        SourceMod = sourceMod;
    }
}

/// <summary>
/// Contract for external modding library adapters that supply custom entities and fusion recipes.
/// </summary>
public interface ICustomEntityProvider
{
    string ProviderName { get; }
    void Collect(CustomEntityCollector collector);
}

/// <summary>
/// Collects entities and recipes reported by <see cref="ICustomEntityProvider"/> implementations.
/// </summary>
public sealed class CustomEntityCollector
{
    private readonly string _sourceMod;
    private readonly Action<CustomEntityEntry> _onEntity;
    private readonly Action<CustomFusionEntry> _onFusion;

    internal CustomEntityCollector(string sourceMod, Action<CustomEntityEntry> onEntity, Action<CustomFusionEntry> onFusion)
    {
        _sourceMod = sourceMod;
        _onEntity = onEntity;
        _onFusion = onFusion;
    }

    public void AddEntity(SettingEntityType kind, int id, string name, Func<Texture2D> textureFactory = null)
    {
        if (id == -1) return;
        _onEntity?.Invoke(new CustomEntityEntry(id, kind, name, _sourceMod, textureFactory));
    }

    public void AddFusion(int resultId, int ingredientA, int ingredientB)
    {
        if (resultId == -1 || ingredientA == -1 || ingredientB == -1) return;
        _onFusion?.Invoke(new CustomFusionEntry(resultId, ingredientA, ingredientB, _sourceMod));
    }
}
