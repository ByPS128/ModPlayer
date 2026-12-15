# Jak ověřit smyčky Checknobankh na původní rutině Kefrens

Sporné byly dvě hodnoty. U nástroje 0A náš přehrávač vracel pozici na +542 bajtů, ProWizard na +1 084. Začátek smyčky přitom sám neurčuje okamžik prvního návratu. Proto jsme zaznamenali dva páry hodnot zapisovaných pro stejnou notu do registrů zvukového čipu Paula.

## Vstup a emulace

Použitý obraz diskety A má SHA-256 `25738c042efdf2202e67a5bd5a40a08766384dfc31a92ed8e248d1b12e26e1e3`. Modul leží na diskové pozici `0x2C600` a měří 142 220 bajtů. CPU Motorola 68000 emuloval Python s knihovnou `machine68k==0.5.3`. Pro výpis instrukcí sloužil `capstone==5.0.9`. Následující adresy jsou šestnáctkové. [Použitý obraz ADF](https://ftp.amigascne.org/pub/amiga/Groups/K/Kefrens/Kefrens-DesertDreamA.adf) · [Rozbor rozložení diskety a vstupů přehrávače](https://demo2.jeskola.net/desert-dream-kefrens-analysis.html)

1. V emulátoru s 1 MiB paměti zkopíruj z ADF 0x720 bajtů od 0xB8 na adresu 0x200. Data od 0x1600 do 0x2C600 (horní mez vynechaná) zkopíruj na 0xBF0. Spusť původní rozbalovací rutinu PP20 na 0x5E6 s A0=0xBF0, A1=0x2BBC0 a A2=0xC00. Po návratu vyčti 0x2000 bajtů od 0xC00.
2. V čistém emulátoru s 15 MiB adresovatelné paměti vlož rozbalenou rutinu na 0xC00 a celý modul na 0x80000. Zavolej inicializaci na 0xC00 s A0=0x80000. Sestaví tabulku skutečných adres nástrojů podle jejich délek. Pro volání jsme použili SR=0x2700, zásobník na 0x7F000 a návratovou adresu 0x78000 s instrukcí 0x60FE (skok na sebe).
3. Vyber tříbajtovou událost noty na pozici uvedené v tabulce, měřeno od začátku modulu. Obě pocházejí z dat skladby. Nastav A0 na adresu události, A3=0x7FFF8, A4=0x143E (stav prvního hlasu) a A5=0xDFF0A0 (registry prvního hlasu). Zavolej obsluhu noty na 0xEBC. Po návratu přečti 32bitový ukazatel z 0xDFF0A0 a 16bitovou délku z 0xDFF0A4. Délka je ve dvoubajtových slovech.
4. Spusť část přerušovací rutiny od 0xD3A a zastav před instrukcí na 0xD70. Tato část zapíše připravené parametry opakování. Přečti stejné dva registry podruhé. Odečtením prvního ukazatele od druhého dostaneš posun smyčky v bajtech. Obě naměřené délky vynásob dvěma.

| Nástroj | Pozice události | První délka v bajtech | Posun opakování v bajtech | Délka opakování v bajtech |
|---|---:|---:|---:|---:|
| 0A | 0x04E4 | 4 820 | +1 084 | 3 724 |
| 19 | 0x4324 | 2 352 | +1 840 | 510 |

## Co přesně měření dokládá

Instrukce na 0xF08 načte posun z hlavičky a instrukce na 0xF0C a 0xF0E ho každá zdvojnásobí. Na 0xF10 se výsledek přičte k adrese nástroje. Při nasazení tónu zapíše kód na 0xFB0 a 0xFB4 původní adresu a celou délku nástroje. Kód na 0xD44 a 0xD48 později zapíše adresu a délku smyčky. U 0A je tedy první průchod dlouhý 4 820 bajtů. Další průchody čtou rozsah [1 084, 4 808).

Adresy registrů byly v experimentu mapované do paměti emulátoru. Měření zachytilo hodnoty po provedení obou úseků původního kódu. Časování DMA, analogový výstup a souběžný běh grafiky dema byly mimo rozsah experimentu. Samostatnou kontrolou výsledného zvuku byl poslech opraveného ModPlayeru. Regresní testy jsou v [UnicDetectionTests](../tests/ModPlayer.Tests/SongLoaders/UnicDetectionTests.cs) a [ChannelSamplesTests](../tests/ModPlayer.Tests/Playback/ChannelSamplesTests.cs).

## Časování efektů

Pro měření z 15. prosince 2026 jsme použili stejnou rutinu, obraz ADF a emulátor jako při měření smyček. Při volání obsluhy noty na 0xEBC ukazoval A0 na tříbajtovou událost, A3 na základ modulu minus osm, A4 na stav kanálu a A5 na 0xDFF0A0. Další kroky obsluhuje rutina na 0x1202. Na adresách 0x142E a 0x1430 jsou délka řádku a počet zbývajících kroků. Před každým voláním jsme v mapované paměti nastavili 0xDFF0A0 na rozpoznatelnou hodnotu a po návratu zkontrolovali, zda rutina zapsala adresu vzorku. Čísla kroků začínají nulou.

| Příkaz | Naměřená vlastnost rutiny Desert Dream | Dopad na přehrávač a export |
|---|---|---|
| ED0 s notou | Při výchozí rychlosti 6 samostatné ED0 po celý řádek nezapíše adresu vzorku. S EE2 na druhém kanálu trvá řádek 12 kroků a adresa se zapíše jednou, v kroku 6. | Oba případy ověřuje test podle zvukového výstupu přehrávače. |
| ED4 | Při šesti i sedmi krocích zápis adresy až v kroku 4. Také událost bez čísla noty provedla zápis. | Aktivní vzorek do té doby pokračuje. ProTracker vyžaduje notu pro zpožděné spuštění. |
| E93 s notou | Při délce 6 zápisy v krocích 0 a 3. Při délce 7 zápisy v krocích 0, 1 a 4. Rutina na 0x1350 kontroluje dělitelnost zbývajícího počtu kroků. | ProTracker při délce 7 zapíše v krocích 0, 3 a 6. Doslovně exportované E93 má v cílovém MODu tuto fázi. |
| EEx | Při délce 6 nastavil EE1 počítadlo na 6 a EE2 na 12. EE0 nastavilo nulu. Checknobankh obsahuje EE2 a EE4, Intro celkem 16 příkazů EEx. | Při rychlosti 6 trvá řádek s EE1, EE2 a EE4 postupně 6, 12 a 24 kroků. Po EE0 začne další řádek po 65 536 krocích. Na společném řádku dá pořadí kanálů EE2, F07 délku 12, opačné pořadí F07, EE2 délku 14. |
| Fxx | F20, F40 a F7D nastavily délku řádku na 32, 64 a 125 kroků. F00 zapsalo nulu. | Ve zdejších čtyřech skladbách se používají malé nenulové hodnoty. U vysokých hodnot by obecná modová interpretace změnila tempo. Při budoucí opravě sladit živé přehrávání a SpeedAndTempoAtOrderStart. Význam následujícího přetečení u F00 zatím neověřen. |
| Dxx | Při spuštění celé obsluhy řádku na 0xD84 pokračovaly syntetické D00, D05, D1F a D3F v další pozici na řádku 0. | Obecný převod UNIC zachovává cílový řádek podle ProWizardu. Všechny čtyři zdejší skladby používají nejvýše D00. Přesná emulace této verze rutiny by vyžadovala odlišení od obecné konverze formátu. |
| 9xx | Na nástroji 0A s opětovným uvedením nástroje a noty dalo 901 posun 256 bajtů a následující 900 posun 0. | Ověřit ještě řádky se zamlčeným nástrojem a posun za konec vzorku. V uvedených čtyřech skladbách se vyskytují nenulové posuny, 900 se nevyskytuje. |

Při ověření nulových parametrů jsme do prvního řádku Checknobankh vložili událost `0D AE D0` a pro prodloužený řádek také `00 0E E2` do druhého kanálu. V samostatném průchodu měl první kanál jen `00 0E E0`. Zbylé kanály a následující řádek byly prázdné. Při EE0 od začátku skladby uplynulo do dalšího řádku 931 279 617 cyklů CIA. Hranici kontrolují [testy časování](../tests/ModPlayer.Tests/Effects/TrackerTimingTests.cs).

Další kandidát k ověření je jemné ladění. Kód na 0xF64 až 0xF84 počítá periodu pomocí tabulky a násobení podepsanou hodnotou; náš přehrávač používá protrackerovou tabulku period. Přesnou shodu je třeba proměřit pro kombinace not a ladění. Tato kontrola nesrovnávala kompletní zvukovou stopu s fyzickou Amigou.

Referenční chování MODu je dohledatelné v metodách retrigNote a noteDelay. [ProTracker 2, zdrojový kód](https://github.com/8bitbubsy/pt2-clone/blob/master/src/pt2_replayer.c) · [Převod Dxx v ProWizardu](https://github.com/neumatho/NostalgicPlayer/blob/HEAD/Source/Agents/ModuleConverters/ProWizardConverter/Formats/UnicTrackerFormatBase.cs)

## Porovnání jednotlivých kanálů po opravě hlasitosti, periody a EEx

Porovnáno 27 160 dvojic řádek–kanál, celkem 156 800 dvojic krok–kanál. Referencí je emulovaný kód dema. V každém kroku se kontrolovala hlasitost uprostřed kroku, perioda jen při nenulové hlasitosti na obou stranách. Ve všech 12 kanálech vyšlo nula rozdílů obou registrů. Čas zvuku se pro porovnání zarovnal samostatně na začátek každého řádku.

Tabulka uvádí počet aktivních řádků s rozdílem efektivní amplitudy alespoň 6 dB před a po opravě. Poslední sloupec je medián korelace průběhu po opravě při posunu nejvýše 88 vzorků.

| Skladba | Kanál | Před | Po | Korelace |
|---|---:|---:|---:|---:|
| Intro | 1 | 300 | 0 | 0,566 |
| Intro | 2 | 88 | 0 | 0,935 |
| Intro | 3 | 252 | 0 | 0,686 |
| Intro | 4 | 60 | 0 | 0,623 |
| checknobankh | 1 | 32 | 2 | 0,881 |
| checknobankh | 2 | 91 | 0 | 0,950 |
| checknobankh | 3 | 65 | 4 | 0,915 |
| checknobankh | 4 | 80 | 1 | 0,955 |
| Part2 | 1 | 80 | 12 | 0,699 |
| Part2 | 2 | 135 | 18 | 0,827 |
| Part2 | 3 | 27 | 12 | 0,898 |
| Part2 | 4 | 111 | 9 | 0,756 |

Společné opravy pokrývají velikost posunu hlasitosti a 64krokovou fázi vibrata. Jen UNIC má vlastní jemné ladění dle původní tabulky na $138c, odpočítávání fáze arpeggia, průběžné zpracování efektů při EEx a časování zápisu periody na řádku bez nové noty. Při rychlosti 6 trvá EE2 u UNIC 12 kroků, u MODu 18. Automatický test ověřuje obě větve.

Zbývající odchylky mají měřitelně různý průběh. V checknobankh na pozici 32, řádku 1 a kanálu 1 činí dozvuk po C00 v referenci jen 14 vzorků nad amplitudou 32. V Part2 na pozici 1, řádku 6 a kanálu 1 má reference signál až od vzorku 5023, náš kanál je po celý řádek tichý. K odlišení zpoždění DMA, polohy ve vzorku a vyhlazení výstupu porovnat zápisy adresy a délky vzorku s jeho skutečnou pozicí kolem těchto dvou událostí. Dále má smysl odděleně ověřit časovač CIA pouze pro Laxity. Začátek posledního řádku Part2 se liší o 20 151 vzorků při 44,1 kHz.

## Časová základna přehrávání

Při přípravě skladby se vybere časovač podle formátu. Každý skutečně přehrávaný krok určí jeho délku jednou, v celých cyklech PAL CIA (709379 Hz). Z téže hodnoty se odvodí čas skladby i počet výstupních snímků. Zbytek dělení při převodu na snímky se přenáší do dalšího kroku. Průchod pro výpočet délky má vlastní přehrávač i pořadové číslo kroku. Při ručním skoku na známou pozici se obnoví fáze časovače i zlomek snímku.

ProTracker nastavuje čítač celočíselným dělením 1773447 / BPM. Přerušení nastane až při podtečení, jeden interval proto trvá o cyklus víc. Laxity používá změřenou posloupnost hodnot z rutiny Kefrens. Podrobný výpočet je česky u obou implementací v ITrackerClock.cs.

Automatické testy porovnávají konec každé ze čtyř skladeb s počtem snímků z emulace při 44,1 kHz. Po zaokrouhlení vychází Intro 10 774 019, checknobankh 11 190 104, Part2 12 665 392 a HiddenPart 2 063 634. U HiddenPart se při skutečném čtení zvuku kontroluje také začátek posledního řádku a fáze po ručním skoku.

## Poloha vzorku v Part2

Kanál 1 na pozici 1, řádku 6. Při 44,1 kHz začíná referenční řádek na výstupním snímku 367494. Původní směšovač nevydal v jeho 5300 snímcích žádný vzorek s absolutní amplitudou nad 32. Po přechodu z 10 na 32 zlomkových bitů a zaokrouhlení přírůstku se první takový vzorek objevil na indexu 5001, reference jej má na 5023.

Poslední spuštění DMA tohoto kanálu před měřeným místem je v referenci na snímku 60090, vypnutí na 60071. V kontrolním průchodu stejnými zápisy jsme posunuli pouze toto zapnutí na 60071; nástup v referenci se posunul z 5023 na 5004. Proto ModPlayer při startu vzorku u Laxity zohledňuje prodlevu rutiny Kefrens odpovídající intervalu $137 hodin CIA. Finální výstup má nástup na 5021. Zbývající dva snímky vyjadřují rozdíl u měřeného prahu amplitudy, nikoli odhad přesnosti pro celou skladbu.
