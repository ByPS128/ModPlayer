# ADR: deník dodaných změn a rozhodnutí

Každý dodaný přírůstek (feature, oprava s rozhodnutím) má v této složce **vlastní soubor**. Slouží jako sdílená
paměť: „tohle už máme hotové a udělali jsme to takhle“.

## Proč soubory, ne jeden deník

Jeden sdílený deník končí při dvou souběžných větvích merge konfliktem. Osvědčené řešení (ADR s datem v názvu):
**jeden soubor na změnu s unikátním názvem a žádný sdílený seznam**. Přehled je výpis této složky seřazený podle názvu.

## Pravidla

- **Název:** `adr_YYYY_MM_DD_PR<číslo>_<slug>.md`, např. `adr_2026_12_06_PR1_opravy-padu.md`. Datum je den dodání,
  číslo je pull request na GitHubu, ve kterém zápis jede, slug jsou 2 až 5 slov (kebab-case, bez diakritiky).
  Zápis bez pull requestu (commit rovnou do `main`): `adr_YYYY_MM_DD__001_<slug>.md`.
- **Zápis jede ve stejné větvi a pull requestu jako změna.** Číslo vznikne až založením pull requestu, soubor se
  proto přidává commitem hned potom. Když review něco změní, soubor se upraví ještě v téže větvi.
- **Žádný index, seznam ani obsah** (ani tady, ani v `.sln`): každý sdílený seznam by konflikty vrátil.
- **Append-only, point-in-time:** soubor popisuje stav v okamžiku dodání a později se nepřepisuje. Změna = nový soubor.
- **Není to specifikace** ani živá dokumentace (`README.md`) nebo konvence (`CLAUDE.md`).

## Obsah souboru

Jen fakta, krátce: proč se rozhodovalo a co se rozhodlo. Bez průběhu práce (jak se hledalo, měřilo a ověřovalo krok
za krokem) a bez připisování lidem (kdo co chtěl nebo navrhl).

```markdown
# Název změny (YYYY-MM-DD)

**Důvod.** Problém nebo potřeba, kvůli které se rozhodovalo (1 až 3 věty).

**Rozhodnutí.** Co se udělalo, krátké odrážky; zamítnutá varianta jednou větou s důvodem, čísla měření jen tam, kde
o rozhodnutí rozhodla.

**Odkazy.** Pull request a související issue jako plné URL.
```
