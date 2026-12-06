# Časování Fxx a skoků ověřené proti referenčním přehrávačům (2026-12-07)

**Co.**

- **`Fxx` do `0x20` včetně nastavuje speed, vyšší hodnota tempo** (dřív hranice `< 0x20`, takže `F20` bylo tempo
  32 BPM). `klisje.mod` má `F20` na posledním řádku patternu 32 jako pomlku na jeden řádek; s tempem 32 BPM hrál
  celý zbytek 3,9× pomaleji s mezerami ticha. Délka skladby 29:03 → 13:21.
- **`Dxx` na posledním řádku patternu** pokračuje dalším orderem za tím, jehož řádek se hraje (`LastPlayedOrder + 1`).
  Dřív se počítalo od `_order`, které už posunul konec patternu, a jeden order se přeskočil (odložený nález 2).
  `cndmcrrp.mod` po patternu 22 přeskočil order 21 a pattern 25 hrál od půlky bez jeho `F06`, tedy dvakrát rychleji.
- **Skok (`Bxx`, `Dxx`) na řádku se zpožděním patternu (`EEx`, x > 0)** cílový řádek nehraje a pokračuje řádkem za
  ním; přeteče-li za konec patternu, dalším orderem od řádku 0.
- **Regresní test délek** (`RealSongsTests.SongDuration_SupportedSong_MatchesReferencePlayer`): 40 skladeb z repa
  proti libopenmpt, `klisje.mod` proti Impulse Trackeru. Chyba ve skocích nebo časování se projeví změnou délky.

**Jak (klíčová rozhodnutí).**

- **Reference:** libopenmpt a libmodplug z ffmpeg 7.1 (`ffprobe -f libopenmpt`, `-f libmodplug`), nahrávky z YouTube
  stažené přes yt-dlp a srovnané s rendery přehrávače vzájemnou korelací obálky a energie v kmitočtových pásmech.
- **R34 b (Petr):** `klisje.mod` hrají reference různě. Impulse Tracker (nahrávka 13:21) a libmodplug (801 s) berou
  `F20` jako speed a `F30` jako tempo 48 BPM (od orderu 83 do konce hraje pomaleji). OpenMPT skladbu pozná jako
  „ProTracker (VBlank)“ (značka M.K., Fxx 0x20 až 0x63, s tempem aspoň 8 minut, s VBlank kratší) a bere všechna Fxx
  jako speed, 10:37. ProTracker 2 by `F20` bral jako 32 BPM jako dřív my. Petr zvolil výklad Impulse Trackeru podle
  nahrávky; zvuk z videa za patternem 32 s ním sedí (shoda obálky 0,85 až 0,97, s dřívější verzí 0,3 až 0,5).
- **R35:** nahrávka verze SOTA (`Condom Corruption SOTA version`, 3:25, stejná verze jako soubor) sedí s opravenou
  verzí celou délkou s posunem do 0,4 s; dřívější verze se od 72 s rozjíždí a končí o 16,7 s napřed. Dlouhá verze na
  YouTube (5:39) jako reference neslouží: autor soubor zkrátil právě skoky `Dxx` do patternu 13.
- **R36:** pravidlo z OpenMPT (`CSoundFile::NextRow`: „When having an EEx effect on the same row as a Dxx jump, the
  target row is not played in ProTracker. Test case: DelayBreak.mod (based on condom_corruption by Travolta)“;
  podmínka je jen typ MOD a zpoždění > 0, platí i pro `Bxx`). Nahrávka SOTA ho potvrzuje: bez něj se render za 104 s
  rozjede o 2,1 s. `cndmcrrp.mod` 190,86 s → 207,32 s, libopenmpt 207,30 s.
- **TDD:** testy v `Effects/PositionJumpTests` a `Playback/PlaybackSnapshotTests` selhaly na dřívějším kódu
  (order 2 místo 1, řádek 5 místo 6, speed 6 místo 32); `EE0` a `F21` hlídají zachované chování.
- **Neověřeno:** sedm skladeb trvá o 0,02 až 0,18 s déle než v libopenmpt, stejně před opravami i po nich (odložený
  nález 16); test jim dává toleranci 0,2 s.
- Postup měření (skripty) nezůstal v repu, byl jednorázový: kopie knihovny s přepínatelným výkladem Fxx,
  `dotnet run` souborové aplikace, ffprobe a numpy.

**Odkazy.**

- PR: https://github.com/ByPS128/ModPlayer/pull/3
- Nahrávky: https://youtu.be/f_gRZQ_G4yI (klisje, Impulse Tracker), https://youtu.be/SMYVZZaIMx0 (Condom Corruption,
  verze SOTA), https://youtu.be/ISfFlLxEajw (Condom Corruption, dlouhá verze)
- OpenMPT: https://github.com/OpenMPT/openmpt/blob/master/soundlib/Sndmix.cpp,
  https://github.com/OpenMPT/openmpt/blob/master/soundlib/Load_mod.cpp
