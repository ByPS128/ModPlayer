using ModPlayer.Tui.Logic;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Informace o skladbě vybrané ve výběru a o tom, co právě hraje.
/// </summary>
internal sealed class SongInfoView : View
{
    private readonly PlaybackSession _session;
    private SongInfo? _info;
    private string? _message;

    public SongInfoView(PlaybackSession session)
    {
        _session = session;
    }

    public void Show(SongInfo? info, string? message)
    {
        _info = info;
        _message = message;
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
        if (_session.CurrentFile is { } playing)
        {
            var state = _session.Player.IsPaused ? "Paused" : "Playing";
            Put(0, line++, $"{state}: {Path.GetFileName(playing)}", Palette.Title);
            line++;
        }

        if (_message is not null)
        {
            Put(0, line++, _message, Palette.Warning);
        }

        if (_info is null)
        {
            return true;
        }

        Put(0, line++, _info.FileName, Palette.Value);
        if (_info.Error is not null)
        {
            Put(0, line, $"Cannot play: {_info.Error}", Palette.Warning);
            return true;
        }

        Put(0, line++, $"Title     {_info.Title}", Palette.Label);
        Put(0, line++, $"Format    {_info.Format}", Palette.Label);
        Put(0, line++, $"Channels  {_info.Channels}", Palette.Label);
        Put(0, line++, $"Orders    {_info.Orders}   Patterns {_info.Patterns}", Palette.Label);
        Put(0, line++, $"Duration  {DisplayText.Time(_info.Duration)}", Palette.Label);
        line++;
        foreach (var instrument in _info.Instruments)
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
