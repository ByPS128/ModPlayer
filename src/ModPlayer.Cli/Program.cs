using ModPlayer.SongLoaders;
using NAudio.Wave;

namespace ModPlayer.Cli;

public sealed class Program
{
    // Složka pro export skladby do WAV a pro nástroje; když chybí, založí se.
    private const string OutputDirectory = "C:\\temp\\";

    //private static string modFileNameToPlay = "Mods\\boesen.mod";
    //private static string modFileNameToPlay = "Mods\\big_time_sensuality.mod";
    //private static string modFileNameToPlay = "Mods\\chaos_engine_title.mod";
    //private static string modFileNameToPlay = "Mods\\cndmcrrp.mod";
    //private static string modFileNameToPlay = "Mods\\space_debris.mod";
    private static string modFileNameToPlay = "Mods\\klisje.mod";
    //private static string modFileNameToPlay = "Mods\\lotus2-title.mod";
    //private static string modFileNameToPlay = "Mods\\loader.mod";
    //private static string modFileNameToPlay = "Mods\\loadsong.mod";
    //private static string modFileNameToPlay = "Mods\\sahara.mod";
    //private static string modFileNameToPlay = "Mods\\testlast.mod";
    //private static string modFileNameToPlay = "Mods\\brimble-superfrog-title.mod";
    //private static string modFileNameToPlay = "Mods\\lethald2.mod";
    //private static string modFileNameToPlay = "Mods\\desert1.mod";
    //private static string modFileNameToPlay = "Mods\\desert2.mod";
    //private static string modFileNameToPlay = "Mods\\desert3.mod";
    //private static string modFileNameToPlay = "Mods\\the_loop_-_loader.mod";
    //private static string modFileNameToPlay = "Mods\\tequila.mod";
    //private static string modFileNameToPlay = "Mods\\TestFiles\\Vibrato\\vibrato-04.mod";
    //private static string modFileNameToPlay = "Mods\\TestFiles\\FastTracker\\8_belle-helene-8ch.md8";
    //private static string modFileNameToPlay = "Mods\\TestFiles\\FastTracker\\pitzdahero-6ch).ft";
    //private static string modFileNameToPlay = "Mods\\TestFiles\\LaxityTracker2\\HiddenPart.unic";

    private static readonly BandControl[] BandControls =
    [
        new(ConsoleKey.Q, ConsoleKey.A, ConsoleKey.Y),
        new(ConsoleKey.W, ConsoleKey.S, ConsoleKey.X),
        new(ConsoleKey.E, ConsoleKey.D, ConsoleKey.C),
        new(ConsoleKey.R, ConsoleKey.F, ConsoleKey.V),
        new(ConsoleKey.T, ConsoleKey.G, ConsoleKey.B)
    ];

    public static async Task Main(string[] args)
    {
        Console.WriteLine("\n\n\nMod Player\n");
        try
        {
            if (DetermineIfParameterPresent(args, "-writefile"))
            {
                Directory.CreateDirectory(OutputDirectory);
                var wavModFileName = Path.Combine(OutputDirectory, Path.GetFileName(modFileNameToPlay) + ".wav");
                Console.WriteLine($"Temporary output audio file: {wavModFileName}");

                // create a wave file with specified time length.
                await CreateWaveFile(modFileNameToPlay, 2 * 60 * 1000, wavModFileName);
                Console.WriteLine("\n\nWave file created.\n\n");

                return;
            }

            using var cancellationTokenSource = new CancellationTokenSource();
            Console.CancelKeyPress += (sender, e) =>
            {
                e.Cancel = true;
                cancellationTokenSource.Cancel(); // Indicates that cancellation has been requested
                Console.WriteLine("\nTerminating the application...");
            };

            Console.WriteLine("Mod Player started. Press CTRL+C to stop.");

            // Passing a CancellationToken to a running task/loop
            await PlayAudioInfinitely(cancellationTokenSource.Token);
        }
        finally
        {
            Console.WriteLine("Mod Player stopped.");
        }
    }

