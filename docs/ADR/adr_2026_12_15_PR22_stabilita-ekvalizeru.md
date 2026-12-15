# Stabilita ekvalizéru při přehrávání (2026-12-15)

**Důvod.** Horní pásmo se při nižších vzorkovacích frekvencích rozkmitalo. Filtry přenášely zvuk do další skladby i přes vypnutí a při souběžném rušení ekvalizéru mohla selhat příprava zvukového bloku.

**Rozhodnutí.**

- Frekvence a zisky pásem patří předvolbě. Pokud je střed pásma na polovině vzorkovací frekvence nebo výše, pásmo si uchová nastavení pro přehratelný výstup a aktuální signál propustí beze změny.
- Při přípravě skladby se filtry sestaví pro její vzorkovací frekvenci. Opětovné zapnutí začíná s čistou historií. Zadání stejného zisku do běžícího filtru jeho historii zachová.
- Zpracování zvukového bloku používá jednu sadu filtrů. Při souběžném založení, zrušení nebo změně nastavení může další blok převzít novou sadu.
- Konzolová ukázka čte aktuální zisk z přehrávače a klávesou mění jediné pásmo. API odmítá nečíselné a nekonečné zisky a při založení pásem před přípravou vyžádá volání `PrepareToPlay`.

**Odkazy.** [PR 22](https://github.com/ByPS128/ModPlayer/pull/22), [úkol 21](https://github.com/ByPS128/ModPlayer/issues/21), [původní oprava útlumu](https://github.com/ByPS128/ModPlayer/pull/20), [úkol 19](https://github.com/ByPS128/ModPlayer/issues/19).
