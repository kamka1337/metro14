using Content.Shared._Stalker.Bands;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Prototypes;

namespace Content.Client._Stalker.Bands;

public sealed partial class BandsSystem : SharedBandsSystem
{
    [Dependency] private IPrototypeManager _prototype = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BandsComponent, GetStatusIconsEvent>(OnGetStatusIcons);
    }

    private void OnGetStatusIcons(Entity<BandsComponent> ent, ref GetStatusIconsEvent args)
    {
        if (!string.IsNullOrWhiteSpace(ent.Comp.BandStatusIcon) &&
            _prototype.TryIndex<StatusIconPrototype>(ent.Comp.BandStatusIcon, out var iconProto))
        {
            args.StatusIcons.Add(iconProto);
        }

        if (!string.IsNullOrWhiteSpace(ent.Comp.AltBand) &&
            _prototype.TryIndex<StatusIconPrototype>(ent.Comp.AltBand, out var altProto))
        {
            args.StatusIcons.Add(altProto);
        }
    }
}
