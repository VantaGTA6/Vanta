# Audio banks (ADAT containers, `.awc`)

Implemented in `src/Vanta.Games.GTA6/Integration/Audio/` (`AwcBank.cs` header and packets, `AwcCodec.cs`
decoding and WAV/Ogg output, `AwcAudio.cs` Explorer panel model). Opus is decoded with Concentus
(BSD-3-Clause, a NuGet dependency).

## Finding banks

Banks are stored in `audio.rpf` as they are, without zlib. `AudioBankIndex.cs` finds them by their magic at a
16-byte step, checks the header and takes the size from the end of the last chunk. The bank list is part of
**Build index**; banks are named by offset because their file names exist only in the archive table.

## Codecs

The codec id is at 0x1C of the 32-byte format chunk:

| Id | Codec |
|---|---|
| 11 | Opus |
| 0 | PCM16 |
| 2 | PCM float32 |
| 5 | XMA2 |

## Not decoded

- XMA2: exported losslessly as `.xma` for an external XMA2 decoder.
- Unknown codec ids: exported raw.
- Music stems beyond the layout above fail with a message instead of guessing.

No game audio, names or hashes are included; the tests build synthetic banks.
