# Analyzátor stylu: podmíněný výraz a dlouhé seznamy argumentů (2026-12-07)

**Důvod.** Podmíněný výraz má být na 3 řádcích jen jako celá hodnota příkazu, v argumentech na jednom řádku, a seznam
argumentů, který se nevejde na řádek, má mít každý argument na samostatném řádku. Vestavěná pravidla .NET nic z toho
nehlídají a formátovač Rideru umí `?:` rozepsat jen všude, výjimku pro argumenty nezná.

**Rozhodnutí.**

- Vlastní Roslyn analyzátor v repu (`tools/ModPlayer.Analyzers`, netstandard2.0, Microsoft.CodeAnalysis 4.8), build
  ho spouští u všech projektů přes `Directory.Build.props`, závažnost error. Opravy jsou ve vlastním projektu
  (`tools/ModPlayer.Analyzers.CodeFixes`), protože potřebují Workspaces, které překladač nemá.
- MP0001: `?:`, který je celou hodnotou přiřazení, inicializace proměnné, `return` nebo členu za `=>`, je na
  3 řádcích, vnořený po úrovních. MP0002: `?:` uvnitř jiného výrazu (argument, závorky, n-tice, lambda, interpolace)
  je na jednom řádku.
- MP0003: seznam argumentů nebo parametrů (volání, `new`, deklarace, záznamy, indexery, atributy) zalomený jen zčásti,
  nebo na řádku delším než `max_line_length` (120, bez komentáře na konci), má každou položku na vlastním řádku,
  zalomení za `(`. Seznam s jednou položkou se nezalamuje.
- MP0003 se nehlásí, kde zalomení řádek nezkrátí nebo čitelnost zhorší: seznam začíná za limitem, leží
  v interpolovaném řetězci, volání je operandem binárního výrazu, nebo za seznamem na řádku pokračuje kód (člen,
  operátor, `?:`). První převod kódu bez těchto výjimek zalamoval uprostřed výrazů a řetězů volání.
- Formátovač Rideru `?:` nerozepisuje ani nespojuje (`chop_if_long`, vnořené `autodetect`), jinak by se
  s analyzátorem přetahoval.
- Analyzátor nekontroluje sám sebe ani své testy (projekty `ModPlayer.Analyzers*` vynechává `Directory.Build.props`).

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/7
- Předchozí krok (styl vynucený buildem): https://github.com/ByPS128/ModPlayer/pull/6
