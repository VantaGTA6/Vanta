"""GTA VI (RAGE 9) binary PSO (PRD0 / PSIN+LSCH+LENM+LSNS+LGID+LRSC+CHKS) & XML metadata decoder."""

from __future__ import annotations

import struct
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from typing import Dict, List, Optional, Tuple


# Common RAGE Jenkins hashes for readable XML tags when no external dictionary is loaded
KNOWN_HASHES: Dict[int, str] = {
    0x6098A50E: "Key",
    0x063FA3F2: "Value",
    0x00000100: "Item",
    0x00000101: "Entry",
}


@dataclass
class PsoFieldDef:
    name_hash: int
    offset: int
    data_type: int
    sub_type: int
    ref_index: int
    ref_hash: int


@dataclass
class PsoStructDef:
    type_hash: int
    name_hash: int
    flags: int
    size: int
    fields: List[PsoFieldDef] = field(default_factory=list)


@dataclass
class PsoEnumDef:
    enum_hash: int
    entries: Dict[int, int] = field(default_factory=dict)  # value -> name_hash


@dataclass
class PsoBlock:
    type_hash: int
    length: int
    data: bytes


@dataclass
class PsoDocument:
    version: int
    root_block_id: int
    structs: Dict[int, PsoStructDef]
    enums: Dict[int, PsoEnumDef]
    blocks: List[PsoBlock]
    sections: Dict[str, int]
    checksum: int = 0


def is_pso(data: bytes) -> bool:
    return len(data) >= 16 and data[:4] == b"PSIN"


def is_xml(data: bytes) -> bool:
    if len(data) < 5:
        return False
    s = data[:64].lstrip(b"\xef\xbb\xbf \t\r\n")
    return s.startswith(b"<?xml") or s.startswith(b"<")


def _fmt_hash(h: int) -> str:
    return KNOWN_HASHES.get(h, f"hash_{h:08X}")


def _decode_ptr(raw: int) -> Tuple[int, int]:
    """Decode Rsc8MetaPointer u64 -> (block_id_1based, data_offset)."""
    if raw == 0:
        return 0, 0
    block_id = raw & 0xFFFF
    data_offset = (raw >> 20) & 0xFFFFF
    return block_id, data_offset


