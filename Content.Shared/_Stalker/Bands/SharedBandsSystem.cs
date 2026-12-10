namespace Content.Shared._Stalker.Bands;

public abstract class SharedBandsSystem : EntitySystem
{
    public void SetBand(
        Entity<BandsComponent?> ent,
        string? bandStatusIcon,
        string? bandName = null,
        string? altBand = null)
    {
        if (!Resolve(ent, ref ent.Comp, logMissing: false))
            return;

        ent.Comp.BandStatusIcon = bandStatusIcon ?? string.Empty;
        if (bandName != null)
            ent.Comp.BandName = bandName;

        if (altBand != null)
            ent.Comp.AltBand = altBand;

        Dirty(ent);
    }
}
