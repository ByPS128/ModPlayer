# Konzolové UI a API přehrávače pro UI (2026-12-06)

**Co.**

- **Projekty (R17):** `src/ModPlayer` je knihovna (net8.0), dosavadní `Program` s ekvalizérem je v `src/ModPlayer.Cli`,
  nové UI v `src/ModPlayer.Tui` (Terminal.Gui 2.6.0, net10.0), testy jeho logiky v `tests/ModPlayer.Tui.Tests`.
- **API přehrávače** (`IModPlayer`), přes které UI přehrávač ovládá:
  - `GetPlaybackSnapshot()`: neměnný snímek na každý tick (order, pattern, řádek, tick, speed, BPM, čas skladby, konec,
    a pro každý kanál nástroj, perioda, hlasitost, zapnutí). Vrací snímek místa, které zvukovka právě hraje
    (`IWavePosition.GetPosition()`), ne posledního namixovaného.
  - `Pause()`, `Resume()`, `IsPaused`, `IsPlaying`; `JumpToOrder` skáče na řádek 0 cílového orderu na konci právě
    hraného ticku a order mimo skladbu hned vyhodí `ArgumentOutOfRangeException` (dřív přepsal jen `_order` a hrálo se
    dál od aktuálního řádku).
  - `RepeatSong` (výchozí true) a konec skladby: bez opakování přehrávač konec ohlásí ve snímku a vydává ticho.
  - `SongDuration`: délka jednoho průchodu, čas skladby ve snímku.
  - `ChannelSamplesEnabled`, `CopyChannelSamples`: vzorky každého kanálu pro osciloskop a VU.
  - čtení nastavení (`MasterVolume`, `StereoPan`, `ChannelsKind`, `CurrentSong`, `IsChannelOn`), `TurnOnOffChannel`,
    API ekvalizéru; `SetMasterVolume` omezí hodnotu na 0 až 64. Nová třída `NoteNames` (perioda na notu podle
    ProTrackeru, 856 = C-1).
- **Knihovna nepíše do konzole** (loadery a neznámý efekt psaly `Console.WriteLine`, celoobrazovkové UI by to
  rozbilo), diagnostika jde do `Debug`.
- **UI:** výběr skladby (složky a všechny soubory, nepodporované šedě s poznámkou, R29), obrazovka přehrávání
  (hlavička s časem a průběhem, hlasitost 0 až 64 a pan 0 až 100 jako ukazatele, VU a osciloskop z Braillových znaků,
  pattern s aktuálním řádkem, hrající nástroje), panel ekvalizéru. Po konci skladby bez opakování hraje další ze složky.
- **Skladby:** do výstupu se kopíruje celá složka `Mods` kromě `.url`, `.mp3`, `.wav`, `.zip` (R28).
- `README.md` se snímky (`docs/images/`), `CLAUDE.md`, `ChangeLog.md`, `.gitignore` (`BenchmarkDotNet.Artifacts`).
- Testy: 224 přehrávače (dřív 108), 39 logiky UI.

**Jak (klíčová rozhodnutí).**

- **Příkazy dovnitř, snímek ven** (vzor libxmp `xmp_get_frame_info` a libopenmpt `get_current_row`); UI a přehrávač
  v jednom procesu (R19), samostatný proces by šel později nad stejným rozhraním.
- **Sladění se zvukem:** NAudio `WaveOutEvent` drží 300 ms bufferu, mixer je o 2 až 3 řádky napřed. Snímky leží
  v kruhovém bufferu 256 ticků s pozicí ve výstupu; nový výstup po `Stop` počítá pozici od nuly, proto si přehrávač
  pamatuje, kde mixer byl při `Play`. Zápis i čtení bez zámků (výměna referencí, `Volatile`).
- **Fronta jen pro skok na order** (mění několik polí, se kterými pracuje vlákno zvuku); jednoduchá nastavení se
  zapisují atomicky, tabulka hlasitostí se staví stranou a vymění celá. Pauza přes `IWavePlayer.Pause()`, zvukovka
  přestane hrát hned.