def parse_pso(data: bytes) -> PsoDocument:
    """Parse GTA 6 PRD0 PSO binary buffer into structured schema + blocks."""
    if not is_pso(data):
        raise ValueError("Not a PSIN/PRD0 PSO buffer")

    secs: Dict[str, bytes] = {}
    sec_sizes: Dict[str, int] = {}
    pos = 0
    while pos + 8 <= len(data):
        tag = data[pos : pos + 4].decode("ascii", errors="replace")
        sz = struct.unpack_from(">I", data, pos + 4)[0]
        if sz < 8 or pos + sz > len(data):
            break
        secs[tag] = data[pos : pos + sz]
        sec_sizes[tag] = sz
        pos += sz

    if "LRSC" not in secs or "LSCH" not in secs or "PSIN" not in secs:
        raise ValueError(f"Missing required PRD0 sections: found {list(secs.keys())}")

    lrsc = secs["LRSC"]
    if len(lrsc) < 0x48 or lrsc[8:12] != b"0DRP":
        raise ValueError("Unsupported PSO LRSC signature (expected 0DRP / PRD0)")

    version = struct.unpack_from("<I", lrsc, 0x0C)[0]
    root_block_id = struct.unpack_from("<I", lrsc, 0x18)[0]
    num_structs, num_enums = struct.unpack_from("<2H", lrsc, 0x40)
    num_blocks = struct.unpack_from("<I", lrsc, 0x44)[0]

    # Parse LSCH (Little-endian Schema)
    lsch = secs["LSCH"]
    structs_list: List[PsoStructDef] = []
    field_counts: List[int] = []
    off = 8
    for _ in range(num_structs):
        th, nh, flags, _pad, _z0, _aa, ssz, _unk, fcnt = struct.unpack_from("<IIHHIQIHH", lsch, off)
        structs_list.append(PsoStructDef(type_hash=th, name_hash=nh, flags=flags, size=ssz))
        field_counts.append(fcnt)
        off += 32
    for sd, fcnt in zip(structs_list, field_counts):
        for _ in range(fcnt):
            fh, fo, ft, fs, ref_idx, ref_hash = struct.unpack_from("<IIBBHI", lsch, off)
            sd.fields.append(PsoFieldDef(fh, fo, ft, fs, ref_idx, ref_hash))
            off += 16
    structs = {sd.type_hash: sd for sd in structs_list}

    # Parse LENM (Little-endian Enums)
    enums: Dict[int, PsoEnumDef] = {}
    lenm = secs.get("LENM", b"")
    if len(lenm) > 8 and num_enums > 0:
        off = 8
        elist: List[Tuple[PsoEnumDef, int]] = []
        for _ in range(num_enums):
            eh, _unk, _ee, cnt = struct.unpack_from("<IIQQ", lenm, off)
            elist.append((PsoEnumDef(enum_hash=eh), cnt))
            off += 24
        for ed, cnt in elist:
            for _ in range(cnt):
                vh, _pad, val = struct.unpack_from("<IIq", lenm, off)
                ed.entries[val] = vh
                off += 16
            enums[ed.enum_hash] = ed

    # Parse PSIN (Block headers + 0x70 align pad + 16-byte aligned payloads)
    psin = secs["PSIN"]
    blk_meta: List[Tuple[int, int]] = []
    off = 8
    for _ in range(num_blocks):
        bh, blen, _aa = struct.unpack_from("<IIQ", psin, off)
        blk_meta.append((bh, blen))
        off += 16
    while off < len(psin) and psin[off] == 0x70:
        off += 1

    blocks: List[PsoBlock] = []
    cur = off
    for bh, blen in blk_meta:
        payload = psin[cur : cur + blen]
        blocks.append(PsoBlock(type_hash=bh, length=blen, data=payload))
        cur += (blen + 15) & ~15

    checksum = 0
    chks = secs.get("CHKS", b"")
    if len(chks) >= 16:
        checksum = struct.unpack_from("<I", chks, 12)[0]

    return PsoDocument(
        version=version,
        root_block_id=root_block_id,
        structs=structs,
        enums=enums,
        blocks=blocks,
        sections=sec_sizes,
        checksum=checksum,
    )


def _read_cstr(buf: bytes, off: int) -> str:
    if off < 0 or off >= len(buf):
        return ""
    end = buf.find(b"\x00", off)
    if end == -1:
        end = len(buf)
    return buf[off:end].decode("utf-8", errors="replace")


