namespace ModPlayer.Models;

/// <summary>Počet hodinových cyklů PAL CIA do dalšího přerušení. Jeden cyklus trvá 1 / 709379 sekundy.</summary>
internal interface ITrackerClock
{
    const int CyclesPerSecond = 709379;

    int GetTickCycles(int bpm, long tickIndex);
}

internal sealed class ProTrackerClock : ITrackerClock
{
    // ProTracker 2.3D vydělí 1773447 hodnotou BPM celočíselně a výsledek zapíše do CIA.
    // Přerušení přijde až po podtečení nuly, proto přičítáme jeden cyklus.
    // Při 125 BPM tak dostaneme 14188 cyklů. Zjednodušení 2,5 / BPM by postupně zkracovalo skladbu.
    public int GetTickCycles(int bpm, long tickIndex) => 1773447 / bpm + 1;
}

internal sealed class LaxityClock : ITrackerClock
{
    // Záznam přerušení rutiny Kefrens z Desert Dream: první interval má hodnotu $3782,
    // kroky 1 až 255 mají $3781. Od kroku 256 se delší interval vrací každý pátý krok.
    // Fázi určuje pořadí kroku od spuštění skladby, pokračuje i přes hranice řádků.
    // Obě hodnoty jsou zápisy do čítače CIA, i zde přerušení nastává až po podtečení.
    public int GetTickCycles(int bpm, long tickIndex)
    {
        var longInterval = tickIndex == 0 || (tickIndex >= 256 && (tickIndex - 256) % 5 == 0);
        return longInterval
            ? 0x3783
            : 0x3782;
    }
}
