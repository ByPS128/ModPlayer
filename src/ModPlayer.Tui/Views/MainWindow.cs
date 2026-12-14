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

    private readonly IApplication app;
    private readonly PlaybackSession session;
    private readonly BrowserView browser;
    private readonly PlayerView player;
    private readonly object? refreshTimeout;

    public MainWindow(IApplication app, PlaybackSession session, StartLocation start)
    {
        this.app = app;
        this.session = session;
        Title = "ModPlayer";

        browser = new BrowserView(
            session,
            start.Directory,
            start.File) { X = 0, Y = 0, Width = Dim.Fill(), Height = Dim.Fill() };
        player = new PlayerView(session) { X = 0, Y = 0, Width = Dim.Fill(), Height = Dim.Fill(), Visible = false };
        browser.SongChosen += OnSongChosen;
        Add(browser, player);

        refreshTimeout = app.AddTimeout(RefreshInterval, OnRefresh);
        if (start.File is not null)
        {
            browser.PlaySelected();
        }
    }

    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.S.WithCtrl && player.Visible && session.Export is { } export)
        {
            var path = Path.ChangeExtension(session.CurrentFile!, ".mod");
            if (string.Equals(path, session.CurrentFile, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Query(app, "Export failed", "The source already has a .mod extension.", "OK");
                return true;
            }

            var overwrite = File.Exists(path);
            if (overwrite && MessageBox.Query(app, "Replace existing MOD?", path, "Cancel", "Replace") != 1)
            {
                return true;
            }

            try
            {
                export.Save(path, overwrite);
                MessageBox.Query(app, "Export complete", path, "OK");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                MessageBox.Query(app, "Export failed", exception.Message, "OK");
            }

            return true;
        }

        if (key == Key.Q.WithCtrl)
        {
            app.RequestStop();
            return true;
        }

        if (key == Key.Esc || key == Key.Tab)
        {
            if (player.Visible)
            {
                ShowBrowser();
            }
            else if (key == Key.Tab && session.CurrentSong is not null)
            {
                ShowPlayer();
            }
            else if (key == Key.Esc)
            {
                app.RequestStop();
            }

            return true;
        }

        return base.OnKeyDown(key);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && refreshTimeout is not null)
        {
            app.RemoveTimeout(refreshTimeout);
        }

        base.Dispose(disposing);
    }

    private void OnSongChosen(object? sender, SongChosenEventArgs e)
    {
        if (session.Play(e.Playlist, e.Index))
        {
            ShowPlayer();
        }
        else
        {
            browser.SetNeedsDraw();
        }
    }

    private bool OnRefresh()
    {
        session.Update();
        if (player.Visible)
        {
            player.SetNeedsDraw();
        }

        return true;
    }

    private void ShowPlayer()
    {
        browser.Visible = false;
        player.Visible = true;
        player.SetFocus();
    }

    private void ShowBrowser()
    {
        player.Visible = false;
        browser.Visible = true;
        browser.FocusList();
    }
}
