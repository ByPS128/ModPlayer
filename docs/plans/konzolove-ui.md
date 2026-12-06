# Konzolové UI přehrávače

Rozdělaná práce ve větvi `feature/console-ui` (worktree `C:\repo\github\ByPS\ModPlayer-worktrees\console-ui`).
Pokus: když se nepovede, větev se zahodí.

## Záměr

Konzolová aplikace, ve které se vybere skladba a pak se ukazuje, jak hraje (pattern, VU kanálů, čas). Přehrávač
a UI jsou oddělené: přehrávač je knihovna, UI samostatný projekt, který ho ovládá jen přes jeho veřejné rozhraní.

## Rozhodnutí (Petr, 6. 12. 2026)

| Bod | Rozhodnutí |
|---|---|
| R17 rozdělení projektů | `src/ModPlayer` knihovna, dnešní `Program` s ekvalizérem v `src/ModPlayer.Cli`, nové UI v `src/ModPlayer.Tui`. Skladby zůstávají v `src/ModPlayer/Mods` (hledají je tam testy), do výstupu se kopírují přes referenci. |
| R18 UI knihovna | Terminal.Gui v2 (2.6.0, MIT). Cílí jen na net10.0, proto je `ModPlayer.Tui` na net10.0, přehrávač zůstává na net8.0. |
| R19 jeden proces | UI a přehrávač běží v jednom procesu. Samostatný proces (služba na pozadí + klient) by šel později nad stejným rozhraním. |
| R20 větev | `feature/console-ui`, tento plán. |
| R21 konec skladby | Podle nastavení, výchozí je opakovat. Bez opakování se po konci skladby přejde na další skladbu ze seznamu. |
| R22 délka a čas | Celková délka, uplynulý čas, ukazatel průběhu. Pozor na skladby, které se cyklí: délka je jeden průchod do prvního návratu na už hranou pozici. Posun ve skladbě po orderech. |
| R23 odkud skladby | Procházení složek na disku, výchozí `Mods`, a cesta ke skladbě nebo složce jako argument příkazové řádky. |
| R24 ovládání za běhu | Pauza, hlasitost, stereo pan, vypínání kanálů, převzorkování (resampling), ekvalizér s posuvníky. Přepínání mono, stereo a 8 bitů za běhu ne (potřebuje nový zvukový výstup). |
| R25 osciloskop | Přehrávač dává ven vzorky jednotlivých kanálů (rozhraní hned v první verzi), kreslení osciloskopu „pokud to půjde“. |
| Ukázka | Jakmile bude funkční část, ukázat Petrovi (snímek obrazovky a příkaz ke spuštění). |

## Architektura

**Příkazy dovnitř, snímek ven** (vzor libxmp `xmp_get_frame_info` a libopenmpt `get_current_row`):

- **Snímek stavu** (`PlaybackSnapshot`) vzniká v přehrávači na každém ticku: order, pattern, řádek, tick, speed, BPM,
  čas ve skladbě, příznak konce, a pro každý kanál nástroj, perioda a hlasitost. Snímek je neměnný objekt v kruhovém
  bufferu, UI si ho čte bez zámků zhruba 30× za sekundu.
- **Zpoždění zvuku.** NAudio `WaveOutEvent` drží 300 ms bufferu (`DesiredLatency` 300, 2 buffery), mixer je tedy
  o 2 až 3 řádky napřed. Snímek nese pozici ve výstupu (`OutputFrame`) a přehrávač vrátí ten, který odpovídá
  `IWavePosition.GetPosition()` (bajty skutečně přehrané zvukovkou; `WaveOutEvent` rozhraní implementuje).
- **Skok na order** mění několik polí, se kterými pracuje vlákno zvuku, proto jde přes frontu a provede se na hranici
  ticku. Jednoduchá nastavení (hlasitost, pan, kanál zapnut, resampling) se zapisují atomicky; tabulka hlasitostí
  se staví stranou a vymění se celá.
- **Pauza** přes `IWavePlayer.Pause()`, obnovení přes `Play()` (NAudio z pauzy pokračuje).
- **Konec skladby a délka.** Přehrávač pozná konec, když skokem (Bxx, Dxx, konec seznamu orderů) dorazí na pozici
  (order, řádek), kterou už hrál; návraty smyčky E6x se nepočítají. Délku a čas každé pozice spočítá při
  `PrepareToPlay` rychlým průchodem bez mixu na kopii skladby (E5x mění finetune nástroje a `PrepareToPlay` zapíná
  kanály, originál se měnit nesmí).
- **Vzorky kanálů** (osciloskop, VU): kruhový buffer na kanál zhruba na 1 s, zapíná se příznakem, aby mixer bez UI
  nic nestál. Výkon se měří benchmarkem `MixerBenchmarks` před změnou a po ní.

## Obrazovky a klávesy (první verze)

- **Výběr skladby:** složky a soubory skladeb, informace o vybrané skladbě (název, formát, kanály, délka).
- **Přehrávání:** hlavička (skladba, formát, order/pattern/řádek, speed/BPM, čas a průběh, nastavení), pattern
  s aktuálním řádkem uprostřed, VU nad kanály, nástroje se zvýrazněním hrajících.
