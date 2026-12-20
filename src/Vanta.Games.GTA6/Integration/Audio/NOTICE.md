# NOTICE

Audio banks (ADAT containers, `.awc`). Parts are ported from **SixNG** (GPL-3.0), commit `fe174a96`,
`crates/sixng-core/src/audio.rs`; the header layout is also documented by **rpf9-audio** (MIT), commit `33c08397`
(`docs/FORMAT.md`, `src/rpf9_audio/awc.py`, `src/rpf9_audio/blocks.py`). Opus is decoded with **Concentus**
(BSD-3-Clause). Licence texts are in the repository `NOTICE.md`.

- `AwcBank.cs`: `audio.rs` (`parse_header`, `read_formats`, `embedded_name`, `packets`, `music_channels`,
  `packet_samples`, `packet_channels`; codec ids at 0x1C of the 32-byte format chunk: 11 Opus, 0 PCM16, 2 PCM float32,
  5 XMA2). Header flags and the 2 KiB packet framing as in rpf9-audio `awc.py`.
- `AwcCodec.cs`: `audio.rs` (`decode`, `wav`, `pcm_wav`, `ogg_crc`, `ogg_page`, `ogg_opus`, `xma2_frames`,
  `xma2_riff`, `pre_skip`). The Opus decoder itself is Concentus.
- `AwcAudio.cs`: new Vanta code (Explorer audio panel model).

Not decoded, and listed as such in the panel: XMA2 (exported losslessly as `.xma` for an external XMA2 decoder) and
unknown codec ids (exported raw). Music stems beyond the layout above fail with a message instead of guessing.
No game audio, names or hashes are included; the tests build synthetic banks.
