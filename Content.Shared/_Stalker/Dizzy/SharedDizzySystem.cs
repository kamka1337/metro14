using Content.Shared._Stalker.Psyonics.Actions.Dizzy;
using Content.Shared.StatusEffect;
using Robust.Shared.Timing;

namespace Content.Shared._Stalker.Dizzy;

public abstract partial class SharedDizzySystem : EntitySystem
{
    public const string DizzyKey = "Dizzy";

    [Dependency] private StatusEffectsSystem _statusEffectsSystem = default!;
    [Dependency] private IGameTiming _gameTiming = default!;

    public override void Initialize()
    {
        base.Initialize();
    }

    public void TryApplyDizziness(EntityUid uid, float power, StatusEffectsComponent? status = null)
    {
        if (!float.IsFinite(power) || power <= 0f)
            return;

        var duration = TimeSpan.FromSeconds(Math.Min(power, 600f));
        if (!Resolve(uid, ref status, false))
            return;

        if (!_statusEffectsSystem.HasStatusEffect(uid, DizzyKey, status))
        {
            _statusEffectsSystem.TryAddStatusEffect<DizzyComponent>(uid, DizzyKey, duration, true, status);
        }
        else
        {
            _statusEffectsSystem.TryAddTime(uid, DizzyKey, duration, status);
        }
    }

    public void TryRemoveDizziness(EntityUid uid)
    {
        _statusEffectsSystem.TryRemoveStatusEffect(uid, DizzyKey);
    }
}
