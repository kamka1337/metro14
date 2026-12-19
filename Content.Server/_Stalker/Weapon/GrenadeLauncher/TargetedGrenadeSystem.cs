using Content.Shared.Trigger.Systems;

namespace Content.Server._Stalker.Weapon.GrenadeLauncher;

/// <summary>
/// Detonates launched grenade projectiles when they reach the aimed distance.
/// </summary>
public sealed partial class TargetedGrenadeSystem : EntitySystem
{
    [Dependency] private TriggerSystem _trigger = default!;

    public void Arm(EntityUid projectile, float distance, float speed, EntityUid? user)
    {
        if (!TryComp<DetonateAtTargetComponent>(projectile, out var comp))
            return;

        if (!float.IsFinite(distance) || distance < 0f || !float.IsFinite(speed) || speed <= 0f)
            comp.RemainingTime = 0f;
        else
            comp.RemainingTime = distance / speed;
        comp.User = user;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<DetonateAtTargetComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!float.IsFinite(comp.RemainingTime))
            {
                comp.RemainingTime = -1f;
                QueueDel(uid);
                continue;
            }

            if (comp.RemainingTime < 0f)
                continue;

            comp.RemainingTime -= frameTime;
            if (comp.RemainingTime > 0f)
                continue;

            comp.RemainingTime = -1f;
            _trigger.Trigger(uid, comp.User, "trigger");

            if (!TerminatingOrDeleted(uid))
                QueueDel(uid);
        }
    }
}
