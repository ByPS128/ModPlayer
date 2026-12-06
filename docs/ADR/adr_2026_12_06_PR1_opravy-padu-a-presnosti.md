# Opravy pádů a přesnosti přehrávání, unit testy a benchmarky (2026-12-06)

**Co.**

- **Pády:** hlasitost nad 64 z efektu `Cxx` i z hlavičky MOD (index mimo tabulku hlasitostí; `space_debris.mod` má
  `C91` na řádku 63 patternů 31 a 33), `E90` (dělení nulou), tremolo (maska `& 64` dávala index 0 nebo 64; padal
  `Bud Rap…bud`), 8bitové stereo (výstup kratší o počet kanálů), zápis do neexistující `C:\temp`.
- **Přesnost:** tempo (tick 2,5 / BPM s se zbytkem do dalšího ticku; dřív celočíselné `BPM * 2 / 5` čtené jednou za
  volání `Read`, při BPM 157 o 1,25 % pomaleji), výška (hodiny PAL 7 093 789,2 Hz; dřív o 0,93 % níž), převod
  záporných vzorků (`j - 256` místo `j - 254`), export WAV (dřív 1000× delší, dvouminutový prázdný kvůli přetečení
  `int`), tremolo přičítá odchylku k hlasitosti nástroje, první pattern loop na kanálu, `EC0` a `ED0`.
- **Stereo pan** je oddělení kanálů: 0 = mono, 100 = plné stereo Amigy, do kanálu se přimíchá (100 - hodnota) / 200
  protějšího. Dřív každá hodnota pod 100 dávala mono. `Program` používá 50, tedy 75 % a 25 %.
- `Stop()` zastaví přehrávání a `Play()` po něm znovu hraje. Ekvalizér má filtry pro každý kanál zvlášť a navrhuje je
  pro vzorkovací frekvenci přehrávače. `Read()` nepíše tečky do konzole. Mixér skládá v 16 bitech a na 8 bitů převádí
  až při zápisu.
- **Loadery:** `SongLoader` vytváří pro každé načtení nový loader (dřív druhé načtení přepsalo první skladbu).
  `UnicLoader` rozpozná UNIC Tracker 2 podle struktury; nepodporované formáty (XM, S3M, PTM) skončí
  `NotSupportedException`. Soubory `.lax` v `TestFiles/LaxityTracker1` jsou UNIC 2 a hrají.
- **Infrastruktura:** `tests/ModPlayer.Tests` (xUnit 2.9.2, FluentAssertions 7.0.0, NSubstitute 5.3.0, 108 testů),
  `tests-benchmarks/ModPlayer.Benchmarks` (BenchmarkDotNet 0.15.8), `CLAUDE.md` s pravidly repa, `docs/ADR`.

**Jak (klíčová rozhodnutí).**

- **TDD:** každý test před opravou selhal ze stejného důvodu jako chyba (výjimka, špatná hodnota, nebo u nových
  signatur nepřeložitelnost). U tempa test potřebuje nový interní údaj o hraném řádku, proto se ověřil dočasným
  vrácením původního vzorce: řádek 27 místo 29.
- **Regresní test reálných skladeb** (`RealSongsTests`) přehraje tři minuty každé podporované skladby z repa. Před
  opravami padaly `space_debris.mod` a `Bud Rap…bud`, ostatní hrály.
- **Struktura testů a benchmarků** podle firemních vzorů: `tests/` jako Orion.VehicleDataConsolidator,
  `tests-benchmarks/` jako Orion.Core.Common; `src/ModPlayer.sln` zůstává v `src`. FluentAssertions na 7.x kvůli
  komerční licenci verze 8.
- **Význam stereo panu** rozhodl Petr (R13). Rozložení kanálů Amigy (1 a 4 vlevo, 2 a 3 vpravo) se nemění.
- **Tempo:** délka ticku se počítá na začátku ticku z aktuálního BPM; změna `Fxx` platí od dalšího ticku, stejně jako
  v původním pořadí kroků.
- **`Stop()`:** přehrávač dostane továrnu na NAudio `IWavePlayer` (interní konstruktor), test ověřuje volání přes
  NSubstitute bez zvukové karty.
- **Hlasitost nad 64** omezuje `ModLoader` a efekt `Cxx` (ProTracker ji omezí také). UNIC soubor s takovou hlasitostí
  rozpoznání odmítne, proto `UnicLoader` omezení nepotřebuje.
- **Rozpoznání UNIC 2:** délka skladby 1 až 128, hlasitosti nejvýš 64, smyčky uvnitř nástrojů, čísla not do 60
  a velikost souboru pokryje hlavičku, patterny i nástroje. Změřeno na všech souborech v repu: skutečné UNIC soubory
  to splní přesně (velikost sedí na bajt), všechny ostatní formáty aspoň jedno pravidlo poruší.
- **Výstupní složka** `Program` zůstává `C:\temp`, jen se před zápisem založí; `SongTools.WriteInstrumentsToFiles`
  dostala složku jako parametr.
- **Výkon** (BenchmarkDotNet ShortRun, jedna sekunda zvuku 44 100 Hz, 16 bitů, stereo, Ryzen 9 5900XT):

  | Skladba | Převzorkování | Před | Po |
  |---|---|---:|---:|
  | `space_debris.mod` | ne / ano | pád | 367 μs / 695 μs |
  | `8_belle-helene-8ch.md8` | ne / ano | 513 μs / 995 μs | 468 μs / 939 μs |

  Bez alokací před i po. Zrychlení u `8_belle-helene` je v rozptylu krátkého běhu a odpovídá zrušenému výpisu do
  konzole.
- **Dopad mimo repo:** projekt `AtariDrumSynthDemo2AmigaMod` ověřuje svůj MOD přehráním přes ModPlayer
  (ProjectReference) a počítá s původními odchylkami tempa a výšky. Po merge se jeho výsledky změní.
- Vedlejší nálezy mimo rozsah (ověřené i neověřené) a otevřená otázka panning efektů jsou v
  `docs/plans/odlozene-nalezy-prehravace.md`.

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/1
