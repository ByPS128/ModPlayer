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