    private static Task PlayAudioInfinitely(CancellationToken cancellationToken)
    {
        var song = SongLoader.LoadFromFile(modFileNameToPlay);
        song.DescribeSong((item, value) => Console.WriteLine($"{item}: {value}"));

        var numberOfBands = BandControls.Length;
        var modPlayer = new ModPlay();
        modPlayer.PrepareToPlay(song, 44100, 16, ChannelsVariation.StereoPan, 32);
        //modPlayer.PrepareToPlay(song, 22050, 8, ChannelsVariation.StereoPan, 32);
        modPlayer.SetStereoPan(50);
        modPlayer.SetEqualizer(numberOfBands); // Inicializujeme ekvalizér
        modPlayer.SetEqualizerGain(0, 24.0f);
        modPlayer.SetEqualizerGain(1, 16.0f);
        modPlayer.SetEqualizerGain(2, -6.0f);
        modPlayer.SetEqualizerGain(3, 12.0f);
        modPlayer.SetEqualizerGain(4, 19.0f);
        modPlayer.EqualizerEnabled = false;
        SongTools.WriteInstrumentsToFiles(song, OutputDirectory);
        //modPlayer.JumpToOrder(80);
        // modPlayer.TurnOnOffAllChannels(false);
        // modPlayer.TurnOnOffChannel(1, true);
        modPlayer.Play();

        // // A loop that runs until Ctrl+C is caught
        // // This also makes it possible to play the generated audio.
        // while (!cancellationToken.IsCancellationRequested) Thread.Sleep(100); // A short pause to make the loop cycle more CPU friendly

        // A loop that runs until Ctrl+C is caught
        while (!cancellationToken.IsCancellationRequested)
        {
            if (modPlayer.EqualizerBandsCount > 0 && Console.KeyAvailable)
            {
                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.Tab)
                {
                    // Přepnutí stavu ekvalizéru
                    modPlayer.EqualizerEnabled = !modPlayer.EqualizerEnabled;
                    Console.WriteLine($"Equalizer {(modPlayer.EqualizerEnabled ? "enabled" : "disabled")}");
                }

                if (modPlayer.EqualizerEnabled is false)
                {
                    // Pokud je ekvalizér zakázán, neprovádíme žádné změny
                    Thread.Sleep(100);
                    continue;
                }

                if (AdjustEqualizerGain(modPlayer, key))
                {
                    var gains = Enumerable.Range(0, numberOfBands).Select(modPlayer.GetEqualizerGain);
                    Console.WriteLine($"Gains: [{string.Join(", ", gains)}]");
                }
            }
            else
            {
                // Pokud klávesa není stisknuta, kontrolujeme čas a provádíme krátkou pauzu
                Thread.Sleep(100);
            }
        }

        return Task.CompletedTask;
    }

    internal static bool AdjustEqualizerGain(IModPlayer player, ConsoleKey key)
    {
        for (var i = 0; i < BandControls.Length; i++)
        {
            var control = BandControls[i];
            if (key == control.UpKey)
            {
                player.SetEqualizerGain(i, Math.Min(24f, player.GetEqualizerGain(i) + 1f));
            }
            else if (key == control.DownKey)
            {
                player.SetEqualizerGain(i, Math.Max(-24f, player.GetEqualizerGain(i) - 1f));
            }
            else if (key == control.ResetKey)
            {
                player.SetEqualizerGain(i, 0f);
            }
            else
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool DetermineIfParameterPresent(string[]? args, string parameterName)
    {
        if (args is null || args.Length == 0)
        {
            return false;
        }

        return args
            .Where(i => !string.IsNullOrWhiteSpace(i) && i.StartsWith("-"))
            .Any(i => string.Equals(i, parameterName, StringComparison.OrdinalIgnoreCase));
    }

    private static Task CreateWaveFile(string modFileName, int milliseconds, string fileName)
    {
        var song = SongLoader.LoadFromFile(modFileNameToPlay);
        var modPlayer = new ModPlay();
        modPlayer.PrepareToPlay(song, 44100, 16, ChannelsVariation.StereoPan, 64);

        using var waveOut = new WaveFileWriter(fileName, modPlayer.WaveFormat);
        modPlayer.WriteWaveData(waveOut, milliseconds);

        return Task.CompletedTask;
    }
}
