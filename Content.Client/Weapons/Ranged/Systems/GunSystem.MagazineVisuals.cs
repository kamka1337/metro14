using Content.Client.Weapons.Ranged.Components;
using Content.Shared.Rounding;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;

namespace Content.Client.Weapons.Ranged.Systems;

public sealed partial class GunSystem
{
    [Dependency] private SharedContainerSystem _magContainers = default!;

    private void InitializeMagazineVisuals()
    {
        SubscribeLocalEvent<MagazineVisualsComponent, ComponentInit>(OnMagazineVisualsInit);
        SubscribeLocalEvent<MagazineVisualsComponent, AppearanceChangeEvent>(OnMagazineVisualsChange);
        SubscribeLocalEvent<MagazineVisualsComponent, EntInsertedIntoContainerMessage>(OnMagazineInserted);
    }

    private void OnMagazineInserted(Entity<MagazineVisualsComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != "gun_magazine")
            return;

        if (!TryComp<SpriteComponent>(ent, out var sprite))
            return;

        if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.Mag, out var magLayer, false) &&
            TryGetMagazineCapacityState((ent, sprite), magLayer, out var capState))
        {
            _sprite.LayerSetVisible((ent, sprite), magLayer, true);
            _sprite.LayerSetRsiState((ent, sprite), magLayer, capState);
        }
    }

    private void OnMagazineVisualsInit(Entity<MagazineVisualsComponent> ent, ref ComponentInit args)
    {
        if (!TryComp<SpriteComponent>(ent, out var sprite)) return;

        if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.Mag, out _, false))
        {
            _sprite.LayerSetRsiState((ent, sprite), GunVisualLayers.Mag, $"{ent.Comp.MagState}-{ent.Comp.MagSteps - 1}");
            _sprite.LayerSetVisible((ent, sprite), GunVisualLayers.Mag, false);
        }

        if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.MagUnshaded, out _, false))
        {
            _sprite.LayerSetRsiState((ent, sprite), GunVisualLayers.MagUnshaded, $"{ent.Comp.MagState}-unshaded-{ent.Comp.MagSteps - 1}");
            _sprite.LayerSetVisible((ent, sprite), GunVisualLayers.MagUnshaded, false);
        }
    }

    private void OnMagazineVisualsChange(Entity<MagazineVisualsComponent> ent, ref AppearanceChangeEvent args)
    {
        // tl;dr
        // 1.If no mag then hide it OR
        // 2. If step 0 isn't visible then hide it (mag or unshaded)
        // 3. Otherwise just do mag / unshaded as is
        var sprite = args.Sprite;

        if (sprite == null) return;

        if (!args.TryGetData<bool>(AmmoVisuals.MagLoaded, out var magloaded) ||
            magloaded is true)
        {
            if (!args.TryGetData<int>(AmmoVisuals.AmmoMax, out var capacity))
                capacity = ent.Comp.MagSteps;

            if (!args.TryGetData<int>(AmmoVisuals.AmmoCount, out var current))
                current = ent.Comp.MagSteps;

            var step = ContentHelpers.RoundToLevels((int)current, (int)capacity, ent.Comp.MagSteps);

            if (step == 0 && !ent.Comp.ZeroVisible)
            {
                if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.Mag, out var magLayer, false))
                {
                    _sprite.LayerSetVisible((ent, sprite), magLayer, false);
                }

                if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.MagUnshaded, out var magUnshadedLayer, false))
                {
                    _sprite.LayerSetVisible((ent, sprite), magUnshadedLayer, false);
                }
            }
            else
            {
                if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.Mag, out var magLayer, false))
                {
                    _sprite.LayerSetVisible((ent, sprite), magLayer, true);
                    var state = $"{ent.Comp.MagState}-{step}";
                    if (TryGetMagazineCapacityState((ent, sprite), magLayer, out var capState))
                        state = capState;
                    _sprite.LayerSetRsiState((ent, sprite), magLayer, state);
                }

                if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.MagUnshaded, out var magUnshadedLayer, false))
                {
                    _sprite.LayerSetVisible((ent, sprite), magUnshadedLayer, true);
                    _sprite.LayerSetRsiState((ent, sprite), magUnshadedLayer, $"{ent.Comp.MagState}-unshaded-{step}");
                }
            }
        }
        else
        {
            if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.Mag, out var magLayer, false))
            {
                _sprite.LayerSetVisible((ent, sprite), magLayer, false);
            }

            if (_sprite.LayerMapTryGet((ent, sprite), GunVisualLayers.MagUnshaded, out var magUnshadedLayer, false))
            {
                _sprite.LayerSetVisible((ent, sprite), magUnshadedLayer, false);
            }
        }
    }

    private bool TryGetMagazineCapacityState(Entity<SpriteComponent> ent, int magLayer, out string state)
    {
        state = string.Empty;
        if (!_magContainers.TryGetContainer(ent, "gun_magazine", out var container) ||
            container.ContainedEntities.Count == 0)
        {
            return false;
        }

        var magUid = container.ContainedEntities[0];
        if (!TryComp<BallisticAmmoProviderComponent>(magUid, out var ballistic))
            return false;

        var capState = ballistic.Capacity.ToString();
        if (_sprite.TryGetLayer(ent.AsNullable(), magLayer, out var layer, false) &&
            (layer.ActualRsi?.TryGetState(capState, out _) == true ||
             ent.Comp.BaseRSI?.TryGetState(capState, out _) == true))
        {
            state = capState;
            return true;
        }

        return false;
    }
}
