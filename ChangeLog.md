### 2024-04-14
Project has been started. The project is a simple music player that can play Amiga mod songs formated files.

### 2024-04-16
A new feature, SongLoader, has been introduced. It works with a set of implementations of the ISongLoader interface. The loader that can parse the given song into a format that the player can play, performs the parsing and plays it.

### 2026-12-06
Crash and playback accuracy fixes, covered by new unit tests (xUnit) and a mixer benchmark (BenchmarkDotNet).
* Crashes fixed: volume above 64 (Cxx, instrument header), E90 retrigger, tremolo, 8-bit stereo output, missing output directory.
* Accuracy: tempo (exact 2.5 / BPM tick length), pitch (PAL Amiga clock), negative sample conversion, WAV export length, stereo pan as channel separation from mono (0) to full Amiga stereo (100), first pattern loop, EC0 and ED0.
* Stop() stops the playback, the equalizer filters each channel separately at the player sample rate, Read() no longer prints dots.
* Loaders create a new song for every load; UNIC files are recognized by their structure, unsupported formats throw NotSupportedException.

Console UI (ModPlayer.Tui) with a song browser and a now playing screen; the player becomes a library.
* Projects: ModPlayer is a class library, the demo program moved to ModPlayer.Cli, the new UI is ModPlayer.Tui (Terminal.Gui v2, .NET 10).
* Player API for front ends: playback snapshot matched to the position the sound card plays, pause and resume, JumpToOrder from row 0 at the next tick, end of song with RepeatSong, song duration, per-channel samples for scopes, equalizer and settings getters, NoteNames.
* The library no longer writes to the console. All songs in Mods are copied to the output.

### 2026-12-07
Playback timing verified against libopenmpt, libmodplug and recordings of real playback.
* Fxx: values up to 0x20 set the speed, higher values the tempo, as in Impulse Tracker and ModPlug (klisje.mod no longer slows down to 32 BPM).
* Dxx on the last row of a pattern no longer skips the next order (cndmcrrp.mod).
* A jump (Bxx, Dxx) on a row with a pattern delay (EEx) skips the target row, as in ProTracker.
* Song durations of all songs in the repository are checked against the reference players.

Sticky pattern view in the console UI (default, S switches to the classic view): the next order follows the end of the pattern like in Open Cubic Player, the rows above are the rows that really played, the preview below plays Bxx and Dxx jumps and E6x loops like the player, row 00 and jump targets are marked red, row numbers are shown on both sides.
* The playback snapshot carries the next position, the pattern loop state of every channel and the last 64 played rows.

JumpToOrder sets the speed and tempo the target order starts with in normal playback, in both directions (teenagdi.mod played at the wrong speed after jumping with the arrow keys). The song analysis remembers them for every position; an order the song never reaches gets them from the Fxx commands of the orders before it.

Code style is enforced by the build (.editorconfig with EnforceCodeStyleInBuild).
* Fields have no underscore prefix: camelCase, constants and static readonly fields PascalCase.
* Every block has braces, a block is followed by a blank line, local variables use var.
* Conditional expressions are formatted on three lines by the Rider (ReSharper) formatter settings in .editorconfig.

Own style analyzers (tools/ModPlayer.Analyzers) are part of the build, with code fixes for Rider and dotnet format.
* MP0001: a conditional expression that is the whole value of an assignment, an initializer, a return or an expression-bodied member is on three lines.
* MP0002: a conditional expression inside another expression (an argument, parentheses, a tuple, a lambda) is on one line.
* MP0003: an argument or parameter list that does not fit on a line of 120 characters, or is wrapped only partly, has every item on its own line.
