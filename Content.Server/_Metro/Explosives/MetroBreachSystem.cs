using Content.Server.Atmos.Components;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.DeviceLinking.Components;
using Content.Shared.Doors;
using Content.Shared.Doors.Components;
using Content.Shared.Doors.Systems;
using Content.Server.Radiation.Components;
using Content.Shared.Trigger;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;

namespace Content.Server._Metro.Explosives;

public sealed partial class MetroBreachSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private AirtightSystem _airtight = default!;
    [Dependency] private SharedDoorSystem _door = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private OccluderSystem _occluder = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MetroBreachChargeComponent, TriggerEvent>(OnChargeTrigger);
        SubscribeLocalEvent<MetroBreachableDoorComponent, BeforeDoorClosedEvent>(OnBeforeDoorClosed);
        SubscribeLocalEvent<MetroBreachableDoorComponent, BeforeDoorOpenedEvent>(OnBeforeDoorOpened);
        SubscribeLocalEvent<MetroBreachableDoorComponent, BeforeDoorDeniedEvent>(OnBeforeDoorDenied);
    }

    private void OnChargeTrigger(Entity<MetroBreachChargeComponent> ent, ref TriggerEvent args)
    {
        if (args.Key != "timer")
            return;

        var coords = _transform.GetMapCoordinates(ent.Owner);

        if (ent.Comp.ExplosionSound != null)
            _audio.PlayPvs(ent.Comp.ExplosionSound, ent.Owner);

        var parent = Transform(ent.Owner).ParentUid;
        if (TryComp<MetroBreachableDoorComponent>(parent, out var parentDoor))
            BreachDoor((parent, parentDoor));

        var doors = _lookup.GetEntitiesInRange<MetroBreachableDoorComponent>(coords, ent.Comp.BreachRadius);
        foreach (var door in doors)
        {
            BreachDoor(door);
        }
    }

    public void BreachDoor(Entity<MetroBreachableDoorComponent> door)
    {
        if (door.Comp.Breached)
            return;

        door.Comp.Breached = true;

        if (TryComp<DoorComponent>(door.Owner, out var doorComp))
        {
            doorComp.ClickOpen = false;
            doorComp.BumpOpen = false;
            doorComp.CanPry = false;
            doorComp.PerformCollisionCheck = false;
            Dirty(door.Owner, doorComp);

            _door.SetState(door.Owner, DoorState.Open, doorComp);
        }

        if (TryComp<PhysicsComponent>(door.Owner, out var physics))
            _physics.SetCanCollide(door.Owner, false, body: physics);

        _occluder.SetEnabled(door.Owner, false);

        if (TryComp<AirtightComponent>(door.Owner, out var airtight))
            _airtight.SetAirblocked((door.Owner, airtight), false);

        RemComp<DoorSignalControlComponent>(door.Owner);
        RemComp<DeviceLinkSinkComponent>(door.Owner);
        RemComp<RadiationBlockerComponent>(door.Owner);
    }

    private void OnBeforeDoorClosed(Entity<MetroBreachableDoorComponent> ent, ref BeforeDoorClosedEvent args)
    {
        if (ent.Comp.Breached)
            args.Cancel();
    }

    private void OnBeforeDoorOpened(Entity<MetroBreachableDoorComponent> ent, ref BeforeDoorOpenedEvent args)
    {
        if (ent.Comp.Breached)
            args.Cancel();
    }

    private void OnBeforeDoorDenied(Entity<MetroBreachableDoorComponent> ent, ref BeforeDoorDeniedEvent args)
    {
        if (ent.Comp.Breached)
            args.Cancel();
    }
}
