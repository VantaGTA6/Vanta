using System.Text.RegularExpressions;
using Vanta.Core.Utilities;

namespace Vanta.Core.Formats.Nif;

public class NiHeader
{
	public string VersionStr;

	public NiFileVersion Version;

	public string Copyright1;

	public string Copyright2;

	public string Copyright3;

	public NiEndianness Endianness;

	public uint UserVersion;

	public uint UserVersion2;

	public uint NumBlocks;

	public uint Unknown0;

	public uint Unknown1;

	public string Creator;

	public string ExportInfo1;

	public string ExportInfo2;

	public string ExportInfo3;

	public ushort NumBlockTypes;

	public string[] BlockTypes;

	public ushort[] BlockTypeIndices;

	public uint[] BlockSizes;

	public uint NumStrings;

	public uint MaxStringLen;

	public string[] Strings;

	public uint NumGroups;

	public uint[] GroupSizes;

	public bool IsValid;

	public bool IsNDS;

	public bool IsGamebryo;

	public bool IsNetImmerse;

	public uint Unknown2;

	public NiHeader(NifReader r)
	{
		r.Header = this;
		VersionStr = r.ReadLine();
		IsNDS = VersionStr?.StartsWith("NDSNIF....@....@....") ?? false;
		IsGamebryo = VersionStr?.StartsWith("Gamebryo File Format") ?? false;
		IsNetImmerse = VersionStr?.StartsWith("NetImmerse File Format") ?? false;
		if (!IsNDS && !IsGamebryo && !IsNetImmerse)
		{
			return;
		}
		NiFileVersion version = NiFileVersion.UNKNOWN;
		int num = VersionStr.IndexOf(", Version ");
		if (num > 0)
		{
			MatchCollection matchCollection = Regex.Matches(VersionStr.Substring(num + 10), "25[0-5]|2[0-4][0-9]|1[0-9][0-9]|[1-9]?[0-9]");
			byte[] array = new byte[4];
			for (int i = 0; i < 4; i++)
			{
				Match match = ((i < matchCollection.Count) ? matchCollection[i] : null);
				if (match == null || !byte.TryParse(match.Value, out array[i]))
				{
					break;
				}
			}
			version = (NiFileVersion)((array[0] << 24) + (array[1] << 16) + (array[2] << 8) + array[3]);
		}
		Version = version;
		if (Version <= NiFileVersion.V3_1)
		{
			Copyright1 = r.ReadLine();
			Copyright2 = r.ReadLine();
			Copyright3 = r.ReadLine();
		}
		if (Version >= NiFileVersion.V3_3_0_13)
		{
			Version = (NiFileVersion)r.ReadUInt32();
			_ = Version;
		}
		if (Version >= NiFileVersion.V20_0_0_4)
		{
			Endianness = (NiEndianness)r.ReadByte();
		}
		if (Version >= NiFileVersion.V10_1_0_0)
		{
			UserVersion = r.ReadUInt32();
		}
		if (Version >= NiFileVersion.V3_3_0_13)
		{
			NumBlocks = r.ReadUInt32();
		}
		if (Version >= NiFileVersion.V10_1_0_0 && (UserVersion >= 10 || (UserVersion == 1 && Version != NiFileVersion.V10_2_0_0)))
		{
			UserVersion2 = r.ReadUInt32();
		}
		if (Version >= NiFileVersion.V30_0_0_2)
		{
			Unknown0 = r.ReadUInt32();
		}
		if (Version >= NiFileVersion.V10_0_1_2 && Version <= NiFileVersion.V10_0_1_2)
		{
			if (Version <= NiFileVersion.V10_0_1_2)
			{
				Unknown1 = r.ReadUInt32();
			}
			Creator = r.ReadString1bLen();
			ExportInfo1 = r.ReadString1bLen();
			ExportInfo2 = r.ReadString1bLen();
		}
		if (Version >= NiFileVersion.V10_1_0_0 && (UserVersion >= 10 || (UserVersion == 1 && Version != NiFileVersion.V10_2_0_0)))
		{
			if (Version <= NiFileVersion.V10_0_1_2)
			{
				Unknown1 = r.ReadUInt32();
			}
			Creator = r.ReadString1bLen();
			if (UserVersion2 > 130)
			{
				Unknown2 = r.ReadUInt32();
			}
			ExportInfo1 = r.ReadString1bLen();
			ExportInfo2 = r.ReadString1bLen();
			if (UserVersion2 == 130)
			{
				ExportInfo3 = r.ReadString1bLen();
			}
		}
		r.Endianess = ((Endianness == NiEndianness.BigEndian) ? DataEndianess.BigEndian : DataEndianess.LittleEndian);
		if (Version >= NiFileVersion.V10_0_1_0)
		{
			NumBlockTypes = r.ReadUInt16();
			BlockTypes = r.ReadString4bArr(NumBlockTypes);
			BlockTypeIndices = r.ReadUshorts(NumBlocks);
		}
		if (Version >= NiFileVersion.V20_2_0_7)
		{
			BlockSizes = r.ReadUints(NumBlocks);
		}
		if (Version >= NiFileVersion.V20_1_0_3)
		{
			NumStrings = r.ReadUInt32();
			MaxStringLen = r.ReadUInt32();
			Strings = r.ReadString4bArr(NumStrings);
		}
		if (Version >= NiFileVersion.V10_0_1_0)
		{
			NumGroups = r.ReadUInt32();
			GroupSizes = r.ReadUints(NumGroups);
		}
		r.Version = Version;
		r.UserVersion = UserVersion;
		r.UserVersion2 = UserVersion2;
		IsValid = true;
		switch (VersionStr)
		{
		}
		_ = VersionStr == "Gamebryo File Format, Version 20.2.0.7";
	}

	public string GetString(uint i)
	{
		if (Strings == null)
		{
			return null;
		}
		if (Strings.Length <= i)
		{
			return null;
		}
		return Strings[i];
	}

	public string GetBlockType(uint i)
	{
		if (BlockTypeIndices == null)
		{
			return null;
		}
		if (BlockTypes == null)
		{
			return null;
		}
		if (i < 0)
		{
			return null;
		}
		if (i >= BlockTypeIndices.Length)
		{
			return null;
		}
		ushort num = BlockTypeIndices[i];
		if (num < 0)
		{
			return null;
		}
		if (num >= BlockTypes.Length)
		{
			return null;
		}
		return BlockTypes[num];
	}

	public uint GetBlockSize(uint i)
	{
		if (BlockSizes == null)
		{
			return 0u;
		}
		if (i < 0)
		{
			return 0u;
		}
		if (i >= BlockSizes.Length)
		{
			return 0u;
		}
		return BlockSizes[i];
	}

	public override string ToString()
	{
		return VersionStr;
	}
}
