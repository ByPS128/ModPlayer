using ModPlayer.SongLoaders;
using ModPlayer.Tui.Logic;
using ModPlayer.Tui.Views;
using Terminal.Gui.App;

namespace ModPlayer.Tui;

/// <summary>
///     Konzolové UI přehrávače: výběr skladby a obrazovka přehrávání. Argument je cesta ke skladbě nebo složce.
/// </summary>
internal static class Program
{
    public static int Main(string[] args)
    {
        var start = StartLocation.Resolve(args, AppContext.BaseDirectory, Environment.CurrentDirectory);
        if (start is null)
        {
            Console.Error.WriteLine($"Path not found: {args[0]}");
            return 1;
        }

        // Přehrávač žije déle než UI: po zavření okna se zastaví zvukový výstup.
        using var player = new ModPlay { ChannelSamplesEnabled = true };
        var session = new PlaybackSession(player, SongLoader.LoadFromFile);

        using var app = Application.Create();
        app.Init();
        using var window = new MainWindow(app, session, start);
        app.Run(window);
        return 0;
    }
}
