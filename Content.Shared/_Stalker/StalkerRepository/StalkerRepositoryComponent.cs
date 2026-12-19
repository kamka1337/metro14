using Content.Shared.Whitelist;
using JetBrains.Annotations;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Serialization;

namespace Content.Shared._Stalker.StalkerRepository;

[RegisterComponent]
public sealed partial class StalkerRepositoryComponent : Component
{
    [DataField("Owner")]
    public string StorageOwner = "";

    [DataField("LoadedDBJson")]
    public string LoadedDbJson = "";

    [ViewVariables]
    public List<RepositoryItemInfo> ContainedItems = new();

    [DataField("whitelist")] public EntityWhitelist? Whitelist;

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public float MaxWeight = 120f; // kilos

    public float CurrentWeight = 0f;

    /// <summary>
    /// Set to true during async loadout operations to prevent race conditions
    /// with manual stash operations (eject/inject).
    /// </summary>
    [ViewVariables]
    public bool LoadoutOperationInProgress;

    /// <summary>
    /// Set to true only after the repository's backing DB key has finished loading.
    /// Prevents overwriting persisted stash data with an empty snapshot.
    /// </summary>
    [ViewVariables]
    public bool LoadedFromDb;
}
/// <summary>
/// Raised on user entity
/// </summary>
public sealed class RepositoryItemInjectedEvent : HandledEntityEventArgs
{
    public EntityUid RepositoryEnt;
    public RepositoryItemInfo Item;

    public RepositoryItemInjectedEvent(EntityUid repositoryEnt, RepositoryItemInfo item)
    {
        RepositoryEnt = repositoryEnt;
        Item = item;
    }
}
