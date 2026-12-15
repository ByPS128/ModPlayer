using ModPlayer.Cli;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Playback;

public sealed class CliEqualizerTests
{
    // První stisk klávesy po načtení předvolby musí vycházet z aktuálního zisku a zachovat ostatní pásma.
    [Theory]
    [InlineData(ConsoleKey.W, 17f)]
    [InlineData(ConsoleKey.S, 15f)]
    [InlineData(ConsoleKey.X, 0f)]
    public void AdjustEqualizerGain_FirstKey_ChangesOnlySelectedBand(ConsoleKey key, float expected)
    {
        using var player = PlayerHarness.Prepare(new SongBuilder().Build());
        var preset = new[] { 24f, 16f, -6f, 12f, 19f };
        player.SetEqualizer(preset.Length);
        for (var i = 0; i < preset.Length; i++)
        {
            player.SetEqualizerGain(i, preset[i]);
        }

        Program.AdjustEqualizerGain(player, key).Should().BeTrue();

        preset[1] = expected;
        Enumerable.Range(0, preset.Length).Select(player.GetEqualizerGain).Should().Equal(preset);
    }
}
