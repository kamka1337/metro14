using Robust.Shared.GameObjects;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared._Stalker.Weapon;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class STWeaponDurabilityComponent : Component
{
    [DataField, AutoNetworkedField]
    public float MaxDurability = 100f;

    [DataField, AutoNetworkedField]
    public float CurrentDurability = 100f;

    [DataField, AutoNetworkedField]
    public float DurabilityLossPerShot = 0.05f;

    [DataField, AutoNetworkedField]
    public bool CanJam = true;

    public float Ratio => !float.IsFinite(MaxDurability) || MaxDurability <= 0f || !float.IsFinite(CurrentDurability)
        ? 1f
        : Math.Clamp(CurrentDurability / MaxDurability, 0f, 1f);
}