using ModPlayer.Models;
using ModPlayer.Tui.Logic;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Obrazovka přehrávání: hlavička se stavem, VU a osciloskop kanálů, pattern s hraným řádkem uprostřed, nástroje
///     a ekvalizér. Kreslí se celá z jednoho snímku přehrávání, který odpovídá právě slyšenému místu.
/// </summary>
internal sealed class PlayerView : View
{
    private const int HeaderHeight = 4;
    private const int RowNumberWidth = 4; // „37 │“

    // Čísla řádků i vpravo („│ 37“, rozhodnutí R42); svislá čára zabere mezeru za posledním kanálem.
    private const int RightRowNumberWidth = 3;
    private const int ChannelWidth = PatternCellFormatter.CellWidth + 1;
    private const int ScopeHeight = 3;
    private const int InstrumentsWidth = 28;
    private const int MeterSamples = 882; // 20 ms při 44,1 kHz
    // 5,8 ms při 44,1 kHz: na 20 bodů šířky je pak vidět tvar vlny, delší okno se slije do šumu.
    private const int ScopeSamples = 256;
    private const string MeterBlocks = " ▏▎▍▌▋▊▉█";

    private const string HelpText =
        " Space pause  ←→ order  ↑↓ volume  1-9 0 channels  PgUp/Dn page  R repeat  I interpolation  E EQ  S patterns  N P song  Esc list  Ctrl+Q quit";

    private const string EqualizerHelpText = " ↑↓ band  ←→ gain  0 reset  Enter on/off  E or Esc close";

    private readonly PlaybackSession session;
    private readonly short[] samples = new short[Math.Max(MeterSamples, ScopeSamples)];
    private int firstChannel;

    // Výchozí je plynulé navázání patternů (rozhodnutí R38), klávesa S přepíná na klasický styl a zpět.
    private PatternViewMode patternMode = PatternViewMode.Sticky;

    public PlayerView(PlaybackSession session)
    {
        this.session = session;
        CanFocus = true;
    }

    /// <summary>
    ///     Je otevřený panel ekvalizéru (šipky pak ovládají ekvalizér, ne pozici ve skladbě).
    /// </summary>
    public bool EqualizerOpen { get; private set; }

    protected override bool OnKeyDown(Key key)
    {
        if (EqualizerOpen && HandleEqualizerKey(key) || HandlePlayerKey(key))
        {
            SetNeedsDraw();
            return true;
        }

        return base.OnKeyDown(key);
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var width = Viewport.Width;
        var height = Viewport.Height;
        for (var line = 0; line < height; line++)
        {
            Put(0, line, new string(' ', width), Palette.Background);
        }

        var song = session.CurrentSong;
        if (song is null)
        {
            Put(1, 1, "Nothing is playing. Esc returns to the song list.", Palette.Label);
            return true;
        }

        var player = session.Player;
        var snapshot = player.GetPlaybackSnapshot();
        var showInstruments = width >= RowNumberWidth + ChannelWidth * Math.Min(song.NumberOfTracks, 4) + RightRowNumberWidth + InstrumentsWidth + 1;
        var channelsWidth = showInstruments
            ? width - InstrumentsWidth - 1
            : width;
        var visibleChannels = Math.Clamp(
            (channelsWidth - RowNumberWidth - RightRowNumberWidth) / ChannelWidth,
            1,
            song.NumberOfTracks);
        firstChannel = Math.Clamp(firstChannel, 0, song.NumberOfTracks - visibleChannels);

        DrawHeader(song, snapshot, width);
        var y = HeaderHeight + 1;
        DrawChannels(song, snapshot, visibleChannels, y);
        y += 3 + ScopeHeight;
        Put(0, y, new string('─', channelsWidth), Palette.Dim);
        y++;

        var patternHeight = height - 1 - y;
        if (EqualizerOpen)
        {
            DrawEqualizer(y, channelsWidth, patternHeight);
        }
        else
        {
            DrawPattern(song, snapshot, visibleChannels, y, patternHeight);
        }

        if (showInstruments)
        {
            DrawInstruments(song, snapshot, channelsWidth + 1, HeaderHeight + 1, height - 2 - HeaderHeight);
        }

        var help = session.Export is null
            ? HelpText
            : " Ctrl+S export MOD " + HelpText;
        Put(
            0,
            height - 1,
            DisplayText.Fit(EqualizerOpen ? EqualizerHelpText : help, width),
            Palette.Help);
        return true;
    }