- **Klávesy** (podle xmp a cli-modplayer): mezerník pauza, ←/→ předchozí a další order, 1 až 9 vypnutí kanálu,
  +/- hlasitost, R opakování, N a P další a předchozí skladba, Esc zpět na výběr.

## Postup

1. R17 rozdělení projektů, build a testy zelené.
2. Přehrávač přes TDD: veřejné API ekvalizéru, skok na order přes frontu, pauza, snímek a jeho synchronizace se
   zvukem, konec skladby a opakování, délka a čas, vzorky kanálů s benchmarkem.
3. `ModPlayer.Tui` a testy jeho logiky obrazovek (model obrazovky bez terminálu).
4. Ukázka Petrovi.
5. Dokumentace (`README.md`, `CLAUDE.md`, `ChangeLog.md`), PR, ADR s číslem PR.

## Pasti

- Terminal.Gui 2.6.0 závisí na Microsoft.Extensions 11.0.0 a cílí jen na net10.0 (SDK 10 na stroji je).
- Dokumentace Terminal.Gui se mezi stránkami rozchází (`OnDrawingContent()` × `OnDrawContent(Rectangle)`,
  `RequestStop()` × `RequestStop(IRunnable?)`, časovač není popsaný): podpisy ověřit v DLL 2.6.0 (`ilspycmd`).
- Snímek nesmí blokovat vlákno zvuku: žádné zámky v `Read`, jen výměna referencí.

## Stav

- Větev a worktree založené z `origin/main` (`2f992d0`).
- Hotovo (body 1 až 3 postupu): rozdělení projektů, API přehrávače (ekvalizér, skok na order, pauza, snímek,
  konec skladby a délka, vzorky kanálů, nastavení), `NoteNames`, knihovna nepíše do konzole, `ModPlayer.Tui`
  (výběr skladby, přehrávání, ekvalizér) a jeho testy.
- Klávesy počítají s českou klávesnicí (Petr ji používá): kanály číslicemi i `+ěščřžýáí`, hlasitost šipkami,
  pan čárkou a tečkou, jinak písmena mimo Y a Z.
- Ukázka Petrovi proběhla (6. 12. 2026). Pak schváleno: R28 celá složka `Mods` do výstupu (kromě `.url`, `.mp3`,
  `.wav`, `.zip`), R29 nepodporované soubory ve výběru šedě s poznámkou, R31 snímky do README (`docs/images/`,
  skladba `cndmcrrp.mod` podle Petra). Petrova poznámka: hlasitost a pan ukazují hodnotu i rozsah. R30 (S3M) teď ne,
  samostatná větev později.
- R27 (`BenchmarkDotNet.Artifacts` do `.gitignore`) schváleno a hotovo. R32: PR do `main`, merguje Petr.
- **R26 (zpomalení převzorkování o 5 až 10 %, tabulka níže) dělat 7. 12. 2026** (Petr: „R26 uděláme zítra“).
  Postup: nová větev z `origin/main` po merge PR, benchmark `main` proti větvi v klidu (nic jiného neběží),
  podezření na vnitřní smyčku `ModPlay.MixTickChunk` (nová větev `trackSamples is not null` a čtení
  `ResamplingEnabled` uvnitř smyčky); zkusit vlastnost načíst do lokální proměnné před smyčkou, případně dvě
  varianty smyčky. Výsledek s čísly do ADR.
- Jednou se při focení přeskočily skladby (8_belle-helene → fatale). V 11 bězích s diagnostikou se to nezopakovalo
  a nepřišla žádná klávesa; nejspíš psal Petr ve chvíli, kdy okno testu převzalo fokus (neověřeno).
- UI je v `main` (PR 2), opravy časování z poslechu skladeb také (PR 3). Plynulé pattern view (R38 až R42) jde
  ve větvi `feature/sticky-pattern-view`.
- Zbývá: R26.

## Budoucí možnosti (neplánované, Petr 7. 12. 2026)

- Registrovat přehrávač ve Windows jako program pro `.mod` a další přípony skladeb (otevření dvojklikem).
  Předtím zjistit, kolik souborů vydání potřebuje: `dotnet publish` umí jeden spustitelný soubor i s runtime
  (`-p:PublishSingleFile=true --self-contained`); velikost a případné soubory navíc pro Terminal.Gui neověřeno.

## Měření mixeru (`MixerBenchmarks`, μs na 1 s zvuku)

| Skladba, převzorkování | `main` 2f992d0 | větev, vzorky kanálů vypnuté | větev, zapnuté |
|---|---|---|---|
| space_debris, ne | 372,5 | 364,9 | 449,8 |
| space_debris, ano | 714,0 | 750,3 | 823,3 |
| 8_belle-helene-8ch, ne | 473,8 | 416,4 | 574,7 |
| 8_belle-helene-8ch, ano | 923,1 | 1 017,7 | 1 105,5 |

Snímky přehrávání alokují 7,8 až 10,9 KB za sekundu (jeden snímek na tick). S převzorkováním je větev pomalejší
o 5 až 10 % i bez vzorků kanálů; příčina zatím neověřená (podezření: rozložení registrů ve vnitřní smyčce mixu).
