# Styl kódu vynucený buildem (2026-12-07)

**Důvod.** Pole se odlišovala prefixem `_` a pravidla stylu v `.editorconfig` build nehlídal, takže se kód
rozcházel. Cílem je jednotný a čitelný kód, u kterého build porušení pravidel zastaví.

**Rozhodnutí.**

- Pravidla jsou v `.editorconfig` se závažností error a build je vynucuje přes `EnforceCodeStyleInBuild`
  (`Directory.Build.props`). Závažnost se zapisuje řádkem `dotnet_diagnostic.<ID>.severity`, zápis
  `volba = hodnota:error` build ignoruje.
- Soukromá a chráněná pole jsou camelCase bez podtržítka, konstanty a statická readonly pole PascalCase (IDE1006).
- Každý blok má složené závorky (IDE0011), za blokem je prázdný řádek (IDE2003, v Roslynu experimentální pravidlo)
  a lokální proměnné používají `var` (IDE0007).
- Zbytečné `this.` (IDE0003) má závažnost error, build ho ale nespouští. Hlásí ho IDE a
  `dotnet format style --verify-no-changes`.
- Podmíněný výraz `?:` je vždy na 3 řádcích, vnořený po úrovních. Žádný analyzátor Roslynu ani Roslynatoru to
  vynutit neumí, proto to dělá formátovač Rideru (ReSharper) podle voleb v `.editorconfig` a build to nehlídá.
  Ostatní volby formátovače drží dosavadní styl. Obrázky zarovnané v komentářích chrání `// @formatter:off`
  a `// @formatter:on`.
- StyleCop ani Roslynator se nepřidávají, potřebná pravidla má Roslyn vestavěná. Jejich nastavení v `.editorconfig`
  bez nainstalovaných analyzátorů se odstranilo.

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/6
