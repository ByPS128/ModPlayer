using ModPlayer.Models;
using ModPlayer.SongLoaders;
using ModPlayer.Tests.TestData;

namespace ModPlayer.Tests.Effects;

public sealed class TrackerTimingTests
{
    [Theory]
    [InlineData(false, 6, "100100")]
    [InlineData(true, 6, "100100")]
    [InlineData(false, 7, "1001001")]
    [InlineData(true, 7, "1100100")]
    public void Retrigger_ReplaysShortSampleOnExpectedTicks(bool laxity, int speed, string expected)
    {
        // A 64-byte one-shot ends within one tick. Read actual PCM from each tick.
        var song = LoadTimingSong(laxity, 0x93, speed);
        var player = PlayerHarness.Prepare(song);
        var ticks = Enumerable.Range(0, speed).Select(_ => PlayerHarness.RenderTicks(player, 1).Any(b => b != 0));
        ticks.Should().Equal(expected.Select(value => value == '1'));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DelayedNote_KeepsPreviousSampleUntilTickFour(bool laxity)
    {
        var song = LoadTimingSong(laxity, 0, 6);
        var original = song.Instruments[1];
        original.LoopStart = 0;
        original.LoopEnd = original.LoopLength = original.Length;
        Array.Fill(original.Data, (byte)20);
        song.Instruments[2] = original with { Data = Enumerable.Repeat((byte)40, original.Data.Length).ToArray() };
        song.Patterns[0].Row[1].Note[0] = song.Patterns[0].Row[0].Note[0] with
        {
            InstrumentNumber = 2,
            Effect = 14,
            EffectParameters = 0xD4,
            EffectParameterX = 13,
            EffectParameterY = 4
        };

        var player = PlayerHarness.Prepare(song);
        player.ChannelSamplesEnabled = true;
        PlayerHarness.RenderFrames(player, FrameAtTick(laxity, 6));
        var tick = 6;
        foreach (var amplitude in new[] { 20, 20, 20, 20, 40, 40 })
        {
            var count = FrameAtTick(laxity, tick + 1) - FrameAtTick(laxity, tick);
            tick++;
            PlayerHarness.RenderFrames(player, count);
            var samples = new short[count];
            player.CopyChannelSamples(0, samples);
            var dmaDelay = laxity && tick == 11
                ? 19
                : 0;
            samples.Take(dmaDelay).Should().Equal(Enumerable.Repeat((short) 0, dmaDelay));
            samples.Skip(dmaDelay).Should().OnlyContain(value => value == amplitude * 64);
        }
    }

    [Theory]
    [InlineData(true, 12)]
    [InlineData(false, 18)]
    public void PatternDelay_AdvancesAfterFormatSpecificDuration(bool laxity, int ticks)
    {
        var player = PlayerHarness.Prepare(LoadTimingSong(laxity, 0xE2, 6));
        PlayerHarness.RenderTicks(player, ticks);
        player.LastPlayedRow.Should().Be(0);
        PlayerHarness.RenderTicks(player, 1);
        player.LastPlayedRow.Should().Be(1);
    }

    // Na běžném řádku rutiny Kefrens ED0 notu nespustí. EE2 na jiném kanálu posune její nástup do kroku 6.
    // Krátký vzorek dozní během jednoho kroku, takže zvuk prozradí i předčasné nebo opakované spuštění.
    [Theory]
    [InlineData(false, 6, -1)]
    [InlineData(true, 12, 6)]
    public void Laxity_ED0_PlaysOnlyOnTheMeasuredTick(bool extendRow, int rowTicks, int attackTick)
    {
        var song = LoadTimingSong(laxity: true, parameter: 0xD0);
        if (extendRow)
        {
            song.Patterns[0].Row[0].Note[1] = new NoteData
            {
                Effect = 14,
                EffectParameters = 0xE2,
                EffectParameterX = 14,
                EffectParameterY = 2
            };
        }

        using var player = PlayerHarness.Prepare(song);
        for (var tick = 0; tick < rowTicks; tick++)
        {
            var frames = FrameAtTick(true, tick + 1) - FrameAtTick(true, tick);
            var audio = PlayerHarness.RenderFrames(player, frames);
            audio.Any(value => value != 0).Should().Be(tick == attackTick, $"tick {tick}");
            player.LastPlayedRow.Should().Be(0);
        }

        PlayerHarness.RenderFrames(player, 1);
        player.LastPlayedRow.Should().Be(1);
    }

    // Při EE0 podteče 16bitové počítadlo Kefrens. Ověřujeme poslední krok řádku i první krok následujícího.
    [Fact]
    public void Laxity_EE0_AdvancesToNextRowAfter65536Ticks()
    {
        var song = LoadTimingSong(laxity: true, parameter: 0xE0);
        using var player = PlayerHarness.Prepare(song, sampleRate: 100);

        // Původní rutina strávila na řádku 931 279 617 cyklů CIA, při 100 Hz tedy 131 280 celých snímků.
        PlayerHarness.RenderFrames(player, 131_280);
        var last = player.GetPlaybackSnapshot()!;
        (last.Row, last.Tick).Should().Be((0, 65_535));

        PlayerHarness.RenderFrames(player, 1);
        var next = player.GetPlaybackSnapshot()!;
        (next.Row, next.Tick).Should().Be((1, 0));
    }

    [Fact]
    public void Checknobankh_OpeningDelayedNoteAttacksSurviveExport()
    {
        var song = SongLoader.LoadFromFile(SongFiles.PathOf("TestFiles/LaxityTracker2/checknobankh.unic"));
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mod");
        try
        {
            new ProTrackerExport(song).Save(path);
            var native = PlayerHarness.Prepare(song);
            var exported = PlayerHarness.Prepare(SongLoader.LoadFromFile(path));
            native.ChannelSamplesEnabled = exported.ChannelSamplesEnabled = true;
            for (var tick = 0; tick < 28; tick++)
            {
                PlayerHarness.RenderFrames(native, FrameAtTick(true, tick + 1) - FrameAtTick(true, tick));
                PlayerHarness.RenderFrames(exported, FrameAtTick(false, tick + 1) - FrameAtTick(false, tick));
                for (var channel = 0; channel < 4; channel++)
                {
                    var a = new short[800];
                    var b = new short[800];
                    native.CopyChannelSamples(channel, a);
                    exported.CopyChannelSamples(channel, b);
                    // ED4 mění periodu předchozího dozvuku u obou formátů v jiném kroku.
                    // Porovnáváme nový náběh a ostatní kanály.
                    if (channel == 0 && tick == 24)
                    {
                        a.Should().OnlyContain(value => value == 0);
                        b.Should().Contain(value => value != 0);
                        continue;
                    }

                    var audible = b.Any(value => value != 0);
                    a.Any(value => value != 0).Should().Be(audible, $"tick {tick}, channel {channel + 1}");
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BinaryBreak_ResumesOnRow31BeforeAndAfterExport()
    {
        var bytes = UnicFileBuilder.Create(numberOfPatterns: 2);
        bytes[UnicFileBuilder.HeaderSize + 1] = 0x1D;
        bytes[UnicFileBuilder.HeaderSize + 2] = 31;
        var song = SongLoader.LoadFromSpan(bytes);
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".mod");
        try
        {
            new ProTrackerExport(song).Save(path);
            foreach (var version in new[] { song, SongLoader.LoadFromFile(path) })
            {
                version.Patterns[0].Row[0].Note[0].EffectParameters.Should().Be(0x31);
                var player = PlayerHarness.Prepare(version);
                PlayerHarness.RenderTicks(player, 7);
                player.LastPlayedOrder.Should().Be(1);
                player.LastPlayedRow.Should().Be(31);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Prvních 28 kroků, před prvním opakováním delšího intervalu Laxity.
    private static int FrameAtTick(bool laxity, int tick)
    {
        var cycles = laxity
            ? 14210L * tick + Math.Min(tick, 1)
            : 14188L * tick;
        return (int) (cycles * 44100 / 709379);
    }

    private static Song LoadTimingSong(bool laxity, byte parameter, int? speed = null)
    {
        var bytes = laxity
            ? UnicFileBuilder.Create()
            : ModFileBuilder.Create();
        var parameterOffset = laxity
            ? UnicFileBuilder.HeaderSize + 2
            : 1087;
        var eventSize = laxity
            ? 3
            : 4;
        bytes[parameterOffset - 1] |= 14;
        bytes[parameterOffset] = parameter;
        if (speed.HasValue)
        {
            bytes[parameterOffset + eventSize - 1] = 15;
            bytes[parameterOffset + eventSize] = (byte) speed.Value;
        }

        return SongLoader.LoadFromSpan(bytes);
    }
}
