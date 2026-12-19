using Content.Shared._Stalker.Modifier;
using Content.Shared._Stalker.Weight.Modifier;

namespace Content.Shared._Stalker.Weight;

public sealed partial class STWeightSystemModifier : EntitySystem
{
    [Dependency] private STWeightSystem _weight = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<STWeightComponent, UpdatedFloatModifierEvent<STWeightMaximumModifierComponent>>(OnUpdatedMaximum);
    }

    private void OnUpdatedMaximum(Entity<STWeightComponent> weight, ref UpdatedFloatModifierEvent<STWeightMaximumModifierComponent> args)
    {
        weight.Comp.MaximumModifier = float.IsFinite(args.Modifier) ? Math.Max(0.01f, args.Modifier) : 1f;
        Dirty(weight.Owner, weight.Comp);
        _weight.TryUpdateWeight(weight.Owner);
    }
}