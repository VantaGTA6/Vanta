"""Build a test DXBC with the audited RGB mix in DefaultPSD's tint branch."""

import argparse
import base64
import ctypes as c
import hashlib
from pathlib import Path
import struct
import sys
import xml.etree.ElementTree as xml


def words(*values):
    return struct.pack(f"<{len(values)}I", *values)


def unpack(data):
    return list(struct.unpack(f"<{len(data) // 4}I", data))


def floats(*values):
    return unpack(struct.pack(f"<{len(values)}f", *values))


def instruction(opcode, *operands):
    return [opcode | (len(operands) + 1) << 24, *operands]


def checksum(data):
    # DXBC uses the MD5 compression function with its own final block.
    # https://github.com/wine-mirror/wine/blob/master/libs/vkd3d/libs/vkd3d-shader/checksum.c
    dll = next((Path(sys.executable).parent / "DLLs").glob("libcrypto*.dll"))
    transform = c.CDLL(str(dll)).MD5_Transform
    transform.argtypes = [c.POINTER(c.c_uint32), c.c_char_p]
    transform.restype = None
    state = (c.c_uint32 * 32)(0x67452301, 0xEFCDAB89, 0x98BADCFE, 0x10325476)
    bit_length = len(data) * 8
    full, tail = divmod(len(data), 64)
    for offset in range(0, full * 64, 64):
        transform(state, data[offset:offset + 64])
    block = data[full * 64:] + b"\x80"
    if tail >= 56:
        transform(state, block.ljust(64, b"\0"))
        block = b""
    transform(state, (words(bit_length) + block).ljust(60, b"\0") + words(bit_length >> 2 | 1))
    return words(*state[:4])


def program(code):
    tokens = unpack(code)
    assert tokens[0] == 0x40 and tokens[1] == len(tokens)
    result = tokens[:2]
    cursor = 2
    replacements = 0
    while cursor < len(tokens):
        token = tokens[cursor]
        length = (token >> 24) & 127
        if token & 0x7FF == 53:
            length = tokens[cursor + 1]
        assert length
        op = tokens[cursor:cursor + length]
        if op == instruction(104, 16):
            op = instruction(104, 17)
        if op == instruction(56, 0x100072, 0, 0x100246, 0, 0x101246, 2):
            # r16.x = 0.5 * dot(base, luminance)
            op = instruction(16, 0x100012, 16, 0x100246, 0, 0x4002,
                             0x3E59999A, 0x3F372474, 0x3D93A92A, 0)
            op += instruction(56, 0x100012, 16, 0x100006, 16, 0x4001, *floats(.5))
            # The RGB-only destination preserves alpha and all later decal operations.
            op += instruction(56, 0x100072, 0, 0x100246, 0, 0x4001, *floats(.5))
            op += instruction(50, 0x100072, 0, 0x100006, 16, 0x101246, 2, 0x100246, 0)
            replacements += 1
        result.extend(op)
        cursor += length
    assert replacements == 1 and result != tokens
    result[1] = len(result)
    return words(*result)


def build(source):
    assert source[:4] == b"DXBC" and checksum(source[20:]) == source[4:20]
    if hashlib.sha256(source).hexdigest() != "f2acd5f0263e65ca6451ec451f09ee4c8e213331fbb27e4dd182596779a3a2d7":
        raise ValueError("DefaultPSD changed. Recheck the tint branch and shader bindings before rebuilding.")
    version, size, count = unpack(source[20:32])
    assert version == 1 and size == len(source)
    sections = []
    for offset in unpack(source[32:32 + 4 * count]):
        kind = source[offset:offset + 4]
        length, = unpack(source[offset + 4:offset + 8])
        payload = source[offset + 8:offset + 8 + length]
        sections.append((kind, program(payload) if kind == b"SHDR" else payload))
    assert sum(kind == b"SHDR" for kind, _ in sections) == 1
    offset = 32 + 4 * count
    offsets = []
    chunks = []
    for kind, payload in sections:
        offsets.append(offset)
        chunks.append(kind + words(len(payload)) + payload)
        offset += len(chunks[-1])
    body = words(version, offset, count, *offsets) + b"".join(chunks)
    return b"DXBC" + checksum(body) + body


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("resources", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    original = base64.b64decode(xml.parse(args.resources).findtext('./data[@name="DefaultPSD"]/value'))
    compiled = build(original)
    args.output.write_bytes(compiled)
    print("default SHA-256", hashlib.sha256(original).hexdigest())
    print("patched SHA-256", hashlib.sha256(compiled).hexdigest())
