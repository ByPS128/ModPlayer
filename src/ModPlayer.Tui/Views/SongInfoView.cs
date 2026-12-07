using ModPlayer.Tui.Logic;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Informace o skladbě vybrané ve výběru a o tom, co právě hraje.
/// </summary>
internal sealed class SongInfoView : View
{
    private readonly PlaybackSession session;
    private SongInfo? info;
    private string? message;

    public SongInfoView(PlaybackSession session)
    {
        this.session = session;
    }

    public void Show(SongInfo? info, string? message)
    {
        this.info = info;
        this.message = message;
        SetNeedsDraw();
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var width = Viewport.Width;
        for (var y = 0; y < Viewport.Height; y++)
        {
            Put(0, y, new string(' ', width), Palette.Background);
        }

        var line = 0;
        if (session.CurrentFile is { } playing)
        {
            var state = session.Player.IsPaused
                ? "Paused"
                : "Playing";
            Put(0, line++, $"{state}: {Path.GetFileName(playing)}", Palette.Title);
            line++;
        }

        if (message is not null)
        {
            Put(0, line++, message, Palette.Warning);
        }

        if (info is null)
        {
            return true;
        }

        Put(0, line++, info.FileName, Palette.Value);
        if (info.Error is not null)
        {
            Put(0, line, $"Cannot play: {info.Error}", Palette.Warning);
            return true;
        }

        Put(0, line++, $"Title     {info.Title}", Palette.Label);
        Put(0, line++, $"Format    {info.Format}", Palette.Label);
        Put(0, line++, $"Channels  {info.Channels}", Palette.Label);
        Put(0, line++, $"Orders    {info.Orders}   Patterns {info.Patterns}", Palette.Label);
        Put(0, line++, $"Duration  {DisplayText.Time(info.Duration)}", Palette.Label);
        line++;
        foreach (var instrument in info.Instruments)
        {
            Put(0, line++, instrument, Palette.Dim);
        }

        return true;
    }

    private void Put(int x, int y, string text, Attribute attribute)
    {
        if (y < 0 || y >= Viewport.Height || text.Length == 0)
        {
            return;
        }

        SetAttribute(attribute);
        Move(x, y);
        AddStr(DisplayText.Fit(text, Viewport.Width - x));
    }
}