- **Konec průchodu:** skok (Bxx, Dxx, konec seznamu orderů) na pozici (order, řádek), která už hrála. Návraty smyčky
  E6x se nepočítají. S opakováním čas skladby skočí na čas první návštěvy cílové pozice, takže u skladeb, které se
  cyklí, neujíždí (Petrova poznámka k R22).
- **Délka** se počítá v `PrepareToPlay` přehráním nanečisto stejným kódem (`ProcessTick`), bez mixu, na kopii
  skladby: efekt E5x mění finetune nástroje a `PrepareToPlay` zapíná kanály. Strop 2 hodiny, chyba průchodu dá
  neznámou délku, ne pád. Ověřeno na všech skladbách v repu (jednotky ms na skladbu). `klisje.mod` vychází na 29 minut
  kvůli `F20` a `F30` (odložený nález 14); `cndmcrrp.mod` 3:10, autor v názvech nástrojů uvádí 3:24 (neověřeno,
  možná odložený nález 2).
- **Vzorky kanálů:** kruhový buffer na kanál, délka mocnina dvou aspoň 1 s výstupu; úsek kanálu, který nehraje, se
  nuluje. Vypnuté nic nestojí.
- **Terminal.Gui 2.6.0** cílí jen na net10.0 (R18), proto má UI jiný framework než knihovna. Dokumentace se mezi
  stránkami rozchází, podpisy se ověřily v DLL přesné verze (`OnDrawingContent(DrawContext?)`,
  `AddTimeout(TimeSpan, Func<bool>)`, `RequestStop()`).
- **Klávesy pro českou klávesnici** (Petr ji používá): kanály číslicemi i `+ěščřžýáí`, hlasitost šipkami, pan čárkou
  a tečkou, ostatní písmena mimo Y a Z. `Key.BaseLayoutKeyCode` by rozložení vyřešil, ale jen s protokolem kitty.
- **Podpora souboru** ve výběru se zjišťuje načtením, ne rozpoznáním formátu: UNIC Tracker 1 rozpozná loader MOD
  a pak na něm spadne (odložený nález 4).
- **TDD:** změny přehrávače měly test, který selhal ze stejného důvodu (např. skok na order hrál řádek 5 místo 0,
  loader a mixer vypsaly text do konzole) nebo kvůli chybějícímu API. Obrazovky ověřené spuštěním ve Windows
  Terminalu a snímky; logika obrazovek (`PlaybackSession`, výběr, formátování, osciloskop) testovaná bez terminálu.
- **Výkon** (BenchmarkDotNet, výchozí job, jedna sekunda zvuku 44 100 Hz, 16 bitů, stereo, Ryzen 9 5900XT; `main`
  `2f992d0` a větev měřené za sebou bez jiné zátěže):

  | Skladba | Převzorkování | `main` | větev | větev se vzorky kanálů |
  |---|---|---:|---:|---:|
  | `space_debris.mod` | ne | 372,5 μs | 364,9 μs | 449,8 μs |
  | `space_debris.mod` | ano | 714,0 μs | 750,3 μs | 823,3 μs |
  | `8_belle-helene-8ch.md8` | ne | 473,8 μs | 416,4 μs | 574,7 μs |
  | `8_belle-helene-8ch.md8` | ano | 923,1 μs | 1 017,7 μs | 1 105,5 μs |

  Snímky alokují 7,8 až 10,9 KB za sekundu zvuku. Zpomalení s převzorkováním o 5 až 10 % i bez vzorků kanálů má
  neověřenou příčinu; řeší se zvlášť (R26 v `docs/plans/konzolove-ui.md`).
- **Past při práci ve worktree:** větev založená z `origin/main` ho sleduje jako upstream, holý `git push` by šel do
  `main`; pushovat výslovně `git push -u origin <větev>`.
- **Nedělá se:** S3M a XM (R30, vyžadují rozšíření mixeru), panning efekty (R14), přepínání mono, stereo a 8 bitů
  za běhu (R24).

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/2
- Plán a otevřené body: `docs/plans/konzolove-ui.md`
- Inspirace: https://github.com/libxmp/libxmp/blob/master/docs/libxmp.rst,
  https://lib.openmpt.org/doc/classopenmpt_1_1module.html, https://github.com/Master290/cli-modplayer
