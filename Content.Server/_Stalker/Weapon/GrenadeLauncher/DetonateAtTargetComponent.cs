namespace Content.Server._Stalker.Weapon.GrenadeLauncher;

[RegisterComponent]
public sealed partial class DetonateAtTargetComponent : Component
{
    /// <summary>
    /// Remaining flight time in seconds before detonating at the aimed target position.
    /// Negative means not armed or already triggered.
    /// </summary>
    [ViewVariables(VVAccess.ReadWrite)]
    public float RemainingTime = -1f;

    [ViewVariables(VVAccess.ReadWrite)]
    public EntityUid? User;
}
