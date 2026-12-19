using Content.Client.Atmos.Components;
using Content.Shared._Stalker.Psyonics.Actions.Shield;
using Content.Shared.Atmos;
using Robust.Client.GameObjects;
using Robust.Shared.Map;

namespace Content.Client.Atmos.EntitySystems;

/// <summary>
/// This handles the display of fire effects on shielded entities.
/// </summary>
public sealed partial class PsyonicsShieldVisualizerSystem : VisualizerSystem<PsyonicsShieldVisualsComponent>
{
    [Dependency] private PointLightSystem _lights = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PsyonicsShieldVisualsComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<PsyonicsShieldVisualsComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(EntityUid uid, PsyonicsShieldVisualsComponent component, ComponentShutdown args)
    {
        if (component.LightEntity != null)
        {
            Del(component.LightEntity.Value);
            component.LightEntity = null;
        }

        // Need LayerMapTryGet because Init fails if there's no existing sprite / appearancecomp
        // which means in some setups (most frequently no AppearanceComp) the layer never exists.
        if (TryComp<SpriteComponent>(uid, out var sprite) &&
            sprite.LayerMapTryGet(ShieldVisualLayers.Shield, out var layer))
        {
            sprite.RemoveLayer(layer);
        }
    }

    private void OnComponentInit(EntityUid uid, PsyonicsShieldVisualsComponent component, ComponentInit args)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite) || !TryComp(uid, out AppearanceComponent? appearance))
            return;

        sprite.LayerMapReserveBlank(ShieldVisualLayers.Shield);
        sprite.LayerSetVisible(ShieldVisualLayers.Shield, false);
        sprite.LayerSetShader(ShieldVisualLayers.Shield, "unshaded");
        if (component.Sprite != null)
            sprite.LayerSetRSI(ShieldVisualLayers.Shield, component.Sprite);

        UpdateAppearance(uid, component, sprite, appearance);
    }

    protected override void OnAppearanceChange(EntityUid uid, PsyonicsShieldVisualsComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite != null)
            UpdateAppearance(uid, component, args.Sprite, args.Component);
    }

    private void UpdateAppearance(EntityUid uid, PsyonicsShieldVisualsComponent component, SpriteComponent sprite, AppearanceComponent appearance)
    {
        if (!sprite.LayerMapTryGet(ShieldVisualLayers.Shield, out var index))
            return;

        AppearanceSystem.TryGetData<bool>(uid, ShieldVisuals.HasShield, out var hasShield, appearance);
        AppearanceSystem.TryGetData<float>(uid, ShieldVisuals.ShieldHealth, out var shieldHealth, appearance);
        sprite.LayerSetVisible(index, hasShield);

        if (!hasShield)
        {
            if (component.LightEntity != null)
            {
                Del(component.LightEntity.Value);
                component.LightEntity = null;
            }

            return;
        }

        sprite.LayerSetState(index, component.State);

        if (component.LightEntity == null || TerminatingOrDeleted(component.LightEntity.Value))
            component.LightEntity = Spawn(null, new EntityCoordinates(uid, default));
        var light = EnsureComp<PointLightComponent>(component.LightEntity.Value);

        var clampedHealth = float.IsFinite(shieldHealth) ? Math.Clamp(shieldHealth, 0f, 1f) : 0f;
        var maxRadius = float.IsFinite(component.LightRadius) ? Math.Max(0f, component.LightRadius) : 0f;
        var maxEnergy = float.IsFinite(component.LightEnergy) ? Math.Max(0f, component.LightEnergy) : 0f;
        _lights.SetColor(component.LightEntity.Value, component.LightColor, light);
        _lights.SetRadius(component.LightEntity.Value, 1.5f + maxRadius * clampedHealth, light);
        _lights.SetEnergy(component.LightEntity.Value, 1f + maxEnergy * clampedHealth, light);

    }
}

public enum ShieldVisualLayers : byte
{
    Shield
}
