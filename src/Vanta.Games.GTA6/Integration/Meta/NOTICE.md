# NOTICE

`RbfFile.cs` reads RBF0 binary XML (GTA V layout and GTA VI's variant with 64-bit scalars) into XML text. Ported from
**OpenSix** (GPL-3.0), https://github.com/mybugga/OpenSix, commit `609db7b6`, `src/OpenSix.Core/Formats/Meta/RbfFile.cs`.
Read side only: the XML-to-RBF writer (`RbfFile.Xml.cs`) is not ported; the float formatter and Latin-1 text decoding
replace OpenSix's `MetaXmlWriter.FormatFloat` and package encoding. The tests build their own RBF0 files.
