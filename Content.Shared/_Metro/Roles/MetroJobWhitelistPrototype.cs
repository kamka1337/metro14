using Content.Shared.Roles;
using Robust.Shared.Prototypes;

namespace Content.Shared._Metro.Roles;

/// <summary>
/// Built-in ckey whitelist for a specific job prototype.
/// </summary>
[Prototype]
public sealed partial class MetroJobWhitelistPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField("job", required: true)]
    public ProtoId<JobPrototype> Job = default!;

    [DataField("ckeys")]
    public List<string> Ckeys = new();
}
