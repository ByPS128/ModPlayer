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
- **Styl kódu** je v `.editorconfig` a build ho vynucuje (`EnforceCodeStyleInBuild` v `Directory.Build.props`):
  pole camelCase bez podtržítka (konstanty a statická readonly pole PascalCase), složené závorky u každého bloku,
  prázdný řádek za blokem, `var`. Porušení opraví `dotnet format style`. Zbytečné `this.` build nehlídá (Roslyn
  pravidlo IDE0003 při buildu nespouští), hlásí ho Rider a `dotnet format style --verify-no-changes`.
- **Vlastní analyzátor stylu** (`tools/ModPlayer.Analyzers`) hlídá v buildu, co vestavěná pravidla neumí. MP0001:
  podmíněný výraz `?:`, který je celou hodnotou přiřazení, inicializace, `return` nebo členu za `=>`, je na 3 řádcích
  (vnořený po úrovních). MP0002: `?:` uvnitř jiného výrazu (argument, závorky, n-tice, lambda) je na jednom řádku.
  MP0003: seznam argumentů nebo parametrů, který se nevejde do `max_line_length` (120) nebo je zalomený jen zčásti,
  má každou položku na vlastním řádku; výjimky (seznam uprostřed výrazu nebo řetězu volání) popisuje
  `ListLayout.Violates`. Opravy nabízí Rider a hromadně je použije `dotnet format analyzers` (příkaz níže).
- **Formátování** (odsazení, mezery) dělá formátovač Rideru (ReSharper) podle `.editorconfig`, build ho nehlídá. Mimo
  Rider stejně přeformátuje `jb cleanupcode` (příkaz níže). Podmíněný výraz formátovač nerozepisuje ani nespojuje, to
  řídí analyzátor. Obrázky zarovnané v komentářích patří mezi `// @formatter:off` a `// @formatter:on`, jinak je
  formátovač posune.
- **Výkon:** ladění výkonu a optimalizace rutin se měří BenchmarkDotNet v samostatných projektech ve složce
  `tests-benchmarks/`; výsledky před změnou a po ní patří do ADR.
- **ADR:** dodané změny a rozhodnutí se zapisují do `docs/ADR/`, pravidla jsou v `docs/ADR/README.md`.
- **Plány** rozdělané práce leží v `docs/plans/` do dokončení; na začátku práce je projdi.
- **Testovací skladby** leží v `src/ModPlayer/Mods/` a `src/ModPlayer/Mods/TestFiles/<formát>/`. Do výstupu se
  kopíruje celá složka (pravidlo v `ModPlayer.csproj`) kromě `.url`, `.mp3`, `.wav` a `.zip`, nová skladba nic
  dalšího nepotřebuje.
- Nové soubory `.md` mimo `docs/ADR/` registruj v `src/ModPlayer.sln` (složka `SolutionItems`), ADR ne.

## Build, test, benchmark

```bash
dotnet build src/ModPlayer.sln
dotnet test tests/ModPlayer.Tests/ModPlayer.Tests.csproj
dotnet test tests/ModPlayer.Tui.Tests/ModPlayer.Tui.Tests.csproj
dotnet test tests/ModPlayer.Analyzers.Tests/ModPlayer.Analyzers.Tests.csproj
dotnet run --project src/ModPlayer.Tui -- [skladba nebo složka]
dotnet run -c Release --project tests-benchmarks/ModPlayer.Benchmarks -- --filter "*"
dotnet format style src/ModPlayer.sln
dotnet format analyzers src/ModPlayer.sln --diagnostics MP0001 MP0002 MP0003 --severity error
jb cleanupcode src/ModPlayer.sln --profile="Built-in: Reformat Code" --include="**/*.cs"
```

`dotnet format analyzers` potřebuje sestavený analyzátor (napřed `dotnet build`). Analyzátor ani jeho testy samy sebe
nekontrolují (projekty `ModPlayer.Analyzers*` vynechává `Directory.Build.props`), jejich kód drž v pravidlech ručně.

`jb` jsou ReSharper Command Line Tools (zdarma, `dotnet tool install -g JetBrains.ReSharper.GlobalTools`). Bez
`--include` formátovač zpracuje i `Directory.Build.props` a umaže v něm konec posledního řádku.

## Struktura

- `src/ModPlayer/` knihovna přehrávače (net8.0): mixer `ModPlay`, rozhraní `IModPlayer`, loadery formátů
  v `SongLoaders/`. Knihovna nepíše do konzole (rozbilo by to konzolové UI), diagnostika jde do `Debug`.
- `src/ModPlayer.Cli/` konzolová ukázka (`Program`): přehraje skladbu, ekvalizér z klávesnice, `-writefile` do WAV.
- `src/ModPlayer.Tui/` konzolové UI v Terminal.Gui v2 (net10.0, Terminal.Gui 2.6 jiný framework nepodporuje).
  Logika bez terminálu je v `Logic/` a testuje se, obrazovky v `Views/`. S přehrávačem mluví jen přes `IModPlayer`:
  příkazy dovnitř, stav ven snímkem `GetPlaybackSnapshot` sladěným s tím, co zvukovka právě hraje.
- `tests/ModPlayer.Tests/` unit testy přehrávače. Skladby pro testy skládá v paměti `SongBuilder`, přehrávač
  obsluhuje `PlayerHarness`. Testy vidí interní členy přes `InternalsVisibleTo` v `ModPlayer.csproj`.
- `tests/ModPlayer.Tui.Tests/` unit testy logiky UI (`PlaybackSession` s NSubstitute za `IModPlayer`).
- `tests-benchmarks/ModPlayer.Benchmarks/` benchmarky BenchmarkDotNet.
- `tools/ModPlayer.Analyzers/` analyzátory stylu MP0001 až MP0003 (netstandard2.0, Microsoft.CodeAnalysis 4.8,
  starší než Roslyn v SDK a Rideru), `tools/ModPlayer.Analyzers.CodeFixes/` jejich opravy (zvlášť, protože potřebují
  Workspaces, které překladač nemá). Testy v `tests/ModPlayer.Analyzers.Tests/` překládají zdrojáky v paměti
  (`AnalyzerHarness`).
- Klávesy UI musí fungovat i na české klávesnici: číslice i znaky `+ěščřžýáí`, bez Y a Z a bez znaků přes AltGr.
