using Vanta.Core.Numerics;
using Vanta.Core.Utilities;

namespace Vanta.Core.Engine;

public class TextureCreateFunc : MetaNode
{
	public string Name;

	public string ParamDef;

	public Colour OnePxColour;

	public ushort CheckerTileCount;

	public ushort CheckerTileSize;

	public Colour CheckerColourA;

	public Colour CheckerColourB;

	public Texture Texture;

	public void Read(MetaNodeReader reader)
	{
		Name = reader.ReadString("@Name");
		ParamDef = reader.ReadString("@ParamDef");
		string name = Name;
		if (!(name == "OnePx"))
		{
			if (name == "Checker")
			{
				CheckerTileCount = reader.ReadUInt16("@TileCount", 0);
				CheckerTileSize = reader.ReadUInt16("@TileSize", 0);
				CheckerColourA = Colour.FromAbgr(reader.ReadUInt32("@ColourA"));
				CheckerColourB = Colour.FromAbgr(reader.ReadUInt32("@ColourB"));
				if (string.IsNullOrEmpty(ParamDef))
				{
					Texture = Texture.CreateChecker(CheckerTileCount, CheckerTileSize, (uint)CheckerColourA.ToRgba(), (uint)CheckerColourB.ToRgba());
				}
			}
		}
		else
		{
			OnePxColour = Colour.FromAbgr(reader.ReadUInt32("@Colour"));
			if (string.IsNullOrEmpty(ParamDef))
			{
				Texture = Texture.CreateOnePx(OnePxColour);
			}
		}
	}

	public void Write(MetaNodeWriter writer)
	{
		writer.WriteString("@Name", Name);
		writer.WriteString("@ParamDef", ParamDef);
		string name = Name;
		if (!(name == "OnePx"))
		{
			if (name == "Checker")
			{
				writer.WriteUInt16("@TileCount", CheckerTileCount);
				writer.WriteUInt16("@TileSize", CheckerTileSize);
				writer.WriteString("@ColourA", "0x" + CheckerColourA.ToHexString());
				writer.WriteString("@ColourB", "0x" + CheckerColourB.ToHexString());
			}
		}
		else
		{
			writer.WriteString("@Colour", "0x" + OnePxColour.ToHexString());
		}
	}

	public Texture Instantiate(in ContentInstParams instParams)
	{
		string name = Name;
		if (!(name == "OnePx"))
		{
			if (name == "Checker")
			{
				return Texture.CreateChecker(CheckerTileCount, CheckerTileSize, (uint)CheckerColourA.ToRgba(), (uint)CheckerColourB.ToRgba());
			}
			return null;
		}
		return Texture.CreateOnePx(GetColourVal("Colour", in instParams, OnePxColour));
	}

	private Colour GetColourVal(string name, in ContentInstParams instParams, Colour defaultVal)
	{
		if (instParams.TryGetParamValue(name, ParamDef, out var valuevec))
		{
			return new Colour(valuevec);
		}
		return defaultVal;
	}
}
