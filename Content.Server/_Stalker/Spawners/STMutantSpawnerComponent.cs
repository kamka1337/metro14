using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Stalker.Spawners;

/// <summary>
/// Spawns a mutant on map init and respawns it after <see cref="Cooldown"/> once it dies or is deleted.
/// </summary>
[RegisterComponent, EntityCategory("Spawner"), AutoGenerateComponentPause]
public sealed partial class STMutantSpawnerComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Prototype;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(15);

    [DataField]
    public EntityUid? SpawnedEntity;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextSpawn;
}
