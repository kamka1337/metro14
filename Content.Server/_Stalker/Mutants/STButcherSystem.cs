using Content.Shared._Stalker.Mutants;
using Content.Shared.DoAfter;
using Content.Shared.Interaction;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Tools;
using Content.Shared.Tools.Components;
using Content.Shared.Tools.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Stalker.Mutants;

/// <summary>
/// Allows butchering dead <see cref="ButcherableComponent"/> mobs on the ground using a slicing tool (knife).
/// </summary>
public sealed partial class STButcherSystem : EntitySystem
{
    private static readonly ProtoId<ToolQualityPrototype> SlicingQuality = "Slicing";

    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ButcherableComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<ButcherableComponent, STKnifeButcherDoAfterEvent>(OnButcherDoAfter);
    }

    private void OnInteractUsing(Entity<ButcherableComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.SpawnedEntities.Count == 0)
            return;

        if (!TryComp<MobStateComponent>(ent, out var mobState) || mobState.CurrentState != MobState.Dead)
            return;

        if (!TryComp<ToolComponent>(args.Used, out var tool) || !_tool.HasQuality(args.Used, SlicingQuality, tool))
            return;

        args.Handled = true;

        var delay = TimeSpan.FromSeconds(ent.Comp.ButcherDelay / Math.Max(0.1f, tool.SpeedModifier));
        _doAfter.TryStartDoAfter(new DoAfterArgs(
            EntityManager,
            args.User,
            delay,
            new STKnifeButcherDoAfterEvent(),
            ent,
            target: ent,
            used: args.Used)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
        });
    }

    private void OnButcherDoAfter(Entity<ButcherableComponent> ent, ref STKnifeButcherDoAfterEvent args)
    {
        if (args.Handled || args.Cancelled)
            return;

        if (!TryComp<MobStateComponent>(ent, out var mobState) || mobState.CurrentState != MobState.Dead)
            return;

        args.Handled = true;

        if (args.Used is { } used && TryComp<ToolComponent>(used, out var tool) && tool.UseSound != null)
            _audio.PlayPvs(tool.UseSound, ent);

        var coords = Transform(ent).Coordinates;
        var spawns = EntitySpawnCollection.GetSpawns(ent.Comp.SpawnedEntities, _random);
        foreach (var proto in spawns)
        {
            SpawnAtPosition(proto, coords);
        }

        RemComp<ButcherableComponent>(ent);
        _popup.PopupEntity("Вы разделали тушу.", ent, args.User);
    }
}
