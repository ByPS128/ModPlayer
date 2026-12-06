# Plynulé pattern view v konzolovém UI (2026-12-07)

**Co.**

- **Plynulý styl pattern view** (výchozí, R38): za koncem patternu rovnou navazuje další order, nad začátkem předchozí,
  jako v Open Cubic Playeru (opencp 0.1.21, nahrávka https://www.youtube.com/watch?v=WeBOcnqTZLI). Klávesa S přepíná
  na klasický styl (jen hraný pattern) a zpět, stav je v hlavičce („Patterns sticky/classic“).
- **Nahoře řádky, které opravdu hrály** (R41): přehrávač si pamatuje posledních 64 přehraných řádků (řádek opakovaný
  zpožděním patternu jednou), po skoku doprostřed patternu jsou nahoře řádky před skokem.
- **Dole to, co zazní** (R39, R40): první řádek pod hraným je pozice, kterou přehrávač už spočítal (`NextOrder`,
  `NextRow`); dál náhled (`PatternLayout.NextPosition`) odehraje `Bxx`, `Dxx`, pravidlo se zpožděním `EEx` a smyčky
  `E6x` i s počítáním, se stavem smyček kanálů ze snímku (`LoopRow`, `LoopCount`).
- **Značka napojení:** řádek 00 každého patternu (jako v Open Cubic Playeru, Petr: „červeně označuje 00 řádek“) a cíl
  skoku nebo smyčky, který nenavazuje na řádek nad sebou, mají číslo bílé na červené. **Čísla řádků jsou vlevo
  i vpravo** (R42), značka na obou stranách.
- Snímek přehrávání (`PlaybackSnapshot`) nese navíc `NextOrder`, `NextRow` a `History`, kanál (`ChannelSnapshot`)
  `LoopRow` a `LoopCount`. Nový typ `PlayedRow`.

**Jak (klíčová rozhodnutí).**

- **Proč pozice od přehrávače:** první krok náhledu by z dat patternu nešel spočítat přesně (stav smyček, zpoždění
  patternu i uživatelský skok zná jen přehrávač). Další kroky už náhled počítá sám, aby přehrávač nemusel simulovat
  dopředu na vlákně zvuku.
- **Historie** je neměnné pole posledních 64 pozic; nové pole vzniká jednou za řádek, snímky na něj jen odkazují,
  takže se čte bez zámků. Průchod nanečisto (délka skladby) historii nevede.
- **Náhled se od přehrávače může lišit** jen ve zjednodušeních: návrat smyčky má na řádku přednost před skokem
  (přehrávač to řeší po kanálech) a `Bxx` s `Dxx` na jednom řádku náhled sčítá podle ProTrackeru, kdežto přehrávač
  nechá platit pozdější kanál (odložený nález 17, žádná skladba v repu to nemá).
- **TDD:** testy snímku (`PlaybackSnapshotTests`, další pozice, smyčka, historie, zpoždění, 64 řádků) a rozložení
  (`PatternLayoutTests`, 16 testů) selhaly na kódu bez změny. Obrazovka ověřená spuštěním s `cndmcrrp.mod`
  (snímek `docs/images/tui-player.png`).
- **Výkon** (BenchmarkDotNet, výchozí job, jedna sekunda zvuku 44 100 Hz, stereo): čas mixeru v rozptylu měření
  (space_debris bez převzorkování 340 μs, s převzorkováním 746 μs; 8_belle-helene 430 μs a 992 μs). Alokace
  7,8 → 14,5 KB a 10,9 → 23,6 KB za sekundu zvuku, pole historie jednou za řádek.
- **Budoucí možnost** (Petr): registrace přehrávače k příponám skladeb ve Windows, zapsaná v
  `docs/plans/konzolove-ui.md`.

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/4
- Inspirace: https://www.youtube.com/watch?v=WeBOcnqTZLI (Open Cubic Player, Travolta – Testlast)
