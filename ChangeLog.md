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

### 2026-12-07
Console UI (ModPlayer.Tui) with a song browser and a now playing screen; the player becomes a library.
* Projects: ModPlayer is a class library, the demo program moved to ModPlayer.Cli, the new UI is ModPlayer.Tui (Terminal.Gui v2, .NET 10).
* Player API for front ends: playback snapshot matched to the position the sound card plays, pause and resume, JumpToOrder from row 0 at the next tick, end of song with RepeatSong, song duration, per-channel samples for scopes, equalizer and settings getters, NoteNames.
* The library no longer writes to the console. All songs in Mods are copied to the output.