    private bool HandlePlayerKey(Key key)
    {
        var song = session.CurrentSong;
        if (key == Key.Space)
        {
            session.TogglePause();
        }
        else if (key == Key.CursorRight)
        {
            session.NextOrder();
        }
        else if (key == Key.CursorLeft)
        {
            session.PreviousOrder();
        }
        else if (key == Key.CursorUp)
        {
            session.ChangeMasterVolume(PlaybackSession.VolumeStep);
        }
        else if (key == Key.CursorDown)
        {
            session.ChangeMasterVolume(-PlaybackSession.VolumeStep);
        }
        else if (key == Key.PageDown)
        {
            firstChannel++;
        }
        else if (key == Key.PageUp)
        {
            firstChannel = Math.Max(0, firstChannel - 1);
        }
        else if (key.IsCtrl || key.IsAlt || key.AsRune.Value == 0)
        {
            return false;
        }
        else
        {
            var character = char.ToLowerInvariant((char) key.AsRune.Value);
            var digit = PlayerKeys.DigitOf(character);
            switch (character)
            {
                case ',':
                    session.ChangeStereoPan(-PlaybackSession.StereoPanStep);
                    break;
                case '.':
                    session.ChangeStereoPan(PlaybackSession.StereoPanStep);
                    break;
                case 'r':
                    session.ToggleRepeat();
                    break;
                case 'm':
                    session.CycleOutputMode();
                    break;
                case 'f':
                    session.ToggleSampleRate();
                    break;
                case 'i':
                    session.ToggleResampling();
                    break;
                case 'e':
                    EqualizerOpen = true;
                    break;
                case 's':
                    patternMode = patternMode == PatternViewMode.Sticky
                        ? PatternViewMode.Classic
                        : PatternViewMode.Sticky;
                    break;
                case 'n':
                    session.NextSong();
                    break;
                case 'p':
                    session.PreviousSong();
                    break;
                default:
                    if (digit == 0)
                    {
                        session.TurnOnAllChannels();
                    }
                    else if (digit is not null && song is not null)
                    {
                        session.ToggleChannel(firstChannel + digit.Value - 1);
                    }
                    else
                    {
                        return false;
                    }

                    break;
            }
        }

        return true;
    }

    private bool HandleEqualizerKey(Key key)
    {
        if (key == Key.CursorUp)
        {
            session.SelectEqualizerBand(-1);
        }
        else if (key == Key.CursorDown)
        {
            session.SelectEqualizerBand(1);
        }
        else if (key == Key.CursorLeft)
        {
            session.ChangeEqualizerGain(-PlaybackSession.EqualizerGainStep);
        }
        else if (key == Key.CursorRight)
        {
            session.ChangeEqualizerGain(PlaybackSession.EqualizerGainStep);
        }
        else if (key == Key.Enter)
        {
            session.ToggleEqualizer();
        }
        else if (key == Key.Esc || key.NoShift == Key.E)
        {
            EqualizerOpen = false;
        }
        else if (key.IsCtrl is false && key.AsRune.Value != 0 && PlayerKeys.DigitOf((char) key.AsRune.Value) == 0)
        {
            session.ResetEqualizerGain();
        }
        else
        {
            return false;
        }

        return true;
    }

    private void DrawHeader(Song song, PlaybackSnapshot? snapshot, int width)
    {
        var player = session.Player;
        var fileName = Path.GetFileName(session.CurrentFile ?? string.Empty);
        var songNumber = $"song {session.CurrentIndex + 1}/{session.Playlist.Count}";
        Put(0, 0, DisplayText.Fit($" {fileName}", width), Palette.Title);
        Put(
            fileName.Length + 3,
            0,
            $"{DisplayText.Clean(song.Name)}   {song.SourceFormat} {DisplayText.Clean(song.Mark)}   {song.NumberOfTracks} channels",
            Palette.Value);
        Put(Math.Max(0, width - songNumber.Length - 1), 0, songNumber, Palette.Label);

        var order = snapshot?.Order ?? 0;
        var position = $" Order {order:D3}/{song.Length - 1:D3}   Pattern {snapshot?.Pattern ?? song.Orders[0]:D2}   Row {snapshot?.Row ?? 0:D2}   " +
                       $"Speed {snapshot?.Speed ?? 6}   BPM {snapshot?.BeatsPerMinute ?? 125}";
        var time = $"{DisplayText.Time(snapshot?.SongTime ?? TimeSpan.Zero)} / {DisplayText.Time(player.SongDuration)} ";
        Put(0, 1, position, Palette.Value);
        Put(Math.Max(0, width - time.Length), 1, time, Palette.Value);

        var progress = player.SongDuration is { } duration && duration > TimeSpan.Zero && snapshot is not null
            ? Math.Clamp(snapshot.SongTime / duration, 0, 1)
            : 0;
        var barWidth = Math.Max(0, width - 2);
        var filled = (int) Math.Round(progress * barWidth);
        Put(1, 2, new string('█', filled) + new string('·', barWidth - filled), Palette.Progress);

        var settings = $" Volume [{DisplayText.LevelBar(player.MasterVolume, SongConstants.VolumeMax, 16)}] {player.MasterVolume}/{SongConstants.VolumeMax}   " +
                       $"[I] Interpolation {OnOff(player.ResamplingEnabled)}   Repeat {OnOff(player.RepeatSong)}   Equalizer {OnOff(player.EqualizerEnabled)}   " +
                       $"Patterns {(patternMode == PatternViewMode.Sticky ? "sticky" : "classic")}";
        if (session.StatusMessage is { } message)
        {
            Put(0, 3, $" {message}", Palette.Warning);
        }
        else
        {
            Put(0, 3, settings, Palette.Label);
        }

        var mode = session.OutputMode == ChannelsVariation.StereoPan
            ? "Stereo pan"
            : session.OutputMode.ToString();
        var output = $" [M] {mode}   [F] {session.SampleRate} Hz";
        Put(0, 4, output, Palette.Value);
        var x = output.Length + 3;
        if (player.IsPaused)
        {
            Put(x, 4, "PAUSED", Palette.Warning);
            x += 9;
        }

        if (session.OutputMode == ChannelsVariation.StereoPan)
        {
            var pan = DisplayText.LevelBar(player.StereoPan, 100, 10);
            Put(x, 4, $"[,] [.] Pan [{pan}] {player.StereoPan}/100", Palette.Label);
        }
    }

