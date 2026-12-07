# Speed a tempo po skoku na order (2026-12-07)

**Co.**

- `JumpToOrder` (šipky v UI) nastaví speed a tempo, se kterými cílový order začíná při normálním přehrávání. Dřív
  zůstaly hodnoty místa, odkud se skákalo: `teenagdi.mod` hraje ordery 5 až 8 rychlostí 6 (`F06` v orderu 5) a od
  orderu 9 rychlostí 3, skok z orderu 4 na 7 nebo z orderu 10 na 6 proto hrál rychlostí 3.
- Nová testovací skladba `src/ModPlayer/Mods/teenagdi.mod` (Petr), v referenčním testu délek s libopenmpt 134,93 s
  (náš přehrávač 134,96 s).

**Jak (klíčová rozhodnutí).**

- **Petrův návrh** byl projít skladbu ke skoku a cestou vyhodnotit příkazy pro speed a tempo, dopředu i dozadu.
  Přehrávač to už dělá při `PrepareToPlay` (průchod nanečisto kvůli délce skladby), proto si průchod u každé pozice
  pamatuje kromě času i speed a tempo, se kterými pozice začíná (před efekty jejího řádku). Skok je jen přečte, na
  vlákně zvuku se nic nepočítá.
- **Order, kam normální přehrávání nedojde** (přeskočí ho skok), dostane výchozí speed 6 a tempo 125 změněné příkazy
  `Fxx` orderů před ním v pořadí, bez sledování skoků. `F00` se přeskakuje (nulový speed, odložený nález 15).
- **Co se při skoku neobnovuje:** stav kanálů (hlasitost, nástroj, portamento) a počítadla smyček `E6x`. Další noty
  kanály srovnají; dřív to bylo stejné.
- **TDD:** tři testy v `Playback/JumpToOrderTests` (skok dopředu, dozadu, na nehraný order) selhaly na dřívějším
  kódu (speed 6 místo 3, 3 místo 6, 6 místo 4). Na `teenagdi.mod` ověřeno skriptem proti `main` a proti opravě:
  skoky 4 → 7 a 10 → 6 dávaly speed 3, teď 6 jako normální přehrávání.

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/5
