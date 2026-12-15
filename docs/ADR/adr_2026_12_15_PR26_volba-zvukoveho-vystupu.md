# Volba zvukového výstupu během přehrávání (2026-12-15)

**Důvod.** Konzolový přehrávač připravoval každou skladbu pro 44 100 Hz a stereo s nastavitelnou šířkou.
Porovnání dalších režimů a frekvencí při poslechu téže pasáže vyžadovalo změnu programu.

**Rozhodnutí.**

- Klávesa M volí jeden ze čtyř způsobů míchání, F vybírá mezi 22 050 a 44 100 Hz. I samostatně ovládá
  lineární interpolaci vzorků nástrojů. Nastavení výstupu platí pro celou relaci včetně změn skladby.
- Změna vychází z aktuální pozice mixéru. Přepočítá zbytek kroku a zpoždění DMA, zachová fázi vzorku,
  zapnutí stop, nastavení ekvalizéru i pauzu. Krátká část zvuku čekající ve frontě zařízení se při jeho výměně
  může přeskočit. Dvoukanálové režimy se stejnou frekvencí sdílejí zařízení i jeho frontu.
- Nové zařízení se otevře před uvolněním původního. Při odmítnutí formátu skladba pokračuje jako dosud.
- Přeslech prostorového režimu zajišťuje kruhová paměť se zpožděním přibližně 23 ms. Délka jednotlivých
  bloků čtených zvukovou kartou neovlivní okamžik, kdy signál zazní v protějším kanálu.

**Odkazy.** [PR 26](https://github.com/ByPS128/ModPlayer/pull/26), [úkol 25](https://github.com/ByPS128/ModPlayer/issues/25).
