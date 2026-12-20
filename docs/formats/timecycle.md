# Timecycle and weather

## Purpose

Weather, time-of-day lighting and timecycle modifiers are plain XML documents, for example in
`common.rpf`. Vanta parses them into modifiers, weather cycles and time samples. The decoder is a
library: Vanta's renderer has its own atmosphere and does not consume these values yet.

## Where in Vanta

| Path | Role |
|---|---|
| `src/Vanta.Games.GTA6/Integration/Timecycle/XmlReader.cs` | `XmlReaderLite`: small XML parser, several documents per entry, number lists |
| `src/Vanta.Games.GTA6/Integration/Timecycle/TimecycleModels.cs` | `DocKind`, `Modifier`, `Axis`, `Cycle`, `TimecycleParser` |
| `src/Vanta.Games.GTA6/Integration/Timecycle/TimecycleDecoder.cs` | Decodes all documents of an archive and names modifier files |
| `src/Vanta.Games.GTA6/Integration/Timecycle/TimecycleIntegration.cs` | Registration |

## Structure as Vanta reads it

**Verified** (`TimecycleTests`: file list, modifier and cycle counts, time samples, sampled modifiers
and one full cycle match SixNG's output on the same archive. An optional test compares everything with
a complete SixNG dump. Synthetic tests cover the XML reader and file naming).

### Container

An entry is UTF-8 text, optionally with a BOM. One entry can hold several XML documents back to back,
and `ParseAll` splits them. Encrypted entries in the external listing are skipped.

### Document kinds (by root element)

| Root element | Kind | Content as read |
|---|---|---|
| `timecycle_modifier_data` | Modifiers | `modifier` elements |
| `timecycle_keyframe_data` | Cycle | `cycle` with `region` children, plus `High_Level_Vars` |
| `time_data` | Time samples | `sample` elements (name, hour, underwater modifier, interpolation type) and `region` names |
| `CContentsOfWeatherXmlFile` | Weather | Generic JSON conversion |
| `CustomClouds` | Clouds | Generic JSON conversion |
| `CDataFileMgr__ContentChangeSetDef` | File list | Only if it lists `TIMECYCLEMOD_FILE` entries: their file names, in order |

### Modifier

Attribute `name`, the other attributes in file order, `submodifiers` (a list of names) and variables:
every leaf child whose text parses as numbers. Each variable gives a list of numbers. Vanta treats the
first as the value and the second as a number whose meaning is **Unknown**. `axis` children carry
their own attributes and variables. Other structured children (weather module blocks) are kept as
generic JSON. A variable written twice is kept twice. Which copy the game uses is **Unknown**.

### Cycle

`cycle@name`, and for each `region@name` a variable list with one number per time sample. The sample
times come from the `time_data` document.

### Naming modifier files

Modifier documents carry no file name. The content change set lists the names, and the archive packs
files in case-insensitive name order, so the documents in offset order are a subsequence of the sorted
list. Vanta aligns them by how well modifier names match each listed name (area code prefix or word
overlap). **Provisional**: a heuristic from SixNG.

## Not decoded yet

- How the game interpolates between samples and applies modifiers.
- Derived daylight and lighting values (SixNG `daylight.rs` is not ported).
- The full variable catalogue (`timecycle::variables` is not ported). Variable meanings follow their
  names only.

## Credits

Ported from SixNG `timecycle.rs` (`Node`, `parse_xml`, `modifiers`, `cycle`, `time_samples`,
`key_tokens`, `fit`, `name_files`, `decode`, `select`); see `Integration/World/NOTICE.md`.
