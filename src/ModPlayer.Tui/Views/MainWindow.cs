using ModPlayer.Tui.Logic;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;

namespace ModPlayer.Tui.Views;

/// <summary>
///     Hlavní okno: přepíná výběr skladby a obrazovku přehrávání a pravidelně je překresluje podle stavu přehrávače.
/// </summary>
internal sealed class MainWindow : Window
{
    // 25 snímků za sekundu: pattern při speed 6 a 125 BPM mění řádek po 120 ms, VU a osciloskop potřebují víc.
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(40);

    private readonly IApplication _app;
    private readonly PlaybackSession _session;
    private readonly BrowserView _browser;
    private readonly PlayerView _player;
    private readonly object? _refreshTimeout;

    public MainWindow(IApplication app, PlaybackSession session, StartLocation start)
    {
        _app = app;
        _session = session;
        Title = "ModPlayer";

        _browser = new BrowserView(session, start.Directory, start.File) { X = 0, Y = 0, Width = Dim.Fill(), Height = Dim.Fill() };
        _player = new PlayerView(session) { X = 0, Y = 0, Width = Dim.Fill(), Height = Dim.Fill(), Visible = false };
        _browser.SongChosen += OnSongChosen;
        Add(_browser, _player);

        _refreshTimeout = app.AddTimeout(RefreshInterval, OnRefresh);
        if (start.File is not null)
        {
            _browser.PlaySelected();
        }
    }

    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.Q.WithCtrl)
        {
            _app.RequestStop();
            return true;
        }

        if (key == Key.Esc || key == Key.Tab)
        {
            if (_player.Visible)
            {
                ShowBrowser();
            }
            else if (key == Key.Tab && _session.CurrentSong is not null)
            {
                ShowPlayer();
            }
            else if (key == Key.Esc)
            {
                _app.RequestStop();
            }

            return true;
        }

        return base.OnKeyDown(key);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _refreshTimeout is not null)
        {
            _app.RemoveTimeout(_refreshTimeout);
        }

        base.Dispose(disposing);
    }

    private void OnSongChosen(object? sender, SongChosenEventArgs e)
    {
        if (_session.Play(e.Playlist, e.Index))
        {
            ShowPlayer();
        }
        else
        {
            _browser.SetNeedsDraw();
        }
    }

    private bool OnRefresh()
    {
        _session.Update();
        if (_player.Visible)
        {
            _player.SetNeedsDraw();
        }

        return true;
    }

    private void ShowPlayer()
    {
        _browser.Visible = false;
        _player.Visible = true;
        _player.SetFocus();
    }

    private void ShowBrowser()
    {
        _player.Visible = false;
        _browser.Visible = true;
        _browser.FocusList();
    }
}
