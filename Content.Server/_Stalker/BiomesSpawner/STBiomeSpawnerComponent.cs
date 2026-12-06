using Content.Shared.Parallax.Biomes;
using Robust.Shared.Prototypes;

namespace Content.Server._Stalker.BiomesSpawner;

/// <summary>
/// Fills the tile in which it is located with the contents of the biome. Includes: tile, decals and entities.
/// </summary>
[RegisterComponent, Access(typeof(STBiomeSpawnerSystem))]
public sealed partial class STBiomeSpawnerComponent : Component
{
    [DataField]
    public ProtoId<BiomeTemplatePrototype> Biome = "STGrasslands";
}
