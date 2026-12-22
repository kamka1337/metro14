using Content.Shared.Inventory;
using Content.Shared.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Metro.Roles;

/// <summary>
/// Replaces/equips random items into specified inventory slots on spawn
/// while preserving dependent slots (such as pockets).
/// </summary>
public sealed partial class MetroRandomGearSpecial : JobSpecial
{
    private static readonly string[] PreservedSlots =
    [
        "pocket1",
        "pocket2",
        "id",
        "belt",
        "suitstorage",
    ];

    [DataField]
    public Dictionary<string, List<EntProtoId>> Slots { get; private set; } = new();

    public override void AfterEquip(EntityUid mob)
    {
        var entMan = IoCManager.Resolve<IEntityManager>();
        var random = IoCManager.Resolve<IRobustRandom>();
        var inv = entMan.System<InventorySystem>();
        var xform = entMan.GetComponent<TransformComponent>(mob);

        // Save items in dependent slots (e.g. pockets tied to legs/jumpsuit) so they don't drop on swap.
        var saved = new List<(string Slot, EntityUid Item)>();
        foreach (var depSlot in PreservedSlots)
        {
            if (Slots.ContainsKey(depSlot))
                continue;

            if (inv.TryGetSlotEntity(mob, depSlot, out var depItem))
            {
                inv.TryUnequip(mob, depSlot, silent: true, force: true);
                saved.Add((depSlot, depItem.Value));
            }
        }

        foreach (var (slot, choices) in Slots)
        {
            if (choices.Count == 0)
                continue;

            var proto = random.Pick(choices);
            var item = entMan.SpawnEntity(proto, xform.Coordinates);

            if (inv.TryGetSlotEntity(mob, slot, out var existing))
            {
                inv.TryUnequip(mob, slot, silent: true, force: true);
                entMan.QueueDeleteEntity(existing.Value);
            }

            if (!inv.TryEquip(mob, item, slot, silent: true, force: true))
                entMan.QueueDeleteEntity(item);
        }

        // Restore saved items back into their slots silently.
        foreach (var (depSlot, depItem) in saved)
        {
            if (!entMan.Deleted(depItem))
                inv.TryEquip(mob, depItem, depSlot, silent: true, force: true);
        }
    }
}
