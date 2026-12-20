# Audio banks (ADAT containers, `.awc`)

Implemented in `src/Vanta.Games.GTA6/Integration/Audio/` (`AwcBank.cs` header and packets, `AwcCodec.cs`
decoding and WAV/Ogg output, `AwcAudio.cs` Explorer panel model). Opus is decoded with Concentus
(BSD-3-Clause, a NuGet dependency).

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
