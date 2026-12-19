using Content.Shared._Stalker.Weapon.Module.Effects;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.GameStates;

namespace Content.Shared._Stalker.Weapon.Module;

[RegisterComponent, NetworkedComponent]
[Access(typeof(STSharedWeaponModuleSystem))]
public sealed partial class STWeaponModuleContainerComponent : Component
{
    [ViewVariables]
    public STWeaponModuleEffect CachedEffect = new();

    [ViewVariables]
    public STWeaponModuleScopeEffect? CachedScopeEffect;

    [ViewVariables]
    public bool IntegratedScopeEffect;

    [ViewVariables]
    public SelectiveFire? BaseAvailableModes;
}
