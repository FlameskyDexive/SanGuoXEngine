# P8 Wwise event report

- `Tools/wwise2ogg/wwise_report.py` parses the source `SoundbanksInfo.xml` without importing Lua or Wwise runtime code.
- The real Windows bank index was parsed successfully with schema 12 and 17,341 included events.
- The report records event IDs, FNV-1 hashes, bank, language, duration and duration type.
- `.wem` decoding and OGG encoding remain open because this host has no verified `vgmstream-cli` and Vorbis-capable `ffmpeg` pair. The editor demo uses the generated PCM cue bridge until that adapter is installed and verified.
