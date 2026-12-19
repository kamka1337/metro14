using System;
using System.Linq;
using Content.Shared.Damage.Systems;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.Shared._Stalker.Armor;

public sealed class STArmorDurabilitySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<STArmorDurabilityComponent, InventoryRelayedEvent<DamageModifyEvent>>(OnDamageModify);
    }

    public float GetDurabilityFraction(STArmorDurabilityComponent component)
    {
        if (!float.IsFinite(component.CurrentDurability) || component.MaxDurability <= 0f || !float.IsFinite(component.MaxDurability))
            return 0f;

        return Math.Clamp(component.CurrentDurability / component.MaxDurability, 0f, 1f);
    }

    public string GetDurabilityState(STArmorDurabilityComponent component)
    {
        var fraction = GetDurabilityFraction(component);

        if (fraction <= 0.2f)
            return "сильно поношенное";

        if (fraction <= 0.4f)
            return "поношенное";

        if (fraction <= 0.7f)
            return "слегка поношенное";

        return "исправное";
    }

    public void RestoreDurability(EntityUid uid, STArmorDurabilityComponent component)
    {
        component.CurrentDurability = component.MaxDurability;
        Dirty(uid, component);
    }

    private void OnDamageModify(EntityUid uid, STArmorDurabilityComponent component, ref InventoryRelayedEvent<DamageModifyEvent> args)
    {
        var damage = args.Args.Damage;

        var totalRelevantDamage = 0f;
        foreach (var entry in damage.DamageDict)
        {
            if (entry.Value <= 0)
                continue;

            var damageType = entry.Key.Id;
            if (!component.AffectedDamageTypes.Contains(damageType))
                continue;

            totalRelevantDamage += (float) entry.Value;
        }

        if (totalRelevantDamage <= 0f)
            return;

        var durabilityLoss = totalRelevantDamage * component.DurabilityLossPerDamage;
        if (durabilityLoss > 0f && float.IsFinite(durabilityLoss))
        {
            component.CurrentDurability = MathF.Max(0f, component.CurrentDurability - durabilityLoss);
            Dirty(uid, component);
        }

        var durabilityFraction = GetDurabilityFraction(component);
        var minProtection = float.IsFinite(component.MinProtectionFactor)
            ? Math.Clamp(component.MinProtectionFactor, 0f, 1f)
            : 1f;
        var protectionFactor = minProtection + ((1f - minProtection) * durabilityFraction);

        foreach (var key in damage.DamageDict.Keys.ToArray())
        {
            var damageType = key.Id;
            if (!component.AffectedDamageTypes.Contains(damageType))
                continue;

            var currentDamage = damage.DamageDict[key];
            if (currentDamage <= 0)
                continue;

            var multiplier = 2f - protectionFactor;
            damage.DamageDict[key] = currentDamage * multiplier;
        }
    }
}
