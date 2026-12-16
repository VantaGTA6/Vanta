using System;
using System.Collections.Generic;
using System.IO;
using Vanta.Core.Engine;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.Nif;

public class NiFile : PiecePack
{
	public NiHeader Header;

	public NiFooter Footer;

	public NiObject[] Blocks;

	public NiObject[] Roots;

	public byte[] ExtraData;

	public NiFile(GameArchiveFileInfo file)
		: base(file)
	{
	}

	public override void Load(byte[] data)
	{
		using MemoryStream input = new MemoryStream(data);
		NifReader r = new NifReader(input, this);
		Read(r);
	}

	public override byte[] Save()
	{
		return null;
	}

	private void Read(NifReader r)
	{
		Header = new NiHeader(r);
		if (!Header.IsValid)
		{
			return;
		}
		NiFileVersion version = Header.Version;
		List<NiObject> list = new List<NiObject>();
		Dictionary<uint, NiObject> dictionary = new Dictionary<uint, NiObject>();
		uint num = 0u;
		long num2 = r.Position;
		while (true)
		{
			if (version >= NiFileVersion.V20_3_0_3)
			{
				if (num2 != r.Position)
				{
					r.Position = num2;
				}
				num2 += Header.GetBlockSize(num);
			}
			if (r.Position == r.Length)
			{
				throw new Exception("Unexpected end of file!");
			}
			long position = r.Position;
			string text = "";
			uint num3 = 0u;
			uint num4 = 0u;
			if (version >= NiFileVersion.V5_0_0_1)
			{
				if (version <= NiFileVersion.V10_1_0_106)
				{
					num4 = r.ReadUInt32();
					if (num4 != 0)
					{
						if (version > NiFileVersion.V10_1_0_0)
						{
							throw new Exception("Unexpected data found instead of start block value!");
						}
						if (num4 <= 256)
						{
						}
					}
				}
				text = Header.GetBlockType(num);
				num3 = Header.GetBlockSize(num);
			}
			else
			{
				text = r.ReadString4bLen();
				if (text == null)
				{
					throw new Exception("Unable to read object type!");
				}
				if (text.Length < 6 || text.Length > 30)
				{
					throw new Exception("Error reading object type!");
				}
			}
			if (version < NiFileVersion.V3_3_0_13)
			{
				if (text == "Top Level Object")
				{
					continue;
				}
				if (text == "End Of File")
				{
					break;
				}
			}
			NiObject niObject = NiObject.Create(text, num3);
			if (niObject == null)
			{
				throw new Exception("Unable to create object of type " + text);
			}
			uint key = num;
			if (version < NiFileVersion.V3_3_0_13)
			{
				key = r.ReadUInt32();
			}
			niObject.File = this;
			niObject.BlockID = num;
			niObject.Read(r);
			list.Add(niObject);
			dictionary[key] = niObject;
			if (version >= NiFileVersion.V20_3_0_3)
			{
				_ = r.Position - position;
				_ = num3;
			}
			if (version >= NiFileVersion.V3_3_0_13)
			{
				num++;
				if (num >= Header.NumBlocks)
				{
					break;
				}
			}
			if (!(niObject is NiUnknown))
			{
			}
		}
		Blocks = list.ToArray();
		_ = r.Position;
		_ = r.Length;
		Footer = new NiFooter(r);
		if (Footer.Roots != null)
		{
			Roots = new NiObject[Footer.Roots.Length];
			for (int i = 0; i < Roots.Length; i++)
			{
				Roots[i] = Blocks[Footer.Roots[i]];
			}
		}
		else if (Blocks.Length != 0)
		{
			Roots = new NiObject[1] { Blocks[0] };
		}
		r.ResolvePtrs(dictionary);
		if (r.Position != r.Length)
		{
			ExtraData = r.ReadBytes((int)(r.Length - r.Position));
		}
		BuildPieces();
	}

	private void BuildPieces()
	{
		if (Roots == null)
		{
			return;
		}
		string fileName = Path.GetFileName(FileInfo?.Path ?? "");
		Pieces = new Dictionary<JenkHash, Piece>();
		for (int i = 0; i < Roots.Length; i++)
		{
			NiObject obj = Roots[i];
			NiObjectNET niObjectNET = obj as NiObjectNET;
			NiPiece niPiece = new NiPiece(obj);
			string obj2 = niObjectNET?.name ?? (fileName + i);
			uint num = JenkHash.GenHash(obj2);
			JenkIndex.Ensure(obj2, "NIF");
			Pieces[num] = niPiece;
			if (Piece == null)
			{
				Piece = niPiece;
			}
		}
	}
}
