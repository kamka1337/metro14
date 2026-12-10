using Robust.Shared.GameStates;

namespace Content.Shared._Stalker.Bands;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class BandsComponent : Component
{
    /// <summary>
    /// Основная иконка (нашивка) группировки, отображаемая над персонажем (например, fourth).
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public string BandStatusIcon = string.Empty;

    /// <summary>
    /// Дополнительная/альтернативная иконка группировки или ранга.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public string AltBand = string.Empty;

    /// <summary>
    /// Название группировки.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public string BandName = string.Empty;

    /// <summary>
    /// Видит ли владелец компонента нашивки других персонажей.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool CanSee = true;
}
