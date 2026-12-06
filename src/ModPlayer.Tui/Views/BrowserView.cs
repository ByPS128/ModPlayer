using System.Collections.ObjectModel;
using ModPlayer.SongLoaders;
using ModPlayer.Tui.Logic;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Attribute = Terminal.Gui.Drawing.Attribute;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Vybraná skladba ke hraní: seznam skladeb, ze kterého se po ní bude pokračovat, a její index v něm.
/// </summary>
internal sealed class SongChosenEventArgs(IReadOnlyList<string> playlist, int index) : EventArgs
{
    public IReadOnlyList<string> Playlist { get; } = playlist;

    public int Index { get; } = index;
}

/// <summary>
///     Výběr skladby: složky a soubory vlevo, informace o vybrané skladbě vpravo (rozhodnutí R23).
/// </summary>
internal sealed class BrowserView : View
{
    private const string HelpText = " Enter play or open   Backspace parent folder   Tab now playing   Esc quit";

    private readonly PlaybackSession _session;
    private readonly ListView _list;
    private readonly SongInfoView _info;
    private readonly Dictionary<string, SongInfo> _infoCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly SongSupport _support = new(SongLoader.LoadFromFile);
    private IReadOnlyList<DirectoryEntry> _entries = Array.Empty<DirectoryEntry>();
    private string _directory;

    public BrowserView(PlaybackSession session, string directory, string? selectFile)
    {
        _session = session;
        _directory = directory;
        CanFocus = true;

        _list = new ListView { X = 0, Y = 0, Width = Dim.Percent(50), Height = Dim.Fill(1) };
        _info = new SongInfoView(session) { X = Pos.Right(_list) + 1, Y = 0, Width = Dim.Fill(), Height = Dim.Fill(1) };
        _list.ValueChanged += (_, _) => ShowSelectedInfo();
        _list.Accepted += (_, _) => ActivateSelected();
        _list.RowRender += OnRowRender;
        Add(_list, _info);

        Open(directory, selectFile);
    }

    public event EventHandler<SongChosenEventArgs>? SongChosen;

    /// <summary>
    ///     Hratelné soubory aktuální složky v pořadí seznamu: z nich se po vybrané skladbě pokračuje.
    /// </summary>
    public IReadOnlyList<string> Files => _entries
        .Where(entry => entry is { Kind: DirectoryEntryKind.File, IsSupported: true })
        .Select(entry => entry.Path)
        .ToList();

    /// <summary>
    ///     Spustí skladbu, kterou výběr ukazuje (start s cestou ke skladbě v příkazové řádce).
    /// </summary>
    public void PlaySelected()
    {
        ActivateSelected();
    }

    public void FocusList()
    {
        _list.SetFocus();
        _info.SetNeedsDraw();
    }

    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.Backspace)
        {
            OpenParent();
            return true;
        }

        return base.OnKeyDown(key);
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        // Seznam a informace kreslí podřízená view, tady jen řádek s nápovědou.
        SetAttribute(Palette.Help);
        Move(0, Viewport.Height - 1);
        AddStr(DisplayText.Fit(HelpText, Viewport.Width));
        return true;
    }

    private void Open(string directory, string? selectPath)
    {
        try
        {
            _entries = SongDirectory.List(directory, _support.IsSupported);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Nepřístupná složka (práva, odpojený disk): zůstane se v té předchozí.
            _info.Show(null, $"Cannot open {directory}: {exception.Message}");
            return;
        }

        _directory = directory;
        Title = directory;
        _list.SetSource(new ObservableCollection<string>(_entries.Select(entry => entry.DisplayName)));
        var selected = selectPath is null
            ? -1
            : _entries.ToList().FindIndex(entry => string.Equals(entry.Path, selectPath, StringComparison.OrdinalIgnoreCase));
        if (selected < 0)
        {
            // Bez určené položky první hratelný soubor (ne „..“), ať jde rovnou hrát.
            selected = Math.Max(0, _entries.ToList().FindIndex(entry => entry is { Kind: DirectoryEntryKind.File, IsSupported: true }));
        }

        _list.SelectedItem = _entries.Count > 0 ? selected : null;
        ShowSelectedInfo();
    }

    private void OpenParent()
    {
        var parent = Directory.GetParent(_directory);
        if (parent is not null)
        {
            Open(parent.FullName, _directory);
        }
    }

    private void ActivateSelected()
    {
        if (_list.SelectedItem is not { } index || index < 0 || index >= _entries.Count)
        {
            return;
        }

        var entry = _entries[index];
        switch (entry.Kind)
        {
            case DirectoryEntryKind.Parent:
                OpenParent();
                break;
            case DirectoryEntryKind.Directory:
                Open(entry.Path, null);
                break;
            default:
                // Nepodporovaný soubor se nehraje; proč, ukazují informace vpravo.
                if (entry.IsSupported)
                {
                    var files = Files;
                    SongChosen?.Invoke(this, new SongChosenEventArgs(files, files.ToList().IndexOf(entry.Path)));
                }

                break;
        }
    }

    /// <summary>
    ///     Nepodporované soubory šedě na pozadí seznamu; vybraný řádek si nechá barvu výběru.
    /// </summary>
    private void OnRowRender(object? sender, ListViewRowEventArgs e)
    {
        if (e.Row < 0 || e.Row >= _entries.Count || _entries[e.Row].IsSupported || e.Row == _list.SelectedItem)
        {
            return;
        }

        var normal = _list.GetAttributeForRole(VisualRole.Normal);
        e.RowAttribute = new Attribute(new Color(ColorName16.DarkGray), normal.Background);
    }

    private void ShowSelectedInfo()
    {
        if (_list.SelectedItem is not { } index || index < 0 || index >= _entries.Count || _entries[index].Kind != DirectoryEntryKind.File)
        {
            _info.Show(null, null);
            return;
        }

        var path = _entries[index].Path;
        if (_infoCache.TryGetValue(path, out var info) is false)
        {
            info = SongInfo.Load(path, SongLoader.LoadFromFile);
            _infoCache[path] = info;
        }

        _info.Show(info, null);
    }
}
