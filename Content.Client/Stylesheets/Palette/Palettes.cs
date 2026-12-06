namespace Content.Client.Stylesheets.Palette;

/// <summary>
///     Stores all style palettes in one accessible location
/// </summary>
/// <remarks>
///     Technically not limited to only colors, can store like, standard padding amounts, and font sizes, maybe?
/// </remarks>
public static class Palettes
{
    // muted tones (Metro 2033 bunker steel & olive)
    public static readonly ColorPalette Navy = ColorPalette.FromHexBase("#363B35", lightnessShift: 0.04f, chromaShift: 0.003f);
    public static readonly ColorPalette Cyan = ColorPalette.FromHexBase("#2E3834", lightnessShift: 0.04f, chromaShift: 0.003f);
    public static readonly ColorPalette Slate = ColorPalette.FromHexBase("#292C28");
    public static readonly ColorPalette Neutral = ColorPalette.FromHexBase("#454843");

    // status tones
    public static readonly ColorPalette Red = ColorPalette.FromHexBase("#b62124", chromaShift: 0.02f);
    public static readonly ColorPalette Amber = ColorPalette.FromHexBase("#c18e36");
    public static readonly ColorPalette Green = ColorPalette.FromHexBase("#3c854a");
    public static readonly StatusPalette Status = new([Red.Base, Amber.Base, Green.Base]);

    // highlight tones (Nixie amber / brass)
    public static readonly ColorPalette Gold = ColorPalette.FromHexBase("#D4953A");
    public static readonly ColorPalette Maroon = ColorPalette.FromHexBase("#9b2236");

    // Intended to be used with `ModulateSelf` to darken / lighten something
    public static readonly ColorPalette AlphaModulate = ColorPalette.FromHexBase("#ffffff");

}
