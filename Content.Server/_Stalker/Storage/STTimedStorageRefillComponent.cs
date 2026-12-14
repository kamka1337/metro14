using Content.Shared.EntityTable.EntitySelectors;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server._Stalker.Storage;

/// <summary>
/// Periodically refills an <see cref="Content.Shared.Storage.Components.EntityStorageComponent"/>
/// from an <see cref="EntityTableSelector"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class STTimedStorageRefillComponent : Component
{
    /// <summary>
    /// Entity table used to generate the storage contents.
    /// </summary>
    [DataField(required: true)]
    public EntityTableSelector Table = default!;

    /// <summary>
    /// Interval between storage refills.
    /// </summary>
    [DataField]
    public TimeSpan Interval = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Whether to delete remaining items inside the storage before refilling.
    /// </summary>
    [DataField]
    public bool ClearBeforeRefill = true;

    /// <summary>
    /// Next scheduled refill time.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextRefill = TimeSpan.Zero;
}
