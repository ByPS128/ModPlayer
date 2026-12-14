# Časování not Laxity Trackeru a ProTrackeru (2026-12-15)

**Důvod.** Stejný příkaz E93 má v původní rutině Desert Dream a v ProTrackeru různou fázi. Při zpoždění noty ED4 přehrává Paula až do změny adresy předchozí vzorek.

**Rozhodnutí.** Načítač přidělí skladbě pravidla EffectTiming. MOD používá ProTracker a UNIC Laxity. Přímé přehrávání i výpočet délky používají stejný přehrávač. Výběr nástroje a aktuálně přehrávaný vzorek mají samostatný stav. Při exportu se E9x zapíše doslova a po opětovném načtení se řídí pravidly MODu. Číslo řádku Dxx převede načítač UNIC na dvě desítkové číslice právě jednou.

**Odkazy.** [PR 13](https://github.com/ByPS128/ModPlayer/pull/13) · [Úkol 12](https://github.com/ByPS128/ModPlayer/issues/12) · [Měření rozdílů](../mereni-paula-desert-dream.md#časování-efektů)