    private void DrawChannels(Song song, PlaybackSnapshot? snapshot, int visibleChannels, int y)
    {
        var player = session.Player;
        var fullScale = ChannelScope.FullScale(player.MasterVolume);
        Put(0, y + 2 + ScopeHeight, "Per", Palette.Label);
        for (var i = 0; i < visibleChannels; i++)
        {
            var track = firstChannel + i;
            var x = RowNumberWidth + i * ChannelWidth;
            var isOn = player.IsChannelOn(track);

            // Klávesa 1 až 9 přepíná viditelné kanály; po posunu stránky kanálů se proto ukáže, která patří kterému.
            var label = firstChannel == 0
                ? $"Ch {track + 1}"
                : $"{i + 1}=Ch {track + 1}";
            label = isOn
                ? label
                : label + " off";
            Put(x, y, DisplayText.Fit(label, PatternCellFormatter.CellWidth), isOn ? Palette.Value : Palette.Dim);

            var meter = samples.AsSpan(0, MeterSamples * session.SampleRate / PlaybackSession.DefaultSampleRate);
            player.CopyChannelSamples(track, meter);
            var level = ChannelScope.PeakLevel(meter, fullScale);
            Put(
                x,
                y + 1,
                MeterBar(level, PatternCellFormatter.CellWidth),
                level < 0.6 ? Palette.MeterLow : level < 0.85 ? Palette.MeterMid : Palette.MeterHigh);

            var scope = samples.AsSpan(0, ScopeSamples * session.SampleRate / PlaybackSession.DefaultSampleRate);
            player.CopyChannelSamples(track, scope);
            var lines = ChannelScope.Render(scope, PatternCellFormatter.CellWidth, ScopeHeight, fullScale);
            for (var line = 0; line < lines.Length; line++)
            {
                Put(x, y + 2 + line, lines[line], isOn ? Palette.Scope : Palette.Dim);
            }

            if (snapshot is not null)
            {
                var channel = snapshot.Channels[track];
                var periods = channel.BasePeriod == channel.Period
                    ? channel.Period.ToString()
                    : $"{channel.BasePeriod}→{channel.Period}";
                Put(x, y + 2 + ScopeHeight, DisplayText.Fit(periods, PatternCellFormatter.CellWidth), Palette.Value);
            }
        }

        if (song.NumberOfTracks > visibleChannels)
        {
            Put(0, y, $"{firstChannel + 1}-{firstChannel + visibleChannels}", Palette.Dim);
        }
    }

    private void DrawPattern(Song song, PlaybackSnapshot? snapshot, int visibleChannels, int top, int height)
    {
        if (height <= 0)
        {
            return;
        }

        var middle = height / 2;
        var lines = PatternLayout.Build(song, snapshot, middle, height - middle - 1, patternMode);
        for (var line = 0; line < lines.Count; line++)
        {
            if (lines[line] is not { } patternLine)
            {
                continue;
            }

            var y = top + line;
            var rightX = RowNumberWidth + visibleChannels * ChannelWidth - 1;
            if (patternLine.IsCurrent)
            {
                Put(0, y, new string(' ', rightX + 1 + RightRowNumberWidth), Palette.CurrentRow);
            }

            // Řádek 00 a cíl skoku v plynulém stylu mají červené číslo vlevo i vpravo (značka napojení jako v Open
            // Cubic Playeru).
            var rowNumberColor = patternLine.IsJunction
                ? Palette.Junction
                : patternLine.IsCurrent
                    ? Palette.CurrentRow
                    : Palette.Dim;
            var separatorColor = patternLine.IsCurrent
                ? Palette.CurrentRow
                : Palette.Dim;
            Put(0, y, $"{patternLine.Row:D2}", rowNumberColor);
            Put(2, y, " │", separatorColor);
            var notes = song.Patterns[patternLine.Pattern].Row[patternLine.Row].Note;
            for (var i = 0; i < visibleChannels; i++)
            {
                var track = firstChannel + i;
                DrawCell(
                    notes[track],
                    RowNumberWidth + i * ChannelWidth,
                    y,
                    patternLine.IsCurrent,
                    session.Player.IsChannelOn(track));
            }

            Put(rightX, y, "│ ", separatorColor);
            Put(rightX + 2, y, $"{patternLine.Row:D2}", rowNumberColor);
        }
    }

