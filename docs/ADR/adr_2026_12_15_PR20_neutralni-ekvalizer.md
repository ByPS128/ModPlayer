# Neutrální ekvalizér při přehrávání (2026-12-15)

**Důvod.** Zapnutí ekvalizéru s pásmy na 0 dB snižovalo amplitudu na 80 %. Stejný pevný útlum ovlivňoval i zisk nastavený na jednotlivých pásmech.

**Rozhodnutí.**

- Pásma na 0 dB se přeskočí. Pokud jsou všechna neutrální, přehrávač vrátí původní vzorky obou kanálů.
- Při úpravě zisku převezmou oba kanály novou sadu filtrů na začátku zvukového bloku. Celý výstup se už dodatečně nezeslabuje.
- Regresní testy porovnávají stejný úsek skladby po jednotlivých vzorcích při přepnutí ekvalizéru a měří účinek nenulových pásem na tónech známých frekvencí.

**Odkazy.** [PR 20](https://github.com/ByPS128/ModPlayer/pull/20), [úkol 19](https://github.com/ByPS128/ModPlayer/issues/19).
