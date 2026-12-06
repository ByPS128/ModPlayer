using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Output;

/// <summary>
///     Testy přesměrovávají sdílený Console.Out, proto běží samostatně, bez souběhu s ostatními testy.
/// </summary>
[CollectionDefinition(nameof(ConsoleOutputTests), DisableParallelization = true)]
public sealed class ConsoleOutputCollection;

[Collection(nameof(ConsoleOutputTests))]
public sealed class ConsoleOutputTests
{
    // Přehrávač je knihovna: renderování zvuku nesmí nic psát do konzole aplikace. Chrání proti ladicím tečkám,
    // které Read vypisoval při každém volání, i při exportu do WAV.
    [Fact]
    public void ReadAndWriteWaveData_WriteNothingToConsole()
    {
        var song = new SongBuilder()
            .WithInstrument(1, SongBuilder.SquareWave(512), loopLength: 512)
            .WithNote(row: 0, track: 0, period: 428, instrument: 1)
            .Build();
        var player = PlayerHarness.Prepare(song);
        var console = new StringWriter();
        var originalConsole = Console.Out;
        Console.SetOut(console);
        try
        {
            PlayerHarness.RenderTicks(player, 12);
            player.WriteWaveData(Stream.Null, 500);
        }
        finally
        {
            Console.SetOut(originalConsole);
        }

        console.ToString().Should().BeEmpty();
    }
}