    private void DrawCell(NoteData note, int x, int y, bool isCurrent, bool isOn)
    {
        var text = PatternCellFormatter.Format(note);
        if (isCurrent || isOn is false)
        {
            Put(x, y, text, isCurrent ? Palette.CurrentRow : Palette.Dim);
            return;
        }

        // „C-2 01 C40“: nota, nástroj a efekt každý svou barvou, prázdné části tlumeně.
        Put(x, y, text[..3], text.StartsWith(NoteNames.NoNote) ? Palette.Dim : Palette.Note);
        Put(x + 4, y, text.Substring(4, 2), note.InstrumentNumber > 0 ? Palette.Instrument : Palette.Dim);
        Put(x + 7, y, text.Substring(7, 3), text[7] == '.' ? Palette.Dim : Palette.Effect);
    }

    private void DrawInstruments(Song song, PlaybackSnapshot? snapshot, int x, int top, int height)
    {
        Put(x, top, "Instruments", Palette.Title);
        var playing = snapshot?.Channels
            .Where(channel => channel.IsOn && channel.Volume > 0)
            .Select(channel => channel.InstrumentNumber)
            .ToHashSet() ?? new HashSet<int>();
        for (var number = 1; number < song.InstrumentsCount && number < height; number++)
        {
            var name = DisplayText.Clean(song.Instruments[number]?.Name);
            Put(
                x,
                top + number,
                DisplayText.Fit($"{number:X2} {name}", InstrumentsWidth),
                playing.Contains(number) ? Palette.Selected : Palette.Label);
        }
    }

    private void DrawEqualizer(int top, int width, int height)
    {
        var player = session.Player;
        Put(1, top, $"Equalizer {OnOff(player.EqualizerEnabled)}", Palette.Title);
        const int barHalf = 12;
        for (var band = 0; band < player.EqualizerBandsCount && band + 2 < height; band++)
        {
            var gain = player.GetEqualizerGain(band);
            var frequency = player.GetEqualizerBandFrequency(band);
            var frequencyText = frequency >= 1000
                ? $"{frequency / 1000:0.0} kHz"
                : $"{frequency:0} Hz";
            var steps = (int) Math.Round(gain / PlaybackSession.EqualizerMaxGain * barHalf);
            var bar = new char[barHalf * 2 + 1];
            for (var i = 0; i < bar.Length; i++)
            {
                var offset = i - barHalf;
                bar[i] = offset == 0
                    ? '│'
                    : (offset < 0 && offset >= steps) || (offset > 0 && offset <= steps)
                        ? '■'
                        : '·';
            }

            var selected = band == session.SelectedEqualizerBand;
            var line = $"{(selected ? "▶" : " ")} {frequencyText,9}  {new string(bar)}  {gain:+0.0;-0.0;0.0} dB";
            Put(1, top + 2 + band, DisplayText.Fit(line, width - 2), selected ? Palette.Selected : Palette.Value);
        }
    }

    /// <summary>
    ///     Vodorovný sloupec VU s osminovými dílky (▏▎▍▌▋▊▉█).
    /// </summary>
    private static string MeterBar(double level, int width)
    {
        var eighths = (int) Math.Round(level * width * 8);
        var bar = new char[width];
        for (var i = 0; i < width; i++)
        {
            var cell = Math.Clamp(eighths - i * 8, 0, 8);
            bar[i] = MeterBlocks[cell];
        }

        return new string(bar);
    }

    private static string OnOff(bool value)
    {
        return value
            ? "on"
            : "off";
    }

    private void Put(int x, int y, string text, Attribute attribute)
    {
        var width = Viewport.Width;
        if (y < 0 || y >= Viewport.Height || x < 0 || x >= width || text.Length == 0)
        {
            return;
        }

        SetAttribute(attribute);
        Move(x, y);
        AddStr(text.Length > width - x ? text[..(width - x)] : text);
    }
}
