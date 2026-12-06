namespace ModPlayer;

/// <summary>
///     Stav přehrávání na začátku jednoho ticku. Vzniká na vlákně zvuku a je neměnný, UI ho proto může číst bez zámků.
/// </summary>
/// <param name="OutputFrame">Pozice ve výstupu (snímky od <see cref="IModPlayer.PrepareToPlay" />), kde tick začíná.</param>
/// <param name="Order">Hraná pozice v pořadí patternů.</param>
/// <param name="Pattern">Číslo patternu na hrané pozici.</param>
/// <param name="Row">Hraný řádek patternu.</param>
/// <param name="Tick">Tick v řádku, od 0 do <paramref name="Speed" /> - 1.</param>
/// <param name="Speed">Počet ticků na řádek.</param>
/// <param name="BeatsPerMinute">Tempo v BPM.</param>
/// <param name="SongTime">Čas od začátku skladby; po návratu smyčkou skladby je to čas místa, kam se skočilo.</param>
/// <param name="HasEnded">Skladba skončila a přehrávač už jen vydává ticho (jen bez opakování skladby).</param>
/// <param name="Channels">Stav každého kanálu (stopy) skladby.</param>
public sealed record PlaybackSnapshot(
    long OutputFrame,
    int Order,
    int Pattern,
    int Row,
    int Tick,
    int Speed,
    int BeatsPerMinute,
    TimeSpan SongTime,
    bool HasEnded,
    IReadOnlyList<ChannelSnapshot> Channels);

/// <summary>
///     Stav jednoho kanálu ve snímku přehrávání.
/// </summary>
/// <param name="InstrumentNumber">Hraný nástroj, 0 = žádný.</param>
/// <param name="Period">Perioda Amigy, kterou kanál hraje (včetně portament), 0 = nic.</param>
/// <param name="Volume">Hlasitost, se kterou se kanál mixuje (0 až 64, včetně tremola).</param>
/// <param name="IsOn">Kanál je zapnutý (vypnutý se nemixuje).</param>
public readonly record struct ChannelSnapshot(int InstrumentNumber, int Period, int Volume, bool IsOn);
