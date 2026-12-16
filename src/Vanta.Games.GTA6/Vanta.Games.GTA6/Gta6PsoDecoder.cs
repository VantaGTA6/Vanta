using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Games.GTA6;

/// <summary>
/// GTA VI (RAGE 9) binary PSO (PRD0: PSIN + LSCH + LENM + LSNS + LGID + LRSC + CHKS)
/// and plain XML metadata decoder.
/// </summary>
public static class Gta6PsoDecoder
{
    public const uint MagicPsin = 0x4E495350u; // "PSIN" (LE read of ASCII 'P','S','I','N')
    public const uint MagicRbf0 = 0x30464252u; // "RBF0"

    public sealed class PsoFieldDef
    {
        public uint NameHash;
        public uint Offset;
        public byte DataType;
        public byte SubType;
        public ushort RefIndex;
        public uint RefHash;
    }

    public sealed class PsoStructDef
    {
        public uint TypeHash;
        public uint NameHash;
        public ushort Flags;
        public uint Size;
        public List<PsoFieldDef> Fields { get; } = new();
    }

    public sealed class PsoEnumDef
    {
        public uint EnumHash;
        public Dictionary<long, uint> Entries { get; } = new();
    }

    public sealed class PsoBlock
    {
        public uint TypeHash;
        public int Length;
        public byte[] Data;
    }

    public sealed class PsoDocument
    {
        public uint Version;
        public int RootBlockId;
        public uint Checksum;
        public Dictionary<uint, PsoStructDef> Structs { get; } = new();
        public Dictionary<uint, PsoEnumDef> Enums { get; } = new();
        public List<PsoBlock> Blocks { get; } = new();
    }

    public static bool IsPso(byte[] data)
        => data != null && data.Length >= 16 && BufferUtil.ReadUint(data, 0) == MagicPsin;

