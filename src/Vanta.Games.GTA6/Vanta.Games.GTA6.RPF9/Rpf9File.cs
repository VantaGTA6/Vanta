using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Text;
using Vanta.Core.Engine;

namespace Vanta.Games.GTA6.RPF9;

/// <summary>
/// Extension hook for plugging in a plaintext/PC-keyed RPF9 TOC reader once the PC build is available,
/// cleanly replacing the Xbox Scarlett zlib-carving fallback without modifying RAGE 9 core decoders.
/// </summary>
public interface IRpf9TocProvider
{
	bool TryReadToc(Rpf9File archive, BinaryReader br, Rpf9DirectoryEntry root);
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public class Rpf9File : GameArchive
{
	public static IRpf9TocProvider TocProvider { get; set; }

	public const uint Rpf9Magic = 0x52504639u; // "RPF9"
	public const uint Rds5Magic = 0x35534452u; // "RDS5"
	public const uint EtpfMagic = 0x46505445u; // "ETPF"

	public long StartPos { get; set; }
	public uint Version { get; set; }
	public uint HeaderSectionEnd { get; set; }
	public uint IndexOffset { get; set; }
	public uint AuxSize { get; set; }
	public ulong ArchiveId { get; set; }
	public ushort HeaderHashCount { get; set; }
	public uint SignatureBlockSize { get; set; }
	public ushort ColumnCount { get; set; }
	public ushort BaseColumnIndex { get; set; }
	public uint EntryCount { get; set; }
	public uint EntriesChecksum { get; set; }
	public byte IndexStride { get; set; }
	public byte Flags { get; set; }
	public byte[] HeaderBlock { get; set; }
	public bool IsRds5Container { get; set; }
	public bool IsConsoleTiled { get; set; } = true;

	public Rpf9File(string fpath, string relpath)
	{
		FileInfo fi = new FileInfo(fpath);
		Name = fi.Name;
		Path = relpath.ToLowerInvariant();
		FilePath = fpath;
		Size = fi.Length;
	}

	public Rpf9File(string name, string path, long filesize)
	{
		Name = name;
		Path = path.ToLowerInvariant();
		FilePath = path;
		Size = filesize;
	}

	public override void ReadStructure(BinaryReader br)
	{
		StartPos = br.BaseStream.Position;
		Version = br.ReadUInt32();

		if (Version == Rds5Magic)
		{
			ReadRds5Structure(br);
			return;
		}

		if (Version != Rpf9Magic)
		{
			byte[] bytes = BitConverter.GetBytes(Version);
			Array.Reverse(bytes);
			throw new Exception($"Invalid RPF9 archive - found \"{BitConverter.ToString(bytes)}\" instead.");
		}

		// Layout verified against game_scarlett_master.exe (0x14087AF70 / 0x14087AFF0)
		HeaderSectionEnd = br.ReadUInt32();     // +0x04
		IndexOffset = br.ReadUInt32();          // +0x08
		AuxSize = br.ReadUInt32();              // +0x0C
		ArchiveId = br.ReadUInt64();            // +0x10
		_ = br.ReadUInt16();                    // +0x18
		HeaderHashCount = br.ReadUInt16();      // +0x1A (4 -> 32 bytes at +0x40)
		SignatureBlockSize = br.ReadUInt32();   // +0x1C (0x150 = 336 bytes at +0x60)
		ColumnCount = br.ReadUInt16();          // +0x20 (column descriptors * 24 bytes at +0x1B0)
		BaseColumnIndex = br.ReadUInt16();      // +0x22
		EntryCount = br.ReadUInt32();           // +0x24
		EntriesChecksum = br.ReadUInt32();      // +0x28 (verified in 0x140C63230)
		IndexStride = br.ReadByte();            // +0x2C (1 or 2)
		Flags = br.ReadByte();                  // +0x2D (bit 0 = aligned/encrypted, bit 3 = checksum)
		_ = br.ReadBytes(18);                   // +0x2E..0x3F
		HeaderBlock = br.ReadBytes(32);         // +0x40..0x5F

		AllEntries = new List<GameArchiveEntry>();
		Children = new List<GameArchive>();

		var root = new Rpf9DirectoryEntry
		{
			Archive = this,
			Name = Name,
			Path = Path
		};
		Root = root;

		// PC drop-in hook: when a plaintext/PC-keyed TOC provider is registered, populate the full tree directly.
		if (TocProvider != null && TocProvider.TryReadToc(this, br, root))
		{
			return;
		}

		// Xbox Scarlett shim: bytes beyond 0x60 for the TOC are hardware-keyed via fiDeviceDirectStorage / XVD.
		// When the PC build drops, register an IRpf9TocProvider to replace this carving fallback.
		long tableLen = Math.Min(Math.Max(0, (long)HeaderSectionEnd - 0x60), Math.Max(0, Size - 0x60));
		if (tableLen > 0)
		{
			var hdrEntry = new Rpf9FileEntry
			{
				Archive = this,
				Parent = root,
				Name = "__rpf9_encrypted_header_table.bin",
				Path = Path + "\\__rpf9_encrypted_header_table.bin",
				Offset = 0x60,
				Size = tableLen,
				UncompressedSize = (uint)tableLen,
				IsEncrypted = true
			};
			root.Files.Add(hdrEntry);
			AllEntries.Add(hdrEntry);
		}

		var infoEntry = new Rpf9FileEntry
		{
			Archive = this,
			Parent = root,
			Name = "__rpf9_header_info.txt",
			Path = Path + "\\__rpf9_header_info.txt",
			Offset = 0,
			Size = 0,
			IsEncrypted = false
		};
		root.Files.Add(infoEntry);
		AllEntries.Add(infoEntry);

		CarveZlibPayloads(br, root);
	}

	private void CarveZlibPayloads(BinaryReader br, Rpf9DirectoryEntry root)
	{
		long scanStart = Math.Max(0x1000L, (HeaderSectionEnd + 0xFFFL) & ~0xFFFL);
		long scanLimit = Math.Min(Size, 64L * 1024 * 1024);
		if (scanStart >= scanLimit)
		{
			return;
		}

		br.BaseStream.Position = StartPos + scanStart;
		int bufLen = (int)(scanLimit - scanStart);
		byte[] buf = br.ReadBytes(bufLen);
		int carvedCount = 0;

		for (int i = 0; i <= buf.Length - 16; i += 16)
		{
			if (buf[i] != 0x78 || (buf[i + 1] != 0x9C && buf[i + 1] != 0xDA))
			{
				continue;
			}

			int maxSlice = Math.Min(262144, buf.Length - i);
			if (!TryDecompressZlibPreview(buf, i, maxSlice, out byte[] preview, out int consumedBytes))
			{
				continue;
			}
			if (preview.Length < 16)
			{
				continue;
			}

			string ext = DetectCarvedExtension(preview);
			long fileOff = scanStart + i;
			int compLen = consumedBytes > 0 ? consumedBytes : maxSlice;
			string name = $"carved_{carvedCount:D4}_0x{fileOff:X}{ext}";

			var entry = new Rpf9FileEntry
			{
				Archive = this,
				Parent = root,
				Name = name,
				Path = Path + "\\" + name,
				Offset = (ulong)fileOff,
				Size = compLen,
				UncompressedSize = (uint)preview.Length,
				IsCompressed = true,
				IsResource = ext == ".rsc.bin"
			};
			root.Files.Add(entry);
			AllEntries.Add(entry);
			carvedCount++;

			if (consumedBytes > 16)
			{
				i += ((consumedBytes - 16) & ~15);
			}
			if (carvedCount >= 256)
			{
				break;
			}
		}
	}

	private static bool TryDecompressZlibPreview(byte[] buf, int offset, int maxCount, out byte[] decompressed, out int consumed)
	{
		decompressed = null;
		consumed = 0;
		try
		{
			using var ms = new MemoryStream(buf, offset, maxCount, writable: false);
			using var zs = new ZLibStream(ms, CompressionMode.Decompress);
			using var outMs = new MemoryStream();
			byte[] tmp = new byte[8192];
			int total = 0;
			int read;
			while ((read = zs.Read(tmp, 0, tmp.Length)) > 0)
			{
				outMs.Write(tmp, 0, read);
				total += read;
				if (total >= 262144)
				{
					break;
				}
			}
			decompressed = outMs.ToArray();
			consumed = FindZlibConsumedLength(buf, offset, maxCount, (int)ms.Position, decompressed);
			return total > 0;
		}
		catch
		{
			return false;
		}
	}

	private static uint ComputeAdler32(ReadOnlySpan<byte> data)
	{
		const uint mod = 65521u;
		uint s1 = 1u, s2 = 0u;
		while (data.Length > 0)
		{
			// the most bytes whose sums still fit in 32 bits
			var part = data[..Math.Min(data.Length, 5552)];
			foreach (byte b in part)
			{
				s1 += b;
				s2 += s1;
			}
			s1 %= mod;
			s2 %= mod;
			data = data[part.Length..];
		}
		return (s2 << 16) | s1;
	}

	/// <summary>
	/// .NET's ZLibStream buffers ahead up to ~8KB from the backing stream, so ms.Position overshoots
	/// the true end of the zlib stream. Locate the exact 4-byte big-endian Adler-32 trailer within
	/// the read-ahead window so 16-byte chunk alignment lands precisely on the next chunk.
	/// </summary>
	private static bool IsZlibHeader(int b0, int b1)
	{
		return b0 == 0x78 && (b1 == 0x01 || b1 == 0x5E || b1 == 0x9C || b1 == 0xDA);
	}

	private static int FindZlibConsumedLength(byte[] buf, int baseOffset, int maxLen, int streamPos, byte[] decompressed)
		=> FindZlibConsumedLength(buf, baseOffset, maxLen, streamPos, decompressed, out _);

	private static int FindZlibConsumedLength(byte[] buf, int baseOffset, int maxLen, int streamPos, byte[] decompressed, out bool foundAdler)
	{
		foundAdler = false;
		if (decompressed == null || decompressed.Length == 0 || streamPos < 6)
			return streamPos;

		uint adler = ComputeAdler32(decompressed);
		byte a0 = (byte)(adler >> 24);
		byte a1 = (byte)(adler >> 16);
		byte a2 = (byte)(adler >> 8);
		byte a3 = (byte)adler;

		int hi = Math.Min(streamPos, maxLen);
		int lo = 2;
		int fallback = -1;
		for (int end = hi; end >= lo + 4; end--)
		{
			int p = baseOffset + end - 4;
			if (buf[p] == a0 && buf[p + 1] == a1 && buf[p + 2] == a2 && buf[p + 3] == a3)
			{
				int nextRel = (end + 15) & ~15;
				if (nextRel + 1 < maxLen && IsZlibHeader(buf[baseOffset + nextRel], buf[baseOffset + nextRel + 1]))
				{
					foundAdler = true;
					return end;
				}
				if (fallback < 0)
					fallback = end;
			}
			// Once the highest Adler-32 trailer is found (e.g. followed by a raw 64 KiB chunk), stop scanning further back
			if (fallback > 0 && fallback - end > 4096)
				break;
		}
		if (fallback > 0)
		{
			foundAdler = true;
			return fallback;
		}
		return streamPos;
	}

	private static string DetectCarvedExtension(byte[] data)
	{
		if (data.Length >= 5 && ((data[0] == '<' && data[1] == '?') || (data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF && data[3] == '<')))
		{
			return ".xml";
		}
		if (data.Length >= 4 && data[0] == 'P' && data[1] == 'S' && data[2] == 'I' && data[3] == 'N')
		{
			return ".pso";
		}
		if (data.Length >= 4 && data[0] == 'A' && data[1] == 'D' && data[2] == 'A' && data[3] == 'T')
		{
			return ".awc";
		}
		if (data.Length >= 4 && data[0] == 'R' && data[1] == 'B' && data[2] == 'F' && data[3] == '0')
		{
			return ".rbf";
		}
		if (data.Length >= 12 && (data[11] & 0xF0) == 0x50)
		{
			return ".rsc.bin";
		}
		return ".bin";
	}

	/// <summary>
	/// Loads a multi-chunk 16-byte-aligned zlib resource starting at <paramref name="offset"/>
	/// into its (Virtual d1, Physical d2) segments for RAGE 9 Drawable / Ped / Fragment decoding,
	/// splitting sys vs gfx via the page-map pointer and aligned sys-pointer density rules.
	/// </summary>
	public (byte[] VirtualData, byte[] PhysicalData) LoadResourceSegments(long offset, int maxChunks = 4096)
	{
		using FileStream fs = File.Open(GetPhysicalFilePath(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		var streams = new List<byte[]>(8);
		long cur = StartPos + offset;
		int sysNeed = 0;
		int totalCollected = 0;
		int prevDecLen = 0;

		int readCap = 131072; // 128 KiB covers 99.9% of 64 KiB RAGE chunks without 16 MiB LOH churn; grows on demand
		byte[] raw = System.Buffers.ArrayPool<byte>.Shared.Rent(readCap);
		try
		{
		for (int ch = 0; ch < maxChunks && cur + 2 < fs.Length; ch++)
		{
			fs.Position = cur;
			int b0 = fs.ReadByte();
			int b1 = fs.ReadByte();

			if (IsZlibHeader(b0, b1))
			{
				byte[] dec = null;
				int consumed = 0;
				while (true)
				{
					fs.Position = cur;
					int maxRead = (int)Math.Min(readCap, fs.Length - cur);
					int got = 0;
					while (got < maxRead)
					{
						int r = fs.Read(raw, got, maxRead - got);
						if (r <= 0) break;
						got += r;
					}
					if (got < 2)
						break;

					try
					{
						using var ms = new MemoryStream(raw, 0, got, writable: false);
						using var zs = new ZLibStream(ms, CompressionMode.Decompress);
						using var outMs = new MemoryStream();
						zs.CopyTo(outMs, 4096);
						dec = outMs.ToArray();
						consumed = FindZlibConsumedLength(raw, 0, got, (int)ms.Position, dec, out bool foundAdler);
						// .NET ZLibStream silently returns truncated bytes on premature EOF without throwing;
						// if the Adler-32 trailer wasn't found and we hit readCap before EOF, grow readCap and retry!
						if (!foundAdler && got == readCap && cur + got < fs.Length && readCap < 16 * 1024 * 1024)
						{
							System.Buffers.ArrayPool<byte>.Shared.Return(raw);
							readCap = Math.Min(16 * 1024 * 1024, readCap * 4);
							raw = System.Buffers.ArrayPool<byte>.Shared.Rent(readCap);
							continue;
						}
						break;
					}
					catch
					{
						if (cur + got < fs.Length && readCap < 16 * 1024 * 1024)
						{
							System.Buffers.ArrayPool<byte>.Shared.Return(raw);
							readCap = Math.Min(16 * 1024 * 1024, readCap * 4);
							raw = System.Buffers.ArrayPool<byte>.Shared.Rent(readCap);
							continue;
						}
						dec = null;
						break;
					}
				}
				if (dec == null || dec.Length == 0 || consumed <= 0)
					break;

				if (ch == 0)
				{
					if (dec.Length >= 16)
					{
						ulong pm = BinaryPrimitives.ReadUInt64LittleEndian(dec.AsSpan(8, 8));
						if ((pm >> 28) == 5UL)
							sysNeed = (int)(pm & 0x0FFFFFFFUL) + 8;
					}
				}
				else if (totalCollected >= sysNeed && (prevDecLen != 65536 || ((cur - StartPos) & 0xFFFL) == 0x10L) && dec.Length >= 16)
				{
					// Break on next resource header (unless mid-64 KiB run at a non-4KiB+0x10 offset)
					ulong q0 = BinaryPrimitives.ReadUInt64LittleEndian(dec.AsSpan(0, 8));
					ulong q1 = BinaryPrimitives.ReadUInt64LittleEndian(dec.AsSpan(8, 8));
					if (q0 == 0 && (q1 >> 28) == 5UL && (q1 & 0x0FFFFFFFUL) < 0x01000000UL)
						break;
				}

				streams.Add(dec);
				totalCollected += dec.Length;
				prevDecLen = dec.Length;

				long relNext = ((cur - StartPos) + consumed + 15L) & ~15L;
				cur = StartPos + relNext;
			}
			else if (prevDecLen == 65536)
			{
				// Up to 8 consecutive incompressible 64 KiB raw chunks followed by a zlib chunk
				int rawCount = 0;
				for (int k = 1; k <= 8; k++)
				{
					long probe = cur + (long)k * 65536L;
					if (probe + 2 > fs.Length)
						break;
					fs.Position = probe;
					int nb0 = fs.ReadByte();
					int nb1 = fs.ReadByte();
					if (IsZlibHeader(nb0, nb1))
					{
						rawCount = k;
						break;
					}
				}
				if (rawCount == 0)
					break;

				bool ok = true;
				for (int k = 0; k < rawCount; k++)
				{
					fs.Position = cur;
					byte[] rawChunk = new byte[65536];
					int got = fs.Read(rawChunk, 0, 65536);
					if (got != 65536) { ok = false; break; }
					streams.Add(rawChunk);
					totalCollected += 65536;
					prevDecLen = 65536;
					cur += 65536;
				}
				if (!ok)
					break;
			}
			else
			{
				break;
			}
		}
		}
		finally
		{
			System.Buffers.ArrayPool<byte>.Shared.Return(raw);
		}

		if (streams.Count == 0)
			return (Array.Empty<byte>(), Array.Empty<byte>());

		using var d1 = new MemoryStream(Math.Max(streams[0].Length, Math.Min(sysNeed, totalCollected)));
		d1.Write(streams[0], 0, streams[0].Length);
		int n = 1;

		// Phase 1: extend sys until the page-map pointer (+0x08) falls inside sys
		while (d1.Length < sysNeed && n < streams.Count)
		{
			d1.Write(streams[n], 0, streams[n].Length);
			n++;
		}

		// Phase 2: extend sys while aligned 0x5xxxxxxx pointers in sys densely target the next stream
		while (n < streams.Count)
		{
			byte[] nextChunk = streams[n];
			byte[] sysBuf = d1.GetBuffer();
			int sysLen = (int)d1.Length;
			int nextLen = nextChunk.Length;
			int targetCount = 0;
			bool exactStart = false;
			for (int o = 0; o + 8 <= sysLen; o += 8)
			{
				ulong p = BinaryPrimitives.ReadUInt64LittleEndian(sysBuf.AsSpan(o, 8));
				if ((p >> 28) == 5UL && (p & 3UL) == 0UL)
				{
					int t = (int)(p & 0x0FFFFFFFUL);
					if (t >= sysLen && t < sysLen + nextLen)
					{
						targetCount++;
						if (t == sysLen && nextLen <= (1 << 20))
							exactStart = true;
					}
				}
			}

			if (targetCount < Math.Max(2, nextLen / 65536) && !exactStart)
				break;

			d1.Write(nextChunk, 0, nextChunk.Length);
			n++;
		}

		using var d2 = new MemoryStream();
		for (int i = n; i < streams.Count; i++)
		{
			byte[] ch = streams[i];
			// Some drawables have a whole FF padding chunk before their graphics data.
			// A palette can also start with FF texels, so check the entire chunk.
			if (d2.Length == 0 && ch.Length >= 16 && ch.AsSpan().IndexOfAnyExcept((byte)0xFF) < 0)
				continue;
			d2.Write(ch, 0, ch.Length);
		}

		return (d1.ToArray(), d2.ToArray());
	}

	private readonly record struct Rds5Chunk(long FileOffset, long VirtOffset, int CompMode, int Pad);
	private Rds5Chunk[] _rds5Chunks = Array.Empty<Rds5Chunk>();

	private void ReadRds5Structure(BinaryReader br)
	{
		IsRds5Container = true;
		uint entryCount = br.ReadUInt32(); // +0x04 (includes header's own entry at +0x10)
		ulong virtRaw = br.ReadUInt64();   // +0x08 (low 40 bits = virtual space size)
		long virtSize = (long)(virtRaw & 0xFFFFFFFFFFUL);
		EntryCount = entryCount;
		HeaderSectionEnd = (uint)(0x10 + entryCount * 8);

		var root = new Rpf9DirectoryEntry
		{
			Archive = this,
			Name = Name,
			Path = Path
		};
		Root = root;
		AllEntries = new List<GameArchiveEntry>();
		Children = new List<GameArchive>();

		// Skip header's own entry at +0x10..+0x17; chunk table holds entryCount - 1 entries at +0x18 (last is terminator)
		long maxTableEntries = Math.Max(0, (Size - 0x18) / 8);
		int tableCount = (int)Math.Min(entryCount > 0 ? entryCount - 1 : 0, (uint)maxTableEntries);
		if (br.BaseStream.Position + 8 <= StartPos + Size)
			br.BaseStream.Position = StartPos + 0x18;

		var chunks = new List<Rds5Chunk>(tableCount);
		for (int i = 0; i < tableCount; i++)
		{
			uint a = br.ReadUInt32();
			uint b = br.ReadUInt32();
			if (a == 0 && b == 0)
				break;
			long fileOff = (long)(a & 0x03FFFFFFu) << 8;
			long virtOff = 0x1000L + (long)(b & 0xFFFFFu) * 0x4000L + (long)(a >> 30) * 0x1000L;
			int compMode = (int)((a >> 26) & 0xFu);
			int pad = (int)(b >> 20);
			chunks.Add(new Rds5Chunk(fileOff, virtOff, compMode, pad));
		}
		_rds5Chunks = chunks.ToArray();

		// ETPF index offset
		long etpfPos = (0x10L + (long)entryCount * 8L + 0xFFL) & ~0xFFL;

		if (etpfPos + 16 <= Size)
		{
			br.BaseStream.Position = StartPos + etpfPos;
			if (br.ReadUInt32() == EtpfMagic)
			{
				uint etpfVer = br.ReadUInt32();
				uint etpfTexCount = br.ReadUInt32();
				uint etpfDataSize = br.ReadUInt32();
				var etpfEntry = new Rpf9FileEntry
				{
					Archive = this,
					Parent = root,
					Name = $"__etpf_table_{etpfTexCount}_entries.bin",
					Path = Path + $"\\__etpf_table_{etpfTexCount}_entries.bin",
					Offset = (ulong)etpfPos,
					Size = Math.Min(etpfDataSize + 16, Math.Max(0, Size - etpfPos)),
					Flags = etpfVer
				};
				root.Files.Add(etpfEntry);
				AllEntries.Add(etpfEntry);

				long maxTex = Math.Min(etpfTexCount, Math.Max(0, (Size - (etpfPos + 16)) / 16));
				var rawEtpf = br.ReadBytes((int)maxTex * 16);

				// Read sorted u64 texture hashes stored immediately after the 16-byte descriptors
				ulong[] hashes = null;
				long hashPos = etpfPos + 16 + (long)etpfTexCount * 16;
				if (hashPos + maxTex * 8 <= Size)
				{
					br.BaseStream.Position = StartPos + hashPos;
					var rawHashes = br.ReadBytes((int)maxTex * 8);
					hashes = new ulong[maxTex];
					for (int i = 0; i < maxTex; i++)
						hashes[i] = BinaryPrimitives.ReadUInt64LittleEndian(rawHashes.AsSpan(i * 8, 8));
				}

				// Parse every ETPF texture descriptor (NOTE: ordered by Hash64, NOT by VirtOffset!)
				var infos = new List<(int Index, EtpfTextureInfo Info)>((int)maxTex);
				for (int i = 0; i < maxTex; i++)
				{
					int bo = i * 16;
					uint ew0 = BinaryPrimitives.ReadUInt32LittleEndian(rawEtpf.AsSpan(bo, 4));
					uint ew1 = BinaryPrimitives.ReadUInt32LittleEndian(rawEtpf.AsSpan(bo + 4, 4));
					ulong loc = BinaryPrimitives.ReadUInt64LittleEndian(rawEtpf.AsSpan(bo + 8, 8));
					int w = (int)(ew0 & 0x3FFFu) + 1;
					int h = (int)((ew0 >> 14) & 0x3FFFu) + 1;
					if (w < 4 || h < 4)
						continue;

					uint mipField = (ew0 >> 28) & 0xFu;
					uint tileMode = (ew1 >> 24) & 0xFu;
					int slices = (int)((ew1 >> 10) & 0x3FFu) + 1;
					int kind = (int)((ew1 >> 20) & 0xFu);
					long texVirt = (long)(loc & 0x1FFFFFu) * 0x1000L + 0x1000L;

					long? cubeBase = null;
					if (tileMode is >= 9u and <= 12u && _rds5Chunks.Length > 0)
					{
						int copies = (int)(tileMode - 8u);
						int cIdx = FindRds5ChunkExact(texVirt);
						if (cIdx >= 0 && cIdx + copies - 1 < _rds5Chunks.Length)
							cubeBase = _rds5Chunks[cIdx + copies - 1].VirtOffset - texVirt;
					}

					int effMips = Gta6TextureDecoder.ComputeInitialMipCount(w, h, mipField, tileMode);

					var info = new EtpfTextureInfo
					{
						Hash64 = hashes != null ? hashes[i] : 0UL,
						Width = w,
						Height = h,
						MipCount = (int)mipField,
						EffectiveMipCount = effMips,
						FormatCode = ew1 & 0xFFFu,
						W1 = ew1,
						VirtOffset = texVirt,
						Slices = slices,
						ResourceKind = kind,
						CubeBase = cubeBase
					};
					infos.Add((i, info));
				}

				// Record virtual-space gap to the next texture so FixMipCounts can run lazily in ExtractEtpfTexture
				// without allocating ~450k Gfx10Layout objects during archive startup.
				var order = new int[infos.Count];
				for (int k = 0; k < order.Length; k++) order[k] = k;
				Array.Sort(order, (a, b) => infos[a].Info.VirtOffset.CompareTo(infos[b].Info.VirtOffset));

				for (int p = 0; p < order.Length; p++)
				{
					var info = infos[order[p]].Info;
					for (int q = p + 1; q < order.Length; q++)
					{
						long nv = infos[order[q]].Info.VirtOffset;
						if (nv > info.VirtOffset)
						{
							info.VirtGap = nv - info.VirtOffset;
							break;
						}
					}
					if (info.VirtGap == 0 && virtSize > info.VirtOffset)
						info.VirtGap = virtSize - info.VirtOffset;
				}

				for (int k = 0; k < infos.Count; k++)
				{
					var (idx, info) = infos[k];
					string texName = $"tex_{idx:D5}_{info.Width}x{info.Height}_fmt{info.FormatCode:X3}.dds";
					var tEntry = new Rpf9FileEntry
					{
						Archive = this,
						Parent = root,
						Name = texName,
						Path = Path + "\\" + texName,
						FileHash = (uint)(info.VirtOffset >> 12),
						Offset = (ulong)info.VirtOffset,
						Size = (long)info.Width * info.Height + 148,
						Flags = info.FormatCode,
						TextureInfo = info
					};
					root.Files.Add(tEntry);
					AllEntries.Add(tEntry);
				}
			}
		}
	}

	private int FindRds5ChunkExact(long virt)
	{
		int lo = 0, hi = _rds5Chunks.Length - 1;
		while (lo <= hi)
		{
			int mid = lo + ((hi - lo) >> 1);
			long v = _rds5Chunks[mid].VirtOffset;
			if (v == virt) return mid;
			if (v < virt) lo = mid + 1;
			else hi = mid - 1;
		}
		return -1;
	}

	/// <summary>
	/// Reads <paramref name="len"/> bytes from the RDS5 virtual space starting at <paramref name="virt"/>,
	/// decompressing only the chunks overlapping [virt, virt + len) to their full chunk virtual span.
	/// </summary>
	private byte[] ReadRds5Virtual(BinaryReader br, long virt, long len)
	{
		if (len <= 0 || len > (64L << 20) || _rds5Chunks.Length < 2)
			return null;

		byte[] outBuf = new byte[len];
		long end = virt + len;
		int count = _rds5Chunks.Length - 1;

		// Binary search for first chunk with v1 > virt (i.e. _rds5Chunks[i+1].VirtOffset > virt)
		int lo = 0, hi = count - 1, first = count;
		while (lo <= hi)
		{
			int mid = lo + ((hi - lo) >> 1);
			if (_rds5Chunks[mid + 1].VirtOffset > virt)
			{
				first = mid;
				hi = mid - 1;
			}
			else
			{
				lo = mid + 1;
			}
		}

		long copied = 0;
		for (int i = first; i < count; i++)
		{
			var c0 = _rds5Chunks[i];
			var c1 = _rds5Chunks[i + 1];
			long v0 = c0.VirtOffset;
			long v1 = c1.VirtOffset;
			if (v0 >= end)
				break;
			if (v1 <= virt || v1 <= v0)
				continue;

			long rawSpan = c1.FileOffset - c0.FileOffset;
			if (rawSpan <= 0 || c0.FileOffset < 0 || StartPos + c0.FileOffset >= br.BaseStream.Length)
				return null;
			int compLen = (int)Math.Min(int.MaxValue, Math.Max(0, rawSpan - c0.Pad));
			if (compLen <= 0)
				return null;

			br.BaseStream.Position = StartPos + c0.FileOffset;
			byte[] comp = br.ReadBytes(compLen);
			if (comp.Length < compLen)
				return null;

			int chunkVirtLen = (int)Math.Min(int.MaxValue, v1 - v0);
			byte[] raw;
			if (Gta6BcpackDecoder.CanDecode(c0.CompMode))
			{
				raw = Gta6BcpackDecoder.Decode(c0.CompMode, comp, chunkVirtLen);
				if (raw == null)
					return null;
			}
			else if (c0.CompMode == 0)
			{
				raw = comp;
			}
			else
			{
				try
				{
					using var ms = new MemoryStream(comp);
					using var zs = new ZLibStream(ms, CompressionMode.Decompress);
					using var outMs = new MemoryStream(chunkVirtLen);
					zs.CopyTo(outMs);
					raw = outMs.ToArray();
				}
				catch
				{
					return null;
				}
			}

			long s = Math.Max(virt, v0);
			long e = Math.Min(Math.Min(end, v1), v0 + raw.Length);
			if (e > s)
			{
				Buffer.BlockCopy(raw, (int)(s - v0), outBuf, (int)(s - virt), (int)(e - s));
				copied += (e - s);
			}
		}

		return copied > 0 ? outBuf : null;
	}

	public override bool EnsureEditable(Func<string, string, bool> confirm)
	{
		return false;
	}

	public override byte[] ExtractFile(GameArchiveFileInfo f, bool compressed = false)
	{
		if (f is not Rpf9FileEntry entry)
		{
			return null;
		}
		if (entry.Name == "__rpf9_header_info.txt")
		{
			StringBuilder sb = new StringBuilder();
			sb.AppendLine($"Archive: {Name}");
			sb.AppendLine($"Size: {Size} bytes");
			sb.AppendLine($"Version: 0x{Version:X8}");
			sb.AppendLine($"HeaderSectionEnd: 0x{HeaderSectionEnd:X8}");
			sb.AppendLine($"IndexOffset: 0x{IndexOffset:X8}");
			sb.AppendLine($"AuxSize: 0x{AuxSize:X8}");
			sb.AppendLine($"ArchiveId: 0x{ArchiveId:X16}");
			sb.AppendLine($"HeaderHashCount: {HeaderHashCount}");
			sb.AppendLine($"SignatureBlockSize: 0x{SignatureBlockSize:X8}");
			sb.AppendLine($"ColumnCount: {ColumnCount} (Base={BaseColumnIndex})");
			sb.AppendLine($"EntryCount: {EntryCount}");
			sb.AppendLine($"EntriesChecksum: 0x{EntriesChecksum:X8}");
			sb.AppendLine($"IndexStride: {IndexStride}");
			sb.AppendLine($"Flags: 0x{Flags:X2}");
			sb.AppendLine($"HeaderBlock[0x40..0x5F]: {(HeaderBlock != null ? BitConverter.ToString(HeaderBlock) : "null")}");
			return Encoding.UTF8.GetBytes(sb.ToString());
		}

		try
		{
			using FileStream fs = File.Open(GetPhysicalFilePath(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			using BinaryReader br = new BinaryReader(fs);
			if (entry.TextureInfo != null)
				return ExtractEtpfTexture(br, entry.TextureInfo, includeMips: false);
			br.BaseStream.Position = StartPos + (long)entry.Offset;
			int len = (int)Math.Min(entry.GetFileSize(), Math.Max(0, br.BaseStream.Length - br.BaseStream.Position));
			byte[] raw = len > 0 ? br.ReadBytes(len) : Array.Empty<byte>();
			// AWC banks are stored uncompressed even where the tree marks every entry compressed
			if (raw.Length >= 4 && raw[0] == 'A' && raw[1] == 'D' && raw[2] == 'A' && raw[3] == 'T')
				return raw;
			if (entry.IsCompressed && !compressed && raw.Length >= 2)
			{
				using var ms = new MemoryStream(raw);
				using var zs = new ZLibStream(ms, CompressionMode.Decompress);
				using var outMs = new MemoryStream();
				zs.CopyTo(outMs);
				return outMs.ToArray();
			}
			return raw;
		}
		catch
		{
			return null;
		}
	}

	private static Gfx10Layout ResolveLayoutWithMipFix(EtpfTextureInfo info, Gta6TextureFormatInfo fmt)
	{
		var layout = Gta6Addrlib.CreateGfx10Layout(
			info.Width,
			info.Height,
			Math.Max(1, info.EffectiveMipCount),
			fmt.BlockBytes,
			fmt.BlockDim,
			info.TileMode,
			info.Slices,
			info.CubeBase);
		if (layout == null || info.MipCountResolved)
			return layout;

		info.MipCountResolved = true;
		long gap = info.VirtGap;
		if (gap <= 0 || gap == layout.Total || info.ResourceKind == 6 || info.TileMode > 3u)
			return layout;

		uint maxDim = (uint)Math.Max(1, Math.Max(info.Width, info.Height));
		int fullMips = 32 - System.Numerics.BitOperations.LeadingZeroCount(maxDim);
		int matchedM = -1;
		Gfx10Layout matchedLayout = null;
		int matchCount = 0;
		for (int m = 1; m <= fullMips; m++)
		{
			var cand = Gta6Addrlib.CreateGfx10Layout(info.Width, info.Height, m, fmt.BlockBytes, fmt.BlockDim, info.TileMode, info.Slices, info.CubeBase);
			if (cand == null)
				continue;
			if (cand.Total == gap)
			{
				matchedM = m;
				matchedLayout = cand;
				matchCount++;
				if (matchCount > 1)
					break;
			}
		}
		if (matchCount == 1 && matchedLayout != null)
		{
			info.EffectiveMipCount = matchedM;
			return matchedLayout;
		}
		return layout;
	}

	/// <summary>
	/// Extracts an ETPF texture with its full mip chain (down to 4x4) for GPU rendering, eliminating distance aliasing.
	/// <see cref="ExtractFile"/> stays mip-0 only to preserve single-mip DDS export &amp; Stage 8 golden SHA-256 parity.
	/// </summary>
	public byte[] ExtractEtpfTextureWithMips(Rpf9FileEntry entry) => ExtractEtpfTextureWithMips(entry, 0);

	/// <summary>Extracts one ETPF array layer as a 2D DDS with its mip chain.</summary>
	public byte[] ExtractEtpfTextureWithMips(Rpf9FileEntry entry, int slice)
		=> ExtractEtpfTextureWithMips(entry, slice, false);

	/// <param name="maxSize">Leaves out the mips larger than this many pixels, without reading them.</param>
	public byte[] ExtractEtpfTextureWithMips(Rpf9FileEntry entry, int slice, bool compactArrayRead, int maxSize = int.MaxValue)
	{
		if (entry?.TextureInfo is not { } info || (uint)slice >= (uint)info.Slices)
			return null;
		try
		{
			using FileStream fs = File.Open(GetPhysicalFilePath(), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			using BinaryReader br = new BinaryReader(fs);
			return ExtractEtpfTexture(br, info, includeMips: true, slice: slice, compactArrayRead: compactArrayRead, maxSize: maxSize);
		}
		catch
		{
			return null;
		}
	}

	/// <summary>The first mip not larger than <paramref name="size"/>, as <see cref="Vanta.Core.Engine.TextureReduction"/> picks it: 0 when that one is not made of whole blocks.</summary>
	internal static int FirstMip(int width, int height, int last, int size)
	{
		int skip = 0;
		while (skip < last && Math.Max(width >> skip, height >> skip) > size) skip++;
		int w = width >> skip, h = height >> skip;
		return w < 4 || h < 4 || w % 4 != 0 || h % 4 != 0 ? 0 : skip;
	}

	private byte[] ExtractEtpfTexture(BinaryReader br, EtpfTextureInfo info, bool includeMips = false, int slice = 0, bool compactArrayRead = false, int maxSize = int.MaxValue)
	{
		if (info == null || _rds5Chunks.Length < 2 || info.ResourceKind == 6)
			return null;

		var fmt = Gta6TextureDecoder.LookupFormat(info.FormatCode, 0, info.Width, info.Height);
		var layout = ResolveLayoutWithMipFix(info, fmt);
		if (layout == null)
			return null;

		// Read the selected layer's mip chain in one virtual read where the layout permits.
		// (eliminating severe distance normal/diffuse speckling & aliasing) with zero duplicate chunk decompressions.
		if (includeMips && layout.Mips.Length > 1)
		{
			int minDim = fmt.BlockDim > 1 ? 4 : 1;
			int mLast = 0;
			long minStart = long.MaxValue;
			long maxEnd = 0;
			for (int m = 0; m < layout.Mips.Length; m++)
			{
				int mw = Math.Max(1, info.Width >> m);
				int mh = Math.Max(1, info.Height >> m);
				if (m > 0 && (mw < minDim || mh < minDim))
					break;
				var (ms, me) = layout.MipSpan(m, slice);
				if (me <= ms)
					break;
				if (ms < minStart) minStart = ms;
				if (me > maxEnd) maxEnd = me;
				mLast = m;
			}

			int first = FirstMip(info.Width, info.Height, mLast, maxSize);
			if (first > 0)
			{
				minStart = long.MaxValue;
				maxEnd = 0;
				for (int m = first; m <= mLast; m++)
				{
					var (ms, me) = layout.MipSpan(m, slice);
					minStart = Math.Min(minStart, ms);
					maxEnd = Math.Max(maxEnd, me);
				}
			}

			long totalSpan = maxEnd - minStart;
			// Viewer arrays can interleave slices between mip spans. Avoid reading
			// intervening layers; if any level is unavailable use the existing path.
			if (compactArrayRead && info.Slices > 1 && mLast > 0 && first == 0)
			{
				long useful = 0;
				for (int m = 0; m <= mLast; m++)
				{
					var (ms, me) = layout.MipSpan(m, slice);
					useful += me - ms;
				}
				if (totalSpan > 2 * useful)
				{
					var chain = new List<byte[]>(mLast + 1);
					for (int m = 0; m <= mLast; m++)
					{
						var (ms, me) = layout.MipSpan(m, slice);
						var tiled = ReadRds5Virtual(br, info.VirtOffset + ms, me - ms);
						if (tiled == null) break;
						byte[] linear;
						if (IsConsoleTiled) linear = layout.UntileMipFromSpan(tiled, m);
						else
						{
							int mw = Math.Max(1, info.Width >> m), mh = Math.Max(1, info.Height >> m);
							int expected = ((mw + fmt.BlockDim - 1) / fmt.BlockDim) * ((mh + fmt.BlockDim - 1) / fmt.BlockDim) * fmt.BlockBytes;
							if (tiled.Length < expected) break;
							linear = new byte[expected];
							Buffer.BlockCopy(tiled, 0, linear, 0, expected);
						}
						if (linear == null) break;
						chain.Add(linear);
					}
					if (chain.Count == mLast + 1)
						return Gta6TextureDecoder.BuildDdsForFormatWithMips(info.Width, info.Height, fmt, chain);
				}
			}
			if (mLast > 0 && totalSpan > 0 && totalSpan <= 64L * 1024 * 1024)
			{
				byte[] fullBuf = ReadRds5Virtual(br, info.VirtOffset + minStart, totalSpan);
				if (fullBuf != null && fullBuf.Length >= totalSpan)
				{
					var mipList = new List<byte[]>(mLast + 1);
					for (int m = first; m <= mLast; m++)
					{
						var (ms, me) = layout.MipSpan(m, slice);
						int relOff = (int)(ms - minStart);
						int relLen = (int)(me - ms);
						if (relOff < 0 || relOff + relLen > fullBuf.Length)
							break;

						byte[] linear;
						if (!IsConsoleTiled)
						{
							int mw = Math.Max(1, info.Width >> m);
							int mh = Math.Max(1, info.Height >> m);
							int ew = Math.Max(1, (mw + fmt.BlockDim - 1) / fmt.BlockDim);
							int eh = Math.Max(1, (mh + fmt.BlockDim - 1) / fmt.BlockDim);
							int expected = ew * eh * fmt.BlockBytes;
							if (relLen < expected)
								break;
							linear = new byte[expected];
							Buffer.BlockCopy(fullBuf, relOff, linear, 0, expected);
						}
						else
						{
							linear = layout.UntileMipFromSpan(fullBuf.AsSpan(relOff, relLen), m);
							if (linear == null)
								break;
						}
						mipList.Add(linear);
					}

					if (mipList.Count > 0)
						return Gta6TextureDecoder.BuildDdsForFormatWithMips(info.Width >> first, info.Height >> first, fmt, mipList);
				}
			}
		}

		// Fallback: try mip 0 first, then smaller mips if a top mip sits in an unsupported/corrupt BCPack chunk.
		for (int m = 0; m < layout.Mips.Length; m++)
		{
			var (mipStart, mipEnd) = layout.MipSpan(m, slice);
			long mipLen = mipEnd - mipStart;
			if (mipLen <= 0)
				continue;

			byte[] tiled = ReadRds5Virtual(br, info.VirtOffset + mipStart, mipLen);
			if (tiled == null || tiled.Length < mipLen)
				continue;

			int mw = Math.Max(1, info.Width >> m);
			int mh = Math.Max(1, info.Height >> m);
			byte[] linear;
			if (!IsConsoleTiled)
			{
				int ew = Math.Max(1, (mw + fmt.BlockDim - 1) / fmt.BlockDim);
				int eh = Math.Max(1, (mh + fmt.BlockDim - 1) / fmt.BlockDim);
				int expected = ew * eh * fmt.BlockBytes;
				if (tiled.Length < expected)
					continue;
				linear = new byte[expected];
				Buffer.BlockCopy(tiled, 0, linear, 0, expected);
			}
			else
			{
				linear = layout.UntileMipFromSpan(tiled, m);
				if (linear == null)
					continue;
			}

			return Gta6TextureDecoder.BuildDdsForFormat(mw, mh, fmt, linear);
		}

		return null;
	}
}
