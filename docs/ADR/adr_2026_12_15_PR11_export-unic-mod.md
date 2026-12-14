# Export hudby Laxity Trackeru do ProTrackeru (2026-12-15)

**Důvod.** Poslech v dalších přehrávačích vyžaduje uložit převedenou skladbu včetně původního prvního průchodu vzorkem a správných dat smyčky.

**Rozhodnutí.** Ctrl+S na obrazovce přehrávání vytvoří vedle zdroje soubor stejného jména s příponou .mod. Výměna existujícího cíle vyžaduje potvrzení, zápis se dokončí přejmenováním dočasného souboru. Export používá hlavičky nástrojů zachycené před spuštěním skladby. Když smyčka končí před koncem vzorku, export připojí kopii opakovaného úseku za celý vzorek a nasměruje na ni smyčku MODu.

**Odkazy.** [PR 11](https://github.com/ByPS128/ModPlayer/pull/11) · [Úkol 10](https://github.com/ByPS128/ModPlayer/issues/10)