def pso_to_xml(doc: PsoDocument, max_depth: int = 12, max_array_items: int = 512) -> str:
    """Serialize a parsed PsoDocument to formatted XML."""

    def get_block(bid: int) -> Optional[PsoBlock]:
        if 1 <= bid <= len(doc.blocks):
            return doc.blocks[bid - 1]
        return None

    def read_elem(
        parent: ET.Element,
        tag: str,
        buf: bytes,
        off: int,
        ftype: int,
        fref: int,
        owner_struct: Optional[PsoStructDef],
        ref_idx: int,
        depth: int,
    ) -> None:
        if depth > max_depth or off < 0 or off > len(buf):
            return
        el = ET.SubElement(parent, tag)
        if ftype == 0x01 and off + 1 <= len(buf):  # Bool
            el.set("value", "true" if buf[off] != 0 else "false")
        elif ftype == 0x10 and off + 1 <= len(buf):  # SByte
            el.set("value", str(struct.unpack_from("<b", buf, off)[0]))
        elif ftype == 0x11 and off + 1 <= len(buf):  # UByte
            el.set("value", str(buf[off]))
        elif ftype == 0x12 and off + 2 <= len(buf):  # SShort
            el.set("value", str(struct.unpack_from("<h", buf, off)[0]))
        elif ftype == 0x13 and off + 2 <= len(buf):  # UShort
            el.set("value", str(struct.unpack_from("<H", buf, off)[0]))
        elif ftype == 0x14 and off + 4 <= len(buf):  # SInt
            el.set("value", str(struct.unpack_from("<i", buf, off)[0]))
        elif ftype == 0x15 and off + 4 <= len(buf):  # UInt
            el.set("value", str(struct.unpack_from("<I", buf, off)[0]))
        elif ftype == 0x17 and off + 8 <= len(buf):  # ULong
            el.set("value", f"0x{struct.unpack_from('<Q', buf, off)[0]:016X}")
        elif ftype == 0x20 and off + 2 <= len(buf):  # Float16
            el.set("value", f"{struct.unpack_from('<e', buf, off)[0]:.6g}")
        elif ftype == 0x21 and off + 4 <= len(buf):  # Float32
            el.set("value", f"{struct.unpack_from('<f', buf, off)[0]:.6g}")
        elif ftype in (0x31, 0x33) and off + 12 <= len(buf):  # Vec3V / Float3
            x, y, z = struct.unpack_from("<3f", buf, off)
            el.set("x", f"{x:.6g}")
            el.set("y", f"{y:.6g}")
            el.set("z", f"{z:.6g}")
        elif ftype == 0x34 and off + 16 <= len(buf):  # Vec4V
            x, y, z, w = struct.unpack_from("<4f", buf, off)
            el.set("x", f"{x:.6g}")
            el.set("y", f"{y:.6g}")
            el.set("z", f"{z:.6g}")
            el.set("w", f"{w:.6g}")
        elif ftype == 0x4A and off + 4 <= len(buf):  # Hash
            h = struct.unpack_from("<I", buf, off)[0]
            el.text = _fmt_hash(h) if h else ""
        elif ftype in (0x60, 0x62) and off + 4 <= len(buf):  # Enum
            v = struct.unpack_from("<i", buf, off)[0] if ftype == 0x62 else buf[off]
            ed = doc.enums.get(fref)
            if ed and v in ed.entries:
                el.text = _fmt_hash(ed.entries[v])
            else:
                el.set("value", str(v))
        elif ftype in (0x63, 0x64, 0x65) and off + 4 <= len(buf):  # Flags
            v = struct.unpack_from("<I", buf, off)[0]
            el.set("value", f"0x{v:08X}")
        elif ftype in (0x42, 0x44, 0x4F) and off + 8 <= len(buf):  # String ptr
            bid, boff = _decode_ptr(struct.unpack_from("<Q", buf, off)[0])
            blk = get_block(bid)
            el.text = _read_cstr(blk.data, boff) if blk else ""
        elif ftype == 0x05:  # Inline struct
            sd = doc.structs.get(fref)
            if sd:
                emit_struct(el, sd, buf, off, depth + 1)
        elif ftype == 0x07 and off + 8 <= len(buf):  # Struct pointer
            bid, boff = _decode_ptr(struct.unpack_from("<Q", buf, off)[0])
            blk = get_block(bid)
            if blk:
                sd = doc.structs.get(blk.type_hash) or doc.structs.get(fref)
                if sd:
                    el.set("type", _fmt_hash(sd.type_hash))
                    emit_struct(el, sd, blk.data, boff, depth + 1)
        elif ftype == 0x52 and off + 16 <= len(buf):  # Array16 (ptr + u16 cnt + u16 cap)
            raw_ptr, cnt, _cap, _pad = struct.unpack_from("<QHHI", buf, off)
            bid, boff = _decode_ptr(raw_ptr)
            blk = get_block(bid)
            el.set("count", str(cnt))
            if blk and cnt > 0:
                elem_fd = owner_struct.fields[ref_idx] if (owner_struct and ref_idx < len(owner_struct.fields)) else None
                emit_array_items(el, blk, boff, cnt, elem_fd, depth + 1)
        elif ftype == 0x5C and off + 16 <= len(buf):  # Array32 (u32 cnt + u32 cap + ptr)
            cnt, _cap, raw_ptr = struct.unpack_from("<IIQ", buf, off)
            bid, boff = _decode_ptr(raw_ptr)
            blk = get_block(bid)
            el.set("count", str(cnt))
            if blk and cnt > 0:
                elem_fd = owner_struct.fields[ref_idx] if (owner_struct and ref_idx < len(owner_struct.fields)) else None
                emit_array_items(el, blk, boff, cnt, elem_fd, depth + 1)
        elif ftype == 0x71 and off + 24 <= len(buf):  # BinaryMap (u64 unk + ptr + u16 cnt + u16 cap)
            _u0, raw_ptr, cnt, _cap, _pad = struct.unpack_from("<QQHHI", buf, off)
            bid, boff = _decode_ptr(raw_ptr)
            blk = get_block(bid)
            el.set("count", str(cnt))
            if blk and cnt > 0:
                sd = doc.structs.get(blk.type_hash)
                if sd and sd.size > 0:
                    for i in range(min(cnt, max_array_items)):
                        item_el = ET.SubElement(el, "Item")
                        emit_struct(item_el, sd, blk.data, boff + i * sd.size, depth + 1)
        elif ftype == 0x53:  # FixedArray
            elem_fd = owner_struct.fields[ref_idx] if (owner_struct and ref_idx < len(owner_struct.fields)) else None
            el.set("fixedCount", str(ref_idx))
            if elem_fd and elem_fd.data_type == 0x05:
                sd = doc.structs.get(elem_fd.ref_hash)
                if sd and sd.size > 0:
                    for i in range(min(ref_idx, max_array_items)):
                        if off + (i + 1) * sd.size <= len(buf):
                            item_el = ET.SubElement(el, "Item")
                            emit_struct(item_el, sd, buf, off + i * sd.size, depth + 1)
        else:
            el.set("rawType", f"0x{ftype:02X}")

    def emit_array_items(
        parent: ET.Element,
        blk: PsoBlock,
        boff: int,
        cnt: int,
        elem_fd: Optional[PsoFieldDef],
        depth: int,
    ) -> None:
        sd = doc.structs.get(blk.type_hash)
        if sd is None and elem_fd is not None and elem_fd.data_type == 0x05:
            sd = doc.structs.get(elem_fd.ref_hash)
        limit = min(cnt, max_array_items)
        if sd is not None and sd.size > 0:
            for i in range(limit):
                ioff = boff + i * sd.size
                if ioff + sd.size > len(blk.data):
                    break
                item_el = ET.SubElement(parent, "Item")
                emit_struct(item_el, sd, blk.data, ioff, depth + 1)
        elif elem_fd is not None:
            stride = {0x01: 1, 0x10: 1, 0x11: 1, 0x12: 2, 0x13: 2, 0x14: 4, 0x15: 4, 0x21: 4, 0x4A: 4, 0x07: 8, 0x17: 8}.get(
                elem_fd.data_type, 0
            )
            if stride > 0:
                for i in range(limit):
                    ioff = boff + i * stride
                    if ioff + stride > len(blk.data):
                        break
                    read_elem(parent, "Item", blk.data, ioff, elem_fd.data_type, elem_fd.ref_hash, None, 0, depth + 1)

    def emit_struct(parent: ET.Element, sd: PsoStructDef, buf: bytes, base: int, depth: int) -> None:
        if depth > max_depth:
            return
        for fd in sd.fields:
            if fd.name_hash == 0x00000100:
                continue  # anonymous array/map element schema descriptor
            read_elem(
                parent,
                _fmt_hash(fd.name_hash),
                buf,
                base + fd.offset,
                fd.data_type,
                fd.ref_hash,
                sd,
                fd.ref_index,
                depth,
            )

    root_blk = get_block(doc.root_block_id) or (doc.blocks[-1] if doc.blocks else None)
    if root_blk is None:
        return '<?xml version="1.0" encoding="UTF-8"?>\n<PsoEmpty />\n'

    root_sd = doc.structs.get(root_blk.type_hash)
    root_tag = _fmt_hash(root_blk.type_hash)
    root_el = ET.Element(root_tag)
    root_el.set("psoVersion", str(doc.version))
    root_el.set("blocks", str(len(doc.blocks)))
    root_el.set("structs", str(len(doc.structs)))
    if root_sd is not None:
        emit_struct(root_el, root_sd, root_blk.data, 0, 0)

    ET.indent(root_el, space="  ")
    return '<?xml version="1.0" encoding="UTF-8"?>\n' + ET.tostring(root_el, encoding="unicode") + "\n"


def decode_meta_to_xml(data: bytes) -> str:
    """Decode either a GTA 6 PRD0 PSO buffer or plain UTF-8 XML to an XML string."""
    if is_pso(data):
        return pso_to_xml(parse_pso(data))
    if is_xml(data):
        return data.decode("utf-8-sig", errors="replace")
    raise ValueError(f"Unrecognized metadata magic: {data[:4]!r}")
