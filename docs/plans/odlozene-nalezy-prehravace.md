# Odložená práce: nálezy v přehrávači mimo opravy z PR 1

Při opravách pádů a přesnosti (PR https://github.com/ByPS128/ModPlayer/pull/1, ADR
`docs/ADR/adr_2026_12_06_PR1_opravy-padu-a-presnosti.md`) se našly další chyby. Do PR nepatřily, protože je Petr
neschválil. Každá oprava jde stejným postupem: test, který na dnešním kódu selže, pak oprava (`CLAUDE.md`).

„Ověřeno“ znamená reprodukci během PR 1, „z kódu“ znamená závěr ze čtení kódu bez spuštění.

| # | Nález | Kde (symbol) | Stav |
|---|---|---|---|
| 1 | Panning efekty `8xx` a `E8x` mixér ignoruje. ProTracker na Amize je také ignoruje, PC trackery je v MOD používají. | `ModPlay.UpdateRow` (`PanValue`), `ModPlay.MixTickChunk` (pevné L R R L) | **čeká na Petrovo rozhodnutí (R14)** |
| 2 | `Dxx` na posledním řádku patternu přeskočí jednu pozici: `D00` na řádku 63 pozice 0 pokračuje pozicí 2. `UpdateRow` počítá `_order + 1`, ale `Read` už `_order` posunul. | `ModPlay.UpdateRow` case `0x0D` | **opraveno ve větvi `fix/playback-timing`** (R35, `cndmcrrp.mod` přeskakoval order 21) |
| 3 | Skladba načtená z proudu nebo `Span` nemá název souboru a `SongTools.WriteInstrumentsToFiles` spadne na `ArgumentException` („Null character in path“): název skladby z MOD obsahuje nulové bajty. | `SongTools.WriteInstrumentsToFiles` | ověřeno |
| 4 | UNIC Tracker 1 (titulek a značka `M.K.`, např. `TestFiles/LaxityTracker1/take-no-fab by s.l.l.unic`) bere `ModLoader` jako MOD a padá na `ArgumentOutOfRangeException` při čtení nástrojů. Stejně padá `ModLoader` na zkráceném souboru (`Slice` za koncem dat). | `ModLoader.LoadInstruments`, `ModLoader.CanHandle` | [Opraveno v úkolu 23](https://github.com/ByPS128/ModPlayer/issues/23). Načítač před čtením ověří délku vzorů a vzorků. `take-no-fab` se ohlásí jako nepodporovaný formát. |
| 5 | Volume slide přičítá `amount + amount`, tedy 2× rychleji než ProTracker přičítá x za tick. | `ModPlay.SlideVolume(int, int)` | z kódu, proti referenci neověřeno |
| 6 | Retrig `E9x` spouští notu v ticku `tick % y == y - 1`, ProTracker v `tick % y == 0`. | `ModPlay.UpdateEffects` case `0x0E/0x9` | z kódu, proti referenci neověřeno |
| 7 | Tremolo a vibrato sdílí pozici v tabulce (`SinePosition`), střídání efektů na kanálu se navzájem ovlivní. | `ModPlay.DoTremolo`, `ModPlay.DoVibrato` | z kódu |
| 8 | `E5x` mění finetune nástroje trvale v datech skladby, ne jen pro kanál. | `ModPlay.UpdateRow` case `0x0E/0x5` | z kódu |
| 9 | `Read` počítá velikost výstupu jako `count - offset`; při nenulovém `offset` je špatně (NAudio volá s 0). | `ModPlay.Read` | z kódu |
| 10 | Po skončení tremola zůstane hlasitost kanálu na poslední hodnotě tremola. | `ModPlay.DoTremolo`, `ModPlay.UpdateRow` | z kódu, chování ProTrackeru neověřeno |
| 11 | Číslo nástroje nad 31 v poškozeném MOD shodí `UpdateRow` na indexu mimo pole nástrojů. | `ModPlay.UpdateRow`, `ModLoader.ParseTrackNote` | z kódu |
| 12 | Krok ve vzorku (`deltapos`, 10 bitů zlomku) se ořezává na celé číslo, vzorky hrají pomaleji až o 0,15 %: perioda 127 při 44 100 Hz o 0,076 % (27 907,0 Hz místo 27 928,3 Hz). | `ModPlay.MixTickChunk`, `FractionalBits` | výpočet; s původní konstantou dává 1,012 %, Rythmizer naměřil 1,01 % |
| 13 | Tempo nemodeluje kvantování časovače CIA na PAL Amize (1 773 447 / BPM celočíselně při 709 379 Hz): při BPM 157 a rychlosti 7 řádek 111,465 ms místo 111,457 ms (+0,0075 %). | `ModPlay.NextTickSamples` | výpočet |
| 14 | `klisje.mod` má `F20` (pozice 31, řádek 63) a `F30` (pozice 82, řádek 63). Přehrávač je bere jako tempo 32 a 48 BPM (ProTracker 2) a jeden průchod pak trvá 29 minut. Pokud skladba pochází ze staršího trackeru, kde Fxx bylo vždy speed (časování VBlank), autor myslel něco jiného. Porovnat s ProTrackerem nebo OpenMPT. | `ModPlay.UpdateRow` case `0x0F` | **vyřešeno ve větvi `fix/playback-timing`** (R34 b: F do 0x20 včetně je speed jako v Impulse Trackeru, skladba trvá 13:21 jako nahrávka; OpenMPT ji hraje jako „ProTracker (VBlank)“ 10:37 a liší se u `F30`) |
| 15 | `F00` v ProTrackeru zastaví skladbu, přehrávač nastaví speed 0 a hraje pak řádek za každý tick. | `ModPlay.UpdateRow` case `0x0F`, `ModPlay.ProcessTick` | z kódu |
| 16 | Sedm skladeb trvá o 0,02 až 0,18 s déle než v libopenmpt (`remixedtitle.mod` 0,18 s, `pitzdahero-6ch).ft` 0,10 s, `MOD_0-8ch.4C2` 0,09 s, `mortal_kombat_cia.mod` a obě `rythmizer-demo-xex` 0,07 s, `helion-8ch.mod` 0,05 s, `9fingers.mod` a `testlast.mod` 0,02 s); stejně před opravami skoků i po nich. Kandidát: kdy začne platit nové tempo z Fxx (my od dalšího ticku, OpenMPT možná hned). Test `SongDuration_SupportedSong_MatchesReferencePlayer` jim dává toleranci 0,2 s. | `ModPlay.ProcessTick`, `ModPlay.NextTickSamples` | měřeno (`ffprobe -f libopenmpt`), příčina neověřená |
| 17 | `Bxx` a `Dxx` na stejném řádku mají v ProTrackeru skočit na order z `Bxx` a řádek z `Dxx`. `UpdateRow` nastaví `neworder` i `newrow` v každém z obou efektů a platí ten z pozdějšího kanálu (`Dxx` vrátí order na další v pořadí, `Bxx` řádek na 0). Náhled plynulého pattern view (`PatternLayout.NextPosition`) to dělá správně, přehrávač ne. Žádná skladba v repu to nepoužívá (délky sedí s libopenmpt). | `ModPlay.UpdateRow` case `0x0B` a `0x0D` | z kódu |

První krok pro toho, kdo to zvedne: zeptat se Petra, které body chce, a u každého začít testem.