    public static bool IsXml(byte[] data)
    {
        if (data == null || data.Length < 4) return false;
        int i = 0;
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) i = 3;
        while (i < data.Length && i < 64 && (data[i] == ' ' || data[i] == '\t' || data[i] == '\r' || data[i] == '\n')) i++;
        return i < data.Length && data[i] == '<';
    }

    private static uint ReadU32BE(byte[] b, int o)
        => ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

    private static (int BlockId, int DataOffset) DecodePtr(ulong raw)
    {
        if (raw == 0) return (0, 0);
        return ((int)(raw & 0xFFFFu), (int)((raw >> 20) & 0xFFFFFu));
    }

    private static string ResolveHash(uint h)
    {
        if (h == 0x6098A50Eu) return "Key";
        if (h == 0x063FA3F2u) return "Value";
        if (h == 0x00000100u) return "Item";
        if (h == 0x00000101u) return "Entry";
        string s = JenkIndex.TryGetString(h);
        if (!string.IsNullOrEmpty(s)) return SanitizeXmlName(s);
        return $"hash_{h:X8}";
    }

    private static string SanitizeXmlName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "Item";
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_' || (i > 0 && ((c >= '0' && c <= '9') || c == '-' || c == '.'));
            sb.Append(ok ? c : '_');
        }
        return sb.Length > 0 ? sb.ToString() : "Item";
    }

    public static PsoDocument ParsePso(byte[] data)
    {
        if (!IsPso(data)) return null;

        var secs = new Dictionary<string, (int Offset, int Length)>(StringComparer.Ordinal);
        int pos = 0;
        while (pos + 8 <= data.Length)
        {
            string tag = Encoding.ASCII.GetString(data, pos, 4);
            int sz = (int)ReadU32BE(data, pos + 4);
            if (sz < 8 || pos + sz > data.Length) break;
            secs[tag] = (pos, sz);
            pos += sz;
        }

        if (!secs.TryGetValue("LRSC", out var lrscSec) ||
            !secs.TryGetValue("LSCH", out var lschSec) ||
            !secs.TryGetValue("PSIN", out var psinSec))
            return null;

        if (lrscSec.Length < 0x48 ||
            data[lrscSec.Offset + 8] != '0' || data[lrscSec.Offset + 9] != 'D' ||
            data[lrscSec.Offset + 10] != 'R' || data[lrscSec.Offset + 11] != 'P')
            return null;

        var doc = new PsoDocument
        {
            Version = BufferUtil.ReadUint(data, lrscSec.Offset + 0x0C),
            RootBlockId = (int)BufferUtil.ReadUint(data, lrscSec.Offset + 0x18),
        };

        int numStructs = BufferUtil.ReadUshort(data, lrscSec.Offset + 0x40);
        int numEnums = BufferUtil.ReadUshort(data, lrscSec.Offset + 0x42);
        int numBlocks = (int)BufferUtil.ReadUint(data, lrscSec.Offset + 0x44);

        // Parse LSCH
        int off = lschSec.Offset + 8;
        int lschEnd = lschSec.Offset + lschSec.Length;
        var sList = new List<(PsoStructDef Def, int FieldCount)>(numStructs);
        for (int i = 0; i < numStructs && off + 32 <= lschEnd; i++)
        {
            var sd = new PsoStructDef
            {
                TypeHash = BufferUtil.ReadUint(data, off),
                NameHash = BufferUtil.ReadUint(data, off + 4),
                Flags = BufferUtil.ReadUshort(data, off + 8),
                Size = BufferUtil.ReadUint(data, off + 24),
            };
            int fcnt = BufferUtil.ReadUshort(data, off + 30);
            sList.Add((sd, fcnt));
            off += 32;
        }
        foreach (var (sd, fcnt) in sList)
        {
            for (int j = 0; j < fcnt && off + 16 <= lschEnd; j++)
            {
                sd.Fields.Add(new PsoFieldDef
                {
                    NameHash = BufferUtil.ReadUint(data, off),
                    Offset = BufferUtil.ReadUint(data, off + 4),
                    DataType = data[off + 8],
                    SubType = data[off + 9],
                    RefIndex = BufferUtil.ReadUshort(data, off + 10),
                    RefHash = BufferUtil.ReadUint(data, off + 12),
                });
                off += 16;
            }
            doc.Structs[sd.TypeHash] = sd;
        }

        // Parse LENM
        if (secs.TryGetValue("LENM", out var lenmSec) && lenmSec.Length > 8 && numEnums > 0)
        {
            off = lenmSec.Offset + 8;
            int lenmEnd = lenmSec.Offset + lenmSec.Length;
            var eList = new List<(PsoEnumDef Def, int Count)>(numEnums);
            for (int i = 0; i < numEnums && off + 24 <= lenmEnd; i++)
            {
                var ed = new PsoEnumDef { EnumHash = BufferUtil.ReadUint(data, off) };
                int cnt = (int)BufferUtil.ReadUlong(data, off + 16);
                eList.Add((ed, cnt));
                off += 24;
            }
            foreach (var (ed, cnt) in eList)
            {
                for (int j = 0; j < cnt && off + 16 <= lenmEnd; j++)
                {
                    uint vh = BufferUtil.ReadUint(data, off);
                    long val = BitConverter.ToInt64(data, off + 8);
                    ed.Entries[val] = vh;
                    off += 16;
                }
                doc.Enums[ed.EnumHash] = ed;
            }
        }

        // Parse PSIN blocks
        off = psinSec.Offset + 8;
        int psinEnd = psinSec.Offset + psinSec.Length;
        var bMeta = new List<(uint Hash, int Len)>(numBlocks);
        for (int i = 0; i < numBlocks && off + 16 <= psinEnd; i++)
        {
            uint bh = BufferUtil.ReadUint(data, off);
            int blen = (int)BufferUtil.ReadUint(data, off + 4);
            bMeta.Add((bh, blen));
            off += 16;
        }
        while (off < psinEnd && data[off] == 0x70) off++;

        int cur = off;
        foreach (var (bh, blen) in bMeta)
        {
            int safeLen = Math.Max(0, Math.Min(blen, psinEnd - cur));
            byte[] payload = new byte[safeLen];
            if (safeLen > 0) Buffer.BlockCopy(data, cur, payload, 0, safeLen);
            doc.Blocks.Add(new PsoBlock { TypeHash = bh, Length = blen, Data = payload });
            cur += (blen + 15) & ~15;
        }

        if (secs.TryGetValue("CHKS", out var chksSec) && chksSec.Length >= 16)
            doc.Checksum = BufferUtil.ReadUint(data, chksSec.Offset + 12);

        return doc;
    }

    public static string ToXml(PsoDocument doc, int maxDepth = 12, int maxArrayItems = 512)
    {
        if (doc == null || doc.Blocks.Count == 0)
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<PsoEmpty />\n";

        PsoBlock GetBlock(int bid) => (bid >= 1 && bid <= doc.Blocks.Count) ? doc.Blocks[bid - 1] : null;

        var settings = new XmlWriterSettings { Indent = true, IndentChars = "  ", Encoding = Encoding.UTF8 };
        var sb = new StringBuilder();
        using var xw = XmlWriter.Create(sb, settings);

        void EmitStruct(PsoStructDef sd, byte[] buf, int baseOff, int depth)
        {
            if (sd == null || depth > maxDepth) return;
            foreach (var fd in sd.Fields)
            {
                if (fd.NameHash == 0x00000100u) continue;
                EmitElem(ResolveHash(fd.NameHash), buf, baseOff + (int)fd.Offset, fd.DataType, fd.RefHash, sd, fd.RefIndex, depth);
            }
        }

        void EmitArrayItems(PsoBlock blk, int boff, int cnt, PsoFieldDef elemFd, int depth)
        {
            doc.Structs.TryGetValue(blk.TypeHash, out var sd);
            if (sd == null && elemFd != null && elemFd.DataType == 0x05)
                doc.Structs.TryGetValue(elemFd.RefHash, out sd);
            int limit = Math.Min(cnt, maxArrayItems);
            if (sd != null && sd.Size > 0)
            {
                for (int i = 0; i < limit; i++)
                {
                    int ioff = boff + i * (int)sd.Size;
                    if (ioff + sd.Size > blk.Data.Length) break;
                    xw.WriteStartElement("Item");
                    EmitStruct(sd, blk.Data, ioff, depth + 1);
                    xw.WriteEndElement();
                }
            }
            else if (elemFd != null)
            {
                int stride = elemFd.DataType switch
                {
                    0x01 or 0x10 or 0x11 => 1,
                    0x12 or 0x13 or 0x20 => 2,
                    0x14 or 0x15 or 0x21 or 0x4A => 4,
                    0x07 or 0x17 => 8,
                    _ => 0,
                };
                if (stride > 0)
                {
                    for (int i = 0; i < limit; i++)
                    {
                        int ioff = boff + i * stride;
                        if (ioff + stride > blk.Data.Length) break;
                        EmitElem("Item", blk.Data, ioff, elemFd.DataType, elemFd.RefHash, null, 0, depth + 1);
                    }
                }
            }
        }

        void EmitElem(string tag, byte[] buf, int off, byte ftype, uint fref, PsoStructDef owner, ushort refIdx, int depth)
        {
            if (depth > maxDepth || off < 0 || off > buf.Length) return;
            var inv = CultureInfo.InvariantCulture;
            xw.WriteStartElement(tag);
            switch (ftype)
            {
                case 0x01 when off + 1 <= buf.Length:
                    xw.WriteAttributeString("value", buf[off] != 0 ? "true" : "false");
                    break;
                case 0x10 when off + 1 <= buf.Length:
                    xw.WriteAttributeString("value", ((sbyte)buf[off]).ToString(inv));
                    break;
                case 0x11 when off + 1 <= buf.Length:
                    xw.WriteAttributeString("value", buf[off].ToString(inv));
                    break;
                case 0x12 when off + 2 <= buf.Length:
                    xw.WriteAttributeString("value", BitConverter.ToInt16(buf, off).ToString(inv));
                    break;
                case 0x13 when off + 2 <= buf.Length:
                    xw.WriteAttributeString("value", BufferUtil.ReadUshort(buf, off).ToString(inv));
                    break;
                case 0x14 when off + 4 <= buf.Length:
                    xw.WriteAttributeString("value", BitConverter.ToInt32(buf, off).ToString(inv));
                    break;
                case 0x15 when off + 4 <= buf.Length:
                    xw.WriteAttributeString("value", BufferUtil.ReadUint(buf, off).ToString(inv));
                    break;
                case 0x17 when off + 8 <= buf.Length:
                    xw.WriteAttributeString("value", $"0x{BufferUtil.ReadUlong(buf, off):X16}");
                    break;
                case 0x21 when off + 4 <= buf.Length:
                    xw.WriteAttributeString("value", BitConverter.ToSingle(buf, off).ToString("G6", inv));
                    break;
                case 0x31 when off + 12 <= buf.Length:
                case 0x33 when off + 12 <= buf.Length:
                    xw.WriteAttributeString("x", BitConverter.ToSingle(buf, off).ToString("G6", inv));
                    xw.WriteAttributeString("y", BitConverter.ToSingle(buf, off + 4).ToString("G6", inv));
                    xw.WriteAttributeString("z", BitConverter.ToSingle(buf, off + 8).ToString("G6", inv));
                    break;
                case 0x34 when off + 16 <= buf.Length:
                    xw.WriteAttributeString("x", BitConverter.ToSingle(buf, off).ToString("G6", inv));
                    xw.WriteAttributeString("y", BitConverter.ToSingle(buf, off + 4).ToString("G6", inv));
                    xw.WriteAttributeString("z", BitConverter.ToSingle(buf, off + 8).ToString("G6", inv));
                    xw.WriteAttributeString("w", BitConverter.ToSingle(buf, off + 12).ToString("G6", inv));
                    break;
                case 0x4A when off + 4 <= buf.Length:
                {
                    uint h = BufferUtil.ReadUint(buf, off);
                    if (h != 0) xw.WriteString(ResolveHash(h));
                    break;
                }
                case 0x60 when off + 1 <= buf.Length:
                case 0x62 when off + 4 <= buf.Length:
                {
                    long v = ftype == 0x62 ? BitConverter.ToInt32(buf, off) : buf[off];
                    if (doc.Enums.TryGetValue(fref, out var ed) && ed.Entries.TryGetValue(v, out uint vh))
                        xw.WriteString(ResolveHash(vh));
                    else
                        xw.WriteAttributeString("value", v.ToString(inv));
                    break;
                }
                case 0x63 when off + 4 <= buf.Length:
                case 0x64 when off + 4 <= buf.Length:
                case 0x65 when off + 4 <= buf.Length:
                    xw.WriteAttributeString("value", $"0x{BufferUtil.ReadUint(buf, off):X8}");
                    break;
                case 0x42 when off + 8 <= buf.Length:
                case 0x44 when off + 8 <= buf.Length:
                case 0x4F when off + 8 <= buf.Length:
                {
                    var (bid, boff) = DecodePtr(BufferUtil.ReadUlong(buf, off));
                    var blk = GetBlock(bid);
                    if (blk != null && boff >= 0 && boff < blk.Data.Length)
                    {
                        int end = Array.IndexOf<byte>(blk.Data, 0, boff);
                        if (end < 0) end = blk.Data.Length;
                        xw.WriteString(Encoding.UTF8.GetString(blk.Data, boff, end - boff));
                    }
                    break;
                }
                case 0x05:
                    if (doc.Structs.TryGetValue(fref, out var inlineSd))
                        EmitStruct(inlineSd, buf, off, depth + 1);
                    break;
                case 0x07 when off + 8 <= buf.Length:
                {
                    var (bid, boff) = DecodePtr(BufferUtil.ReadUlong(buf, off));
                    var blk = GetBlock(bid);
                    if (blk != null && (doc.Structs.TryGetValue(blk.TypeHash, out var sd) || doc.Structs.TryGetValue(fref, out sd)))
                    {
                        xw.WriteAttributeString("type", ResolveHash(sd.TypeHash));
                        EmitStruct(sd, blk.Data, boff, depth + 1);
                    }
                    break;
                }
                case 0x52 when off + 16 <= buf.Length:
                {
                    var (bid, boff) = DecodePtr(BufferUtil.ReadUlong(buf, off));
                    int cnt = BufferUtil.ReadUshort(buf, off + 8);
                    xw.WriteAttributeString("count", cnt.ToString(inv));
                    var blk = GetBlock(bid);
                    if (blk != null && cnt > 0)
                    {
                        var elemFd = (owner != null && refIdx < owner.Fields.Count) ? owner.Fields[refIdx] : null;
                        EmitArrayItems(blk, boff, cnt, elemFd, depth + 1);
                    }
                    break;
                }
                case 0x5C when off + 16 <= buf.Length:
                {
                    int cnt = (int)BufferUtil.ReadUint(buf, off);
                    var (bid, boff) = DecodePtr(BufferUtil.ReadUlong(buf, off + 8));
                    xw.WriteAttributeString("count", cnt.ToString(inv));
                    var blk = GetBlock(bid);
                    if (blk != null && cnt > 0)
                    {
                        var elemFd = (owner != null && refIdx < owner.Fields.Count) ? owner.Fields[refIdx] : null;
                        EmitArrayItems(blk, boff, cnt, elemFd, depth + 1);
                    }
                    break;
                }
                case 0x71 when off + 24 <= buf.Length:
                {
                    var (bid, boff) = DecodePtr(BufferUtil.ReadUlong(buf, off + 8));
                    int cnt = BufferUtil.ReadUshort(buf, off + 16);
                    xw.WriteAttributeString("count", cnt.ToString(inv));
                    var blk = GetBlock(bid);
                    if (blk != null && cnt > 0 && doc.Structs.TryGetValue(blk.TypeHash, out var sd) && sd.Size > 0)
                    {
                        int limit = Math.Min(cnt, maxArrayItems);
                        for (int i = 0; i < limit; i++)
                        {
                            int ioff = boff + i * (int)sd.Size;
                            if (ioff + sd.Size > blk.Data.Length) break;
                            xw.WriteStartElement("Item");
                            EmitStruct(sd, blk.Data, ioff, depth + 1);
                            xw.WriteEndElement();
                        }
                    }
                    break;
                }
                default:
                    xw.WriteAttributeString("rawType", $"0x{ftype:X2}");
                    break;
            }
            xw.WriteEndElement();
        }

        var rootBlk = GetBlock(doc.RootBlockId) ?? doc.Blocks[^1];
        xw.WriteStartDocument();
        xw.WriteStartElement(ResolveHash(rootBlk.TypeHash));
        xw.WriteAttributeString("psoVersion", doc.Version.ToString(CultureInfo.InvariantCulture));
        xw.WriteAttributeString("blocks", doc.Blocks.Count.ToString(CultureInfo.InvariantCulture));
        xw.WriteAttributeString("structs", doc.Structs.Count.ToString(CultureInfo.InvariantCulture));
        if (doc.Structs.TryGetValue(rootBlk.TypeHash, out var rootSd))
            EmitStruct(rootSd, rootBlk.Data, 0, 0);
        xw.WriteEndElement();
        xw.WriteEndDocument();
        xw.Flush();
        return sb.ToString();
    }

    public static string DecodeToXml(byte[] data)
    {
        if (IsPso(data))
        {
            var doc = ParsePso(data);
            return doc != null ? ToXml(doc) : null;
        }
        if (IsXml(data))
            return TextUtil.GetUTF8Text(data);
        return null;
    }
}
