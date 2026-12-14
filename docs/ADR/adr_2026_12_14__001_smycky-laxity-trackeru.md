# Smyčky Laxity Trackeru v Desert Dream (2026-12-14)

**Důvod.** V úvodu Checknobankh se při návratech nástrojů ozývalo lupání. Číselná shoda mezi hlavičkami původního UNIC a převedeného MODu ponechávala otevřenou otázku jednotek a délky prvního průchodu.

**Rozhodnutí.** Původní rutina pro nástroj 0A nastavila první průchod na 4 820 bajtů a opakování na +1 084 o délce 3 724 bajtů. Načítač UNIC převádí začátek ze čtyřbajtových jednotek a délku ze slov. Pro varianty, kde by takový začátek přesáhl s délkou smyčky rozsah nástroje, zachovává dosavadní dvoubajtovou jednotku. Směšovač přehraje celý vzorek jednou, pak opakuje určený úsek a zachová zlomkovou část pozice při návratu. Poslech opraveného Checknobankh potvrdil odstranění lupání.

**Odkazy.** [Postup měření na původní rutině](../mereni-paula-desert-dream.md) · [PR 9](https://github.com/ByPS128/ModPlayer/pull/9) · [Úkol 8](https://github.com/ByPS128/ModPlayer/issues/8)
