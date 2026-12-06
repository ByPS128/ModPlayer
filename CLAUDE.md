# CLAUDE.md

> V tomto repu si s uživatelem píšeme **česky**.

## Co to je

ModPlayer je přehrávač Amiga MOD a příbuzných formátů (FastTracker, StarTracker, Octalyzer, UNIC) v .NET 8 nad
NAudio. Účel, historie a reference pro ladění efektů: `README.md`.

## Konvence

- **Jazyk:** komentáře v kódu, XML dokumentace a dokumentace (`docs/`, ADR) česky. Anglicky identifikátory a vše, co
  vyleze z běžícího kódu (výstup konzole, texty výjimek, hlášky asercí). Commit message anglicky jako dosavadní historie.
- **TDD:** nejdřív test, který na dnešním kódu selže (u chyby ze stejného důvodu, jakým chyba vzniká), pak oprava;
  test zůstává jako regresní. Kde test napsat nejde, změna i commit řeknou proč a jak se ověřila jinak.
- **Unit testy:** xUnit, FluentAssertions 7.x (verze 8 má komerční licenci) a NSubstitute. Každý test má nad metodou
  český komentář: co testuje a co tím chrání.
- **Výkon:** ladění výkonu a optimalizace rutin se měří BenchmarkDotNet v samostatných projektech ve složce
  `tests-benchmarks/`; výsledky před změnou a po ní patří do ADR.
- **ADR:** dodané změny a rozhodnutí se zapisují do `docs/ADR/`, pravidla jsou v `docs/ADR/README.md`.
- **Plány** rozdělané práce leží v `docs/plans/` do dokončení; na začátku práce je projdi.
- **Testovací skladby** leží v `src/ModPlayer/Mods/` a `src/ModPlayer/Mods/TestFiles/<formát>/`. Každá nová skladba
  potřebuje v `ModPlayer.csproj` položku s `CopyToOutputDirectory`, jinak ji `Program` nenajde.
- Nové soubory `.md` mimo `docs/ADR/` registruj v `src/ModPlayer.sln` (složka `SolutionItems`), ADR ne.

## Build, test, benchmark

```bash
dotnet build src/ModPlayer.sln
dotnet test tests/ModPlayer.Tests/ModPlayer.Tests.csproj
dotnet run -c Release --project tests-benchmarks/ModPlayer.Benchmarks -- --filter "*"
```

## Struktura

- `src/ModPlayer/` přehrávač a konzolová ukázka (`Program`), loadery formátů v `SongLoaders/`.
- `tests/ModPlayer.Tests/` unit testy. Skladby pro testy skládá v paměti `SongBuilder`, přehrávač obsluhuje
  `PlayerHarness`. Testy vidí interní členy přes `InternalsVisibleTo` v `ModPlayer.csproj`.
- `tests-benchmarks/ModPlayer.Benchmarks/` benchmarky BenchmarkDotNet.
