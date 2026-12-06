using Robust.Shared.Prototypes;

namespace Content.Shared._Stalker.Psyonics.Actions.Meditation;

[RegisterComponent]
public sealed partial class PsyonicsActionMeditationComponent : BasePsyonicsActionComponent
{
    public TimeSpan LastRecovery = TimeSpan.FromSeconds(0f);
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public override EntProtoId ActionId { get; set; } = "ActionPsyonicsMeditation";

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public override int Cost { get; set; } = 0;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public int RecoverPerPeriod { get; set; } = 1;

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public int PeriodSeconds { get; set; } = 1;

    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public bool IsActive = false;
}
