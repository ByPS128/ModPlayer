# Porovnání pěti MODů s editorem ProTracker 2.3D

Reference vznikla provedením strojového kódu programu PT2.3D z archivu Protracker_v2.3d.zip
(SHA-256 programu 6cf603b8d684c943a393175b2ba6d5530d7221c0ca04c63c61b8388e09372323).
V emulátoru 68000 se volala rutina editoru na souborovém offsetu 0x13b7e s původními daty MODu v paměti.
Příprava ukazatelů na vzorky a volání obrazovkových rutin byly nahrazené. Nastaven režim PAL/CIA.
Po každém volání se porovnala pozice v pořadí, řádek a poslední hodnoty registrů periody a hlasitosti
všech čtyř kanálů s výstupní frekvencí a hlasitostí ModPlayeru. První průchod končí zastavením nebo návratem skladby.

| Soubor | Společné hudební kroky | Příklad ověřeného chování |
| --- | ---: | --- |
| boesen.mod | 10 268 | Pozice 9, řádek 35, kanál 4. ED2 ponechá periodu 285 v krocích 0 a 1, hodnotu 320 zapíše v kroku 2. |
| 9fingers.mod | 9 264 | Jemně laděný cíl portamenta a postupné změny BPM na pozici 27. |
| lethald2.mod | 16 046 | Posuv periody končí na 856. Při prodloužení řádku pokračuje efekt i v kroku nula další skupiny. |
| cndmcrrp.mod | 11 145 | EE2 s EB2 opakuje jemnou změnu hlasitosti. F00 ukončuje přehrávání na pozici 44, řádku 63. |
| klisje.mod | 31 815 | Směr portamenta zůstává uložený a arpeggio může přesáhnout na další ladicí tabulku. |

V uvedených společných krocích se shodovala perioda i hlasitost všech kanálů. U klisje bylo nutné zarovnat
kroky podle řádků. Na pozici 31, řádku 63 náš zvolený výklad F20 přidává 31 kroků a jiné tempo přetrvá až do F30.
V cndmcrrp samotné volání editoru zpracovávající F00 nevytvoří další slyšitelný interval. Porovnání hodnot
registrů neověřuje signál mezi zápisy, adresy DMA, filtry ani výstupní zvuk vzorek po vzorku.

## Zastřižení noty EC2 a pozdější C40

Soubor `src/ModPlayer/Mods/TestFiles/NoteCut/ec2-resume.mod` obsahuje jediný vzorek s krátkou tišší částí a navazující hlasitější částí. První kanál na řádku 0 spustí notu s EC2. Na řádku 1 zvýší C40 hlasitost bez nové noty. Při poslechu má po odmlce nastoupit hlasitější část vzorku.

V programu PT2.3D na souborových pozicích $147A8 až $147C0 porovná rutina parametr efektu s krokem. Na shodě provede CLR.B $13(A6) a RTS. Při druhém kroku byl v záznamu jediný zápis kanálu, nulová hlasitost na $DFF0A8. Obsluha nechá ukazatel DMA pokračovat. Na začátku následujícího řádku C40 vrátí hlasitost na 64.

Přiložený mono WAV (44,1 kHz) vznikl ze zápisů editoru v emulaci 68000 a modelu Pauly bez analogových filtrů. Při úvodním spuštění byla dvě čekání DMA aproximována po 19 výstupních snímcích. Mediány absolutní amplitudy v oknech 500–755, 3000–3255 a 5350–5605 jsou v referenci i ModPlayeru 1536, 0 a 6144.
