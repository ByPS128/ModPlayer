# Rozpoznání MODu a nulové parametry efektů Laxity (2026-12-15)

**Důvod.** Soubor `take-no-fab by s.l.l.unic` sdílí značku `M.K.` s ProTrackerem. Při načtení jeho tříbajtových not jako čtyřbajtových vyšel začátek vzorků na nesprávné místo a načítač se dostal za konec souboru.

Soubor má 146 522 bajtů a shoduje se bajt po bajtu s veřejnou ukázkou BZR Playeru. Knihovna libxmp 4.7.4 jej rozpoznala jako `UNIC Tracker` a přehrála celý první průchod. Původní způsob vytvoření této kopie zůstává neznámý. [Ukázka UNIC Trackeru v BZR Playeru](https://bzrplayer.blazer.nu/fileformat/unic-tracker/89)

**Rozhodnutí.** U značek `M.K.` a `M!K!` načítač před přijetím souboru ověří, že se do něj vejdou všechny vzory a vzorky uvedené v hlavičce. Další data za posledním vzorkem jsou přípustná. Soubor `take-no-fab` se tak ohlásí jako nepodporovaný.

Tři regresní případy hlídají časování ED0 a EE0 naměřené na původní rutině Kefrens. Při rychlosti 6 samostatné ED0 po celý řádek notu nespustí. S EE2 na druhém kanálu zazní v kroku 6. Samotné EE0 prodlouží řádek na 65 536 kroků.

**Odkazy.** [PR 24](https://github.com/ByPS128/ModPlayer/pull/24) · [Úkol 23](https://github.com/ByPS128/ModPlayer/issues/23) · [Měření na rutině Kefrens](../mereni-paula-desert-dream.md#časování-efektů)
