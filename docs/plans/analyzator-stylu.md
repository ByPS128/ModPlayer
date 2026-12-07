# Analyzátor stylu: podmíněný výraz a dlouhé seznamy argumentů

Rozdělaná práce ve větvi `feature/style-analyzers` (worktree `C:\repo\github\ByPS\ModPlayer-worktrees\style-analyzers`),
navazuje na PR https://github.com/ByPS128/ModPlayer/pull/6 (styl vynucený buildem). Končí PR do `main`, merguje Petr.

## Proč vlastní analyzátor

Vestavěná pravidla .NET (IDExxxx, formátovací volby) zalamování argumentů ani rozpis `?:` nehlídají (dokumentace
style-rules, csharp-formatting-options). Formátovač Rideru (ReSharper) umí `?:` rozepsat jen všude (`chop_always`), nebo
jen dlouhé (`chop_if_long`), výjimku podle místa nezná. Build proto bude spouštět vlastní analyzátor z repa.

## Rozhodnutí (Petr, 7. 12. 2026)

| Bod | Rozhodnutí |
|---|---|
| R6 | `?:` v argumentech se nerozepisuje. Když se argumenty nevejdou na řádek, každý je na samostatném řádku a `?:` v něm zůstává na jednom řádku. |
| R7 | Na 3 řádky jen `?:`, který je celým výrazem přiřazení, inicializace proměnné, `return` a výrazu za `=>` (člen). Uvnitř jiného výrazu (argument, závorky, n-tice, lambda, interpolace) na jednom řádku. Vnořený `?:` ve větvi rozepsaného `?:` se rozepisuje po úrovních (dohoda z PR 6). |
| R8 | Limit délky řádku 120 znaků. |
| R9 | Pravidlo pro seznamy platí pro všechny seznamy argumentů a parametrů: volání, `new`, konstruktory, deklarace metod, záznamy, indexery, atributy. |

## Návrh pravidel

- **MP0001** `?:` podle R7 musí mít `?` i `:` na začátku vlastního řádku (podmínka, větev, větev).
- **MP0002** ostatní `?:` mají `?` a `:` na stejném řádku jako konec podmínky a konec první větve (větev sama může mít
  víc řádků, např. lambda s blokem).
- **MP0003** seznam argumentů nebo parametrů: když je zalomený jen zčásti (některý řádek má dvě a víc položek), nebo
  když na řádku delším než 120 znaků (bez komentáře na konci) začínají dvě a víc položek a zalomení řádek zkrátí, musí
  být každá položka na vlastním řádku. Zalomení nepomůže a nehlásí se: seznam začíná až za limitem, leží
  v interpolovaném řetězci, a u argumentů volání, které je operandem binárního výrazu, nebo za seznamem na řádku
  pokračuje kód (člen, operátor, `?:`; povolené jsou jen `)`, `]`, `}`, `;`, `,` a `{` inicializátoru). Hlásí se jen
  nejvnější seznam, který řádek zaplňuje. Seznam s jednou položkou se nezalamuje. Výjimky vznikly po prvním převodu
  kódu, kde zalomení uprostřed výrazu čitelnost zhoršilo (`Math.Min(…) + …`, `.WithOrders(0, 1).WithNote(…)`).
- Oprava: zalomení za `(`, položky odsazené o 4 mezery vůči řádku se začátkem seznamu, `)` hned za poslední položkou
  (precedent: `WaveFormat.CreateCustomFormat(` v `ModPlay.SupportMethods.cs`, záznam `SongInfo`).
- Limit se čte z `.editorconfig` (`max_line_length = 120`), stejný klíč čte i ReSharper.

## Postup

1. Projekt `tools/ModPlayer.Analyzers` (netstandard2.0, analyzátory i opravy), testy `tests/ModPlayer.Analyzers.Tests`.
   Napojení přes `Directory.Build.props` (`ProjectReference` s `OutputItemType="Analyzer"`), mimo samotný analyzátor
   a jeho testy.
2. TDD: testy pravidel a oprav nejdřív (kostra analyzátoru nic nehlásí, testy selžou), pak implementace.
3. Převod kódu opravami, pak `jb cleanupcode` (odsazení), build, testy, druhý běh formátovače beze změn.
4. ReSharper: `?:` už nerozepisovat sám (ověřit, že `chop_if_long` nebo jiná volba zachová oba tvary).
5. Dokumentace (`CLAUDE.md`, `ChangeLog.md`), PR, ADR s číslem PR, tento plán smazat.

## Pasti

- Analyzátor nesmí vyhodit výjimku (build hlásí AD0001). Verze Microsoft.CodeAnalysis musí být nižší než Roslyn
  v SDK, Rideru a `dotnet format`.
- Build nespouští IDE0003; ověřování pravidel dělat zkušebním souborem, který build musí zastavit.
- `jb cleanupcode` bez `--include="**/*.cs"` umaže konec posledního řádku v `Directory.Build.props`.
