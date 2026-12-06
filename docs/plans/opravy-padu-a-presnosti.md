# Plán: opravy pádů a přesnosti přehrávání

Zadání (Petr, 6. 12. 2026): opravit oprávněné výtky z revize kódu, začít pády. Pravidla repa (česky komentáře, TDD,
xUnit + FluentAssertions + NSubstitute, BenchmarkDotNet, ADR) jsou v `CLAUDE.md`. Větev
`fix/crashes-and-playback-accuracy`, worktree `C:\repo\github\ByPS\ModPlayer-worktrees\crashes-and-playback-accuracy`
(hlavní checkout zůstává na `main`, protože na něj ProjectReference odkazuje projekt `AtariDrumSynthDemo2AmigaMod`).

## Postup u každé položky

Test, který na dnešním kódu selže ze stejného důvodu jako chyba (výstup selhání si poznamenat do ADR), oprava,
zelená celá sada, samostatný commit. Skladby pro testy skládá `tests/ModPlayer.Tests/TestData/SongBuilder.cs`.

## Položky (pořadí = pořadí práce)

| # | Co | Kde (symbol) | Oprava |
|---|---|---|---|
| 1 | Loadery sdílejí jednu instanci `Song`, druhé načtení přepíše první | `SongLoader` (statické instance loaderů), `Loaderbase._song` | nová instance loaderu na každé načtení |
| 2 | Pád: `Cxx` nad 64 a hlasitost nástroje nad 64 indexují mimo `_volumeTable` | `ModPlay.UpdateRow` case `0x0C`, `ModLoader/UnicLoader.ParseInstruments` | omezit na 0 až 64 |
| 3 | Pád: `E90` dělí nulou | `ModPlay.UpdateEffects` case `0x0E/0x9` | při y = 0 nic |
| 4 | Pád a ztlumení: tremolo maskuje `& 64` (index 0 nebo 64) a nastavuje hlasitost místo odchylky | `ModPlay.DoTremolo` | maska 63, hlasitost = Volume ± odchylka, vlastní pozice tremola |
| 5 | Pád: 8bitové stereo zapisuje do výstupu krátkého o počet kanálů; stereo pan v 8 bitech zdvojí bias | `ModPlay.Read` | mixovat v 16 bitech, na 8 bitů převést až při zápisu |
| 6 | Pád: zápis nástrojů a WAV do neexistující `C:\temp` | `SongTools.WriteInstrumentsToFiles`, `Program.CreateWaveFile` | složku založit |
| 7 | Hlasitost: záporné vzorky přes `j - 254` místo `j - 256` | `ModPlay.SetMasterVolume` | `- 256` |
| 8 | Tempo: celočíselné `BPM * 2 / 5`, při BPM 157 o 1,25 % pomaleji; BPM se navíc čte jen jednou za volání `Read` | `ModPlay.Read` | přesná délka ticku 2,5 / BPM s se zbytkem do dalšího ticku, počítaná po zpracování řádku |
| 9 | Výška: hodiny 3 513 865 Hz místo PAL 3 546 894,6 Hz (o 0,93 % níž) | `ModPlay.Period2Frequency` | PAL |
| 10 | Export WAV: chybí `/ 1000`, `int` přeteče, dvě minuty dají prázdný WAV | `ModPlay.WriteWaveData` | `long` a `/ 1000` |
| 11 | `Stop()` nezastaví, `Play()` si přehrávač neuloží | `ModPlay.Play/Stop` | uložit `IWavePlayer` (továrna kvůli testu s NSubstitute) |
| 12 | Ekvalizér: `SetGain` natvrdo 44 100 Hz, levý a pravý kanál sdílí stav filtru | `Equalizer` | uložená vzorkovací frekvence, filtry pro každý kanál zvlášť |
| 13 | `Read` píše tečky do konzole | `ModPlay.Read`, `WriteWaveData` | pryč |
| 14 | Pattern loop přeskočí první smyčku na kanálu (`PatternLoopCount` začíná na 0) | `ModPlay.UpdateRow` case `0x0E/0x6`, `TrackData` | výchozí stav -1 |
| 15 | `EC0` ani `ED0` se neprovede (tick 0 jde jen přes `UpdateRow`) | `ModPlay.UpdateRow/UpdateEffects` | `EC0` uřízne hned, `ED0` nezpozdí |
| 16 | `UnicLoader.CanHandle` vrací vždy `true`, neznámý formát skončí šumem nebo pádem | `UnicLoader` | kontrola struktury souboru |
| 17 | Stereo pan: `_stereoPanValue / 100` celočíselně, `SetStereoPan(50)` dává mono | `ModPlay.Read` | oddělení kanálů: 0 = mono, 100 = plné stereo Amigy, protějšího kanálu (100 - hodnota) / 200 (rozhodl Petr, R13, 6. 12. 2026) |
| 18 | Panning efekty `8xx` a `E8x` v mixéru | `ModPlay.MixTickChunk` | **čeká na Petrovo rozhodnutí (R14)**: ProTracker na Amize je ignoruje, PC trackery je v MOD používají |

## Co se nedělá (vědomě)

- Vedlejší nálezy mimo schválený rozsah se jen hlásí Petrovi (seznam v ADR).

## Ověření

`dotnet test tests/ModPlayer.Tests/ModPlayer.Tests.csproj`; benchmark mixéru před změnami a po nich
(`dotnet run -c Release --project tests-benchmarks/ModPlayer.Benchmarks -- --filter "*" --job short`).
