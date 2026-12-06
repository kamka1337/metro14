using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Shared.ContentPack;
using Robust.Shared.Timing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Content.Client._Metro.UserInterface;

/// <summary>
/// Loads and applies the custom Metro 2033 tactical cursor across the world and UI controls.
/// </summary>
public sealed partial class MetroCursorUIController : UIController
{
    [Dependency] private IClyde _clyde = default!;
    [Dependency] private IResourceManager _res = default!;

    private const string CursorPath = "/Textures/_Metro/Interface/Cursors/metro_cursor.png";
    private ICursor? _metroCursor;

    public override void Initialize()
    {
        base.Initialize();

        if (!_res.TryContentFileRead(CursorPath, out var stream))
            return;

        using (stream)
        {
            using var image = Image.Load<Rgba32>(stream);
            _metroCursor = _clyde.CreateCursor(image, new Vector2i(1, 1));
        }

        UIManager.WorldCursor = _metroCursor;
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (_metroCursor == null)
            return;

        if (UIManager.CurrentlyHovered is { DefaultCursorShape: Control.CursorShape.Arrow, CustomCursorShape: null } hovered)
        {
            hovered.CustomCursorShape = _metroCursor;
        }
    }
}
